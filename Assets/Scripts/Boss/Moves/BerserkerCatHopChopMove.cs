using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 躍肩劈（Dec 25）：從左上啟動，白光可擋，結束架式落地。數值讀 BerserkerCatHopChopData。
    /// 肩膀把刀頂起來 → 踮腳離地、刀拉到腦後停住 → 往前一小跳劈進地面（裂痕、碎土）。方向在拉滿之後還會跟，出刀才鎖。
    /// </summary>
    public class BerserkerCatHopChopMove : BerserkerCatSwordMove
    {
        [Header("砍進地面（視覺）")]
        [SerializeField] TimedFx crackPrefab;
        [SerializeField] [ColorUsage(true, true)] Color crackColor = new Color(0.05f, 0.03f, 0.03f, 0.9f);
        [Min(0f)] [SerializeField] float crackSize = 1.7f;

        BerserkerCatHopChopData Chop => Data as BerserkerCatHopChopData;
        float LiftTime => Windup(Chop.liftTime);
        public override float TelegraphTime => SplitTelegraph(Chop.liftTime);
        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerSlash;

        bool hanging;

        protected override void OnTelegraphStart()
        {
            hanging = false;
            Poser.SetMovePose(BerserkerCatMovePose.HopLift, LiftTime * 0.9f, 0f);
        }

        protected override void OnTelegraphTick(float dt)
        {
            if (Timer < LiftTime) return;
            if (!hanging)
            {
                hanging = true;
                Poser.SetMovePose(BerserkerCatMovePose.HopHang, (TelegraphTime - LiftTime) * 0.6f);
            }
            float u = Mathf.Clamp01((Timer - LiftTime) / Mathf.Max(0.01f, TelegraphTime - LiftTime));
            Lift(Chop.hopHeight * (1f - (1f - u) * (1f - u)));
        }

        protected override void OnActiveTick(float dt)
        {
            float u = Mathf.Clamp01(Timer / Mathf.Max(0.01f, SwingDuration));
            Lift(Chop.hopHeight * (1f - u * u));
        }

        protected override void StartSwing() => Poser.Swing(BerserkerCatMovePose.HopLand, SwingDuration, BerserkerCatMovePose.HopThrough, 0.5f);

        protected override void OnSwingEnd()
        {
            Lift(0f);
            Vector3 tip = OnGround(Boss.transform.position + StrikeDirection * (Sword.reach * 0.6f));
            Impact(BossImpactKind.BerserkerChop, tip);
            TimedFx.Spawn(crackPrefab, tip + Vector3.up * 0.03f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), crackColor, crackSize);
            DustAt(tip, 1.4f);
        }

        void Lift(float height)
        {
            var p = Boss.transform.position;
            p.y = GroundY + height;
            Boss.transform.position = p;
        }

        public override void End()
        {
            Lift(0f);
            base.End();
        }
    }
}
