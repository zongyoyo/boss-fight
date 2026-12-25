using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>肩撞（Dec 25）：左肩甲轉到前面 → 往前一撞，身體打開時刀已經拉到右後（結束架式），順勢接下一刀。白光可擋。</summary>
    public class BerserkerCatBashMove : BerserkerCatSwordMove
    {
        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerBash;

        protected override void OnTelegraphStart() => Poser.SetMovePose(BerserkerCatMovePose.BashWindup, TelegraphTime * 0.6f);

        protected override void StartSwing()
        {
            Poser.Swing(BerserkerCatMovePose.BashStrike, SwingDuration * 0.8f, null, 0.5f, BerserkerCatMovePose.BashSettle);
            DustAt(Boss.transform.position, 0.9f);
        }

        // 肩膀前面一圈被推開的氣浪，放在撞到底的位置
        protected override void SpawnSlashFx(Vector3 origin, Vector3 forward) =>
            TimedFx.Spawn(slashPrefab, origin + forward * (Mathf.Min(LungeDistance, RoomToTarget(forward)) + Boss.BodyRadius + 0.5f) + Vector3.up * slashHeight, Quaternion.LookRotation(forward), slashColor, slashSize);
    }
}
