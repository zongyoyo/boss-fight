using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 十字月牙（Dec 25，第二階段）：預兆 telegraphTime → 第一刀放出一道劍氣 → interval 秒後第二刀再放一道，兩道在玩家的位置交叉成 X。
    /// 地上兩條長方形從預兆開始就畫，依序填滿（第二條等第一刀出手才開始填）；第一條在預兆結束前、第二條在出手前 lockTime 秒鎖住，之前都跟著玩家。
    /// 傷害倍率、失衡值是每一道的。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "CrossWave", menuName = "BossFight/Boss/Berserker Cat/Cross Wave")]
    public class BerserkerCatCrossWaveData : BerserkerCatMoveData
    {
        [Header("兩刀")]
        [Tooltip("揮一刀的時間（秒），揮到底那一刻放出劍氣")]
        [Min(0.01f)] public float swingTime = 0.12f;
        [Tooltip("第一刀到第二刀（秒）")]
        [Min(0.05f)] public float interval = 0.45f;
        [Tooltip("每一道出手前幾秒方向鎖定")]
        [Min(0f)] public float lockTime = 0.2f;
        [Tooltip("兩道的起點離中線多遠 (m)：越大交叉的角度越開")]
        [Min(0f)] public float startOffset = 1.7f;

        [Header("劍氣")]
        [Min(0.1f)] public float waveWidth = 1.9f;
        [Min(0.1f)] public float waveLength = 16.2f;
        [Tooltip("一道推到底的時間（秒）")]
        [Min(0.01f)] public float waveTime = 0.5f;
        [Min(0.1f)] public float hitHeight = 2.5f;
        [Tooltip("打中玩家時的反應等級")]
        public HitReaction reaction = HitReaction.Medium;
    }
}
