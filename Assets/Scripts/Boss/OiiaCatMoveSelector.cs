using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// OIIA 貓的連招選招（接在 BossController 的 moveSelector 欄位），規則讀 OiiaCatComboData。
    /// 一輪：第一招照距離、冷卻、權重抽 → 進入破綻時決定接不接、接哪一招（follows）；要接就把破綻縮到 linkRecovery，省下的秒數記著 →
    /// 最後一招的破綻 = 招式自己的 ＋ 這一輪省下的（反擊的時間不會因為連招變少）；這一輪轉了 dizzySpins 次以上就自己轉暈。
    /// 一輪結束後壓低身體繞著玩家走 BossPhaseData.RandomInterval 秒，再開始下一輪；玩家在背後時可能直接甩尾巴。
    /// 階段的固定開場序列（BossController.NextOpeningMove）優先，照順序一招一招出，不連招；玩家太近時先用 retreatMove 跳開。
    /// 選好的接招到了要出手時距離不對，就從同一招的 follows 改挑；都不行就收招，省下的破綻補在繞圈的時間上。
    /// 頭暈、硬直、轉階段、F3 指定的招都會結束這一輪。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class OiiaCatMoveSelector : MonoBehaviour, IBossMoveSelector
    {
        [SerializeField] OiiaCatComboData data;
        [SerializeField] OiiaCatPoser poser;
        [Tooltip("繞著玩家走時身體往走的方向轉幾度（頭還是看著玩家），純視覺")]
        [SerializeField] float prowlHeading = 48f;
        [Tooltip("起步、停下、換方向時走速每秒變化多少倍")]
        [Min(0.1f)] [SerializeField] float prowlEase = 5f;

        enum Activity
        {
            /// <summary>這一幀要挑一輪的第一招。</summary>
            Choosing,
            /// <summary>正在出招（或剛出完、頭暈剛結束）。</summary>
            Attacking,
            /// <summary>選好接招了，停一下再出。</summary>
            Linking,
            /// <summary>一輪之間：繞著玩家走。</summary>
            Prowling,
        }

        BossController boss;
        Activity activity;
        BossMove chained, opener, goal;
        OiiaCatComboData.Rule rule;    // 目前（剛出完）這一招的規則
        bool combo;                    // 目前這一招是連招的一部分（不是開場序列、F3、進場招式）
        bool dizzy, trimmed;
        int moves, spins;
        float saved, trim, timer, duration, approach, side = 1f, pace, turnTimer;
        readonly List<BossMove> options = new List<BossMove>();
        readonly List<float> weights = new List<float>();

        public BossMove ChainedMove => chained;
        /// <summary>這一輪出了幾招、省下多少破綻（Debug、測試讀）。</summary>
        public int ComboCount => moves;
        public float SavedRecovery => saved;
        public OiiaCatComboData Data => data;

        void Awake() => boss = GetComponent<BossController>();

        void OnEnable()
        {
            boss.OnMoveChosen += HandleChosen;
            boss.OnStateChanged += HandleState;
            boss.OnPhaseChanged += HandlePhase;
        }

        void OnDisable()
        {
            boss.OnMoveChosen -= HandleChosen;
            boss.OnStateChanged -= HandleState;
            boss.OnPhaseChanged -= HandlePhase;
        }

        // ---------- 事件 ----------

        void HandleChosen(BossMoveChoice choice)
        {
            bool linked = chained != null && choice.move == chained && choice.source == MoveChoiceSource.Stance;
            if (!linked) ClearCombo();
            combo = choice.source == MoveChoiceSource.Stance;
            if (combo && !linked) opener = choice.move;
            chained = null;
            trimmed = false;
            rule = RuleOf(choice.move);
            if (rule == null || rule.counts) moves++;
            if (choice.move.Spins) spins++;
            activity = Activity.Attacking;
            Stop();
        }

        void HandleState(BossState state)
        {
            switch (state)
            {
                case BossState.Recovery:
                    PlanNext();
                    break;
                case BossState.Stunned:
                case BossState.Flinched:
                case BossState.Transition:
                case BossState.Defeated:
                    ClearCombo();
                    activity = Activity.Attacking;
                    Stop();
                    break;
            }
        }

        void HandlePhase(BossPhaseData phase)
        {
            if (!boss.HasStarted) return;
            ClearCombo();
            activity = Activity.Attacking;
        }

        void ClearCombo()
        {
            chained = null;
            rule = null;
            combo = dizzy = trimmed = false;
            moves = spins = 0;
            saved = trim = 0f;
        }

        // ---------- 接招 ----------

        // 剛進入破綻（招式的 BeginRecovery 還沒跑）：決定接不接、接哪一招
        void PlanNext()
        {
            if (!combo || rule == null) return;
            var phase = boss.Phase;
            if (rule.move == data.retreatMove && boss.NextOpeningMove != null) // 為了開場序列拉開距離的：接那一招
            {
                chained = boss.NextOpeningMove;
                return;
            }
            bool more = !rule.counts || moves < phase.comboMin || moves < phase.comboMax && Random.value < phase.chainChance;
            if (more) chained = PickFollow();
            dizzy = chained == null && spins >= data.dizzySpins;
            if (dizzy) poser.SetWobble(true);
        }

        BossMove PickFollow()
        {
            float distance = boss.DistanceToTarget;
            bool rear = TargetAngle > data.rearAngle;
            options.Clear();
            weights.Clear();
            foreach (var f in rule.follows)
            {
                var move = Find(f.move);
                if (move == null || f.weight <= 0f || !Linkable(move, distance)) continue;
                options.Add(move);
                weights.Add(f.weight * (rear && f.move == data.rearMove ? data.rearLinkScale : 1f));
            }
            return Draw();
        }

        public float Recovery(BossMove move, float full)
        {
            if (!combo) return full;
            if (chained == null) return Mathf.Max(full, dizzy ? data.dizzyTime : 0f) + saved;
            float kept = Mathf.Min(full, rule.linkRecovery);
            trim = full - kept;
            trimmed = true;
            return kept;
        }

        // ---------- 選招 ----------

        public bool TryChoose(float dt, float distance, out BossMove move, out int candidateCount)
        {
            move = null;
            candidateCount = 0;
            if (data == null || poser == null) return false;
            switch (activity)
            {
                case Activity.Attacking:
                    if (trimmed) saved += trim;
                    trimmed = false;
                    if (chained != null) BeginLink();
                    else BeginProwl(0f);
                    break;
                case Activity.Linking:
                    timer += dt;
                    if (timer < duration) Prowl(dt, distance);
                    break;
                case Activity.Prowling:
                    timer += dt;
                    Prowl(dt, distance);
                    if (timer >= duration) StartChoosing();
                    break;
            }
            if (activity == Activity.Linking && timer >= duration) return TryLink(distance, out move, out candidateCount);
            return activity == Activity.Choosing && TryOpen(dt, distance, out move, out candidateCount);
        }

        void BeginLink()
        {
            var phase = boss.Phase;
            activity = Activity.Linking;
            timer = 0f;
            duration = rule.counts && Random.value < phase.slowLinkChance ? Random.Range(phase.slowLinkMin, Mathf.Max(phase.slowLinkMin, phase.slowLinkMax)) : 0f;
            PickSide();
        }

        bool TryLink(float distance, out BossMove move, out int count)
        {
            move = chained;
            count = 1;
            if (chained == boss.NextOpeningMove || Linkable(chained, distance)) return true;
            chained = PickFollow();
            move = chained;
            count = options.Count;
            if (chained != null) return true;
            BeginProwl(saved); // 接不成：省下的破綻補在繞圈的時間上
            return false;
        }

        bool TryOpen(float dt, float distance, out BossMove move, out int count)
        {
            count = 0;
            move = boss.NextOpeningMove;
            var phase = boss.Phase;
            if (move != null)
            {
                if (move.Data.InRange(distance)) return true;
                var retreat = Find(data.retreatMove);
                if (distance < move.Data.minDistance && retreat != null && Usable(retreat, distance))
                {
                    move = retreat;
                    count = 1;
                    return true;
                }
                Approach(move, distance, dt);
                if (approach >= phase.repositionTimeout)
                {
                    boss.SkipOpeningMove();
                    approach = 0f;
                }
                move = null;
                return false;
            }

            var pool = data.PoolOf(phase);
            if (pool == null) return false;
            options.Clear();
            weights.Clear();
            goal = null;
            float nearest = float.PositiveInfinity;
            foreach (var r in pool.rules)
            {
                var m = Find(r.move);
                float weight = m != null ? m.Data.WeightAt(distance) * r.opener * (m == opener ? data.openerRepeatScale : 1f) : 0f;
                if (weight <= 0f || !m.CanChoose || !boss.IsReady(m)) continue;
                float gap = m.Data.DistanceToRange(distance);
                if (gap <= 0f)
                {
                    options.Add(m);
                    weights.Add(weight);
                }
                else if (gap < nearest)
                {
                    nearest = gap;
                    goal = m;
                }
            }
            count = options.Count;
            move = Draw();
            if (move != null) return true;
            if (goal == null) // 全部在冷卻：繼續繞
            {
                approach = 0f;
                Prowl(dt, distance);
                return false;
            }
            Approach(goal, distance, dt);
            if (approach < phase.repositionTimeout) return false;
            move = goal; // 玩家一直拉開或貼著：不等了，直接出
            count = 1;
            return true;
        }

        void Approach(BossMove move, float distance, float dt)
        {
            approach += dt;
            pace = 0f;
            poser.SetHeading(0f);
            boss.FaceTarget(dt);
            boss.WalkTowardRange(move.Data, distance, dt);
        }

        // ---------- 繞著玩家走 ----------

        void BeginProwl(float extra)
        {
            ClearCombo();
            timer = 0f;
            duration = boss.Phase.RandomInterval() + extra;
            activity = Activity.Prowling;
            PickSide();
            // 玩家貪刀站在背後：不繞圈，直接甩尾巴
            var rear = Find(data.rearMove);
            if (extra > 0f || boss.NextOpeningMove != null || rear == null || TargetAngle <= data.rearAngle || Random.value >= data.rearChance) return;
            if (!Usable(rear, boss.DistanceToTarget)) return;
            chained = rear;
            duration = 0f;
            activity = Activity.Linking;
        }

        void StartChoosing()
        {
            activity = Activity.Choosing;
            approach = 0f;
        }

        void PickSide()
        {
            side = Random.value < 0.5f ? -1f : 1f;
            turnTimer = Random.Range(data.prowlTurnMin, Mathf.Max(data.prowlTurnMin, data.prowlTurnMax));
        }

        void Prowl(float dt, float distance)
        {
            boss.FaceTarget(dt);
            var target = boss.Target;
            if (target == null || boss.Phase.stationary) return;
            turnTimer -= dt;
            if (turnTimer <= 0f) PickSide();
            Vector3 to = Flat(target.position - transform.position);
            if (to.sqrMagnitude < 1e-4f) return;
            Vector3 dir = to.normalized, tangent = Vector3.Cross(Vector3.up, dir);
            float off = distance - data.prowlDistance;
            float radial = Mathf.Abs(off) <= data.prowlSlack ? 0f : Mathf.Clamp(off / 2f, -1f, 1f);
            pace = Mathf.MoveTowards(pace, side, prowlEase * dt);
            Vector3 step = (tangent * pace + dir * radial).normalized * (Mathf.Max(Mathf.Abs(pace), Mathf.Abs(radial)) * boss.Phase.moveSpeed * data.prowlSpeed * dt);
            Vector3 next = boss.ClampToArena(transform.position + step);
            if (Flat(next - transform.position).magnitude < step.magnitude * 0.5f) side = -side; // 走到牆邊：換邊
            transform.position = next;
            poser.SetAct(OiiaCatAct.Prowl);
            poser.SetHeading(prowlHeading * pace);
        }

        // 不走了（開始出招、被打斷）：收掉走路的姿勢，下一招才不會歪著身體出
        void Stop()
        {
            pace = 0f;
            approach = 0f;
            poser.SetAct(OiiaCatAct.None);
            poser.SetHeading(0f);
        }

        // ---------- 共用 ----------

        /// <summary>玩家的方向離正前方幾度。</summary>
        float TargetAngle => boss.Target != null ? Vector3.Angle(Flat(transform.forward), Flat(boss.Target.position - transform.position)) : 0f;

        bool Usable(BossMove move, float distance) => move.CanChoose && boss.IsReady(move) && move.Data.InRange(distance);

        // 接招：玩家追近了一點也算
        bool Linkable(BossMove move, float distance) => Usable(move, distance < move.Data.minDistance ? Mathf.Min(distance + data.linkSlack, move.Data.minDistance) : distance);

        OiiaCatComboData.Rule RuleOf(BossMove move)
        {
            var pool = data != null ? data.PoolOf(boss.Phase) : null;
            if (pool == null) return null;
            foreach (var r in pool.rules) if (r.move == move.Data) return r;
            return null;
        }

        BossMove Find(BossMoveData d)
        {
            if (d == null) return null;
            foreach (var m in boss.Moves) if (m.Data == d) return m;
            return null;
        }

        // options、weights 加權抽一個；沒有候選是 null
        BossMove Draw()
        {
            float total = 0f;
            foreach (float w in weights) total += w;
            if (total <= 0f) return null;
            float r = Random.value * total;
            for (int i = 0; i < options.Count; i++)
            {
                r -= weights[i];
                if (r < 0f) return options[i];
            }
            return options[options.Count - 1];
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
