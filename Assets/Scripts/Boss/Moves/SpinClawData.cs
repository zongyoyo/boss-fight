using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 陀螺連爪（第二階段）：張開爪子轉起來，一步一步逼近，每走一步整圈抓一下，共 turns 下。
    /// 每一下的圓先畫在那一步的落點，走到、填滿的那一刻才打。資產在 Assets/ScriptableObjects/Boss/Moves/Phase2/。
    /// </summary>
    [CreateAssetMenu(fileName = "SpinClaw", menuName = "BossFight/Boss/Moves/Spin Claw")]
    public class SpinClawData : BossMoveData
    {
        [Header("陀螺連爪")]
        [Tooltip("抓幾下（隨機範圍）")]
        [Min(1)] public int turnsMin = 2;
        [Min(1)] public int turnsMax = 3;
        [Tooltip("兩下之間幾秒；玩家直接受擊後有 0.5 秒無敵，要比它長才每下都打得到")]
        [Min(0.1f)] public float beat = 0.58f;
        [Tooltip("每一下往前走多遠 (m)、花幾秒走（在那一拍的最後）")]
        [Min(0f)] public float stepDistance = 1.8f;
        [Min(0.01f)] public float stepTime = 0.24f;
        [Tooltip("走到離玩家身體只剩這個空隙 (m) 就停")]
        [Min(0f)] public float stopGap = 0.8f;
        [Tooltip("每一下最多往玩家轉幾度")]
        [Range(0f, 180f)] public float turnLimit = 70f;
        [Tooltip("判定：圓的半徑、高度 (m) 與持續時間（秒）")]
        [Min(0.1f)] public float radius = 2.8f;
        [Min(0.1f)] public float hitHeight = 1.8f;
        [Min(0.01f)] public float hitWindow = 0.1f;
        [Tooltip("第一下出手前幾秒鎖住方向")]
        [Min(0f)] public float lockTime = 0.28f;
    }
}
