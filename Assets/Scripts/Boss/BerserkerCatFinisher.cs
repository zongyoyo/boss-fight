using System;
using BossFight.Boss.Moves;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的終結技「墜月」的觸發與流程（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」、已確認事項）：Boss 根物件。數值讀墜月招式的 BerserkerCatMoonfallData。
    /// 鎖血：開打起 BossHealth.HealthFloor = 血量上限 × triggerHealthRatio（25%），墜月結束、力竭開始才解除；超過的傷害不算。
    /// 觸發：triggerPhase（第二階段）起血量降到鎖血線時記下，等目前的招打完（選擇器的收刀、等待、踱步不算招，直接觸發；暈眩中就等暈眩結束，跳過回整與怒吼）。
    /// 整場只觸發一次；觸發到力竭前 Boss 無敵（BossHealth.Invulnerable）、失衡凍結（BossStagger.Frozen）。
    /// 流程（每段用 BossController.StartScriptedMove 出，來源 MoveChoiceSource.Finisher；段與段之間 SuspendCombat，選擇器不會插招）：
    /// 1. 歸位（returnMove：怒吼的另一份資料，先後躍到場地中央再咆哮推開）→ crackGap 秒
    /// 2. 三裂：跳斬 crackCount 次（一般傷害），每次 crackGap 秒；落點交給 LandingFilter（離場地邊緣至少 slabEdgeMargin、岩板兩兩至少 slabSeparation，
    ///    玩家站著不動時往外偏），落地（OnLanded）後在圈心掀起一塊岩板（BerserkerCatSlab，寬面朝場地中心；還沒長出來時玩家站在腳底就挪開）→ moonGap 秒
    /// 3. 升月、膨脹（潛伏撲擊）、躍起砍下、墜落爆炸、落回中央（moonfallMove）
    /// 4. 力竭：解除鎖血與無敵、失衡值填滿、暈眩 exhaustStunTime 秒（之後照選擇器的規則回整 → 怒吼 → 無）。
    /// Boss 倒下（含 F6）時中止：岩板收掉、狀態還原。演出提示點用 OnCue 送給 BattleManager（流程狀態、音樂、慢動作、「月落」）與 Cutscene 層的 BerserkerCatFinisherStage（轉暗、紅光）。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class BerserkerCatFinisher : MonoBehaviour
    {
        [Tooltip("歸位：怒吼的另一份資料（leapToCenter）")]
        [SerializeField] BerserkerCatRoarMove returnMove;
        [Tooltip("三裂：跳斬（跟平常的跳斬同一招）")]
        [SerializeField] BerserkerCatJumpSlashMove crackMove;
        [Tooltip("升月、膨脹、躍起砍下、墜落爆炸、落回中央；數值也讀它的資料")]
        [SerializeField] BerserkerCatMoonfallMove moonfallMove;
        [Tooltip("三塊岩板（Awake 時脫離 Boss）")]
        [SerializeField] BerserkerCatSlab[] slabs = new BerserkerCatSlab[0];

        public enum Step { Armed, Pending, Return, CrackGap, Crack, MoonGap, Moonfall, Done }

        /// <summary>演出提示點與那一段的秒數。</summary>
        public event Action<BerserkerCatFinisherCue, float> OnCue;

        public Step Current { get; private set; } = Step.Armed;
        /// <summary>墜月從觸發到力竭之間（含等目前的招打完）。</summary>
        public bool Active => Current != Step.Armed && Current != Step.Done;
        /// <summary>即死的判定開著（BattleManager 用它認出「月落」）。</summary>
        public bool LethalWindow => moonfallMove != null && moonfallMove.LethalWindow;
        public int CrackIndex { get; private set; }
        public BerserkerCatMoonfallMove MoonfallMove => moonfallMove;
        public BerserkerCatMoonfallData Data => moonfallMove != null ? moonfallMove.Data as BerserkerCatMoonfallData : null;
        /// <summary>墜月即死後重試從哪個階段開始（0 起算）。</summary>
        public int RetryPhaseIndex => Data != null ? Mathf.Max(0, Data.retryFromPhase - 1) : 0;
        /// <summary>鎖血線（目前的血量上限 × triggerHealthRatio）。</summary>
        public float LockHealth => Data != null && health != null ? health.Max * Data.triggerHealthRatio : 0f;
        public System.Collections.Generic.IReadOnlyList<BerserkerCatSlab> Slabs => slabs;

        BossController boss;
        BossHealth health;
        BossStagger stagger;
        float gapTimer;
        bool exhaustPending;
        BerserkerCatSlab.State[] slabStates;

        void Awake()
        {
            boss = GetComponent<BossController>();
            health = GetComponent<BossHealth>();
            stagger = GetComponent<BossStagger>();
            if (Data == null) Debug.LogError("[狂戰貓] BerserkerCatFinisher 沒有接墜月招式（或資料不是 BerserkerCatMoonfallData），墜月不會觸發。", this);
            if (moonfallMove != null) moonfallMove.SetSlabs(slabs);
        }

        void OnEnable()
        {
            health.OnBossHealthChanged += HandleHealthChanged;
            boss.OnMoveFinished += HandleMoveFinished;
            boss.OnStateChanged += HandleStateChanged;
            if (crackMove != null) crackMove.OnLanded += HandleLanded;
            if (moonfallMove != null) moonfallMove.OnCue += Forward;
        }

        void OnDisable()
        {
            health.OnBossHealthChanged -= HandleHealthChanged;
            boss.OnMoveFinished -= HandleMoveFinished;
            boss.OnStateChanged -= HandleStateChanged;
            if (crackMove != null) crackMove.OnLanded -= HandleLanded;
            if (moonfallMove != null) moonfallMove.OnCue -= Forward;
        }

        void Start()
        {
            if (Current == Step.Armed && Data != null) health.HealthFloor = LockHealth;
        }

        void Forward(BerserkerCatFinisherCue cue, float seconds) => OnCue?.Invoke(cue, seconds);

        /// <summary>這一招是墜月的一段（F3 指定時改成觸發整個墜月）。</summary>
        public bool Owns(BossMove move) => move != null && (move == returnMove || move == moonfallMove);

        // ---------- 觸發 ----------

        void HandleHealthChanged(float current, float max)
        {
            if (Current != Step.Armed || Data == null) return;
            health.HealthFloor = LockHealth; // 血量上限被 F12 改過時跟著
            if (boss.HasStarted && boss.PhaseIndex + 1 >= Data.triggerPhase && current <= LockHealth + 0.01f)
            {
                Current = Step.Pending;
                TryBegin();
            }
        }

        void LateUpdate()
        {
            if (exhaustPending)
            {
                exhaustPending = false;
                if (Current == Step.Moonfall) Exhaust();
            }
            switch (Current)
            {
                case Step.Pending:
                    TryBegin();
                    break;
                case Step.CrackGap:
                case Step.MoonGap:
                    boss.FaceTarget(Time.deltaTime);
                    gapTimer -= Time.deltaTime;
                    if (gapTimer > 0f) break;
                    if (Current == Step.CrackGap) StartCrack();
                    else StartPart(Step.Moonfall, moonfallMove);
                    break;
            }
            KeepSlabsClear();
        }

        // 目前的招打完才開始：只有 Idle／ChooseMove（沒有招在跑）時；暈眩、轉階段中等它結束
        void TryBegin()
        {
            if (Current != Step.Pending || !boss.HasStarted) return;
            if (boss.State != BossState.Idle && boss.State != BossState.ChooseMove) return;
            if (returnMove == null || crackMove == null || moonfallMove == null) return;
            health.Invulnerable = true;
            if (stagger != null) stagger.Frozen = true;
            CrackIndex = 0;
            foreach (var s in slabs) if (s != null) s.HideImmediate();
            crackMove.LandingFilter = FilterLanding;
            OnCue?.Invoke(BerserkerCatFinisherCue.Triggered, 0f);
            StartPart(Step.Return, returnMove);
        }

        void StartPart(Step step, BossMove move)
        {
            Current = step;
            if (!boss.StartScriptedMove(move, MoveChoiceSource.Finisher))
            {
                Debug.LogWarning($"[狂戰貓] 墜月：{move.DisplayName} 出不了（Boss 狀態 {boss.State}），中止墜月。", this);
                Abort();
            }
        }

        void StartCrack()
        {
            OnCue?.Invoke(BerserkerCatFinisherCue.Crack, CrackIndex);
            StartPart(Step.Crack, crackMove);
        }

        void HandleMoveFinished(BossMove move)
        {
            var d = Data;
            switch (Current)
            {
                case Step.Return when move == returnMove:
                    Gap(Step.CrackGap, d.crackGap);
                    break;
                case Step.Crack when move == crackMove:
                    CrackIndex++;
                    if (CrackIndex < d.crackCount) Gap(Step.CrackGap, d.crackGap);
                    else Gap(Step.MoonGap, d.moonGap);
                    break;
                case Step.Moonfall when move == moonfallMove:
                    exhaustPending = true; // 等這一幀所有 OnMoveFinished 處理完（選擇器換到落地）再暈眩，暈眩才會進回整
                    break;
            }
        }

        // 段與段之間：停住選招（選擇器不會插招），面向玩家等 seconds 秒
        void Gap(Step step, float seconds)
        {
            Current = step;
            gapTimer = seconds;
            boss.SuspendCombat();
        }

        // 力竭：解除鎖血與無敵、失衡值填滿、暈眩
        void Exhaust()
        {
            var d = Data;
            Current = Step.Done;
            Release();
            if (stagger != null) stagger.FillImbalance();
            boss.Stun(d.exhaustStunTime);
            OnCue?.Invoke(BerserkerCatFinisherCue.Exhausted, d.exhaustStunTime);
        }

        void Release()
        {
            health.HealthFloor = 0f;
            health.Invulnerable = false;
            if (stagger != null) stagger.Frozen = false;
            if (crackMove != null) crackMove.LandingFilter = null;
        }

        void Abort()
        {
            exhaustPending = false;
            bool wasActive = Active;
            Current = Step.Done;
            Release();
            foreach (var s in slabs) if (s != null) s.Crumble(Data != null ? Data.slabCrumbleTime : 0.01f);
            if (wasActive) OnCue?.Invoke(BerserkerCatFinisherCue.Aborted, 0f);
        }

        void HandleStateChanged(BossState state)
        {
            if (state == BossState.Defeated && Current != Step.Done) Abort();
        }

        // ---------- 岩板 ----------

        // 三裂的落點：離場地邊緣至少 slabEdgeMargin、跟已經掀起的岩板至少 slabSeparation（往外推開）；推不開就在已有岩板周圍找最近的合格點
        Vector3 FilterLanding(Vector3 p)
        {
            var d = Data;
            Vector3 c = boss.ArenaCenter;
            float inner = Mathf.Max(0f, (boss.Arena != null ? boss.Arena.radius : d.slabEdgeMargin * 2f) - d.slabEdgeMargin);
            Vector3 q = ClampRadial(p, c, inner);
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (var s in slabs)
                {
                    if (s == null || !s.InUse) continue;
                    Vector3 off = Flat(q - s.Center);
                    if (off.magnitude >= d.slabSeparation) continue;
                    Vector3 dir = off.sqrMagnitude > 1e-4f ? off.normalized : OutwardOf(s.Center, c);
                    q = ClampRadial(s.Center + dir * d.slabSeparation, c, inner);
                }
            }
            if (Fits(q, d.slabSeparation)) return q;

            // 角落裡推不開：在每塊岩板周圍（剛好 slabSeparation）找離原本的點最近、又都合格的位置
            const int Samples = 32;
            float best = float.PositiveInfinity;
            Vector3 pick = q;
            foreach (var s in slabs)
            {
                if (s == null || !s.InUse) continue;
                for (int i = 0; i < Samples; i++)
                {
                    float a = i * Mathf.PI * 2f / Samples;
                    Vector3 cand = s.Center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (d.slabSeparation + 0.01f);
                    if (Flat(cand - c).magnitude > inner || !Fits(cand, d.slabSeparation)) continue;
                    float dist = Flat(cand - p).sqrMagnitude;
                    if (dist < best)
                    {
                        best = dist;
                        pick = cand;
                    }
                }
            }
            return pick;
        }

        bool Fits(Vector3 q, float separation)
        {
            foreach (var s in slabs)
            {
                if (s != null && s.InUse && Flat(q - s.Center).magnitude < separation - 0.01f) return false;
            }
            return true;
        }

        void HandleLanded(Vector3 center)
        {
            if (Current != Step.Crack || CrackIndex >= slabs.Length || slabs[CrackIndex] == null) return;
            var d = Data;
            var slab = slabs[CrackIndex];
            Vector3 toCenter = Flat(boss.ArenaCenter - center);
            Vector3 facing = toCenter.sqrMagnitude > 0.25f ? toCenter.normalized : Flat(boss.transform.forward).normalized;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            moonfallMove.ShadowMapping(out float shadowScale, out float shadowOffset, out float shadowMax);
            slab.SetShadowMapping(shadowScale, shadowOffset, shadowMax);
            slab.Raise(center, Quaternion.LookRotation(facing), d.slabWidth, d.slabHeight, d.slabThickness, d.slabRiseDelay, d.slabRiseTime);
        }

        // 還沒長出來的岩板：玩家站在腳底就沿厚度方向挪開（玩家被跳斬打到、正被推開時常常還在原地）；開始破土時送 BerserkerSlabRise（碎石聲、震動）
        void KeepSlabsClear()
        {
            if (slabStates == null || slabStates.Length != slabs.Length) slabStates = new BerserkerCatSlab.State[slabs.Length];
            for (int i = 0; i < slabs.Length; i++)
            {
                var s = slabs[i];
                if (s == null) continue;
                if (s.Current == BerserkerCatSlab.State.Rising && slabStates[i] != BerserkerCatSlab.State.Rising)
                    boss.NotifyImpact(BossImpactKind.BerserkerSlabRise, s.Center + Vector3.up);
                slabStates[i] = s.Current;
            }
            var target = boss.Target;
            if (target == null) return;
            float r = boss.TargetBodyRadius + 0.1f;
            foreach (var s in slabs)
            {
                if (s == null || s.Current != BerserkerCatSlab.State.Waiting || !s.FootprintContains(target.position, r)) continue;
                Vector3 local = s.transform.InverseTransformPoint(target.position);
                float sign = local.z >= 0f ? -1f : 1f;
                float need = s.Thickness * 0.5f + r - Mathf.Abs(local.z) + 0.05f;
                s.MoveTo(s.Center + s.transform.forward * (sign * need));
            }
        }

        // ---------- Debug ----------

        /// <summary>Debug：不管血量，下一次能出招時觸發墜月（F3 指定墜月）。已經觸發過就重新開放一次。</summary>
        public void DebugTrigger()
        {
            if (Active || Data == null) return;
            health.HealthFloor = Mathf.Min(LockHealth, health.Current);
            Current = Step.Pending;
            TryBegin();
        }

        /// <summary>Debug：解除鎖血、不再觸發（F6 勝利前）。</summary>
        public void DebugDisarm()
        {
            if (Active) Abort();
            Current = Step.Done;
            Release();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 ClampRadial(Vector3 p, Vector3 c, float radius)
        {
            Vector3 off = Flat(p - c);
            if (off.magnitude > radius) off = off.normalized * radius;
            return new Vector3(c.x + off.x, p.y, c.z + off.z);
        }

        Vector3 OutwardOf(Vector3 point, Vector3 c)
        {
            Vector3 o = Flat(point - c);
            if (o.sqrMagnitude > 1e-4f) return o.normalized;
            Vector3 f = Flat(boss.transform.forward);
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }
    }
}
