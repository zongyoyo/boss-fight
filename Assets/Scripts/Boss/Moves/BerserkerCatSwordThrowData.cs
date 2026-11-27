using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 擲刃（T40，`docs/boss-berserker-cat.md`「7. 擲刃」）：（中）後仰蓄力 →（小）停頓 →（快）擲出，白光可擋，結束架式丟出。
    /// 預兆 telegraphTime：刀刃反光、鈴鐺急響，地上一條白色飛行路線跟著瞄準方向轉、從 Boss 往外填滿（使用者確認加的）；出手時鎖定方向，瞄準玩家當下的位置。
    /// 刀直線飛 flightSpeed m/s，飛到玩家當下的位置（最遠 maxRange；使用者確認），超出場地就插在邊緣；直接打中玩家照原路線飛完插地；
    /// 被格擋或盾反時彈開，插在玩家前方 deflectDistance（靠 Boss 那一側）。刀插地時出招結束，接後仰回正 recoveryTime。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "SwordThrow", menuName = "BossFight/Boss/Berserker Cat/Sword Throw")]
    public class BerserkerCatSwordThrowData : BerserkerCatMoveData
    {
        [Header("飛行")]
        [Tooltip("刀飛行的速度 (m/s)")]
        [Min(0.1f)] public float flightSpeed = 18f;
        [Tooltip("最遠飛多遠 (m)：8 身位 = 7.2；玩家比較近時插在玩家當下的位置")]
        [Min(0f)] public float maxRange = 7.2f;
        [Tooltip("撞到場地邊緣時插在邊緣往內多遠 (m)")]
        [Min(0f)] public float wallMargin = 0.6f;
        [Tooltip("被格擋時彈開，插在玩家前方多遠 (m)：2 身位 = 1.8")]
        [Min(0f)] public float deflectDistance = 1.8f;

        [Header("判定")]
        [Tooltip("刀的判定半徑 (m)：沿飛行路線掃過寬 2 × 這個值的方塊；地上的路線也是這個寬度")]
        [Min(0.05f)] public float hitRadius = 0.9f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 2.4f;

        [Header("受擊反應（T38）")]
        [Tooltip("打中玩家時的反應等級（企劃書：中）")]
        public HitReaction reaction = HitReaction.Medium;
    }
}
