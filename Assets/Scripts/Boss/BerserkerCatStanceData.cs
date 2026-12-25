using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>玩家離狂戰貓多遠（企劃書「距離分級」）：從狂戰貓的身體表面量到玩家中心。</summary>
    public enum BerserkerCatRange
    {
        Near,
        Mid,
        Far,
    }

    /// <summary>權重表裡一個候選的種類。往後加、不要插在中間（資產存數字）。</summary>
    public enum BerserkerCatChoiceKind
    {
        /// <summary>出一招（move）。</summary>
        Move,
        /// <summary>收刀／不派生：在這個架式等到維持上限，再做這個架式的超時處理（收刀、拔刀、取刀）。</summary>
        Hold,
        /// <summary>踱步：繞著玩家側移一段時間再重新抽。</summary>
        Pace,
        /// <summary>逼近：走向玩家，距離分級變近（或逾時）再重新抽。</summary>
        Approach,
        /// <summary>四足衝刺逼近：用衝刺速度逼近。</summary>
        Dash,
        /// <summary>緩步逼近：慢慢逼近，距離分級變近就重新抽，維持上限到了就做超時處理（左上的遠距離）。</summary>
        SlowApproach,
        /// <summary>取刀：玩家離刀插點 retrieveDistance 內用 retrieveNear（拔刃斬），以外用 retrieveFar（瞬刃劍氣）。</summary>
        Retrieve,
    }

    /// <summary>架式維持上限到了（或連段達上限、選了「收刀／不派生」）之後做什麼。</summary>
    public enum BerserkerCatTimeout
    {
        /// <summary>不限時（無、回整）。</summary>
        None,
        /// <summary>收刀 sheathTime 秒 → 無。</summary>
        Sheath,
        /// <summary>拔刀 pullOutTime 秒 → 右後（落地）。</summary>
        PullOut,
        /// <summary>必定取刀（丟出）。</summary>
        Retrieve,
    }

    /// <summary>權重表的一格裡的一個候選。</summary>
    [Serializable]
    public class BerserkerCatCandidate
    {
        [Tooltip("候選的種類")]
        public BerserkerCatChoiceKind kind;
        [Tooltip("種類是「出一招」時出哪一招（要掛在 Boss 的招式清單裡）")]
        public BerserkerCatMoveData move;
        [Tooltip("權重（企劃書「AI 出招邏輯」的表）")]
        [Min(0f)] public float weight;
        [Tooltip("從第幾階段起才是候選（T43：第二階段新增的轉換，例如落地 → 跳斬）；1 = 一直都是")]
        [Min(1)] public int minPhase = 1;
    }

    /// <summary>一個架式的權重表（近、中、遠三格）與超時處理。</summary>
    [Serializable]
    public class BerserkerCatStanceEntry
    {
        [Tooltip("哪個架式")]
        public BerserkerCatStance stance;
        [Tooltip("維持上限到了做什麼（維持上限本身在上面的「架式維持上限」，F12 可調）")]
        public BerserkerCatTimeout timeout;
        [Tooltip("這個架式的收刀／拔刀（Hold）權重乘上階段的 holdWeightScale（T43：企劃書「第二階段右後與落地的收刀／拔刀權重減半」）")]
        public bool holdWeightScaled;
        [Tooltip("玩家在近距離時的候選")]
        public BerserkerCatCandidate[] near = new BerserkerCatCandidate[0];
        [Tooltip("玩家在中距離時的候選")]
        public BerserkerCatCandidate[] mid = new BerserkerCatCandidate[0];
        [Tooltip("玩家在遠距離時的候選")]
        public BerserkerCatCandidate[] far = new BerserkerCatCandidate[0];

        public BerserkerCatCandidate[] At(BerserkerCatRange range) =>
            range == BerserkerCatRange.Near ? near : range == BerserkerCatRange.Mid ? mid : far;
    }

    /// <summary>
    /// 狂戰貓的架式選招（T37，`docs/boss-berserker-cat.md`「架式系統」「AI 出招邏輯」）：每個架式的維持上限與超時處理、
    /// 架式 × 距離分級的候選與權重、連段上限、同招限制、收刀權重遞增、收刀與拔刀的時間、走位速度。
    /// 連段之間的喘息讀 BossPhaseData.moveIntervalMin／Max（第一階段 1.0–1.5、第二階段 0.5–1.0）。
    /// BerserkerCatMoveSelector 讀；執行期只讀不寫。資產在 Assets/ScriptableObjects/Boss/BerserkerCat/Stances.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "Stances", menuName = "BossFight/Boss/Berserker Cat Stances")]
    public class BerserkerCatStanceData : ScriptableObject
    {
        [Header("距離分級（從狂戰貓的身體表面量到玩家中心）")]
        [Tooltip("小於這個距離 (m) 是近（2 身位 = 1.8 m）")]
        [Min(0f)] public float nearDistance = 1.8f;
        [Tooltip("小於這個距離 (m) 是中，以上是遠（5 身位 = 4.5 m）")]
        [Min(0f)] public float midDistance = 4.5f;

        [Header("架式維持上限（秒）")]
        [Tooltip("左上")]
        [Min(0f)] public float holdLeftShoulder = 1.5f;
        [Tooltip("右後")]
        [Min(0f)] public float holdRightBack = 1f;
        [Tooltip("上")]
        [Min(0f)] public float holdOverhead = 1f;
        [Tooltip("丟出（或做完一個空手動作）")]
        [Min(0f)] public float holdThrown = 2f;
        [Tooltip("落地：沒派生就拔刀")]
        [Min(0f)] public float holdLanded = 0.5f;

        [Header("不計入連段的動作")]
        [Tooltip("收刀（秒）：持刀架式超時，把刀放回「無」，期間不攻擊")]
        [Min(0f)] public float sheathTime = 0.6f;
        [Tooltip("拔刀（秒）：落地沒派生，刀卡在地上，之後進入右後")]
        [Min(0f)] public float pullOutTime = 1f;

        [Header("連段")]
        [Tooltip("第一階段一次連段的攻擊招數上限（架刀、收刀不計）")]
        [Min(1)] public int comboLimitPhase1 = 4;
        [Tooltip("第二階段的連段上限")]
        [Min(1)] public int comboLimitPhase2 = 6;
        [Tooltip("同一招在一次連段中最多連續出幾次")]
        [Min(1)] public int sameMoveMaxRepeat = 2;
        [Tooltip("連段第 2 招起每多一招，「收刀／不派生」的權重加多少")]
        [Min(0f)] public float holdBonusPerMove = 10f;
        [Tooltip("上一次連段的起手招這次再抽到的權重倍率：起手不要一直是同一招（1 = 不管）")]
        [Range(0f, 1f)] public float openerRepeatScale = 0.25f;

        [Header("接招節奏（Dec 25）")]
        [Tooltip("後搖不是懲罰窗口的招，收勢只留這麼久（秒）就交給下一招；省下來的後搖不派生時補在架式維持上，反擊的時間不變")]
        [Min(0f)] public float chainRecovery = 0.1f;
        [Tooltip("快接的機率：收勢直接變成下一招的蓄力")]
        [Range(0f, 1f)] public float quickChainChance = 0.45f;
        [Tooltip("慢接的機率：帶著架式繞半步再出手，騙太早按的人；其餘照省下來的後搖等（原本的節奏）")]
        [Range(0f, 1f)] public float slowChainChance = 0.25f;
        [Tooltip("慢接多等幾秒（最短、最長；第二階段乘架式維持的倍率）")]
        [Min(0f)] public float slowChainMin = 0.45f;
        [Min(0f)] public float slowChainMax = 0.8f;
        [Tooltip("在架式裡繞著玩家走的速度 (m/s)；落地（刀卡在地上）不走")]
        [Min(0f)] public float prowlSpeed = 1.1f;

        [Header("走位")]
        [Tooltip("踱步（繞玩家側移）的速度 (m/s)")]
        [Min(0f)] public float paceSpeed = 1.2f;
        [Tooltip("「無」近距離選到踱步時踱幾秒（最短）")]
        [Min(0f)] public float paceTimeMin = 0.8f;
        [Tooltip("踱幾秒（最長）")]
        [Min(0f)] public float paceTimeMax = 1.4f;
        [Tooltip("逼近的速度 (m/s)")]
        [Min(0f)] public float approachSpeed = 3f;
        [Tooltip("緩步逼近（左上的遠距離）的速度 (m/s)")]
        [Min(0f)] public float slowApproachSpeed = 1.2f;
        [Tooltip("四足衝刺逼近的速度 (m/s)")]
        [Min(0f)] public float dashSpeed = 7f;
        [Tooltip("逼近、衝刺最多走幾秒（還沒走近就重新抽）")]
        [Min(0.1f)] public float approachTimeout = 3f;

        [Header("墊步（Dec 4，使用者決定）")]
        [Tooltip("玩家幾乎貼近（身體表面到玩家中心小於這個距離，m）時不走路：踱步改成墊步，喘息改成站著、墊步、再站著（1 身位 = 0.9 m）")]
        [Min(0f)] public float sidestepGap = 0.9f;
        [Tooltip("墊一步繞著玩家往左或往右移動的距離 (m，弧長)，距離玩家不變（3 身位 = 2.7 m）")]
        [Min(0f)] public float sidestepDistance = 2.7f;
        [Tooltip("墊一步的時間（秒，先快後慢）；墊完下一次抽選一定出招（不踱步、不逼近、不收刀）")]
        [Min(0.01f)] public float sidestepTime = 0.2f;
        [Tooltip("喘息中貼近時，先站著喘息時間的這個比例再墊步，剩下的時間變成墊步之後的後搖（站著面向玩家）；喘息總長不變")]
        [Range(0f, 1f)] public float sidestepStandRatio = 0.5f;

        [Header("後撤墊步（Dec 4，使用者決定）")]
        [Tooltip("第幾階段起墊步有機率改成往後墊，墊完直接出後撤劍氣")]
        [Min(1)] public int backstepMinPhase = 2;
        [Tooltip("墊步改成往後墊的機率")]
        [Range(0f, 1f)] public float backstepChance = 0.3f;
        [Tooltip("往後墊的距離 (m，直線遠離玩家，不出場地；3 身位 = 2.7 m)")]
        [Min(0f)] public float backstepDistance = 2.7f;
        [Tooltip("往後墊的時間（秒，先快後慢）")]
        [Min(0.01f)] public float backstepTime = 0.25f;
        [Tooltip("往後墊之後出的招（後撤劍氣：拿著刀直接發的瞬刃劍氣）；留空就不會往後墊")]
        public BerserkerCatMoveData backstepMove;

        [Header("取刀")]
        [Tooltip("玩家離刀插點這個距離 (m) 內用拔刃斬，以外用瞬刃劍氣（3 身位 = 2.7 m）")]
        [Min(0f)] public float retrieveDistance = 2.7f;
        [Tooltip("玩家在刀旁時的取刀技（拔刃斬）")]
        public BerserkerCatMoveData retrieveNear;
        [Tooltip("玩家離刀遠時的取刀技（瞬刃劍氣）")]
        public BerserkerCatMoveData retrieveFar;

        [Header("派生（T39，企劃書「派生條件」「AI 出招邏輯」）")]
        [Tooltip("招式命中擊飛後（tauntIfLaunched 的招）改成理毛嘲諷的機率；其餘收刀")]
        [Range(0f, 1f)] public float tauntChance = 0.5f;
        [Tooltip("理毛嘲諷的時間（秒），之後回到無（連段結束）")]
        [Min(0f)] public float tauntTime = 1.5f;
        [Tooltip("玩家在近距離補血（啃骨頭）時加權的招式（斜砍）")]
        public BerserkerCatMoveData healPunishMove;
        [Tooltip("玩家在近距離補血時這招的權重加多少")]
        [Min(0f)] public float healPunishBonus = 20f;

        [Header("權重表（第一階段起始權重；第二階段的新招與新轉換也在表上，用招式的 phase 或候選的 minPhase 排除）")]
        [Tooltip("每個架式一列；沒有列的架式只會做超時處理")]
        public BerserkerCatStanceEntry[] stances = new BerserkerCatStanceEntry[0];

        public BerserkerCatStanceEntry Entry(BerserkerCatStance stance)
        {
            if (stances == null) return null;
            foreach (var e in stances)
            {
                if (e != null && e.stance == stance) return e;
            }
            return null;
        }

        /// <summary>架式的維持上限（秒，第一階段的基準）；0 = 不限（無、回整）。第二階段的縮短由選擇器乘上 BossPhaseData.holdScale。</summary>
        public float HoldLimit(BerserkerCatStance stance)
        {
            switch (stance)
            {
                case BerserkerCatStance.LeftShoulder: return holdLeftShoulder;
                case BerserkerCatStance.RightBack: return holdRightBack;
                case BerserkerCatStance.Overhead: return holdOverhead;
                case BerserkerCatStance.Thrown: return holdThrown;
                case BerserkerCatStance.Landed: return holdLanded;
                default: return 0f;
            }
        }

        /// <summary>階段（BossController.PhaseIndex）的連段上限。</summary>
        public int ComboLimit(int phaseIndex) => phaseIndex <= 0 ? comboLimitPhase1 : comboLimitPhase2;

        public BerserkerCatRange RangeOf(float gap) =>
            gap < nearDistance ? BerserkerCatRange.Near : gap < midDistance ? BerserkerCatRange.Mid : BerserkerCatRange.Far;
    }
}
