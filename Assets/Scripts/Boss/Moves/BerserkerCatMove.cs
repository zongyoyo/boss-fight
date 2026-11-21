using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂戰貓招式的基底（T37）：接好同一隻貓的 BerserkerCatPoser（姿勢、肢體提示）、BerserkerCatMoveSelector（架式、刀插點）
    /// 與 BerserkerCatData（T39：基準傷害），資料是 BerserkerCatMoveData（啟動與結束架式、傷害倍率、失衡值、派生）。
    /// 招式正常結束後由選擇器把架式換成 endStance；招式自己在出手的那一刻換姿勢（Poser.SetStance、SetMovePose、Swing）。
    /// T37 的假招式與 T39 起的真招式都繼承這個類別。
    /// </summary>
    public abstract class BerserkerCatMove : BossMove
    {
        [Tooltip("狂戰貓的程序化姿勢")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("架式選招（目前架式、刀插點）")]
        [SerializeField] BerserkerCatMoveSelector selector;
        [Tooltip("狂戰貓的整體數值（基準傷害）")]
        [SerializeField] BerserkerCatData catData;

        protected BerserkerCatPoser Poser => poser;
        protected BerserkerCatMoveSelector Selector => selector;
        protected BerserkerCatMoveData CatData => Data as BerserkerCatMoveData;
        /// <summary>這招一下的傷害：基準傷害 × 傷害倍率。</summary>
        protected float Damage => (catData != null ? catData.baseDamage : 0f) * (CatData != null ? CatData.damageMultiplier : 0f);
        /// <summary>目前的架式（沒有選擇器時當成無）。</summary>
        protected BerserkerCatStance CurrentStance => selector != null ? selector.Stance : BerserkerCatStance.None;

        /// <summary>玩家離狂戰貓身體表面的距離分級（沒有選擇器時算近）。</summary>
        protected BerserkerCatRange TargetRange()
        {
            if (selector == null || selector.Data == null) return BerserkerCatRange.Near;
            float gap = Mathf.Max(0f, Boss.DistanceToTarget - Boss.BodyRadius);
            return selector.Data.RangeOf(gap);
        }
    }
}
