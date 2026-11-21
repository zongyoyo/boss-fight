#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using BossFight.Boss;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.DebugTools
{
    /// <summary>
    /// 狂戰貓專屬的 Debug 工具（T36；F1–F7 與 F12 跟其他 Boss 戰共用 BossDebugTools／BalanceDebugPanel）：
    /// F8 切換下一個架式（無 → 左上 → 右後 → 上 → 丟出 → 落地 → 回整）、F9 切換肢體提示（無 → 尾巴豎直炸毛 → 飛機耳 → 紅眼閃 → 搖臀）、
    /// F10 切換動作（站著 → 踱步 → 理毛 → 暈眩跪地）。只改 BerserkerCatPoser 的姿勢，不影響 Boss 的狀態機（T37 起招式會自己換架式）。
    /// 左邊玩家狀態下面一行顯示目前的架式、提示與動作。按鍵直接讀 Keyboard.current，不放進 Input Actions。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatDebugTools : MonoBehaviour, IDebugCheats
    {
        [SerializeField] BerserkerCatPoser poser;

        static readonly string[] StanceNames = { "無", "左上", "右後", "上", "丟出", "落地", "回整" };
        static readonly string[] CueNames = { "無", "尾巴豎直炸毛", "飛機耳", "紅眼閃", "搖臀" };
        static readonly string[] ActionNames = { "站著", "踱步", "理毛", "暈眩跪地" };
        const int StanceCount = 7, CueCount = 5, ActionCount = 4;
        const float PanelTop = 350f; // 左上 PlayerDebugOverlay（10–340）的下面
        const float PanelWidth = 620f;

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
        }
    }
}
#endif
