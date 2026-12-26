using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 吐毛球：乾嘔幾下，朝玩家吐出一顆毛球直線飛出去；被盾反時毛球飛回來打在貓自己身上（傷害、失衡、硬直）。
    /// 資產在 Assets/ScriptableObjects/Boss/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "Hairball", menuName = "BossFight/Boss/Moves/Hairball")]
    public class HairballData : BossMoveData
    {
        [Header("吐毛球")]
        [Tooltip("飛行速度 (m/s)")]
        [Min(0.1f)] public float speed = 11f;
        [Tooltip("最遠飛多遠 (m)；碰到場地邊緣也會破掉")]
        [Min(0.1f)] public float maxDistance = 16f;
        [Tooltip("毛球的判定半徑 (m)；地上的路線寬度是它的兩倍")]
        [Min(0.05f)] public float ballRadius = 0.55f;
        [Tooltip("毛球中心離地高度 (m)")]
        [Min(0f)] public float ballHeight = 0.95f;
        [Tooltip("從 Boss 中心往前多遠吐出來 (m)")]
        [Min(0f)] public float spawnForward = 1.5f;
        [Tooltip("出手前幾秒鎖住方向")]
        [Min(0f)] public float lockTime = 0.15f;
        [Tooltip("吐出去後多久進入破綻（秒）")]
        [Min(0f)] public float spitTime = 0.18f;

        [Header("被盾反：飛回去打自己")]
        [Tooltip("飛回去的速度 (m/s)")]
        [Min(0.1f)] public float returnSpeed = 18f;
        [Tooltip("打在貓身上的傷害")]
        [Min(0f)] public float returnDamage = 30f;
        [Tooltip("額外加的失衡值（盾反本身的失衡值另外算）")]
        [Min(0f)] public float returnImbalance = 5f;
        [Tooltip("貓硬直幾秒（打斷正在接的招）")]
        [Min(0f)] public float returnFlinch = 0.7f;
    }
}
