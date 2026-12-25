using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 擲刃（T40）：上或右後啟動，白光可擋，結束架式丟出。數值讀 BerserkerCatSwordThrowData。
    /// 預兆：後仰蓄力（ThrowWindup）、刀刃反光、鈴鐺急響（BerserkerCatBell.Rattle）並轉向玩家；地上一條白色飛行路線（寬 2 × hitRadius）跟著瞄準方向轉、從 Boss 往外填滿。
    /// 出招：鎖定方向，手上的刀變成場上的刀（BerserkerCatFieldSword.Throw）飛向玩家當下的位置（最遠 maxRange、超出場地插在邊緣）；
    /// 被格擋或盾反時刀彈開，插在玩家前方 deflectDistance；直接打中照原路線飛完。刀插地時把刀插點交給選擇器、出招結束，接後仰回正（recoveryTime）。
    /// End 收掉路線與姿勢；被打斷時刀還在飛就收回（暈眩、轉階段時選擇器也會收回）。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatSwordThrowMove : BerserkerCatMove
    {
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;
        [Tooltip("刀插地時揚起的塵土（視覺）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.3f, 0.26f, 0.28f, 0.7f);
        [Min(0f)] [SerializeField] float dustSize = 1.2f;

        BerserkerCatSwordThrowData Throw => Data as BerserkerCatSwordThrowData;

        GroundTelegraph area;
        Vector3 aimDir;
        bool thrown, stuck, deflected;

        /// <summary>刀已經插在地上（出招結束）。</summary>
        public bool Stuck => stuck;
        /// <summary>這次被格擋彈開了。</summary>
        public bool Deflected => deflected;

        void Awake()
        {
            if (Throw == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatSwordThrowData。", this);
            if (FieldSword == null) Debug.LogError($"[狂戰貓] {name} 沒有接場上的刀（BerserkerCatFieldSword），擲刃不會丟出刀。", this);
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
            FieldSword.OnStuck += HandleStuck;
        }

        void OnDisable()
        {
            if (FieldSword == null) return;
            FieldSword.OnHit -= HandleHit;
            FieldSword.OnStuck -= HandleStuck;
        }

        public override void BeginTelegraph()
        {
            thrown = stuck = deflected = false;
            Poser.SetMovePose(BerserkerCatMovePose.ThrowWindup, TelegraphTime * 0.55f);
            Poser.GlintBlade();
            Impact(BossImpactKind.BerserkerGlint, Poser.SwordTip);
            if (Bell != null) Bell.Rattle(TelegraphTime);
            aimDir = AimDirection();
            if (area != null) area.ShowRect(OnGround(Boss.transform.position), aimDir, PlannedEnd(aimDir).distance, Throw.hitRadius * 2f, Data.canBlock);
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            aimDir = AimDirection();
            if (area == null) return;
            area.MoveRect(OnGround(Boss.transform.position), aimDir, PlannedEnd(aimDir).distance, Throw.hitRadius * 2f);
            area.SetFill(TelegraphTime > 0f ? Boss.StateTime / TelegraphTime : 1f);
        }

        public override void BeginActive()
        {
            var t = Throw;
            aimDir = AimDirection();
            var plan = PlannedEnd(aimDir);
            if (Bell != null) Bell.StopRattle();
            Poser.Swing(BerserkerCatMovePose.ThrowRelease, 0.14f, BerserkerCatMovePose.ThrowThrough, 0.35f);
            Poser.SetSwordHeld(false);
            if (area != null)
            {
                area.MoveRect(OnGround(Boss.transform.position), aimDir, plan.distance, t.hitRadius * 2f);
                area.SetFill(1f);
                area.Strike();
                // 試玩回饋 4：出手就淡出，飛行中的刀本身就是提示（留到插地會擋住視線）
                area.Hide();
            }
            Impact(BossImpactKind.BerserkerThrow, Poser.GripPosition);
            if (FieldSword == null)
            {
                // 沒接場上的刀：直接當作插在終點（Console 已經報錯）
                HandleStuck(plan.point);
                return;
            }
            thrown = true;
            FieldSword.Throw(Poser.GripPosition, plan.point, t.flightSpeed,
                             new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: t.reaction), t.hitRadius, t.hitHeight);
        }

        public override bool TickActive(float dt) => stuck;

        public override void BeginRecovery() => Poser.SetMovePose(BerserkerCatMovePose.ThrowSettle, 0.25f, 0f);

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
            // 刀還在飛就收回（插好的刀由選擇器在暈眩、轉階段時收回）
            if (thrown && !stuck && FieldSword != null) FieldSword.Recall();
            base.Interrupt();
        }

        void HandleHit(HitReport report)
        {
            if (Boss.CurrentMove != this) return;
            ReportHit(report);
            if (deflected || (report.result != DamageResult.Blocked && report.result != DamageResult.Parried)) return;
            deflected = true;
            Vector3 player = report.hurtbox != null ? report.hurtbox.transform.position : FieldSword.transform.position;
            Vector3 back = OnGround(Boss.ClampToArena(player - aimDir * Throw.deflectDistance, Throw.wallMargin));
            FieldSword.Deflect(back);
        }

        void HandleStuck(Vector3 point)
        {
            if (stuck) return;
            stuck = true;
            if (Selector != null) Selector.SetSwordPoint(point);
            Impact(BossImpactKind.BerserkerSwordStick, point);
            TimedFx.Spawn(dustPrefab, point + Vector3.up * 0.2f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            if (area != null) area.Hide();
        }

        Vector3 AimDirection()
        {
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - Boss.transform.position) : Vector3.zero;
            if (to.sqrMagnitude < 1e-4f) to = Flat(Boss.transform.forward);
            return to.normalized;
        }

        // 刀的終點：玩家當下的位置（最遠 maxRange），超出場地就插在邊緣
        (Vector3 point, float distance) PlannedEnd(Vector3 dir)
        {
            var t = Throw;
            Vector3 origin = OnGround(Boss.transform.position);
            var target = Boss.Target;
            float reach = target != null ? Mathf.Min(Flat(target.position - origin).magnitude, t.maxRange) : t.maxRange;
            Vector3 point = RayToArenaEdge(origin, dir, reach, t.wallMargin);
            return (point, Flat(point - origin).magnitude);
        }
    }
}
