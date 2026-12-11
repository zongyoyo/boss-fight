using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>這一招跟重刃刀的關係（擲刃每次連段一次、空手限一次、取刀）。</summary>
    public enum BerserkerCatSwordUse
    {
        /// <summary>一般持刀招（或不碰刀的動作）。</summary>
        None,
        /// <summary>把刀擲出去，之後進入丟出（擲刃）；每次連段最多一次。</summary>
        Throw,
        /// <summary>丟出中的空手動作（貓爪連擊、飛撲壓制）；每次丟出最多一個。</summary>
        BareHand,
        /// <summary>取刀技（拔刃斬、瞬刃劍氣）：回到刀旁把刀拿回來。</summary>
        Retrieve,
    }

    /// <summary>
    /// 狂戰貓一招的共通數值（T37，`docs/boss-berserker-cat.md`「攻擊招式」表）：BossMoveData 加上啟動架式與結束架式。
    /// 架式選招（BerserkerCatMoveSelector）照 BerserkerCatStanceData 的權重表抽出這招，招式正常結束後進入 endStance。
    /// T37 的假招式（BerserkerCatPlaceholderData）與 T39 起的真招式都繼承這份。執行期只讀不寫。
    /// </summary>
    public abstract class BerserkerCatMoveData : BossMoveData
    {
        [Header("架式")]
        [Tooltip("可以從哪些架式啟動（企劃書「攻擊招式」表的啟動架式）；Builder 檢查權重表時用")]
        public BerserkerCatStance[] startStances = new BerserkerCatStance[0];
        [Tooltip("招式正常結束後的架式（被打斷不算）")]
        public BerserkerCatStance endStance;
        [Tooltip("算進連段上限（架刀、怒吼不算）")]
        public bool countsTowardCombo = true;
        [Tooltip("跟重刃刀的關係：擲出（每次連段一次）、空手（每次丟出一個）、取刀")]
        public BerserkerCatSwordUse swordUse;

        [Header("傷害與失衡（T39）")]
        [Tooltip("傷害倍率（斜砍 = 1.0）；實際傷害 = BerserkerCatData.baseDamage × 這個值。BossMoveData.damage 不用")]
        [Min(0f)] public float damageMultiplier;
        [Tooltip("被格擋時給狂戰貓累積的失衡值（企劃書每招的「失衡值」）；盾反再乘 BerserkerCatData.parryImbalanceMultiplier（T42）。不可格擋招填 0")]
        [Min(0f)] public float blockImbalance;

        [Header("階段倍率（T43）")]
        [Tooltip("套用階段的前搖與後搖倍率（BossPhaseData.windupScale／recoveryScale）。第二階段新招（數值本來就是第二階段的）與跳斬（鎖定時間不變）關掉")]
        public bool phaseScaling = true;

        [Header("懲罰窗口（T42）")]
        [Tooltip("這招的後搖是懲罰窗口：期間玩家打中狂戰貓才累積失衡（企劃書：水平斬踉蹌、擲刃後仰回正、貓爪撲抓後、飛撲撲空滑行）")]
        public bool recoveryIsPunishWindow;

        [Header("派生（T39，企劃書「派生條件」）")]
        [Tooltip("這招被格擋或盾反後，下一次抽選時這招的權重加上 bonusWeightIfBlocked（上斬 → 跳斬）；留空 = 沒有")]
        public BerserkerCatMoveData bonusMoveIfBlocked;
        [Tooltip("被格擋後加的權重")]
        [Min(0f)] public float bonusWeightIfBlocked;
        [Tooltip("這招命中擊飛（直接命中或破防）後不接攻擊，改成理毛嘲諷或收刀（上斬、拔刃斬）；機率與時間在 BerserkerCatStanceData")]
        public bool tauntIfLaunched;
        [Tooltip("這招命中擊飛（直接命中或破防）後立刻出這招追擊，取代 tauntIfLaunched 的理毛或收刀，這招自己的後搖也省掉（Dec 11 使用者決定：上斬 → 跳劈追擊）；留空 = 沒有")]
        public BerserkerCatMoveData followUpIfLaunched;
        [Tooltip("這招之後沒派生（選了收刀／不派生或連段達上限）時，改成頭暈搖晃這麼多秒（懲罰窗口）再回到無，取代「維持 → 收刀」（T43：狂嵐旋斬 1.2）；0 = 沒有")]
        [Min(0f)] public float dizzyIfNoFollowUp;
        [Tooltip("這招之後一定接下一刀：結束後在 endStance 抽選時不收刀／不派生（架刀：放刀前的反光預告了快速斜砍，1.1.1 起左上有收刀，抽到時會舉刀反光卻不砍；Dec 4 修）。玩家在遠距離時照表先逼近")]
        public bool mustFollowUp;

        /// <summary>可以從這個架式啟動。</summary>
        public bool StartsFrom(BerserkerCatStance stance)
        {
            if (startStances == null) return false;
            foreach (var s in startStances)
            {
                if (s == stance) return true;
            }
            return false;
        }
    }
}
