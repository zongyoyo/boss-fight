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
            { HitReaction.Light, HitReaction.Medium, HitReaction.Heavy, HitReaction.Extreme, HitReaction.Launch, HitReaction.Pin, HitReaction.Default };
        static readonly string[] TestNames = { "小", "中", "大", "極大", "地面擊飛", "壓制", "沒指定（照原本）" };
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

        static readonly string[] StanceNames = { "無", "左上", "右後", "上", "丟出", "落地", "回整" };
        static readonly string[] CueNames = { "無", "尾巴豎直炸毛", "飛機耳", "紅眼閃", "搖臀" };
        static readonly string[] ActionNames = { "站著", "踱步", "理毛", "暈眩跪地" };
        const int StanceCount = 7, CueCount = 5, ActionCount = 4;
        const float PanelTop = 350f; // 左上 PlayerDebugOverlay（10–340）的下面
        const float PanelWidth = 620f;
        const float SelectorHeight = 400f;
        static readonly string[] ActivityNames = { "抽選", "出招", "不派生（等維持上限）", "收刀", "拔刀", "踱步", "喘息（踱步）", "逼近", "四足衝刺逼近", "緩步逼近", "暈眩", "理毛嘲諷", "頭暈搖晃（懲罰窗口）", "墊步", "墊步後搖" };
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
            string text = "<b>狂戰貓</b>　F8 架式　F9 肢體提示　F10 動作\n" +
                          $"架式 <b>{(stance < StanceNames.Length ? StanceNames[stance] : stance.ToString())}</b>　" +
                          $"提示 <b>{CueNames[cue]}</b>　動作 <b>{(action < ActionNames.Length ? ActionNames[action] : action.ToString())}</b>";
            text += $"\nF11 測試受擊 <b>{TestNames[testIndex]}</b>（Shift+F11 換）　上次：{LastResult}　推開 {LastDistance:0.00} m　最高 {LastHeight:0.00} m　" +
                    $"{(measuring ? "進行中" : "恢復")} {LastRecoverTime:0.00} s";
            GUI.Label(new Rect(10f, PanelTop, PanelWidth, 66f), text, style);
            if (selector != null) GUI.Label(new Rect(10f, PanelTop + 68f, PanelWidth, SelectorHeight), SelectorText(), style);
        }

        string SelectorText()
        {
            var s = selector;
            sb.Clear();
            int act = (int)s.CurrentActivity;
            string activity = act < ActivityNames.Length ? ActivityNames[act] : s.CurrentActivity.ToString();
            string hold = s.HoldLimit > 0f ? $"{s.HoldTime:0.0} / {s.HoldLimit:0.0} s" : "不限";
            sb.AppendLine($"<b>架式選招</b>　架式 <b>{BerserkerCatText.Stance(s.Stance)}</b>（維持 {hold}）　動作 <b>{activity}</b>" +
                          (s.ActivityDuration > 0f ? $" {s.ActivityTime:0.0}/{s.ActivityDuration:0.0} s" : ""));
            sb.AppendLine($"連段 <b>{s.ComboCount} / {s.ComboLimit}</b>　距離 {s.Gap:0.0} m（{BerserkerCatText.Range(s.Range)}）　" +
                          $"刀插點 {(s.HasSwordPoint ? $"離玩家 {DistanceToSword(s):0.0} m" : "—")}" +
                          (s.ThrownThisCombo ? "　已擲刃" : "") + (s.BareHandUsed ? "　已空手" : ""));
            sb.AppendLine($"上一個選擇 <b>{s.LastChoice}</b>");
            if (stagger == null) stagger = s.GetComponent<BossStagger>();
            if (rule == null) rule = s.GetComponent<BerserkerCatImbalanceRule>();
            if (stagger != null)
            {
                string decay = stagger.IsStunned ? "暈眩中" : stagger.IsDecaying ? $"衰減 −{stagger.DecayRate:0.#}/s" :
                               stagger.Current > 0f ? $"{stagger.DecayDelayRemaining:0.0} s 後衰減" : "";
                sb.Append($"失衡 <b>{stagger.Current:0.#} / {stagger.Max:0}</b>　{decay}");
                if (rule != null)
                    sb.Append($"　{(rule.InPunishWindow ? "<b><color=#ffd25a>懲罰窗口</color></b>" : "窗口外")}" +
                              $"{(rule.Unarmed ? "　<color=#ffd25a>刀不在手上（累積加倍率）</color>" : "")}　上次 {rule.LastGain}");
                sb.AppendLine();
            }
            if (finisher == null) finisher = s.GetComponent<BerserkerCatFinisher>();
            if (finisher != null) sb.AppendLine(FinisherText(finisher));
            sb.Append("候選 ");
            if (s.Candidates.Count == 0) sb.Append("—");
            foreach (var c in s.Candidates)
            {
                string w = Mathf.Approximately(c.weight, c.baseWeight) ? $"{c.weight:0.#}" : $"{c.baseWeight:0.#}→{c.weight:0.#}";
                string note = c.note.Length > 0 ? $"（{c.note}）" : "";
                string item = $"{c.label} {w}{note}";
                if (c.picked) item = $"<b><color=#7dff7d>{item}</color></b>";
                else if (c.weight <= 0f) item = $"<color=#888888>{item}</color>";
                sb.Append(item).Append("　");
            }
            sb.AppendLine();
            sb.AppendLine("最近的架式轉換");
            foreach (var line in s.RecentTransitions) sb.AppendLine($"　{line}");
            return sb.ToString();
        }

        static readonly string[] FinisherSteps = { "待命", "等目前的招打完", "歸位", "三裂間隔", "三裂", "升月前", "墜月", "結束" };
        static readonly string[] MoonStages = { "—", "升月", "膨脹", "躍起", "墜落", "亮點", "爆炸", "落回中央" };
        static readonly string[] PounceStages = { "潛伏", "搖臀", "停頓", "飛撲", "撞岩板愣住", "後搖" };

        string FinisherText(BerserkerCatFinisher f)
        {
            int step = (int)f.Current;
            string text = $"墜月 <b>{(step < FinisherSteps.Length ? FinisherSteps[step] : f.Current.ToString())}</b>　鎖血 {f.LockHealth:0}";
            if (f.Current == BerserkerCatFinisher.Step.Crack || f.Current == BerserkerCatFinisher.Step.CrackGap) text += $"　三裂 {f.CrackIndex + 1}";
            var m = f.MoonfallMove;
            if (m == null || m.CurrentStage == BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Idle) return text;
            int st = (int)m.CurrentStage, ps = (int)m.CurrentPounce;
            text += $"　{MoonStages[st]} {m.StageTime:0.0} s　{(m.TargetShadowed ? "<color=#7dbaff>在影子裡</color>" : "<color=#ff7d7d>月光下</color>")}" +
                    $"　被照到 {m.Exposure:0.0} s　撲擊 {m.Pounces}（撞岩板 {m.Bonks}）　{PounceStages[ps]}";
            if (m.CurrentStage >= BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Grow)
                text += $"\n　膨脹 {m.GrowDuration:0.0} s（最遠跑到影子 {(float.IsInfinity(m.WorstRunTime) ? "沒有影子" : $"{m.WorstRunTime:0.00} s")}）　鈴 {m.Bells}/3" +
                        (m.CurrentStage == BossFight.Boss.Moves.BerserkerCatMoonfallMove.Stage.Blast ? $"　衝擊波 {m.RingRadius:0.0} m" : "") +
                        (m.JudgedSafe.HasValue ? $"　判定 <b>{(m.JudgedSafe.Value ? "安全" : "即死")}</b>" : "") + (m.LethalWindow ? "　<color=#ff5050>即死判定中</color>" : "");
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
