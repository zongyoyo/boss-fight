using System;
using System.Collections.Generic;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的架式選招（T37，`docs/boss-berserker-cat.md`「架式系統」「AI 出招邏輯」）：接在 BossController 的 moveSelector 欄位。
    /// 每次進入架式時依「目前架式 × 玩家距離分級」從 BerserkerCatStanceData 的權重表加權抽一個候選：
    /// 出一招（招式正常結束後進入它的 endStance）、收刀／不派生（等到維持上限再做超時處理）、踱步、逼近、四足衝刺逼近、緩步逼近、取刀。
    /// 超時處理：左上、右後、上收刀 sheathTime 秒 → 無；落地拔刀 pullOutTime 秒 → 右後；丟出必定取刀（玩家離刀插點近用拔刃斬、遠用瞬刃劍氣）。
    /// 連段：從「無」出第一招開始，回到「無」結束，接著踱步喘息（BossPhaseData.moveIntervalMin／Max）才開始下一輪。
    /// 攻擊招數（countsTowardCombo）達階段上限後必定收刀（落地先拔刀；丟出照常取刀、不計入）；同招最多連續 sameMoveMaxRepeat 次；
    /// 擲刃每次連段一次；丟出中做完一個空手動作後必定取刀；連段第 2 招起每多一招「收刀／不派生」權重 +holdBonusPerMove。
    /// 暈眩打斷時連段歸零，暈眩結束進入回整（必定怒吼 → 無）；轉階段時連段歸零、回到無。
    /// 派生（T39）：招式被格擋或盾反後，下一次抽選時它的 bonusMoveIfBlocked 權重 +bonusWeightIfBlocked（上斬 → 跳斬 +20）；
    /// 接招節奏（Dec 25）：不是懲罰窗口的後搖縮到 chainRecovery（TrimRecovery），接下一招時抽快接（立刻）、照原本的後搖、慢接（帶著架式繞半步）；
    /// 不派生時省下的後搖補在架式維持上，這段時間帶著架式繞著玩家走。上一次連段的起手招這次權重乘 openerRepeatScale。
    /// 命中擊飛（直接命中或破防）後：資料接了 followUpIfLaunched 的招（上斬，Dec 11）不經權重表立刻出那一招追擊（跳劈追擊）；
    /// 其餘 tauntIfLaunched 的招命中擊飛（直接命中或破防）後不接攻擊，tauntChance 的機率理毛嘲諷 tauntTime 秒後回到無，否則立刻收刀；
    /// 玩家在近距離補血（BossController.TargetHealing）時 healPunishMove（斜砍）權重 +healPunishBonus。命中結果從 BossController.OnMoveHit 拿。
    /// 姿勢交給同物件的 BerserkerCatPoser（架式、踱步）；招式自己的肢體提示由招式處理。
    /// 距離分級從狂戰貓的身體表面（BossController.BodyRadius）量到玩家中心。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class BerserkerCatMoveSelector : MonoBehaviour, IBossMoveSelector
    {
        [Tooltip("架式的維持上限、權重表、連段規則")]
        [SerializeField] BerserkerCatStanceData data;
        [Tooltip("狂戰貓的程序化姿勢（換架式、踱步）")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("擲刃丟到場上的刀（T40）：暈眩、轉階段時收回手上（佔位）")]
        [SerializeField] BerserkerCatFieldSword fieldSword;
        [Tooltip("墊步時腳下的塵土（Dec 4；Fx_BerserkerDust，純視覺）")]
        [SerializeField] TimedFx sidestepDust;
        [SerializeField] [ColorUsage(true, true)] Color sidestepDustColor = new Color(0.3f, 0.26f, 0.28f, 0.6f);
        [Min(0f)] [SerializeField] float sidestepDustSize = 1.2f;
        [Tooltip("每次架式轉換都在 Console 寫一行")]
        [SerializeField] bool logTransitions = true;
        [Tooltip("Debug 面板保留最近幾次架式轉換")]
        [Range(1, 20)] [SerializeField] int historySize = 8;

        /// <summary>選擇器現在在做什麼。</summary>
        public enum Activity
        {
            /// <summary>這一幀要抽選。</summary>
            Choosing,
            /// <summary>正在出招（BossController 的預兆到破綻）。</summary>
            Attacking,
            /// <summary>收刀／不派生：在架式裡等到維持上限。</summary>
            Holding,
            Sheathing,
            PullingOut,
            Pacing,
            /// <summary>連段之間的喘息（踱步）。</summary>
            Breather,
            Approaching,
            Dashing,
            SlowApproaching,
            /// <summary>暈眩中（結束後進入回整）。</summary>
            Stunned,
            /// <summary>理毛嘲諷（命中擊飛之後，T39）。</summary>
            Taunting,
            /// <summary>轉太多圈頭暈搖晃（狂嵐旋斬沒派生，T43）：懲罰窗口，結束回到無。</summary>
            Dizzy,
            /// <summary>墊步（Dec 4）：玩家幾乎貼近時取代踱步，繞玩家往左或往右快速墊一步（第二階段有機率往後墊），墊完一定出招。</summary>
            Sidestepping,
            /// <summary>墊步之後的後搖（喘息剩下的時間，站著面向玩家）。</summary>
            SidestepPause,
            /// <summary>已經選好下一招，帶著架式繞半步再出手（接招節奏，Dec 25）。</summary>
            Poising,
        }

        /// <summary>這次抽選的一個候選（Debug 面板顯示）。</summary>
        public readonly struct CandidateView
        {
            public readonly string label;
            /// <summary>權重表上的值。</summary>
            public readonly float baseWeight;
            /// <summary>實際用的權重（加上遞增；被排除為 0）。</summary>
            public readonly float weight;
            /// <summary>被排除的原因或加權說明；空字串 = 照表。</summary>
            public readonly string note;
            public readonly bool picked;

            public CandidateView(string label, float baseWeight, float weight, string note, bool picked)
            {
                this.label = label;
                this.baseWeight = baseWeight;
                this.weight = weight;
                this.note = note;
                this.picked = picked;
            }
        }

        /// <summary>架式轉換（舊架式、新架式、經由什麼：招式名稱、收刀、拔刀、暈眩、轉階段）。</summary>
        public event Action<BerserkerCatStance, BerserkerCatStance, string> OnStanceChanged;

        public BerserkerCatStanceData Data => data;
        public BerserkerCatStance Stance { get; private set; }
        public Activity CurrentActivity { get; private set; }
        /// <summary>進入目前架式後在架式裡等了幾秒（出招期間不算）。</summary>
        public float HoldTime { get; private set; }
        /// <summary>目前架式的維持上限（秒），第二階段乘上 BossPhaseData.holdScale（T43）。</summary>
        public float HoldLimit => data != null ? ScaleHold(data.HoldLimit(Stance)) : 0f;
        /// <summary>收刀、拔刀的時間（秒），第二階段乘上 BossPhaseData.recoveryScale（不低於 recoveryFloor，T43）。</summary>
        public float SheathTime => data != null ? ScaleRecovery(data.sheathTime) : 0f;
        public float PullOutTime => data != null ? ScaleRecovery(data.pullOutTime) : 0f;
        /// <summary>這一次連段已經出的攻擊招數。</summary>
        public int ComboCount { get; private set; }
        public int ComboLimit => data != null ? data.ComboLimit(boss != null ? boss.PhaseIndex : 0) : 0;
        /// <summary>踱步、逼近、收刀、拔刀已經做了幾秒，與預定的秒數（0 = 不限）。</summary>
        public float ActivityTime { get; private set; }
        public float ActivityDuration { get; private set; }
        /// <summary>上一次選擇時的距離（身體表面到玩家中心，m）與分級。</summary>
        public float Gap { get; private set; }
        public BerserkerCatRange Range { get; private set; }
        /// <summary>上一個選擇（招式名稱或動作）。</summary>
        public string LastChoice { get; private set; } = "—";
        public IReadOnlyList<CandidateView> Candidates => candidates;
        public IReadOnlyList<string> RecentTransitions => history;
        /// <summary>刀插在哪裡（擲刃後到取刀前）；沒有擲出時 HasSwordPoint 為 false。</summary>
        public bool HasSwordPoint { get; private set; }
        public Vector3 SwordPoint { get; private set; }
        /// <summary>這次丟出已經做過空手動作。</summary>
        public bool BareHandUsed { get; private set; }
        /// <summary>這次連段已經擲過刃。</summary>
        public bool ThrownThisCombo { get; private set; }
        /// <summary>下一次抽選要加權的招式（被格擋的派生）；沒有時是 null。</summary>
        public BerserkerCatMoveData PendingBonusMove => pendingBonusMove;
        /// <summary>上一招的命中結果（Debug 面板）：被格擋、命中擊飛。</summary>
        public bool LastMoveBlocked { get; private set; }
        public bool LastMoveLaunched { get; private set; }
        /// <summary>
        /// 選擇器這邊的懲罰窗口（T42，企劃書各招的「懲罰窗口」）：收刀 sheathTime 秒、拔刀 pullOutTime 秒。
        /// 不派生的等待、落地 0.5 秒、理毛、踱步都不算（使用者決定）；招式後搖的窗口由招式自己宣告（BossMove.InPunishWindow）。
        /// </summary>
        public bool InPunishWindow => CurrentActivity == Activity.Sheathing || CurrentActivity == Activity.PullingOut || CurrentActivity == Activity.Dizzy;

        BossController boss;
        readonly List<CandidateView> candidates = new List<CandidateView>();
        readonly List<string> history = new List<string>();
        readonly List<BerserkerCatCandidate> pool = new List<BerserkerCatCandidate>();
        readonly List<float> poolWeights = new List<float>();
        BossMove lastMove;
        int repeatCount;
        bool breatherPending;
        BerserkerCatRange activityRange;
        float paceSign = 1f;
        // 派生（T39）：這一招的命中結果、下一次抽選的加權、命中擊飛後的理毛或收刀
        bool moveBlocked, moveLaunched, launchFollowUp;
        // 命中擊飛後立刻出的追擊（上斬 → 跳劈追擊，Dec 11）
        BerserkerCatMoveData pendingLaunchChase;
        BerserkerCatMoveData pendingBonusMove, activeBonusMove;
        float pendingDizzy, activeDizzy; // 上一招沒派生時要頭暈搖晃幾秒（狂嵐旋斬，T43）
        bool followUpRequired; // 上一招是 mustFollowUp（架刀）：這個架式裡出下一招之前不收刀／不派生（Dec 4）
        bool attackRequired; // 剛墊完步：下一次抽選只出招（Dec 4）
        bool standing; // 喘息中玩家幾乎貼近：站著不走（Dec 4）
        Vector3 sidestepCenter, sidestepFrom, backstepTo;
        float sidestepRadius, sidestepFromAngle, sidestepAngle, sidestepPause;
        bool backstepping, backstepPending; // 這次是往後墊；墊完（含後搖）直接出後撤劍氣
        float pendingBonusWeight, activeBonusWeight;
        float chainDebt; // 這一招省下來的後搖（秒），交給下一次接招或架式維持
        BossMove poised; // 慢接：選好了、還沒出手的招
        BerserkerCatMoveData lastOpener;
        int pullStep;
        string pendingBonusReason, activeBonusReason;

        void Awake()
        {
            boss = GetComponent<BossController>();
            if (data == null) Debug.LogError("[狂戰貓] 架式選招沒有接 BerserkerCatStanceData，Boss 不會出招。", this);
        }

        void OnEnable()
        {
            boss.OnStateChanged += HandleStateChanged;
            boss.OnMoveFinished += HandleMoveFinished;
            boss.OnMoveHit += HandleMoveHit;
        }

        void OnDisable()
        {
            boss.OnStateChanged -= HandleStateChanged;
            boss.OnMoveFinished -= HandleMoveFinished;
            boss.OnMoveHit -= HandleMoveHit;
        }

        /// <summary>
        /// 這一招正常結束時改用別的結束架式（試玩回饋 1：回旋擲刃被格擋時刀落地 → 丟出；被盾反時照原本的架式但接頭暈搖晃）。
        /// swordDropped：刀落在場上（算這次連段擲過刃）；stagger &gt; 0：進入架式後頭暈搖晃這麼久（懲罰窗口）再回到無。只用在下一次 OnMoveFinished。
        /// </summary>
        public void OverrideNextEndStance(BerserkerCatStance stance, bool swordDropped, float stagger, string reason)
        {
            endOverride = stance;
            endOverrideDropped = swordDropped;
            endOverrideStagger = stagger;
            endOverrideReason = reason;
            hasEndOverride = true;
        }

        bool hasEndOverride, endOverrideDropped;
        BerserkerCatStance endOverride;
        float endOverrideStagger;
        string endOverrideReason;

        /// <summary>擲刃把刀插在哪裡（取刀技回到這裡）：T40 起由擲刃在場上的刀插地那一刻設定（T37 的假擲刃也還用）。</summary>
        public void SetSwordPoint(Vector3 point)
        {
            SwordPoint = point;
            HasSwordPoint = true;
        }

        /// <summary>招式的後搖留給接招（Dec 25）：最多留 chainRecovery 秒，省下來的記著（不派生時補回架式維持）。沒有架式表時（F3 測試）不縮。</summary>
        public float TrimRecovery(float full)
        {
            if (data == null) return full;
            float kept = Mathf.Min(full, data.chainRecovery);
            chainDebt = full - kept;
            return kept;
        }

        // ---------- IBossMoveSelector ----------

        public bool TryChoose(float dt, float distance, out BossMove move, out int candidateCount)
        {
            move = null;
            candidateCount = 0;
            if (data == null) return false;
            float gap = Mathf.Max(0f, distance - boss.BodyRadius);
            var range = data.RangeOf(gap);
            Gap = gap;
            Range = range;
            HoldTime += dt;
            ActivityTime += dt;

            switch (CurrentActivity)
            {
                case Activity.Attacking:
                case Activity.Stunned:
                    // 招式結束（或暈眩結束）後回到選招
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.Sheathing:
                    boss.FaceTarget(dt);
                    if (ActivityTime >= SheathTime) EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.try_choose.0"));
                    return false;
                case Activity.PullingOut:
                    TickPullOut();
                    if (ActivityTime >= PullOutTime) EnterStance(BerserkerCatStance.RightBack, GameText.Get("debug.berserker_cat_selector.try_choose.1"));
                    return false;
                case Activity.Dizzy:
                    if (ActivityTime < ActivityDuration) return false;
                    if (poser != null) poser.ClearMovePose();
                    EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.try_choose.2"));
                    return false;
                case Activity.Taunting:
                    if (ActivityTime < ActivityDuration) return false;
                    if (poser != null) poser.SetAction(BerserkerCatAction.None);
                    EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.try_choose.3"));
                    return false;
                case Activity.Holding:
                    Prowl(dt);
                    if (HoldTime >= HoldLimit + chainDebt) return Timeout(gap, out move, out candidateCount);
                    return false;
                case Activity.Poising:
                    Prowl(dt);
                    if (ActivityTime < ActivityDuration) return false;
                    move = poised;
                    poised = null;
                    if (move != null && InReach(move, range))
                    {
                        candidateCount = 1;
                        SetActivity(Activity.Attacking, 0f);
                        return true;
                    }
                    move = null; // 玩家已經走遠或貼近：重新抽
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.Pacing:
                    if (gap < data.sidestepGap)
                    {
                        // 玩家幾乎貼近：不再走路，直接墊步
                        StartSidestep(GameText.Get("debug.berserker_cat_selector.try_choose.4"), 0f);
                        return false;
                    }
                    Strafe(dt);
                    if (ActivityTime < ActivityDuration) return false;
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.Breather:
                    // 喘息總長不變；玩家幾乎貼近時站著不走（使用者決定），站到 sidestepStandRatio 就墊步，剩下的時間是墊步的後搖
                    SetStanding(gap < data.sidestepGap);
                    if (standing)
                    {
                        boss.FaceTarget(dt);
                        if (ActivityTime >= ActivityDuration * data.sidestepStandRatio)
                        {
                            StartSidestep(GameText.Get("debug.berserker_cat_selector.try_choose.5"), Mathf.Max(0f, ActivityDuration - ActivityTime));
                            return false;
                        }
                    }
                    else Strafe(dt);
                    if (ActivityTime < ActivityDuration) return false;
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.Sidestepping:
                    Sidestep(dt);
                    if (ActivityTime < ActivityDuration) return false;
                    if (sidestepPause > 0f)
                    {
                        SetActivity(Activity.SidestepPause, sidestepPause);
                        return false;
                    }
                    if (backstepPending) return StartBackstepMove(out move, out candidateCount);
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.SidestepPause:
                    boss.FaceTarget(dt);
                    if (ActivityTime < ActivityDuration) return false;
                    if (backstepPending) return StartBackstepMove(out move, out candidateCount);
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.Approaching:
                case Activity.Dashing:
                    Advance(CurrentActivity == Activity.Dashing ? data.dashSpeed : data.approachSpeed, dt);
                    if (range >= activityRange && ActivityTime < data.approachTimeout) return false;
                    SetActivity(Activity.Choosing, 0f);
                    break;
                case Activity.SlowApproaching:
                    Advance(data.slowApproachSpeed, dt);
                    if (range < activityRange) SetActivity(Activity.Choosing, 0f);
                    else if (HoldTime >= HoldLimit) return Timeout(gap, out move, out candidateCount);
                    else return false;
                    break;
            }

            return Choose(gap, range, out move, out candidateCount);
        }

        // ---------- 抽選 ----------

        bool Choose(float gap, BerserkerCatRange range, out BossMove move, out int candidateCount)
        {
            move = null;
            candidateCount = 0;
            candidates.Clear();
            boss.FaceTarget(Time.deltaTime);

            if (Stance == BerserkerCatStance.None && breatherPending)
            {
                breatherPending = false;
                LastChoice = GameText.Get("debug.berserker_cat_selector.choose.0");
                StartMoving(Activity.Breather, boss.Phase.RandomInterval(), range);
                return false;
            }

            // 沒派生的頭暈（狂嵐旋斬）只看這一次抽選
            activeDizzy = pendingDizzy;
            pendingDizzy = 0f;

            // 命中擊飛而且接了追擊：不經權重表、不看連段上限，立刻出（Dec 11）
            if (pendingLaunchChase != null)
            {
                var chase = pendingLaunchChase;
                pendingLaunchChase = null;
                move = FindMove(chase);
                if (move != null)
                {
                    candidateCount = 1;
                    candidates.Add(new CandidateView(chase.displayName, 100f, 100f, GameText.Get("debug.berserker_cat_selector.choose.launch_chase"), true));
                    LastChoice = chase.displayName;
                    SetActivity(Activity.Attacking, 0f);
                    return true;
                }
                Debug.LogError($"[狂戰貓] 追擊 {chase.name} 沒有掛在 Boss 上，改照原本的理毛或收刀。", this);
                launchFollowUp = true;
            }

            // 命中擊飛：不接攻擊，理毛嘲諷或收刀
            if (launchFollowUp)
            {
                launchFollowUp = false;
                if (UnityEngine.Random.value < data.tauntChance)
                {
                    LastChoice = GameText.Get("debug.berserker_cat_selector.choose.1");
                    SetActivity(Activity.Taunting, data.tauntTime);
                    if (poser != null) poser.SetAction(BerserkerCatAction.Groom);
                }
                else
                {
                    LastChoice = GameText.Get("debug.berserker_cat_selector.choose.2");
                    SetActivity(Activity.Sheathing, SheathTime);
                    if (poser != null) poser.SetStance(BerserkerCatStance.None);
                }
                return false;
            }

            // 被格擋的加權只用在這一次抽選
            activeBonusMove = pendingBonusMove;
            activeBonusWeight = pendingBonusWeight;
            activeBonusReason = pendingBonusReason;
            pendingBonusMove = null;

            var entry = data.Entry(Stance);
            bool armed = Stance != BerserkerCatStance.None && Stance != BerserkerCatStance.Recover;
            if (armed && ComboCount >= ComboLimit)
            {
                // 達上限：必定收刀（落地先拔刀）；丟出照常取刀、不計入上限
                if (Stance == BerserkerCatStance.Thrown) return Retrieve(gap, GameText.Get("debug.berserker_cat_selector.choose.3"), out move, out candidateCount);
                if (StartDizzy(GameText.Get("debug.berserker_cat_selector.choose.4"))) return false;
                LastChoice = GameText.Format("debug.berserker_cat_selector.choose.5", BerserkerCatText.Timeout(TimeoutOf(entry)));
                SetActivity(Activity.Holding, 0f);
                return false;
            }
            if (Stance == BerserkerCatStance.Thrown && BareHandUsed) return Retrieve(gap, GameText.Get("debug.berserker_cat_selector.choose.6"), out move, out candidateCount);

            var list = entry != null ? entry.At(range) : null;
            pool.Clear();
            poolWeights.Clear();
            float total = 0f;
            if (list != null)
            {
                foreach (var c in list)
                {
                    if (c == null) continue;
                    float w = EffectiveWeight(entry, c, out string note);
                    candidates.Add(new CandidateView(Label(entry, c), c.weight, w, note, false));
                    if (w <= 0f) continue;
                    pool.Add(c);
                    poolWeights.Add(w);
                    total += w;
                }
            }
            if (pool.Count == 0)
            {
                // 表上沒有能做的：做這個架式的超時處理（無、回整沒有超時就踱步）
                if (TimeoutOf(entry) == BerserkerCatTimeout.None)
                {
                    LastChoice = GameText.Get("debug.berserker_cat_selector.choose.7");
                    StartMoving(Activity.Pacing, RandomPaceTime(), range);
                }
                else
                {
                    LastChoice = GameText.Format("debug.berserker_cat_selector.choose.8", BerserkerCatText.Timeout(TimeoutOf(entry)));
                    SetActivity(Activity.Holding, 0f);
                }
                return false;
            }

            float r = UnityEngine.Random.value * total;
            int index = pool.Count - 1;
            for (int i = 0; i < pool.Count; i++)
            {
                r -= poolWeights[i];
                if (r < 0f)
                {
                    index = i;
                    break;
                }
            }
            var pick = pool[index];
            MarkPicked(pick, entry);
            candidateCount = pool.Count;
            return Execute(entry, pick, gap, range, out move);
        }

        float EffectiveWeight(BerserkerCatStanceEntry entry, BerserkerCatCandidate c, out string note)
        {
            note = "";
            if (c.weight <= 0f) return 0f;
            if (boss.PhaseIndex + 1 < c.minPhase)
            {
                note = GameText.Format("debug.berserker_cat_selector.effective_weight.0", c.minPhase);
                return 0f;
            }
            if (attackRequired && c.kind != BerserkerCatChoiceKind.Move && c.kind != BerserkerCatChoiceKind.Retrieve)
            {
                note = GameText.Get("debug.berserker_cat_selector.effective_weight.1");
                return 0f;
            }
            switch (c.kind)
            {
                case BerserkerCatChoiceKind.Move:
                {
                    var m = FindMove(c.move);
                    if (m == null)
                    {
                        note = GameText.Get("debug.berserker_cat_selector.effective_weight.2");
                        return 0f;
                    }
                    var d = c.move;
                    if (d.phase > boss.Phase.movePool) note = GameText.Format("debug.berserker_cat_selector.effective_weight.0", d.phase);
                    else if (!boss.IsReady(m)) note = GameText.Format("debug.berserker_cat_selector.effective_weight.3", boss.CooldownRemaining(m));
                    else if (!m.CanChoose) note = GameText.Get("debug.berserker_cat_selector.effective_weight.4");
                    else if (followUpRequired && m == lastMove) note = GameText.Get("debug.berserker_cat_selector.effective_weight.14"); // 肩撞之後接的是刀，不是再撞一次
                    else if (m == lastMove && repeatCount >= data.sameMoveMaxRepeat) note = GameText.Format("debug.berserker_cat_selector.effective_weight.5", repeatCount);
                    else if (d.swordUse == BerserkerCatSwordUse.Throw && ThrownThisCombo) note = GameText.Get("debug.berserker_cat_selector.effective_weight.6");
                    else if (d.swordUse == BerserkerCatSwordUse.BareHand && BareHandUsed) note = GameText.Get("debug.berserker_cat_selector.effective_weight.7");
                    if (note.Length > 0) return 0f;
                    float w = c.weight;
                    if (activeBonusMove != null && d == activeBonusMove && activeBonusWeight > 0f)
                    {
                        w += activeBonusWeight;
                        note = GameText.Format("debug.berserker_cat_selector.effective_weight.8", activeBonusWeight, activeBonusReason);
                    }
                    if (Stance == BerserkerCatStance.None && d == lastOpener && data.openerRepeatScale < 1f)
                    {
                        w *= data.openerRepeatScale;
                        note = GameText.Format("debug.berserker_cat_selector.effective_weight.13", data.openerRepeatScale);
                    }
                    if (boss.TargetHealing && Range == BerserkerCatRange.Near && d == data.healPunishMove && data.healPunishBonus > 0f)
                    {
                        w += data.healPunishBonus;
                        note += (note.Length > 0 ? " " : "") + GameText.Format("debug.berserker_cat_selector.effective_weight.9", data.healPunishBonus);
                    }
                    return w;
                }
                case BerserkerCatChoiceKind.Hold:
                {
                    if (followUpRequired)
                    {
                        note = GameText.Get("debug.berserker_cat_selector.effective_weight.10");
                        return 0f;
                    }
                    float bonus = data.holdBonusPerMove * Mathf.Max(0, ComboCount - 1);
                    float baseWeight = c.weight;
                    float scale = entry != null && entry.holdWeightScaled && boss.Phase != null ? boss.Phase.holdWeightScale : 1f;
                    if (!Mathf.Approximately(scale, 1f))
                    {
                        baseWeight *= scale;
                        note = GameText.Format("debug.berserker_cat_selector.effective_weight.11", scale);
                    }
                    if (bonus > 0f) note += (note.Length > 0 ? " " : "") + GameText.Format("debug.berserker_cat_selector.effective_weight.12", bonus, ComboCount);
                    return baseWeight + bonus;
                }
                case BerserkerCatChoiceKind.Retrieve:
                    return ResolveRetrieve() != null ? c.weight : 0f;
                default:
                    return c.weight;
            }
        }

        bool Execute(BerserkerCatStanceEntry entry, BerserkerCatCandidate pick, float gap, BerserkerCatRange range, out BossMove move)
        {
            move = null;
            switch (pick.kind)
            {
                case BerserkerCatChoiceKind.Move:
                    move = FindMove(pick.move);
                    if (Stance == BerserkerCatStance.None) lastOpener = pick.move;
                    LastChoice = pick.move.displayName;
                    float wait = Stance == BerserkerCatStance.None || followUpRequired || attackRequired ? 0f : ChainWait();
                    followUpRequired = false;
                    attackRequired = false;
                    if (move != null && wait > 0f)
                    {
                        poised = move;
                        move = null;
                        SetActivity(Activity.Poising, wait);
                        return false;
                    }
                    SetActivity(Activity.Attacking, 0f);
                    return move != null;
                case BerserkerCatChoiceKind.Hold:
                    if (StartDizzy(GameText.Get("debug.berserker_cat_selector.execute.0"))) return false;
                    LastChoice = GameText.Format("debug.berserker_cat_selector.execute.1", BerserkerCatText.Timeout(TimeoutOf(entry)));
                    SetActivity(Activity.Holding, 0f);
                    return false;
                case BerserkerCatChoiceKind.Pace:
                    LastChoice = GameText.Get("debug.berserker_cat_selector.execute.2");
                    if (gap < data.sidestepGap) StartSidestep(GameText.Get("debug.berserker_cat_selector.try_choose.4"), 0f);
                    else StartMoving(Activity.Pacing, RandomPaceTime(), range);
                    return false;
                case BerserkerCatChoiceKind.Approach:
                    LastChoice = GameText.Get("debug.berserker_cat_selector.execute.3");
                    StartMoving(Activity.Approaching, data.approachTimeout, range);
                    return false;
                case BerserkerCatChoiceKind.Dash:
                    LastChoice = GameText.Get("debug.berserker_cat_selector.execute.4");
                    StartMoving(Activity.Dashing, data.approachTimeout, range);
                    return false;
                case BerserkerCatChoiceKind.SlowApproach:
                    LastChoice = GameText.Get("debug.berserker_cat_selector.execute.5");
                    StartMoving(Activity.SlowApproaching, 0f, range);
                    return false;
                case BerserkerCatChoiceKind.Retrieve:
                    return Retrieve(gap, null, out move, out _);
            }
            return false;
        }

        // 接招節奏：快接 = 0（收勢直接變蓄力）、慢接 = 帶著架式多等一下、其餘 = 照省下來的後搖
        float ChainWait()
        {
            float r = UnityEngine.Random.value;
            if (r < data.quickChainChance) return 0f;
            if (r < data.quickChainChance + data.slowChainChance) return ScaleHold(UnityEngine.Random.Range(data.slowChainMin, Mathf.Max(data.slowChainMin, data.slowChainMax)));
            return chainDebt;
        }

        // 慢接等完之後，這招還在玩家目前距離的候選裡（取刀技不看距離）
        bool InReach(BossMove move, BerserkerCatRange range)
        {
            var list = data.Entry(Stance)?.At(range);
            if (list == null) return false;
            foreach (var c in list)
            {
                if (c != null && c.kind == BerserkerCatChoiceKind.Move && c.move == move.Data) return true;
            }
            return false;
        }

        // 在架式裡繞著玩家走；刀卡在地上（落地）時只轉向
        void Prowl(float dt)
        {
            if (Stance == BerserkerCatStance.Landed) boss.FaceTarget(dt);
            else Strafe(dt, data.prowlSpeed);
        }

        // 拔刀的動作：使勁 → 鬆一下 → 再使勁 → 拔出來（各段占拔刀時間的比例，純視覺）
        static readonly float[] PullSteps = { 0f, 0.32f, 0.44f, 0.76f };

        void TickPullOut()
        {
            if (poser == null) return;
            float u = PullOutTime > 0f ? ActivityTime / PullOutTime : 1f;
            while (pullStep < PullSteps.Length && u >= PullSteps[pullStep])
            {
                switch (pullStep++)
                {
                    case 0: poser.SetMovePose(BerserkerCatMovePose.PullStrainA, PullOutTime * 0.2f, 0.5f); break;
                    case 1: poser.ClearMovePose(); continue;
                    case 2: poser.SetMovePose(BerserkerCatMovePose.PullStrainB, PullOutTime * 0.18f, 0.5f); break;
                    case 3: poser.Swing(BerserkerCatMovePose.PullFree, PullOutTime * 0.18f); break;
                }
                bool free = pullStep == PullSteps.Length;
                boss.NotifyImpact(free ? BossImpactKind.BerserkerPullFree : BossImpactKind.BerserkerPull, poser.SwordTip);
                if (sidestepDust != null)
                    TimedFx.Spawn(sidestepDust, new Vector3(poser.SwordTip.x, transform.position.y + 0.1f, poser.SwordTip.z), Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), sidestepDustColor, sidestepDustSize * (free ? 1.4f : 0.6f));
            }
        }

        // 上一招（狂嵐旋斬）沒派生：頭暈搖晃取代「維持 → 收刀」，搖完回到無（T43）
        bool StartDizzy(string reason)
        {
            if (activeDizzy <= 0f) return false;
            float time = activeDizzy;
            activeDizzy = 0f;
            LastChoice = GameText.Format("debug.berserker_cat_selector.start_dizzy.0", reason);
            SetActivity(Activity.Dizzy, time);
            if (poser != null) poser.SetMovePose(BerserkerCatMovePose.Stumble);
            return true;
        }

        float ScaleHold(float seconds) => boss != null && boss.Phase != null ? boss.Phase.ScaleHold(seconds) : seconds;
        float ScaleRecovery(float seconds) => boss != null && boss.Phase != null ? boss.Phase.ScaleRecovery(seconds) : seconds;

        // 維持上限到了（或選了收刀／不派生）：照這個架式的超時處理
        bool Timeout(float gap, out BossMove move, out int candidateCount)
        {
            move = null;
            candidateCount = 0;
            switch (TimeoutOf(data.Entry(Stance)))
            {
                case BerserkerCatTimeout.PullOut:
                    SetActivity(Activity.PullingOut, PullOutTime);
                    return false;
                case BerserkerCatTimeout.Retrieve:
                    return Retrieve(gap, GameText.Get("debug.berserker_cat_selector.timeout.0"), out move, out candidateCount);
                case BerserkerCatTimeout.None:
                    SetActivity(Activity.Choosing, 0f);
                    return false;
                default:
                    SetActivity(Activity.Sheathing, SheathTime);
                    if (poser != null) poser.SetStance(BerserkerCatStance.None); // 收刀的動作：刀慢慢放回身側
                    return false;
            }
        }

        bool Retrieve(float gap, string reason, out BossMove move, out int candidateCount)
        {
            candidateCount = 1;
            var d = ResolveRetrieve();
            move = FindMove(d);
            if (move == null)
            {
                Debug.LogError("[狂戰貓] 取刀技（拔刃斬、瞬刃劍氣）沒有掛在 Boss 上，直接回到無。", this);
                HasSwordPoint = false;
                EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.retrieve.0"));
                return false;
            }
            if (reason != null)
            {
                candidates.Clear();
                candidates.Add(new CandidateView(d.displayName, 100f, 100f, reason, true));
            }
            LastChoice = d.displayName;
            SetActivity(Activity.Attacking, 0f);
            return true;
        }

        BerserkerCatMoveData ResolveRetrieve()
        {
            var target = boss.Target;
            Vector3 point = HasSwordPoint ? SwordPoint : transform.position;
            bool near = target != null && Flat(target.position - point).magnitude <= data.retrieveDistance;
            var first = near ? data.retrieveNear : data.retrieveFar;
            var second = near ? data.retrieveFar : data.retrieveNear;
            return FindMove(first) != null ? first : FindMove(second) != null ? second : null;
        }

        // ---------- 招式結束、打斷 ----------

        void HandleStateChanged(BossState state)
        {
            if (state != BossState.Flinched && poser != null && poser.Action == BerserkerCatAction.Hurt) poser.SetAction(BerserkerCatAction.None); // 硬直結束
            switch (state)
            {
                case BossState.Telegraph:
                    moveBlocked = moveLaunched = false;
                    chainDebt = 0f;
                    poised = null;
                    hasEndOverride = false;
                    SetActivity(Activity.Attacking, 0f);
                    if (poser != null) poser.SetAction(BerserkerCatAction.None);
                    break;
                case BossState.Stunned:
                    // 暈眩不計入連段，回整後連段歸零；暈眩結束就是回整
                    EndCombo();
                    breatherPending = false;
                    ClearDerivation();
                    RecallSword();
                    EnterStance(BerserkerCatStance.Recover, GameText.Get("debug.berserker_cat_selector.handle_state_changed.0"));
                    SetActivity(Activity.Stunned, 0f);
                    break;
                case BossState.Transition:
                    EndCombo();
                    ClearDerivation();
                    RecallSword();
                    EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.handle_state_changed.1"));
                    break;
                case BossState.Flinched:
                    // 被投擲物打到硬直（招式已被打斷）：連段結束、刀回到手上，硬直結束後從「無」重新選
                    EndCombo();
                    breatherPending = false;
                    ClearDerivation();
                    RecallSword();
                    if (poser != null)
                    {
                        poser.ClearMovePose();
                        poser.SetAction(BerserkerCatAction.Hurt);
                    }
                    EnterStance(BerserkerCatStance.None, GameText.Get("debug.berserker_cat_selector.handle_state_changed.2"));
                    break;
                case BossState.Defeated:
                    SetActivity(Activity.Choosing, 0f);
                    if (poser != null) poser.SetAction(BerserkerCatAction.None);
                    break;
            }
        }

        void HandleMoveFinished(BossMove move)
        {
            if (!(move.Data is BerserkerCatMoveData d)) return;
            if (d.countsTowardCombo && ComboCount < ComboLimit) ComboCount++;
            if (move == lastMove) repeatCount++;
            else
            {
                lastMove = move;
                repeatCount = 1;
            }
            switch (d.swordUse)
            {
                case BerserkerCatSwordUse.Throw:
                    ThrownThisCombo = true;
                    if (!HasSwordPoint) SetSwordPoint(transform.position); // 招式沒設刀插點時（例如 F3 指定的別招）就插在腳邊
                    break;
                case BerserkerCatSwordUse.BareHand:
                    BareHandUsed = true;
                    break;
                case BerserkerCatSwordUse.Retrieve:
                    HasSwordPoint = false;
                    break;
            }
            if (hasEndOverride)
            {
                hasEndOverride = false;
                if (endOverrideDropped) ThrownThisCombo = true;
                EnterStance(endOverride, endOverrideReason);
                if (endOverrideStagger > 0f)
                {
                    LastChoice = endOverrideReason + GameText.Get("debug.berserker_cat_selector.handle_move_finished.0");
                    SetActivity(Activity.Dizzy, endOverrideStagger);
                    if (poser != null) poser.SetMovePose(BerserkerCatMovePose.Stumble);
                }
                moveBlocked = moveLaunched = false; // 已經照被格擋處理，不再派生
                return;
            }
            EnterStance(d.endStance, d.displayName);
            followUpRequired = d.mustFollowUp;

            // 派生：被格擋 → 下一次抽選加權；命中擊飛 → 理毛或收刀（取代下一次抽選）
            LastMoveBlocked = moveBlocked;
            LastMoveLaunched = moveLaunched;
            pendingDizzy = d.dizzyIfNoFollowUp;
            if (moveLaunched && d.followUpIfLaunched != null) pendingLaunchChase = d.followUpIfLaunched;
            else if (moveLaunched && d.tauntIfLaunched) launchFollowUp = true;
            else if (moveBlocked && d.bonusMoveIfBlocked != null)
            {
                pendingBonusMove = d.bonusMoveIfBlocked;
                pendingBonusWeight = d.bonusWeightIfBlocked;
                pendingBonusReason = d.displayName;
            }
        }

        // 這一招打到玩家的結果：格擋或盾反算「被格擋」，直接命中或破防算「命中」（極大的攻擊破防時照樣擊飛）
        void HandleMoveHit(BossMove move, HitReport report)
        {
            if (move != boss.CurrentMove) return;
            switch (report.result)
            {
                case DamageResult.Blocked:
                case DamageResult.Parried:
                    moveBlocked = true;
                    break;
                case DamageResult.Hit:
                case DamageResult.GuardBroken:
                    moveLaunched = true;
                    break;
            }
        }

        // 刀還插在場上（或在飛）時被暈眩、轉階段打斷：刀直接回到手上（T40 的佔位，T42 使用者決定維持）
        void RecallSword()
        {
            if (fieldSword != null) fieldSword.Recall();
            HasSwordPoint = false;
        }

        void ClearDerivation()
        {
            launchFollowUp = false;
            pendingLaunchChase = null;
            followUpRequired = false;
            attackRequired = false;
            backstepPending = false;
            hasEndOverride = false;
            pendingDizzy = activeDizzy = 0f;
            pendingBonusMove = activeBonusMove = null;
            poised = null;
            chainDebt = 0f;
        }

        void EnterStance(BerserkerCatStance next, string via)
        {
            var from = Stance;
            Stance = next;
            HoldTime = 0f;
            followUpRequired = false; // 換了架式就不算（HandleMoveFinished 在進入招式的 endStance 之後再設）
            attackRequired = false;
            backstepPending = false;
            SetActivity(Activity.Choosing, 0f);
            if (next != BerserkerCatStance.Thrown) BareHandUsed = false;
            if (poser != null)
            {
                poser.SetStance(next);
                if (poser.MovePose.HasValue) poser.ClearMovePose(); // 拔刀的動作到這裡為止
            }

            string line = GameText.Format("debug.berserker_cat_selector.enter_stance.0", BerserkerCatText.Stance(from), via, BerserkerCatText.Stance(next), ComboCount, ComboLimit);
            history.Insert(0, line);
            if (history.Count > historySize) history.RemoveRange(historySize, history.Count - historySize);
            if (logTransitions) Debug.Log($"[狂戰貓] {line}");
            OnStanceChanged?.Invoke(from, next, via);

            // 回到「無」= 這次連段結束，下一輪前先喘息
            if (next == BerserkerCatStance.None && from != BerserkerCatStance.None)
            {
                EndCombo();
                breatherPending = true;
            }
        }

        void EndCombo()
        {
            ComboCount = 0;
            lastMove = null;
            repeatCount = 0;
            ThrownThisCombo = false;
        }

        // ---------- 走位 ----------

        void SetActivity(Activity next, float duration)
        {
            CurrentActivity = next;
            ActivityTime = 0f;
            ActivityDuration = duration;
            standing = false;
            bool moving = next == Activity.Pacing || next == Activity.Breather || next == Activity.Approaching ||
                          next == Activity.Dashing || next == Activity.SlowApproaching;
            bool prowling = next == Activity.Holding || next == Activity.Poising;
            if (prowling) paceSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            pullStep = 0;
            // 招式與暈眩的姿勢由招式、BossStunVisual 處理
            if (poser != null && next != Activity.Attacking && next != Activity.Stunned && boss.State != BossState.Stunned)
            {
                poser.SetAction(next == Activity.Dashing ? BerserkerCatAction.Dash : next == Activity.Approaching ? BerserkerCatAction.Stalk : moving ? BerserkerCatAction.Pace : prowling ? BerserkerCatAction.Prowl : BerserkerCatAction.None);
                poser.SetTail(BerserkerCatTail.Low);
            }
        }

        void StartMoving(Activity activity, float duration, BerserkerCatRange range)
        {
            activityRange = range;
            if (activity == Activity.Pacing || activity == Activity.Breather) paceSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            SetActivity(activity, duration);
        }

        // 喘息中站著（玩家幾乎貼近）或走路，切換時換姿勢
        void SetStanding(bool value)
        {
            if (standing == value) return;
            standing = value;
            if (poser != null && boss.State != BossState.Stunned) poser.SetAction(value ? BerserkerCatAction.None : BerserkerCatAction.Pace);
        }

        // 墊步（Dec 4）：繞著玩家往左或往右快速墊一步（距離玩家不變），出不了場地那一邊就換另一邊；
        // 第二階段起有 backstepChance 改成直線往後墊，墊完（含後搖）直接出後撤劍氣。pause：墊完站著的後搖（喘息剩下的時間）
        void StartSidestep(string reason, float pause)
        {
            var target = boss.Target;
            LastChoice = reason;
            attackRequired = true;
            sidestepPause = pause;
            if (target == null)
            {
                SetActivity(Activity.Choosing, 0f);
                return;
            }
            sidestepCenter = Flat(target.position);
            Vector3 offset = Flat(transform.position) - sidestepCenter;
            sidestepFrom = transform.position;
            backstepping = boss.PhaseIndex + 1 >= data.backstepMinPhase && data.backstepMove != null && FindMove(data.backstepMove) != null &&
                           UnityEngine.Random.value < data.backstepChance;
            backstepPending = backstepping;
            if (backstepping)
            {
                Vector3 away = offset.sqrMagnitude > 1e-6f ? offset.normalized : -Flat(transform.forward).normalized;
                backstepTo = boss.ClampToArena(sidestepFrom + away * data.backstepDistance);
                LastChoice = reason + GameText.Get("debug.berserker_cat_selector.start_sidestep.0");
                SetActivity(Activity.Sidestepping, data.backstepTime);
                if (poser != null) poser.Sidestep(0f, data.backstepTime);
            }
            else
            {
                sidestepRadius = Mathf.Max(offset.magnitude, boss.BodyRadius + boss.TargetBodyRadius);
                sidestepFromAngle = Mathf.Atan2(offset.x, offset.z);
                float sweep = data.sidestepDistance / sidestepRadius;
                float sign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                if (!SidestepFits(sign * sweep)) sign = -sign;
                sidestepAngle = sign * sweep;
                SetActivity(Activity.Sidestepping, data.sidestepTime);
                if (poser != null) poser.Sidestep(-Mathf.Sign(sidestepAngle), data.sidestepTime); // 俯視順時針繞著玩家走 = 往自己的左邊
            }
            if (sidestepDust != null)
                TimedFx.Spawn(sidestepDust, transform.position + Vector3.up * 0.2f, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), sidestepDustColor, sidestepDustSize);
            boss.NotifyImpact(BossImpactKind.BerserkerSidestep, transform.position);
        }

        Vector3 SidestepPoint(float angle)
        {
            float a = sidestepFromAngle + angle;
            return new Vector3(sidestepCenter.x + Mathf.Sin(a) * sidestepRadius, sidestepFrom.y, sidestepCenter.z + Mathf.Cos(a) * sidestepRadius);
        }

        bool SidestepFits(float angle)
        {
            Vector3 end = SidestepPoint(angle);
            return Flat(boss.ClampToArena(end) - end).sqrMagnitude < 1e-4f;
        }

        void Sidestep(float dt)
        {
            float t = ActivityDuration > 0f ? Mathf.Clamp01(ActivityTime / ActivityDuration) : 1f;
            float eased = 1f - (1f - t) * (1f - t); // 先快後慢
            transform.position = backstepping ? Vector3.Lerp(sidestepFrom, backstepTo, eased) : boss.ClampToArena(SidestepPoint(sidestepAngle * eased));
            boss.FaceTarget(dt);
        }

        // 往後墊完：直接出後撤劍氣（不經權重表；連段照常計數）
        bool StartBackstepMove(out BossMove move, out int candidateCount)
        {
            backstepPending = false;
            attackRequired = false;
            move = FindMove(data.backstepMove);
            candidateCount = move != null ? 1 : 0;
            if (move == null)
            {
                SetActivity(Activity.Choosing, 0f);
                return false;
            }
            LastChoice = data.backstepMove.displayName;
            SetActivity(Activity.Attacking, 0f);
            return true;
        }

        float RandomPaceTime() => UnityEngine.Random.Range(data.paceTimeMin, Mathf.Max(data.paceTimeMin, data.paceTimeMax));

        // 踱步：繞著玩家側移、距離不變；碰到場地邊緣就換方向
        void Strafe(float dt) => Strafe(dt, data.paceSpeed);

        void Strafe(float dt, float speed)
        {
            var target = boss.Target;
            boss.FaceTarget(dt);
            if (target == null) return;
            Vector3 offset = Flat(transform.position - target.position);
            float radius = offset.magnitude;
            if (radius < 1e-3f) return;
            Vector3 tangent = Vector3.Cross(Vector3.up, offset / radius) * paceSign;
            Vector3 next = transform.position + tangent * (speed * dt);
            Vector3 around = Flat(next - target.position);
            next = new Vector3(target.position.x, transform.position.y, target.position.z) + around.normalized * radius;
            Vector3 clamped = boss.ClampToArena(next);
            if ((Flat(clamped - next)).sqrMagnitude > 1e-6f) paceSign = -paceSign;
            transform.position = clamped;
        }

        // 逼近：直線走向玩家，不會走進玩家身體
        void Advance(float speed, float dt)
        {
            var target = boss.Target;
            boss.FaceTarget(dt);
            if (target == null) return;
            Vector3 to = Flat(target.position - transform.position);
            float room = to.magnitude - boss.BodyRadius - boss.TargetBodyRadius;
            if (room <= 0f) return;
            Vector3 next = transform.position + to.normalized * Mathf.Min(speed * dt, room);
            transform.position = boss.ClampToArena(next);
        }

        // ---------- 工具 ----------

        BossMove FindMove(BerserkerCatMoveData d)
        {
            if (d == null) return null;
            foreach (var m in boss.Moves)
            {
                if (m != null && m.Data == d) return m;
            }
            return null;
        }

        static BerserkerCatTimeout TimeoutOf(BerserkerCatStanceEntry entry) => entry != null ? entry.timeout : BerserkerCatTimeout.Sheath;

        static string Label(BerserkerCatStanceEntry entry, BerserkerCatCandidate c)
        {
            switch (c.kind)
            {
                case BerserkerCatChoiceKind.Move: return c.move != null ? c.move.displayName : GameText.Get("debug.berserker_cat_selector.label.0");
                case BerserkerCatChoiceKind.Hold: return BerserkerCatText.Timeout(TimeoutOf(entry));
                case BerserkerCatChoiceKind.Pace: return GameText.Get("debug.berserker_cat_selector.execute.2");
                case BerserkerCatChoiceKind.Approach: return GameText.Get("debug.berserker_cat_selector.execute.3");
                case BerserkerCatChoiceKind.Dash: return GameText.Get("debug.berserker_cat_selector.execute.4");
                case BerserkerCatChoiceKind.SlowApproach: return GameText.Get("debug.berserker_cat_selector.execute.5");
                case BerserkerCatChoiceKind.Retrieve: return GameText.Get("debug.berserker_cat_selector.label.1");
                default: return c.kind.ToString();
            }
        }

        void MarkPicked(BerserkerCatCandidate pick, BerserkerCatStanceEntry entry)
        {
            string label = Label(entry, pick);
            for (int i = 0; i < candidates.Count; i++)
            {
                var v = candidates[i];
                if (v.label != label || v.weight <= 0f) continue;
                candidates[i] = new CandidateView(v.label, v.baseWeight, v.weight, v.note, true);
                return;
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
