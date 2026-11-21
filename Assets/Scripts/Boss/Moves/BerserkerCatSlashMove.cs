using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 斜砍（T39）：從左上往右下砍，白光可擋，反應小，結束架式右後。數值讀 BerserkerCatSlashData。
    /// 從無啟動：抬手到左上（SlashRaise）→ 停頓 → 揮刀，預兆 telegraphTime；
    /// 從左上啟動（快速版，架刀、反手斬之後）：沒有抬手與停頓，預兆 quickTelegraphTime，一開始刀刃反光（BerserkerGlint）。
    /// 預兆開始時玩家不在近距離（中、遠）就是突進版：揮刀時往前踏 dashDistance，踏到玩家身前就停；地上的扇形畫在預計的落點。
    /// </summary>
    public class BerserkerCatSlashMove : BerserkerCatSwordMove
    {
        BerserkerCatSlashData Slash => Data as BerserkerCatSlashData;

        bool dash;

        /// <summary>這次是快速版（從左上啟動）。</summary>
        public bool IsQuick => CurrentStance == BerserkerCatStance.LeftShoulder;
        /// <summary>這次是突進版（預兆開始時玩家不在近距離）。</summary>
        public bool IsDash => dash;

        public override float TelegraphTime =>
            (IsQuick ? Slash.quickTelegraphTime : Data.telegraphTime) + (Boss != null ? Boss.Difficulty.telegraphBonus : 0f);

        protected override float LungeDistance => dash ? Slash.dashDistance : Sword.lungeDistance;
        protected override float LungeTime => dash ? Slash.dashDuration : Sword.lungeDuration;

        public override void BeginTelegraph()
        {
            dash = TargetRange() != BerserkerCatRange.Near;
            base.BeginTelegraph();
        }

        protected override void OnTelegraphStart()
        {
            if (IsQuick)
            {
                // 快速版：刀已經扛在左肩，只有刀刃反光
                Poser.GlintBlade();
                Impact(BossImpactKind.BerserkerGlint, Poser.SwordTip);
            }
            else Poser.SetMovePose(BerserkerCatMovePose.SlashRaise);
            if (Sword.bristleTail) Poser.SetTail(BerserkerCatTail.Bristle);
        }

        protected override void StartSwing()
        {
            // 從左肩先帶到左上方再砍下來，刀才會從前面掃過
            if (IsQuick) Poser.Swing(BerserkerCatMovePose.SlashFollow, Sword.swingTime, BerserkerCatMovePose.SlashRaise, 0.25f);
            else Poser.Swing(BerserkerCatMovePose.SlashFollow, Sword.swingTime);
        }
    }
}
