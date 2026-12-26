using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 甩尾橫掃：預兆翹起屁股、尾巴炸毛，整隻轉一大圈把尾巴甩過玩家站的方向，轉完剛好面向玩家。
    /// 專門對付站在背後、側面的玩家（OiiaCatComboData.rearMove）；正面也能用。資產在 Assets/ScriptableObjects/Boss/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "TailSweep", menuName = "BossFight/Boss/Moves/Tail Sweep")]
    public class TailSweepData : BossMoveData
    {
        [Header("甩尾橫掃")]
        [Tooltip("扇形判定的半徑 (m)，從 Boss 中心量；身體往後伸出約 2 m，要比它長才打得到背後的人")]
        [Min(0.1f)] public float reach = 4.2f;
        [Tooltip("扇形的張角（度）")]
        [Range(10f, 360f)] public float angle = 150f;
        [Tooltip("判定的高度 (m)")]
        [Min(0.1f)] public float hitHeight = 1.6f;
        [Tooltip("判定持續幾秒")]
        [Min(0.01f)] public float sweepTime = 0.16f;
        [Tooltip("預兆中扇形跟著玩家轉的速度（度/秒）")]
        [Min(0f)] public float trackSpeed = 220f;
        [Tooltip("出手前幾秒鎖住方向")]
        [Min(0f)] public float lockTime = 0.22f;
    }
}
