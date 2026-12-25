using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 瞬身背斬（Dec 25，第二階段）：化成殘影消失 vanishTime 秒，出現在玩家的另一側（鎖定時就是背後），再蓄 telegraphTime 秒橫掃一刀；要轉身擋。
    /// 橫掃的數值是 BerserkerCatSwordData 那一組。
    /// </summary>
    [CreateAssetMenu(fileName = "BlinkSlash", menuName = "BossFight/Boss/Berserker Cat/Blink Slash")]
    public class BerserkerCatBlinkSlashData : BerserkerCatSwordData
    {
        [Header("瞬身")]
        [Tooltip("消失的時間（秒，無敵）；之後才開始 telegraphTime 的預兆")]
        [Min(0f)] public float vanishTime = 0.25f;
        [Tooltip("現身時離玩家的身體多遠 (m)")]
        [Min(0f)] public float appearGap = 1.4f;
        [Tooltip("現身的位置最多偏離正對面幾度（隨機）")]
        [Range(0f, 90f)] public float appearSpread = 25f;
    }
}
