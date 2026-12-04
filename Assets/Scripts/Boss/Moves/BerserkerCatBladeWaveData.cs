using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 瞬刃劍氣（T40，`docs/boss-berserker-cat.md`「11. 瞬刃劍氣」）：取刀技（玩家離刀插點 2.7 m 以上）。
    /// （快）化為殘影消失 vanishTime 秒（無敵、原地留殘影、鈴鐺一響、刀周圍地面泛白光）→ 在刀旁現身 →（小）停頓握柄、瞄準（停頓開始時鎖定方向，瞄準玩家當下的位置；
    /// 地上寬 waveWidth、長 waveLength 的白色長方形從刀往外填滿）→（極快）拔刀橫揮：劍氣 waveTime 秒從刀推到底，判定跟著前緣掃過。白光可擋，結束架式右後。
    /// telegraphTime = 消失 + 停頓。地上留一道刀痕 scarTime 秒。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "BladeWave", menuName = "BossFight/Boss/Berserker Cat/Blade Wave")]
    public class BerserkerCatBladeWaveData : BerserkerCatMoveData
    {
        [Header("消失與現身")]
        [Tooltip("手上拿著刀直接發（Dec 4 的後撤劍氣：第二階段墊步改成往後墊之後接）：不消失、不找場上的刀，從自己身前朝玩家發；vanishTime 不用")]
        public bool fromHand;
        [Tooltip("化為殘影消失到在刀旁現身的時間（秒，含在 telegraphTime 裡；這段無敵）")]
        [Min(0f)] public float vanishTime = 0.25f;

        [Header("劍氣")]
        [Tooltip("劍氣的寬度 (m)：2 身位 = 1.8")]
        [Min(0.1f)] public float waveWidth = 1.8f;
        [Tooltip("劍氣從刀往前延伸的長度 (m)：12 身位 = 10.8")]
        [Min(0.1f)] public float waveLength = 10.8f;
        [Tooltip("劍氣推進到底的時間（秒）")]
        [Min(0.01f)] public float waveTime = 0.5f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 2.5f;
        [Tooltip("拔刀橫揮的時間（秒，姿勢）")]
        [Min(0.01f)] public float swingTime = 0.12f;
        [Tooltip("地上的刀痕留多久（秒）")]
        [Min(0f)] public float scarTime = 2f;

        [Header("受擊反應（T38）")]
        [Tooltip("打中玩家時的反應等級（企劃書：中）")]
        public HitReaction reaction = HitReaction.Medium;
    }
}
