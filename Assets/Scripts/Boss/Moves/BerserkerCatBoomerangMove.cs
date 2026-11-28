using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 回旋擲刃（T43）：第二階段，上或右後啟動，白光可擋，結束架式右後（不進入丟出）。數值讀 BerserkerCatBoomerangData。
    /// 預兆：後仰（ThrowWindup）、刀刃反光、鈴鐺急響並轉向玩家；地上一個白圈（判定半徑）在手前方由中心往外填滿。BossController 照 canBlock 送白光與叮聲。
    /// 出招：手上的刀變成場上的刀（BerserkerCatFieldSword.Boomerang），去程沿弧線穿過玩家當下的位置飛到折返點、回程從另一側彎回手上；
    /// 去程、回程各開一次判定（格擋方向與擊退以刀的位置為來源，所以回程從背後來時要轉身才擋得到），被格擋照樣飛完。
    /// 地上的白圈一直跟著刀（看得到的白圈就是判定）；回程折返前 returnWarning 秒再閃一次白光與叮聲（Telegraph）。鈴鐺全程標示刀的位置（場上的刀每 0.12 秒在刀的位置響）。
    /// 刀飛行時 Boss 緩步逼近玩家；刀回到手上（BerserkerCatch）出招結束，接後搖。被打斷時刀直接收回。
    /// 第二階段外觀：殘影帶紅色火星（這招只在第二階段出，所以一直帶）。
    /// 這裡的數字（火星顏色、大小、間隔）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatBoomerangMove : BerserkerCatMove
    {
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("紅色火星（視覺）")]
        [SerializeField] TimedFx emberPrefab;
        [SerializeField] [ColorUsage(true, true)] Color emberColor = new Color(5f, 0.9f, 0.4f, 1f);
        [Min(0f)] [SerializeField] float emberSize = 0.35f;
        [Min(0.01f)] [SerializeField] float emberInterval = 0.05f;

        BerserkerCatBoomerangData Boom => Data as BerserkerCatBoomerangData;

        GroundTelegraph area;
        bool thrown, caught, warned;
        float emberTimer;

        /// <summary>刀已經回到手上。</summary>
        public bool Caught => caught;

        void Awake()
        {
            if (Boom == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatBoomerangData。", this);
            if (FieldSword == null) Debug.LogError($"[狂戰貓] {name} 沒有接場上的刀（BerserkerCatFieldSword），回旋擲刃不會丟出刀。", this);
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
            }
        }

        void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
        }

        void OnEnable()
        {
            if (FieldSword == null) return;
            FieldSword.OnHit += HandleHit;
            FieldSword.OnCaught += HandleCaught;
        }

        void OnDisable()
        {
            if (FieldSword == null) return;
            FieldSword.OnHit -= HandleHit;
            FieldSword.OnCaught -= HandleCaught;
        }

        public override float TelegraphTime => SplitTelegraph(Boom.leanTime);

        public override void BeginTelegraph()
        {
            thrown = caught = warned = false;
            Poser.SetMovePose(BerserkerCatMovePose.ThrowWindup);
            Poser.GlintBlade();
            Impact(BossImpactKind.BerserkerGlint, Poser.SwordTip);
            if (Bell != null) Bell.Rattle(TelegraphTime);
            if (area != null)
            {
                area.ShowCircle(MarkerPoint(), Boom.hitRadius, Data.canBlock);
                area.SetFill(0f);
            }
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            if (area == null) return;
            area.MoveCircle(MarkerPoint(), Boom.hitRadius);
            area.SetFill(TelegraphTime > 0f ? Boss.StateTime / TelegraphTime : 1f);
        }

        public override void BeginActive()
        {
            var b = Boom;
            if (Bell != null) Bell.StopRattle();
            Poser.Swing(BerserkerCatMovePose.ThrowRelease, 0.12f);
            Poser.SetSwordHeld(false);
            Impact(BossImpactKind.BerserkerThrow, Poser.GripPosition);
            if (area != null)
            {
                area.SetFill(1f);
                area.Strike();
            }
            if (FieldSword == null)
            {
                HandleCaught(); // 沒接場上的刀（Console 已經報錯）：直接當作接回來
                return;
            }

            Vector3 origin = OnGround(Boss.transform.position);
            Vector3 aim = AimDirection();
            var target = Boss.Target;
            float reach = target != null ? Mathf.Min(Flat(target.position - origin).magnitude, b.maxRange) : b.maxRange;
            Vector3 through = RayToArenaEdge(origin, aim, reach, b.wallMargin);
            // 折返點：玩家後方 overshoot、往隨機一側偏 sideOffset；不出場地
            Vector3 side = Vector3.Cross(Vector3.up, aim) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 apex = OnGround(Boss.ClampToArena(through + aim * b.overshoot + side * b.sideOffset, b.wallMargin));
            thrown = true;
            FieldSword.Boomerang(Poser.GripPosition, through, apex, side, b.returnCurve, () => Poser.GripPosition,
                                 b.outTime, b.returnTime, b.flightHeight,
                                 new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: b.reaction), b.hitRadius, b.hitHeight);
            Poser.ClearMovePose();
        }

        public override bool TickActive(float dt)
        {
            if (caught) return true;
            var b = Boom;
            // 刀飛行時緩步逼近玩家
            Boss.FaceTarget(dt);
            var target = Boss.Target;
            if (target != null)
            {
                Vector3 to = Flat(target.position - Boss.transform.position);
                if (to.sqrMagnitude > 1e-4f)
                {
                    Vector3 dir = to.normalized;
                    float step = Mathf.Min(b.approachSpeed * dt, RoomToTarget(dir, b.approachStopGap));
                    if (step > 0f) Boss.transform.position = Boss.ClampToArena(Boss.transform.position + dir * step);
                }
            }
            if (FieldSword != null && FieldSword.Current == BerserkerCatFieldSword.State.Boomerang)
            {
                Vector3 pos = FieldSword.transform.position;
                if (area != null) area.MoveCircle(OnGround(pos), b.hitRadius);
                // 回程折返前再預告一次（招式中途的預兆：白光、叮聲）
                if (!warned && !FieldSword.Returning && FieldSword.TimeToTurn <= b.returnWarning)
                {
                    warned = true;
                    Telegraph(Data.canBlock, b.returnWarning);
                }
                emberTimer -= dt;
                if (emberTimer <= 0f && emberPrefab != null)
                {
                    emberTimer = emberInterval;
                    TimedFx.Spawn(emberPrefab, pos + Random.insideUnitSphere * 0.4f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), emberColor, emberSize);
                }
            }
            return caught;
        }

        public override void End()
        {
            if (Bell != null) Bell.StopRattle();
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.SetSwordHeld(null);
            Poser.ResetPose();
        }

        public override void Interrupt()
        {
            // 刀還在飛就收回（暈眩、轉階段時選擇器也會收回）
            if (thrown && !caught && FieldSword != null) FieldSword.Recall();
            base.Interrupt();
        }

        void HandleHit(HitReport report)
        {
            if (Boss.CurrentMove != this) return;
            ReportHit(report);
        }

        void HandleCaught()
        {
            if (caught) return;
            caught = true;
            Poser.SetSwordHeld(null);
            Impact(BossImpactKind.BerserkerCatch, Poser.GripPosition);
            if (area != null) area.Hide();
        }

        Vector3 AimDirection()
        {
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - Boss.transform.position) : Vector3.zero;
            if (to.sqrMagnitude < 1e-4f) to = Flat(Boss.transform.forward);
            return to.normalized;
        }

        // 預兆時的白圈：手前方（刀出手的地方）
        Vector3 MarkerPoint() => OnGround(Boss.transform.position + Flat(Boss.transform.forward).normalized * (Boss.BodyRadius + Boom.hitRadius));
    }
}
