using BossFight.Player;

namespace BossFight.Progression
{
    /// <summary>
    /// ThrowableEffect 掛在角色上的元件：啟用時裝上投擲物、停用時卸下。
    /// 重新套用數值時 PlayerLoadout 先停用舊的、再掛新的，PlayerThrow 看到同一種投擲物就保留次數與冷卻（不會補滿）。
    /// </summary>
    public class ThrowableBehaviour : PlayerEffectBehaviour
    {
        PlayerThrow Throw => Rig != null ? Rig.Throw : null;

        // Attach 在 AddComponent 之後才 SetEffect：第一次 OnEnable 時 Effect 還是 null，由 Start 補上
        void OnEnable() => Equip();

        void Start() => Equip();

        void OnDisable()
        {
            if (Throw != null) Throw.Clear(this);
        }

        void Equip()
        {
            if (Throw != null && Effect is ThrowableEffect e && e.throwable != null) Throw.SetThrowable(e.throwable, this);
        }
    }
}
