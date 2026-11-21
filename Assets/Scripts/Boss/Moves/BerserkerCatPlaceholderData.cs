using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>假招式怎麼移動（取刀技回到刀旁）。</summary>
    public enum BerserkerCatPlaceholderTravel
    {
        /// <summary>原地。</summary>
        None,
        /// <summary>預兆前段衝到刀插點（拔刃斬的四足衝刺）。</summary>
        DashToSword,
        /// <summary>預兆一開始就瞬移到刀插點（瞬刃劍氣）。</summary>
        BlinkToSword,
    }

    /// <summary>
    /// T37 的假招式數值（BerserkerCatPlaceholderMove）：只有預兆、出招、後搖的時間與起訖架式，不放判定、不造成傷害。
    /// 時間照企劃書「數值尺度」的描述詞估；T39 起換成真的招式資料。資產在 ScriptableObjects/Boss/BerserkerCat/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCatPlaceholder", menuName = "BossFight/Boss/Berserker Cat Placeholder Move")]
    public class BerserkerCatPlaceholderData : BerserkerCatMoveData
    {
        [Header("假招式")]
        [Tooltip("出招最短幾秒（架刀的維持時間是隨機的）")]
        [Min(0f)] public float activeTimeMin = 0.2f;
        [Tooltip("出招最長幾秒")]
        [Min(0f)] public float activeTimeMax = 0.2f;
        [Tooltip("預兆時尾巴豎直炸毛（重招）")]
        public bool bristleTail;
        [Tooltip("預兆時伏低搖臀（飛撲壓制）")]
        public bool hipWiggle;
        [Tooltip("怎麼回到刀旁（取刀技）")]
        public BerserkerCatPlaceholderTravel travel;
        [Tooltip("衝到刀插點用預兆的前幾成時間")]
        [Range(0.05f, 1f)] public float travelShare = 0.6f;
        [Tooltip("擲刃：刀飛多遠就插地 (m)（8 身位 = 7.2 m；玩家更近時插在玩家腳下）")]
        [Min(0f)] public float throwRange = 7.2f;

        /// <summary>這次出招的秒數。</summary>
        public float RandomActiveTime() => Random.Range(activeTimeMin, Mathf.Max(activeTimeMin, activeTimeMax));
    }
}
