using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 殘影爪（第二階段）：伸著爪子從玩家身邊衝過去抓一下，停下時身上分出一隻紫色殘影往回撲，慢一拍再抓第二下。
    /// 殘影被打一下就碎（第二下取消）。傷害 damage 是衝過去那一下。資產在 Assets/ScriptableObjects/Boss/Moves/Phase2/。
    /// </summary>
    [CreateAssetMenu(fileName = "Afterimage", menuName = "BossFight/Boss/Moves/Afterimage Claw")]
    public class AfterimageData : BossMoveData
    {
        [Header("衝過去")]
        [Tooltip("衝到玩家後方多遠 (m)")]
        [Min(0f)] public float passDistance = 4.4f;
        [Tooltip("最多衝多遠 (m)")]
        [Min(0.1f)] public float maxDash = 10f;
        [Tooltip("衝過去花幾秒")]
        [Min(0.05f)] public float dashTime = 0.26f;
        [Tooltip("判定：前後長、寬、高 (m)，以 Boss 為中心")]
        [Min(0.1f)] public float hitLength = 2.2f;
        [Min(0.1f)] public float hitWidth = 2f;
        [Min(0.1f)] public float hitHeight = 1.8f;
        [Tooltip("出手前幾秒鎖住方向")]
        [Min(0f)] public float lockTime = 0.16f;

        [Header("殘影的一下")]
        [Tooltip("殘影撲到離玩家多遠 (m，在貓這一側)")]
        [Min(0f)] public float echoShort = 1.9f;
        [Tooltip("衝完多久殘影才抓（秒）；玩家直接受擊後有 0.5 秒無敵，要比它長才打得到")]
        [Min(0.1f)] public float echoDelay = 0.6f;
        [Tooltip("殘影從貓身上撲到玩家面前花幾秒")]
        [Min(0.01f)] public float echoLeap = 0.3f;
        [Min(0f)] public float echoDamage = 16f;
        [Tooltip("判定：殘影前方的扇形半徑 (m) 與張角（度）")]
        [Min(0.1f)] public float echoReach = 3.2f;
        [Range(10f, 360f)] public float echoAngle = 110f;
        [Min(0.01f)] public float echoWindow = 0.1f;
    }
}
