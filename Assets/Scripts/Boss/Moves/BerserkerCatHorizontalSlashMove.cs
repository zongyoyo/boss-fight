using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 水平斬（T39）：落地或右後啟動，（快）刀往更後方伸、身體扭轉、刀尖拖地噴火花、尾巴豎直（BerserkerScrape）→（小）停頓 →
    /// （極快）連帶身體轉一整圈（Poser.Spin），以 Boss 為圓心 360 度、半徑 reach，白光可擋，反應大；放一圈刀光與塵土（BerserkerSpin）。
    /// 轉完踉蹌（後搖，Stumble 姿勢），結束架式無。數值讀 BerserkerCatHorizontalSlashData。
    /// </summary>
    public class BerserkerCatHorizontalSlashMove : BerserkerCatSwordMove
    {
        [Header("塵土圈（視覺）")]
        [Tooltip("轉一圈時地上揚起幾團塵土")]
        [Min(0)] [SerializeField] int dustCount = 8;

        BerserkerCatHorizontalSlashData SpinData => Data as BerserkerCatHorizontalSlashData;

        float sparkTimer;

        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerSpin;

        protected override void OnTelegraphStart()
        {
            base.OnTelegraphStart();
            sparkTimer = 0f;
            Impact(BossImpactKind.BerserkerScrape, OnGround(Poser.SwordTip));
        }

        protected override void OnTelegraphTick(float dt)
        {
            sparkTimer -= dt;
            if (sparkTimer > 0f) return;
            sparkTimer = SpinData.sparkInterval;
            SparkAtTip();
        }

        protected override void StartSwing()
        {
            Poser.Swing(followPose, Sword.swingTime * 0.25f);
            Poser.Spin(Sword.swingTime, SpinData.turns);
        }

        protected override void SpawnSlashFx(Vector3 origin, Vector3 forward)
        {
            // 360 度的環狀刀光（平放的圓環），地面同步掃出一圈塵土
            if (slashPrefab != null)
                TimedFx.Spawn(slashPrefab, origin + Vector3.up * slashHeight, Quaternion.LookRotation(forward), slashColor, slashSize);
            for (int i = 0; i < dustCount; i++)
            {
                float a = i * Mathf.PI * 2f / Mathf.Max(1, dustCount);
                DustAt(origin + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Sword.reach * 0.8f), 0.8f);
            }
        }

        public override void BeginRecovery()
        {
            base.BeginRecovery();
            Poser.SetMovePose(BerserkerCatMovePose.Stumble); // 轉完收不住，踉蹌
        }
    }
}
