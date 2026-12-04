using BossFight.Player;
using UnityEngine;

namespace BossFight.Progression
{
    /// <summary>
    /// 投擲物裝備的效果（Dec 4，使用者決定：被捕捉的 OIIA）：穿上時把 throwable 交給角色身上的 PlayerThrow，卸下時拿掉（ThrowableBehaviour）。
    /// 投擲物欄要先學會技能「投擲物」才有（SkillNode.unlocksSlots）。數值都在 ThrowableData。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Progression/Effects/Throwable", fileName = "ThrowableEffect")]
    public class ThrowableEffect : PlayerEffect<ThrowableBehaviour>
    {
        [Tooltip("丟出去的投擲物與它的數值")]
        public ThrowableData throwable;
    }
}
