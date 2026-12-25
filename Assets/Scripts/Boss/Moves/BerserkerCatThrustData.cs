using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>突刺（Dec 25）：中距起手的長直線。範圍是往前 reach × lineWidth 的長方形，其餘照 BerserkerCatSwordData。</summary>
    [CreateAssetMenu(fileName = "Thrust", menuName = "BossFight/Boss/Berserker Cat/Thrust")]
    public class BerserkerCatThrustData : BerserkerCatSwordData
    {
        [Header("突刺")]
        [Tooltip("預兆的最後幾秒方向鎖定（往旁邊閃就躲得過）")]
        [Min(0f)] public float lockTime = 0.15f;
    }
}
