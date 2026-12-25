#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using System.Collections;
using BossFight.Boss;
using BossFight.Core;
using BossFight.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.DebugTools
{
    /// <summary>
    /// 狂戰貓專屬的 Debug 工具（T36；F1–F7 與 F12 跟其他 Boss 戰共用 BossDebugTools／BalanceDebugPanel）：
    /// F8 切換下一個架式（無 → 左上 → 右後 → 上 → 丟出 → 落地 → 回整）、F9 切換肢體提示（無 → 尾巴豎直炸毛 → 飛機耳 → 紅眼閃 → 搖臀）、
    /// F10 切換動作（站著 → 踱步 → 理毛 → 暈眩跪地）。只改 BerserkerCatPoser 的姿勢，不影響 Boss 的狀態機（開打後架式選招下一次換架式就會蓋掉）。
    /// 左邊玩家狀態下面顯示姿勢一行，再加上架式選招（T37）：目前架式與維持時間、正在做的動作、連段數、距離分級、上一個選擇、
    /// 這次的候選與實際權重（含收刀遞增、被排除的原因），以及最近的架式轉換。按鍵直接讀 Keyboard.current，不放進 Input Actions。
    /// 失衡（T42）：目前值／上限、衰減、是不是懲罰窗口、刀在不在手上、上一次累積的來源與加了多少（BerserkerCatImbalanceRule）。
    /// 墜月（T44）：流程的哪一步、鎖血線、三裂第幾次、月巡／定位／倒數的時間、玩家在不在影子裡、被照到的秒數、撲擊與撞岩板次數、
    /// 這次的倒數與「最遠跑到影子」的秒數、第三聲鈴的判定（BerserkerCatFinisher、BerserkerCatMoonfallMove）。
    /// 受擊反應測試（T38，還沒有真招式時驗收用）：F11 從狂戰貓的位置對玩家打一下目前選的反應等級（直接呼叫 PlayerHealth.TakeDamage，
    /// 可格擋、可盾反；壓制不可格擋），Shift+F11 換下一級；壓制由這裡接著打 3 下連抓再踢開（大）。面板顯示上一次的結果、推開距離、最高高度與恢復時間。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatDebugTools : MonoBehaviour, IDebugCheats, IPlayerBinding
    {
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("架式選招（T37）；留空只顯示姿勢")]
        [SerializeField] BerserkerCatMoveSelector selector;

        [Header("受擊反應測試（T38，F11 打一下、Shift+F11 換等級；Debug 工具的參數）")]
        [Tooltip("測試攻擊的傷害（斜砍 1.0 倍 = 12）")]
        [Min(0f)] [SerializeField] float testDamage = 12f;
        [Tooltip("壓制：撲中、每下連抓、踢開的傷害（企劃書 0.4、0.4 × 3、0.6 倍）")]
        [SerializeField] Vector3 pinDamage = new Vector3(4.8f, 4.8f, 7.2f);
        [Tooltip("壓制：連抓幾下")]
        [Min(0)] [SerializeField] int pinRakes = 3;
        [Tooltip("壓制：撲中到第一下、每下之間、最後一下到踢開的間隔（秒）")]
        [Min(0.01f)] [SerializeField] float pinInterval = 0.35f;

        static readonly HitReaction[] TestReactions =
            { HitReaction.Light, HitReaction.Medium, HitReaction.Heavy, HitReaction.Extreme, HitReaction.Launch, HitReaction.Pin, HitReaction.Default, HitReaction.Slam };
        static string[] TestNames => new[] { GameText.Get("debug.berserker_cat_tools.test_names.0"), GameText.Get("debug.berserker_cat_tools.test_names.1"), GameText.Get("debug.berserker_cat_tools.test_names.2"), GameText.Get("debug.berserker_cat_tools.test_names.3"), GameText.Get("debug.berserker_cat_tools.test_names.4"), GameText.Get("debug.berserker_cat_tools.test_names.5"), GameText.Get("debug.berserker_cat_tools.test_names.6"), GameText.Get("debug.berserker_cat_tools.test_names.7") };
        PlayerRig rig;
        int testIndex;
        Coroutine pinRoutine;
        bool measuring;
        Vector3 measureStart;
        float measureStartTime;

        /// <summary>上一次測試的結算結果、水平推開距離、離起點的最高高度、到能自由操作的秒數（背景驗收讀）。</summary>
        public DamageResult LastResult { get; private set; } = DamageResult.Ignored;
        public float LastDistance { get; private set; }
        public float LastHeight { get; private set; }
        public float LastRecoverTime { get; private set; }
        public bool Measuring => measuring;
        public HitReaction SelectedReaction => TestReactions[testIndex];

        public void BindPlayer(PlayerRig value) => rig = value;

        static string[] StanceNames => new[] { GameText.Get("debug.berserker_cat_tools.stance_names.0"), GameText.Get("debug.berserker_cat_tools.stance_names.1"), GameText.Get("debug.berserker_cat_tools.stance_names.2"), GameText.Get("debug.berserker_cat_tools.stance_names.3"), GameText.Get("debug.berserker_cat_tools.stance_names.4"), GameText.Get("debug.berserker_cat_tools.stance_names.5"), GameText.Get("debug.berserker_cat_tools.stance_names.6") };
        static string[] CueNames => new[] { GameText.Get("debug.berserker_cat_tools.stance_names.0"), GameText.Get("debug.berserker_cat_tools.cue_names.0"), GameText.Get("debug.berserker_cat_tools.cue_names.1"), GameText.Get("debug.berserker_cat_tools.cue_names.2"), GameText.Get("debug.berserker_cat_tools.cue_names.3") };
        static string[] ActionNames => new[] { GameText.Get("debug.berserker_cat_tools.action_names.0"), GameText.Get("debug.berserker_cat_tools.action_names.1"), GameText.Get("debug.berserker_cat_tools.action_names.2"), GameText.Get("debug.berserker_cat_tools.action_names.3") };
        const int StanceCount = 7, CueCount = 5, ActionCount = (int)BerserkerCatAction.Sleep;
        const float PanelTop = 350f; // 左上 PlayerDebugOverlay（10–340）的下面
        const float PanelWidth = 620f;
        const float SelectorHeight = 400f;
        static string[] ActivityNames => new[] { GameText.Get("debug.berserker_cat_tools.activity_names.0"), GameText.Get("debug.berserker_cat_tools.activity_names.1"), GameText.Get("debug.berserker_cat_tools.activity_names.2"), GameText.Get("debug.berserker_cat_tools.activity_names.3"), GameText.Get("debug.berserker_cat_tools.activity_names.4"), GameText.Get("debug.berserker_cat_tools.action_names.1"), GameText.Get("debug.berserker_cat_tools.activity_names.5"), GameText.Get("debug.berserker_cat_tools.activity_names.6"), GameText.Get("debug.berserker_cat_tools.activity_names.7"), GameText.Get("debug.berserker_cat_tools.activity_names.8"), GameText.Get("debug.berserker_cat_tools.activity_names.9"), GameText.Get("debug.berserker_cat_tools.activity_names.10"), GameText.Get("debug.berserker_cat_tools.activity_names.11"), GameText.Get("debug.berserker_cat_tools.activity_names.12"), GameText.Get("debug.berserker_cat_tools.activity_names.13"), GameText.Get("debug.berserker_cat_tools.activity_names.14") };
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();

        int cue;
        GUIStyle style;
        BossStagger stagger;
        BerserkerCatFinisher finisher;
        BerserkerCatImbalanceRule rule;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || poser == null || Time.deltaTime <= 0f) return; // 暫停（F12 面板、ESC 選單）時不動
            if (kb.f8Key.wasPressedThisFrame) poser.SetStance((BerserkerCatStance)(((int)poser.Stance + 1) % StanceCount));
            if (kb.f9Key.wasPressedThisFrame) SetCue((cue + 1) % CueCount);
            if (kb.f10Key.wasPressedThisFrame) poser.SetAction((BerserkerCatAction)(((int)poser.Action + 1) % ActionCount));
            if (kb.f11Key.wasPressedThisFrame)
            {
                if (kb.shiftKey.isPressed) testIndex = (testIndex + 1) % TestReactions.Length;
                else FireTest(SelectedReaction);
            }
            UpdateMeasure();
        }

        /// <summary>從狂戰貓的位置對玩家打一下 reaction 等級的測試攻擊（壓制會接著連抓、踢開）。</summary>
        public void FireTest(HitReaction reaction)
        {
            if (rig == null || rig.Health == null || rig.Controller == null || poser == null) return;
            if (pinRoutine != null) StopCoroutine(pinRoutine);
            pinRoutine = null;
            measuring = true;
            measureStart = rig.transform.position;
            measureStartTime = Time.time;
            LastDistance = LastHeight = LastRecoverTime = 0f;
            bool pin = reaction == HitReaction.Pin;
            LastResult = Hit(pin ? pinDamage.x : testDamage, reaction, !pin);
            if (pin && rig.Controller.IsPinned) pinRoutine = StartCoroutine(PinSequence());
        }

        DamageResult Hit(float damage, HitReaction reaction, bool blockable) =>
            rig.Health.TakeDamage(new DamageInfo(damage, blockable, blockable, 0f, poser.transform.position, poser.gameObject, reaction: reaction)).result;

        // 壓制：連抓（壓制的攻擊）pinRakes 下，最後踢開（大）；中途被放開就停
        IEnumerator PinSequence()
        {
            for (int i = 0; i < pinRakes; i++)
            {
                yield return new WaitForSeconds(pinInterval);
                if (rig == null || !rig.Controller.IsPinned) yield break;
                Hit(pinDamage.y, HitReaction.Pin, false);
            }
            yield return new WaitForSeconds(pinInterval);
            if (rig != null && rig.Controller.IsPinned) Hit(pinDamage.z, HitReaction.Heavy, false);
            pinRoutine = null;
        }

        // 量推開距離、最高高度，回到沒有動作、沒在推、站在地上、能移動時停表
        void UpdateMeasure()
        {
            if (!measuring || rig == null) return;
            var c = rig.Controller;
            Vector3 d = rig.transform.position - measureStart;
            LastHeight = Mathf.Max(LastHeight, d.y);
            LastDistance = new Vector2(d.x, d.z).magnitude;
            LastRecoverTime = Time.time - measureStartTime;
            if (pinRoutine == null && c.Action == PlayerAction.None && !c.IsKnockbackActive && !c.IsHitStunned && c.IsGrounded) measuring = false;
        }

        void SetCue(int value)
        {
            cue = value;
            poser.SetTail(cue == 1 ? BerserkerCatTail.Bristle : BerserkerCatTail.Low);
            poser.SetEarsFlat(cue == 2);
            poser.SetHipWiggle(cue == 4);
            if (cue == 3) poser.FlashEyes();
        }

        /// <summary>關掉開發者模式時回到站著、無架式、沒有提示。</summary>
        public void ClearCheats()
        {
            if (pinRoutine != null) StopCoroutine(pinRoutine);
            pinRoutine = null;
            if (rig != null && rig.Health != null) rig.Health.ReleasePin();
            if (poser == null) return;
            poser.SetStance(BerserkerCatStance.None);
            poser.SetAction(BerserkerCatAction.None);
            SetCue(0);
        }

        void OnGUI()
        {
            if (poser == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
            int stance = (int)poser.Stance, action = (int)poser.Action;
            string text = GameText.Get("debug.berserker_cat_tools.on_gui.0") +
                          GameText.Format("debug.berserker_cat_tools.on_gui.1", (stance < StanceNames.Length ? StanceNames[stance] : stance.ToString())) +
                          GameText.Format("debug.berserker_cat_tools.on_gui.2", CueNames[cue], (action < ActionNames.Length ? ActionNames[action] : action.ToString()));
            text += GameText.Format("debug.berserker_cat_tools.on_gui.3", TestNames[testIndex], LastResult, LastDistance, LastHeight) +
                    $"{(measuring ? GameText.Get("debug.berserker_cat_tools.on_gui.4") : GameText.Get("debug.berserker_cat_tools.on_gui.5"))} {LastRecoverTime:0.00} s";
            GUI.Label(new Rect(10f, PanelTop, PanelWidth, 66f), text, style);
            if (selector != null) GUI.Label(new Rect(10f, PanelTop + 68f, PanelWidth, SelectorHeight), SelectorText(), style);
        }

        string SelectorText()
        {
            var s = selector;
            sb.Clear();
            int act = (int)s.CurrentActivity;
            string activity = act < ActivityNames.Length ? ActivityNames[act] : s.CurrentActivity.ToString();
            string hold = s.HoldLimit > 0f ? $"{s.HoldTime:0.0} / {s.HoldLimit:0.0} s" : GameText.Get("debug.berserker_cat_tools.selector_text.0");
            sb.AppendLine(GameText.Format("debug.berserker_cat_tools.selector_text.1", BerserkerCatText.Stance(s.Stance), hold, activity) +
                          (s.ActivityDuration > 0f ? $" {s.ActivityTime:0.0}/{s.ActivityDuration:0.0} s" : ""));
            sb.AppendLine(GameText.Format("debug.berserker_cat_tools.selector_text.2", s.ComboCount, s.ComboLimit, s.Gap, BerserkerCatText.Range(s.Range)) +
                          GameText.Format("debug.berserker_cat_tools.selector_text.4", (s.HasSwordPoint ? GameText.Format("debug.berserker_cat_tools.selector_text.3", DistanceToSword(s)) : "—")) +
                          (s.ThrownThisCombo ? GameText.Get("debug.berserker_cat_tools.selector_text.5") : "") + (s.BareHandUsed ? GameText.Get("debug.berserker_cat_tools.selector_text.6") : ""));
            sb.AppendLine(GameText.Format("debug.berserker_cat_tools.selector_text.7", s.LastChoice));
            if (stagger == null) stagger = s.GetComponent<BossStagger>();
            if (rule == null) rule = s.GetComponent<BerserkerCatImbalanceRule>();
            if (stagger != null)
            {
                string decay = stagger.IsStunned ? GameText.Get("debug.berserker_cat_tools.selector_text.8") : stagger.IsDecaying ? GameText.Format("debug.berserker_cat_tools.selector_text.9", stagger.DecayRate) :
                               stagger.Current > 0f ? GameText.Format("debug.berserker_cat_tools.selector_text.10", stagger.DecayDelayRemaining) : "";
                sb.Append(GameText.Format("debug.berserker_cat_tools.selector_text.11", stagger.Current, stagger.Max, decay));
                if (rule != null)
                    sb.Append(GameText.Format("debug.berserker_cat_tools.selector_text.14", (rule.InPunishWindow ? GameText.Get("debug.berserker_cat_tools.selector_text.12") : GameText.Get("debug.berserker_cat_tools.selector_text.13"))) +
                              GameText.Format("debug.berserker_cat_tools.selector_text.16", (rule.Unarmed ? GameText.Get("debug.berserker_cat_tools.selector_text.15") : ""), rule.LastGain));
                sb.AppendLine();
            }
            if (finisher == null) finisher = s.GetComponent<BerserkerCatFinisher>();
            if (finisher != null) sb.AppendLine(FinisherText(finisher));
            sb.Append(GameText.Get("debug.berserker_cat_tools.selector_text.17"));
            if (s.Candidates.Count == 0) sb.Append("—");
            foreach (var c in s.Candidates)
            {
                string w = Mathf.Approximately(c.weight, c.baseWeight) ? $"{c.weight:0.#}" : $"{c.baseWeight:0.#}→{c.weight:0.#}";
                string note = c.note.Length > 0 ? GameText.Format("debug.berserker_cat_tools.selector_text.18", c.note) : "";
                string item = $"{c.label} {w}{note}";
                if (c.picked) item = $"<b><color=#7dff7d>{item}</color></b>";
                else if (c.weight <= 0f) item = $"<color=#888888>{item}</color>";
                sb.Append(item).Append(GameText.Get("debug.berserker_cat_tools.selector_text.19"));
            }
            sb.AppendLine();
            sb.AppendLine(GameText.Get("debug.berserker_cat_tools.selector_text.20"));
            foreach (var line in s.RecentTransitions) sb.AppendLine(GameText.Format("debug.berserker_cat_tools.selector_text.14", line));
            return sb.ToString();
        }

        static string[] FinisherSteps => new[] { GameText.Get("debug.berserker_cat_tools.finisher_steps.0"), GameText.Get("debug.berserker_cat_tools.finisher_steps.1"), GameText.Get("debug.berserker_cat_tools.finisher_steps.2"), GameText.Get("debug.berserker_cat_tools.finisher_steps.3"), GameText.Get("debug.berserker_cat_tools.finisher_steps.4"), GameText.Get("debug.berserker_cat_tools.finisher_steps.5"), GameText.Get("debug.berserker_cat_tools.finisher_steps.6"), GameText.Get("debug.berserker_cat_tools.finisher_steps.7") };
        static string[] MoonStages => new[] { "—", GameText.Get("debug.berserker_cat_tools.moon_stages.0"), GameText.Get("debug.berserker_cat_tools.moon_stages.1"), GameText.Get("debug.berserker_cat_tools.moon_stages.7"), GameText.Get("debug.berserker_cat_tools.moon_stages.2"), GameText.Get("debug.berserker_cat_tools.moon_stages.8"), GameText.Get("debug.berserker_cat_tools.moon_stages.9"), GameText.Get("debug.berserker_cat_tools.moon_stages.3"), GameText.Get("debug.berserker_cat_tools.moon_stages.4"), GameText.Get("debug.berserker_cat_tools.moon_stages.5"), GameText.Get("debug.berserker_cat_tools.moon_stages.6"), GameText.Get("debug.berserker_cat_tools.moon_stages.10") };
        static string[] PounceStages => new[] { GameText.Get("debug.berserker_cat_tools.pounce_stages.0"), GameText.Get("debug.berserker_cat_tools.cue_names.3"), GameText.Get("debug.berserker_cat_tools.pounce_stages.1"), GameText.Get("debug.berserker_cat_tools.pounce_stages.2"), GameText.Get("debug.berserker_cat_tools.pounce_stages.3"), GameText.Get("debug.berserker_cat_tools.pounce_stages.4") };

        string FinisherText(BerserkerCatFinisher f)
        {
            int step = (int)f.Current;
            string text = GameText.Format("debug.berserker_cat_tools.finisher_text.0", (step < FinisherSteps.Length ? FinisherSteps[step] : f.Current.ToString()), f.LockHealth);
            if (f.Current == BerserkerCatFinisher.Step.Crack || f.Current == BerserkerCatFinisher.Step.CrackGap) text += GameText.Format("debug.berserker_cat_tools.finisher_text.1", f.CrackIndex + 1);
            var m = f.MoonfallMove;
            if (m == null || m.CurrentStage == BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Idle) return text;
            int st = (int)m.CurrentStage, ps = (int)m.CurrentPounce;
            text += GameText.Format("debug.berserker_cat_tools.finisher_text.4", MoonStages[st], m.StageTime, (m.TargetShadowed ? GameText.Get("debug.berserker_cat_tools.finisher_text.2") : GameText.Get("debug.berserker_cat_tools.finisher_text.3"))) +
                    GameText.Format("debug.berserker_cat_tools.finisher_text.5", m.Exposure, m.Pounces, m.Bonks, PounceStages[ps]);
            if (m.CurrentStage >= BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Grow)
                text += GameText.Format("debug.berserker_cat_tools.finisher_text.7", m.GrowDuration, (float.IsInfinity(m.WorstRunTime) ? GameText.Get("debug.berserker_cat_tools.finisher_text.6") : $"{m.WorstRunTime:0.00} s"), m.Bells) +
                        (m.CurrentStage == BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Blast ? GameText.Format("debug.berserker_cat_tools.finisher_text.8", m.RingRadius) : "") +
                        (m.JudgedSafe.HasValue ? GameText.Format("debug.berserker_cat_tools.finisher_text.11", (m.JudgedSafe.Value ? GameText.Get("debug.berserker_cat_tools.finisher_text.9") : GameText.Get("debug.berserker_cat_tools.finisher_text.10"))) : "") + (m.LethalWindow ? GameText.Get("debug.berserker_cat_tools.finisher_text.12") : "");
            return text;
        }

        float DistanceToSword(BerserkerCatMoveSelector s)
        {
            var boss = s.GetComponent<BossController>();
            var target = boss != null ? boss.Target : null;
            if (target == null) return 0f;
            Vector3 d = target.position - s.SwordPoint;
            d.y = 0f;
            return d.magnitude;
        }
    }
}
#endif
