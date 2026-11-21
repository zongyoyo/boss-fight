using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 斜砍（T39）：從無啟動時（快）抬手 →（小）停頓 →（快）揮刀，預兆是 BossMoveData.telegraphTime；
    /// 從左上啟動（快速版）省略抬手與停頓，預兆只有 quickTelegraphTime 的刀刃反光。
    /// 玩家在距離分級「中」時改用突進版：揮刀時往前踏 dashDistance（取代 lungeDistance），踏到玩家身前就停。
    /// </summary>
    [CreateAssetMenu(fileName = "Slash", menuName = "BossFight/Boss/Berserker Cat/Slash")]
    public class BerserkerCatSlashData : BerserkerCatSwordData
    {
        [Header("斜砍")]
        [Tooltip("從左上啟動（快速版）的預兆（秒）：只有刀刃反光")]
        [Min(0f)] public float quickTelegraphTime = 0.25f;
        [Tooltip("突進版（玩家在中距離）往前踏的距離 (m)；2 身位 = 1.8 m")]
        [Min(0f)] public float dashDistance = 1.8f;
        [Tooltip("突進版的踏步時間（秒）")]
        [Min(0.01f)] public float dashDuration = 0.2f;
    }
}
