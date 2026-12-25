using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 突刺（Dec 25）：刀平拉到右腰、左手瞄準 → 弓步刺出一條窄而長的直線。白光可擋，結束架式右後。
    /// 預兆最後 lockTime 秒鎖住方向，刀刃反光一閃就是鎖住的那一刻。
    /// </summary>
    public class BerserkerCatThrustMove : BerserkerCatSwordMove
    {
        BerserkerCatThrustData Thrust => Data as BerserkerCatThrustData;
        bool locked;

        protected override bool TracksTarget => !locked;
        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerThrust;

        protected override void OnTelegraphStart()
        {
            locked = false;
            Poser.SetMovePose(BerserkerCatMovePose.ThrustWindup, TelegraphTime * 0.6f);
        }

        protected override void OnTelegraphTick(float dt)
        {
            if (locked || Timer < TelegraphTime - Thrust.lockTime) return;
            locked = true;
            Poser.GlintBlade();
        }

        protected override void StartSwing()
        {
            Poser.Swing(BerserkerCatMovePose.ThrustStrike, SwingDuration * 0.7f, null, 0.5f, BerserkerCatMovePose.ThrustSettle);
            DustAt(Boss.transform.position);
        }

        // 一道往前的長矛形刀光（prefab 長 1 m，沿 +Z）
        protected override void SpawnSlashFx(Vector3 origin, Vector3 forward) =>
            TimedFx.Spawn(Poser.BladeFx(slashPrefab), origin + forward * (Boss.BodyRadius * 0.5f) + Vector3.up * slashHeight, Quaternion.LookRotation(forward), slashColor, Sword.reach);
    }
}
