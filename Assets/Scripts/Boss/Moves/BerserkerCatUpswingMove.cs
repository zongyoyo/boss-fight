using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 上斬（T39）：右後啟動，（小）停頓：重踏揚起塵土、刀尖拖在地上噴火花、尾巴豎直炸毛（BerserkerScrape）→（極快）從身後貼地往前往上斬，
    /// 帶起土石（BerserkerUpswing），白光可擋，反應極大，結束架式上。數值讀 BerserkerCatUpswingData。
    /// 攻擊帶著畫面停頓（DamageInfo.hitStop，被打方播）：擋下 0.10 秒、命中擊飛 0.15 秒接慢動作；被擋下時另外送 BerserkerUpswingClash（中度震動）。
    /// 被格擋後跳斬 +20、命中擊飛後改理毛或收刀，由選擇器照 BerserkerCatMoveData 的派生欄位處理。
    /// </summary>
    public class BerserkerCatUpswingMove : BerserkerCatSwordMove
    {
        BerserkerCatUpswingData Upswing => Data as BerserkerCatUpswingData;

        float sparkTimer;

        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerUpswing;

        protected override void OnTelegraphStart()
        {
            base.OnTelegraphStart();
            sparkTimer = 0f;
            Vector3 stomp = Boss.transform.position + Boss.transform.forward * 1.15f - Boss.transform.right * 0.45f; // 左爪拍下去的地方
            DustAt(stomp);
            Impact(BossImpactKind.BerserkerScrape, OnGround(stomp));
        }

        protected override void OnTelegraphTick(float dt)
        {
            sparkTimer -= dt;
            if (sparkTimer > 0f) return;
            sparkTimer = Upswing.sparkInterval;
            SparkAtTip();
        }

        protected override void StartSwing() =>
            Poser.Swing(followPose, Sword.swingTime, BerserkerCatMovePose.UpswingThrough, 0.4f);

        // 接了跳劈追擊時，擊飛的玩家在最高點滯空，讓 Boss 跳到比玩家高再劈下（Dec 11）
        protected override DamageInfo BuildDamage() =>
            base.BuildDamage().WithHitStop(Upswing.HitStop).WithAirHang(CatData.followUpIfLaunched != null ? Upswing.launchHangTime : 0f);

        protected override void SpawnSlashFx(Vector3 origin, Vector3 forward)
        {
            base.SpawnSlashFx(origin, forward);
            // 刀從地面撩起，帶起一些土石
            DustAt(origin + forward * (Sword.reach * 0.35f), 1.2f);
            DustAt(origin + forward * (Sword.reach * 0.7f), 0.9f);
        }

        protected override void OnHitReported(in HitReport report)
        {
            if (report.result == DamageResult.Blocked)
                Impact(BossImpactKind.BerserkerUpswingClash, report.hurtbox != null ? report.hurtbox.Center : Boss.transform.position);
        }
    }
}
