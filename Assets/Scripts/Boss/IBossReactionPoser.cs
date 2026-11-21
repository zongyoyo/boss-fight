using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// Boss 佔位模型對戰鬥事件的反應姿勢（T36）：被打後仰、倒地、回到一般姿勢、頭暈。
    /// BossDamageFeedback 與 BossStunVisual 只認這個介面，所以 OIIA 貓（OiiaCatPoser）與狂戰貓（BerserkerCatPoser）共用同一套回饋元件。
    /// </summary>
    public interface IBossReactionPoser
    {
        /// <summary>被打一下：往 away（世界座標的水平方向，遠離攻擊者）仰一下；strength = 1 是一般命中。</summary>
        void Flinch(Vector3 away, float strength);
        /// <summary>倒地：往 away 倒下，之後不會自己扶起來。</summary>
        void Fall(Vector3 away);
        /// <summary>回到一般姿勢（倒地前先呼叫）。</summary>
        void ResetPose();
        /// <summary>頭暈的姿勢開關（OIIA 是左右搖晃、狂戰貓是單膝跪地插刀）。</summary>
        void SetStunned(bool on);
    }
}
