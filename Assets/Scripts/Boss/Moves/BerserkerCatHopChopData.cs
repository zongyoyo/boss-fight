using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 躍肩劈（Dec 25）：刀扛左肩時的慢招，騙太早格擋、太早閃的人。預兆 = 頂起來 liftTime →（其餘）踮著腳往後拉滿 → 往前一小跳劈進地面。
    /// 範圍是往前 reach × lineWidth 的長方形，其餘照 BerserkerCatSwordData。
    /// </summary>
    [CreateAssetMenu(fileName = "HopChop", menuName = "BossFight/Boss/Berserker Cat/Hop Chop")]
    public class BerserkerCatHopChopData : BerserkerCatSwordData
    {
        [Header("躍肩劈")]
        [Tooltip("把刀從左肩頂起來的時間（秒），算在預兆裡")]
        [Min(0f)] public float liftTime = 0.3f;
        [Tooltip("拉滿時離地多高 (m)")]
        [Min(0f)] public float hopHeight = 0.45f;
    }
}
