using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 頭槌：低頭往後縮，沿一條窄窄的直線撞過去，碰到玩家就停。中距離的快招。資產在 Assets/ScriptableObjects/Boss/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "HeadButt", menuName = "BossFight/Boss/Moves/Head Butt")]
    public class HeadButtData : BossMoveData
    {
        [Header("頭槌")]
        [Tooltip("最多往前撞多遠 (m)")]
        [Min(0f)] public float dashDistance = 4.2f;
        [Tooltip("撞過去花幾秒")]
        [Min(0.05f)] public float dashTime = 0.2f;
        [Tooltip("撞到離玩家身體只剩這個空隙 (m) 就停下")]
        [Min(0f)] public float stopGap = 0.85f;
        [Tooltip("判定：從 Boss 中心往前多長 (m)、多寬、多高")]
        [Min(0.1f)] public float hitReach = 2.4f;
        [Min(0.1f)] public float hitWidth = 1.6f;
        [Min(0.1f)] public float hitHeight = 1.8f;
        [Tooltip("停下後判定再留幾秒")]
        [Min(0f)] public float hitLinger = 0.05f;
        [Tooltip("出手前幾秒鎖住方向")]
        [Min(0f)] public float lockTime = 0.15f;
        [Tooltip("撞完煞不住再往前滑多遠 (m)、滑幾秒")]
        [Min(0f)] public float skidDistance = 0.4f;
        [Min(0.01f)] public float skidTime = 0.25f;
    }
}
