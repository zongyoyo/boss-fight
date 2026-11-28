using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂嵐旋斬（T43）：第二階段，落地或右後啟動，白光可擋，結束架式上。數值讀 BerserkerCatWhirlwindData。
    /// 預兆：刀拖地後拉蓄力（SpinWindup）、刀尖刮地火花（BerserkerScrape）、尾巴豎直炸毛、鈴鐺連響並轉向玩家；第一圈的白圈畫在第一圈的落點，跟著轉向移動、預兆結束時鎖定。
    /// 出招：模型連續轉 spinCount 圈（Poser.Spin），每圈先推進到落點、最後 hitWindow 秒在落點開圓形判定（白圈填滿那一刻），放環狀刀光、旋風煙塵與 BerserkerWhirl；
    /// 下一圈的方向在這一圈開始時決定（往玩家轉、受 turnSpeed 限制），白圈也在那時畫好，所以每圈有一圈以上的預警。最後一圈開始時畫收尾的扇形，
    /// 轉完上撩收尾（UpswingFollow，扇形判定、反應極大，BerserkerUpswing）。判定的位置是畫出來的圈，Boss 被玩家擋住推不到時判定照樣在圈上。
    /// 每一下被格擋的失衡值由 DamageInfo.imbalance 帶給失衡規則（每圈 8、收尾 20）。End／Interrupt 收掉判定、範圍與姿勢。
    /// 這裡的數字（刀光、火花、煙塵的大小與顏色）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatWhirlwindMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("攻擊判定（招式的子物件，每圈擺到落點），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成三份輪流用）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("特效（視覺）")]
        [Tooltip("每圈的環狀刀光")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(3f, 3f, 3f, 1f);
        [Min(0f)] [SerializeField] float ringSize = 2.4f;
        [Tooltip("收尾上撩的刀光")]
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(3f, 3f, 3f, 1f);
        [Min(0f)] [SerializeField] float slashSize = 3.3f;
        [Tooltip("火花（刀尖刮地）與紅色火星")]
        [SerializeField] TimedFx sparkPrefab;
        [SerializeField] [ColorUsage(true, true)] Color sparkColor = new Color(4f, 2.6f, 1f, 1f);
        [SerializeField] [ColorUsage(true, true)] Color emberColor = new Color(5f, 0.9f, 0.4f, 1f);
        [Min(0f)] [SerializeField] float sparkSize = 0.5f;
        [Tooltip("旋風狀的煙塵")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.55f, 0.47f, 0.38f, 0.7f);
        [Min(0f)] [SerializeField] float dustSize = 1.4f;
        [Min(0)] [SerializeField] int dustPerSpin = 6;

        BerserkerCatWhirlwindData Whirl => Data as BerserkerCatWhirlwindData;

        readonly GroundTelegraph[] areas = new GroundTelegraph[3];
        // 每一圈：方向、起點、落點與它的白圈；收尾的方向與扇形
        Vector3[] headings = new Vector3[0], starts = new Vector3[0], centers = new Vector3[0];
        GroundTelegraph[] spinAreas = new GroundTelegraph[0];
        GroundTelegraph finisherArea;
        Vector3 finisherHeading;
        float timer, sparkTimer;
        int spin, nextArea;
        bool hitOpen, finishing, finisherDrawn;

        /// <summary>現在在第幾圈（0 起算）；收尾時等於 spinCount。</summary>
        public int CurrentSpin => finishing ? Whirl.spinCount : spin;

        void Awake()
        {
            if (Whirl == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatWhirlwindData。", this);
            if (telegraphPrefab == null) return;
            for (int i = 0; i < areas.Length; i++)
            {
                areas[i] = Instantiate(telegraphPrefab);
                areas[i].name = $"{name}_Telegraph{i + 1}";
            }
        }

        void OnDestroy()
        {
            foreach (var a in areas)
            {
                if (a != null) Destroy(a.gameObject);
            }
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.OnHit += ReportHit;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= ReportHit;
        }

        public override float TelegraphTime => SplitTelegraph(Whirl.chargeTime);

        // ---------- 預兆 ----------

        public override void BeginTelegraph()
        {
            var w = Whirl;
            int n = Mathf.Max(1, w.spinCount);
            headings = new Vector3[n];
            starts = new Vector3[n];
            centers = new Vector3[n];
            spinAreas = new GroundTelegraph[n];
            finisherArea = null;
            finisherDrawn = finishing = hitOpen = false;
            timer = sparkTimer = 0f;
            spin = 0;
            nextArea = 0;

            Poser.SetMovePose(BerserkerCatMovePose.SpinWindup);
            Poser.SetTail(BerserkerCatTail.Bristle);
            if (Bell != null) Bell.Rattle(TelegraphTime);
            Impact(BossImpactKind.BerserkerScrape, OnGround(Poser.SwordTip));

            headings[0] = Facing();
            Plan(0, OnGround(Boss.transform.position));
            spinAreas[0] = DrawCircle(centers[0]);
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            timer += dt;
            // 第一圈的方向跟著轉向，預兆結束時鎖定
            headings[0] = Facing();
            Plan(0, OnGround(Boss.transform.position));
            if (spinAreas[0] != null)
            {
                spinAreas[0].MoveCircle(centers[0], Whirl.spinRadius);
                spinAreas[0].SetFill(timer / FirstHitAt);
            }
            sparkTimer -= dt;
            if (sparkTimer <= 0f)
            {
                sparkTimer = Whirl.sparkInterval;
                Spark(Poser.SwordTip, sparkColor);
            }
        }

        // 預兆開始到第一圈開判定的時間（白圈從預兆開始填到這裡）
        float FirstHitAt => Mathf.Max(0.01f, TelegraphTime + Mathf.Max(0f, Whirl.spinTime - Whirl.hitWindow));

        // ---------- 出招 ----------

        public override void BeginActive()
        {
            var w = Whirl;
            timer = 0f;
            if (Bell != null) Bell.StopRattle();
            Poser.Swing(BerserkerCatMovePose.SpinStrike, w.spinTime * 0.3f);
            Poser.Spin(w.spinTime * w.spinCount, w.spinCount);
            StartSpin(0);
        }

        public override bool TickActive(float dt)
        {
            var w = Whirl;
            timer += dt;
            if (!finishing)
            {
                float local = timer - spin * w.spinTime;
                float move = Mathf.Max(0.01f, w.spinTime - w.hitWindow);
                // 推進到這一圈的落點（先快後慢），被玩家擋住就停
                float u = Mathf.Clamp01(local / move);
                Vector3 want = Vector3.Lerp(starts[spin], centers[spin], 1f - (1f - u) * (1f - u));
                Vector3 step = Flat(want - Boss.transform.position);
                if (step.sqrMagnitude > 1e-8f)
                {
                    float room = RoomToTarget(step.normalized, w.stopGap);
                    Boss.transform.position = Boss.ClampToArena(Boss.transform.position + step.normalized * Mathf.Min(step.magnitude, room));
                }
                Boss.transform.rotation = Quaternion.LookRotation(headings[spin]);
                UpdateFills();
                if (!hitOpen && local >= move) OpenSpinHit();
                if (local >= w.spinTime)
                {
                    CloseHit();
                    if (spin + 1 < w.spinCount) StartSpin(spin + 1);
                    else StartFinisher();
                }
                return false;
            }

            float t = timer - w.spinCount * w.spinTime;
            if (t < w.finisherTime) return false;
            CloseHit();
            return true;
        }

        public override void BeginRecovery() => CloseHit();

        public override void End()
        {
            CloseHit();
            foreach (var a in areas)
            {
                if (a != null) a.HideImmediate();
            }
            if (Bell != null) Bell.StopRattle();
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        // 一圈開始：鎖定這一圈的方向（已經在上一圈開始時決定），畫下一圈的白圈（最後一圈開始時畫收尾的扇形）
        void StartSpin(int index)
        {
            var w = Whirl;
            spin = index;
            starts[index] = OnGround(Boss.transform.position);
            if (index + 1 < w.spinCount)
            {
                headings[index + 1] = TurnToward(headings[index]);
                Plan(index + 1, centers[index]);
                spinAreas[index + 1] = DrawCircle(centers[index + 1]);
            }
            else if (!finisherDrawn)
            {
                finisherDrawn = true;
                finisherHeading = TurnToward(headings[index]);
                finisherArea = NextArea();
                if (finisherArea != null)
                {
                    finisherArea.ShowSector(centers[index], finisherHeading, w.finisherReach, w.finisherArc, finisherArea.ColorFor(Data.canBlock));
                    finisherArea.SetFill(0f);
                }
            }
            if (index > 0) Impact(BossImpactKind.BerserkerWhirl, Boss.transform.position + Vector3.up * 1.5f);
        }

        // 下一圈的白圈從畫出來（這一圈開始）填到它開判定：一圈 + 推進的時間
        float SpinLead => Mathf.Max(0.01f, Whirl.spinTime + Mathf.Max(0f, Whirl.spinTime - Whirl.hitWindow));

        // 還沒開判定的白圈與收尾扇形：從畫出來的那一刻填到開判定的那一刻
        void UpdateFills()
        {
            var w = Whirl;
            for (int k = spin; k < spinAreas.Length; k++)
            {
                if (spinAreas[k] == null || (k == spin && hitOpen)) continue;
                float fill = k == 0 ? (TelegraphTime + timer) / FirstHitAt : (timer - (k - 1) * w.spinTime) / SpinLead;
                spinAreas[k].SetFill(fill);
            }
            if (finisherArea != null && finisherDrawn)
                finisherArea.SetFill((timer - (w.spinCount - 1) * w.spinTime) / Mathf.Max(0.01f, w.spinTime));
        }

        void OpenSpinHit()
        {
            var w = Whirl;
            hitOpen = true;
            Vector3 c = centers[spin];
            if (hitbox != null)
            {
                hitbox.transform.SetPositionAndRotation(c, Quaternion.LookRotation(headings[spin]));
                hitbox.SetCylinder(new Vector3(0f, w.hitHeight * 0.5f, 0f), w.spinRadius, w.hitHeight);
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, CatData.blockImbalance,
                                               reaction: w.spinReaction, blockPushDistance: w.blockPushDistance));
            }
            if (spinAreas[spin] != null)
            {
                spinAreas[spin].SetFill(1f);
                spinAreas[spin].Strike();
            }
            // 第一圈的衝擊在出招一開始已經有刀光；每圈都放環狀刀光、旋風煙塵
            if (spin == 0) Impact(BossImpactKind.BerserkerWhirl, c + Vector3.up * 1.5f);
            TimedFx.Spawn(ringPrefab, c + Vector3.up * 1.2f, Quaternion.LookRotation(headings[spin]), ringColor, ringSize);
            for (int i = 0; i < dustPerSpin; i++)
            {
                float a = (i + spin * 0.5f) * Mathf.PI * 2f / Mathf.Max(1, dustPerSpin);
                TimedFx.Spawn(dustPrefab, c + new Vector3(Mathf.Sin(a), 0.25f, Mathf.Cos(a)) * (w.spinRadius * 0.75f),
                              Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            }
            for (int i = 0; i < 3; i++) Spark(c + Random.insideUnitSphere * w.spinRadius * 0.6f + Vector3.up * 1f, emberColor);
        }

        void StartFinisher()
        {
            var w = Whirl;
            finishing = true;
            Boss.transform.rotation = Quaternion.LookRotation(finisherHeading);
            Poser.Swing(BerserkerCatMovePose.UpswingFollow, w.finisherTime);
            Vector3 origin = OnGround(Boss.transform.position);
            if (hitbox != null)
            {
                // 收尾的扇形畫在最後一圈的落點，判定也在那裡
                hitbox.transform.SetPositionAndRotation(centers[w.spinCount - 1], Quaternion.LookRotation(finisherHeading));
                hitbox.SetSector(new Vector3(0f, w.hitHeight * 0.5f, 0f), w.finisherReach, w.hitHeight + 1f, w.finisherArc);
                hitbox.Activate(new DamageInfo(BaseDamage * w.finisherMultiplier, Data.canBlock, Data.canParry, w.finisherImbalance,
                                               reaction: w.finisherReaction));
                hitOpen = true;
            }
            if (finisherArea != null)
            {
                finisherArea.SetFill(1f);
                finisherArea.Strike();
            }
            TimedFx.Spawn(slashPrefab, origin + finisherHeading * (w.finisherReach * 0.35f) + Vector3.up * 1.4f,
                          Quaternion.LookRotation(finisherHeading) * Quaternion.Euler(0f, 0f, 90f), slashColor, slashSize);
            Impact(BossImpactKind.BerserkerUpswing, origin + finisherHeading * (w.finisherReach * 0.5f) + Vector3.up * 1.4f);
            for (int i = 0; i < 4; i++) Spark(origin + finisherHeading * (w.finisherReach * (0.4f + 0.15f * i)) + Vector3.up * (0.6f + 0.5f * i), emberColor);
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen)
            {
                if (finishing) { if (finisherArea != null) finisherArea.Hide(); }
                else if (spin < spinAreas.Length && spinAreas[spin] != null) spinAreas[spin].Hide();
            }
            hitOpen = false;
        }

        // ---------- 工具 ----------

        // 第 index 圈的落點：從 from 沿那一圈的方向推進 spinAdvance，不出場地
        void Plan(int index, Vector3 from)
        {
            centers[index] = OnGround(Boss.ClampToArena(from + headings[index] * Whirl.spinAdvance));
        }

        Vector3 Facing()
        {
            Vector3 f = Flat(Boss.transform.forward);
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }

        // 往玩家轉，一圈最多轉 turnSpeed × spinTime 度
        Vector3 TurnToward(Vector3 from)
        {
            var target = Boss.Target;
            if (target == null) return from;
            Vector3 to = Flat(target.position - Boss.transform.position);
            if (to.sqrMagnitude < 1e-4f) return from;
            float maxRad = Whirl.turnSpeed * Whirl.spinTime * Mathf.Deg2Rad;
            Vector3 next = Vector3.RotateTowards(from, to.normalized, maxRad, 0f);
            next.y = 0f;
            return next.sqrMagnitude > 1e-6f ? next.normalized : from;
        }

        GroundTelegraph DrawCircle(Vector3 center)
        {
            var a = NextArea();
            if (a == null) return null;
            a.ShowCircle(center, Whirl.spinRadius, Data.canBlock);
            a.SetFill(0f);
            return a;
        }

        GroundTelegraph NextArea()
        {
            if (areas[0] == null) return null;
            var a = areas[nextArea % areas.Length];
            nextArea++;
            return a;
        }

        void Spark(Vector3 position, Color color)
        {
            if (sparkPrefab == null) return;
            position.y = Mathf.Max(GroundY + 0.05f, position.y);
            TimedFx.Spawn(sparkPrefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), color, sparkSize);
        }
    }
}
