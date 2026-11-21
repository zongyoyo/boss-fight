using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 水平斬（T39）：（快）刀往更後方伸 →（小）停頓 →（極快）連帶身體轉 turns 圈的 360 度攻擊，半徑 reach（3 身位 = 2.7 m），反應大；
    /// 轉完慣性踉蹌（後搖 recoveryTime 0.8 秒，企劃書的懲罰窗口）。第二階段 30% 轉 2 圈是 T43。
    /// </summary>
    [CreateAssetMenu(fileName = "HorizontalSlash", menuName = "BossFight/Boss/Berserker Cat/Horizontal Slash")]
    public class BerserkerCatHorizontalSlashData : BerserkerCatSwordData
    {
        [Header("水平斬")]
        [Tooltip("轉幾圈")]
        [Min(1)] public int turns = 1;
        [Tooltip("刀尖刮地的火花每隔幾秒噴一次（預兆期間）")]
        [Min(0.02f)] public float sparkInterval = 0.08f;
    }
}
