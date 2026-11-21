using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 架刀（T39）：（中）抬刀扛到左肩（預兆 BossMoveData.telegraphTime，不送預兆閃光與預兆音效：沒有傷害）→ 維持 holdTimeMin–holdTimeMax 秒（隨機），
    /// 期間刀身微光，玩家不在近距離時緩步逼近（速度讀 BerserkerCatStanceData.slowApproachSpeed）；放刀前 glintLead 秒刀刃反光一閃。
    /// 結束架式左上（接快速斜砍）。不計入連段。
    /// </summary>
    [CreateAssetMenu(fileName = "Guard", menuName = "BossFight/Boss/Berserker Cat/Guard")]
    public class BerserkerCatGuardData : BerserkerCatMoveData
    {
        [Header("架刀")]
        [Tooltip("維持最短幾秒")]
        [Min(0f)] public float holdTimeMin = 0.3f;
        [Tooltip("維持最長幾秒")]
        [Min(0f)] public float holdTimeMax = 1.5f;
        [Tooltip("放刀前幾秒刀刃反光")]
        [Min(0f)] public float glintLead = 0.15f;
        [Tooltip("維持期間緩步逼近（玩家不在近距離時）")]
        public bool approachWhileHolding = true;

        /// <summary>這次維持幾秒。</summary>
        public float RandomHoldTime() => Random.Range(holdTimeMin, Mathf.Max(holdTimeMin, holdTimeMax));
    }
}
