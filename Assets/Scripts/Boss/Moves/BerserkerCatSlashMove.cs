using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 斜砍（T39）：從左上往右下砍，白光可擋，反應小，結束架式右後。數值讀 BerserkerCatSlashData。
    /// 從無啟動：先往左腰拉（SlashGather）→ 甩到左上（SlashRaise）→ 停頓 → 揮刀，預兆 telegraphTime；
    /// 從左上啟動（快速版，架刀、反手斬之後）：沒有抬手與停頓，預兆 quickTelegraphTime，一開始刀刃反光（BerserkerGlint）。
    /// 預兆開始時玩家不在近距離（中、遠）就是突進版：揮刀時往前踏 dashDistance，踏到玩家身前就停；地上的扇形畫在預計的落點。
    /// </summary>
    public class BerserkerCatSlashMove : BerserkerCatSwordMove
    {
        BerserkerCatSlashData Slash => Data as BerserkerCatSlashData;

        /// <summary>兩段蓄力各占預兆的比例（視覺）。</summary>
        const float GatherShare = 0.36f, RaiseShare = 0.4f;

        bool dash, raised;

        /// <summary>這次是快速版（從左上啟動）。</summary>
        public bool IsQuick => CurrentStance == BerserkerCatStance.LeftShoulder;
        /// <summary>這次是突進版（預兆開始時玩家不在近距離）。</summary>
        public bool IsDash => dash;

        public override float TelegraphTime =>
            Windup(IsQuick ? Slash.quickTelegraphTime : Data.telegraphTime) + TelegraphBonus;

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
                // 快速版：刀已經扛在左肩，刀刃反光、身體往左擰緊
                Poser.GlintBlade();
                Impact(BossImpactKind.BerserkerGlint, Poser.SwordTip);
            }
            // 從無起手分兩段：先往左腰拉，再甩上左肩（raised 之後才算抬手）
            raised = IsQuick;
            if (IsQuick) Poser.SetMovePose(BerserkerCatMovePose.SlashRaise, TelegraphTime * 0.7f);
            else Poser.SetMovePose(BerserkerCatMovePose.SlashGather, TelegraphTime * GatherShare, 0f);
            if (Sword.bristleTail) Poser.SetTail(BerserkerCatTail.Bristle);
        }

        protected override void OnTelegraphTick(float dt)
        {
            if (raised || Timer < TelegraphTime * GatherShare) return;
            raised = true;
            Poser.SetMovePose(BerserkerCatMovePose.SlashRaise, TelegraphTime * RaiseShare);
        }

        protected override void StartSwing() =>
            Poser.Swing(BerserkerCatMovePose.SlashFollow, Sword.swingTime, BerserkerCatMovePose.SlashThrough, 0.4f);
    }
}
