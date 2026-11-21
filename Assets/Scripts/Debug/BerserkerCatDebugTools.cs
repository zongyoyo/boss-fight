#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using BossFight.Boss;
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
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatDebugTools : MonoBehaviour, IDebugCheats
    {
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("架式選招（T37）；留空只顯示姿勢")]
        [SerializeField] BerserkerCatMoveSelector selector;

        static readonly string[] StanceNames = { "無", "左上", "右後", "上", "丟出", "落地", "回整" };
        static readonly string[] CueNames = { "無", "尾巴豎直炸毛", "飛機耳", "紅眼閃", "搖臀" };
        static readonly string[] ActionNames = { "站著", "踱步", "理毛", "暈眩跪地" };
        const int StanceCount = 7, CueCount = 5, ActionCount = 4;
        const float PanelTop = 350f; // 左上 PlayerDebugOverlay（10–340）的下面
        const float PanelWidth = 620f;
        const float SelectorHeight = 330f;
        static readonly string[] ActivityNames = { "抽選", "出招", "不派生（等維持上限）", "收刀", "拔刀", "踱步", "喘息（踱步）", "逼近", "四足衝刺逼近", "緩步逼近", "暈眩" };
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();

        int cue;
        GUIStyle style;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || poser == null || Time.deltaTime <= 0f) return; // 暫停（F12 面板、ESC 選單）時不動
            if (kb.f8Key.wasPressedThisFrame) poser.SetStance((BerserkerCatStance)(((int)poser.Stance + 1) % StanceCount));
            if (kb.f9Key.wasPressedThisFrame) SetCue((cue + 1) % CueCount);
            if (kb.f10Key.wasPressedThisFrame) poser.SetAction((BerserkerCatAction)(((int)poser.Action + 1) % ActionCount));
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
            GUI.Label(new Rect(10f, PanelTop, PanelWidth, 44f), text, style);
            if (selector != null) GUI.Label(new Rect(10f, PanelTop + 46f, PanelWidth, SelectorHeight), SelectorText(), style);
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
