using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 炸毛後跳：弓背哈氣，往後跳開，沒有傷害；一定會接下一招（OiiaCatComboData 的 counts 關著），用來拉開距離再飛撲、衝撞或吐毛球。
    /// 資產在 Assets/ScriptableObjects/Boss/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "BackHop", menuName = "BossFight/Boss/Moves/Back Hop")]
    public class BackHopData : BossMoveData
    {
        [Header("炸毛後跳")]
        [Tooltip("往後跳多遠 (m)")]
        [Min(0f)] public float hopDistance = 5f;
        [Tooltip("後面至少要有多少空間 (m) 才會出")]
        [Min(0f)] public float minRoom = 2.4f;
        [Tooltip("滯空時間（秒）與最高點 (m)")]
        [Min(0.05f)] public float hopTime = 0.38f;
        [Min(0f)] public float hopHeight = 1.05f;
        [Tooltip("正後方空間不夠時，往兩側偏幾度再試")]
        [Range(0f, 90f)] public float sideAngle = 45f;
    }
}
