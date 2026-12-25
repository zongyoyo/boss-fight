using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 拖刀衝斬（Dec 25）：遠距起手。預兆 = 壓低 telegraphTime → 拖著刀衝到玩家面前（runSpeed，最多 runTimeMax 秒）→ 煞住 brakeTime（方向鎖定），接著一刀斜撩。
    /// 地上的扇形從一開始就畫在預計煞住的地方，整段預兆填滿。撩斬的數值是 BerserkerCatSwordData 那一組。
    /// </summary>
    [CreateAssetMenu(fileName = "DragSlash", menuName = "BossFight/Boss/Berserker Cat/Drag Slash")]
    public class BerserkerCatDragSlashData : BerserkerCatSwordData
    {
        [Header("拖刀衝刺")]
        [Tooltip("衝刺的速度 (m/s)")]
        [Min(0.1f)] public float runSpeed = 11f;
        [Tooltip("最多衝幾秒（玩家更遠時衝不到，靠撩斬的踏步補）")]
        [Min(0f)] public float runTimeMax = 0.9f;
        [Tooltip("衝到離玩家的身體還剩這個空隙 (m) 就煞住")]
        [Min(0f)] public float stopGap = 1.4f;
        [Tooltip("煞住到出刀（秒）；這段時間方向鎖定，往旁邊閃就躲得過")]
        [Min(0f)] public float brakeTime = 0.25f;
        [Tooltip("煞車時往前滑的距離 (m)")]
        [Min(0f)] public float brakeSlide = 0.6f;
    }
}
