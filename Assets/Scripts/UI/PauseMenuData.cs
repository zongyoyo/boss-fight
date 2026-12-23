using BossFight.Core;
using System;
using UnityEngine;

namespace BossFight.UI
{
    /// <summary>ESC 選單秘技的一個輸入：鍵盤是方向鍵與 A、B 字母鍵，手把是十字鍵與 A（下）、B（右）鍵。</summary>
    public enum MenuCodeInput
    {
        Up,
        Down,
        Left,
        Right,
        A,
        B,
    }

    /// <summary>
    /// ESC 選單的文字、顏色、改鍵清單、試聽音效、難度頁的文字與解鎖開發者模式的秘技。PauseMenuUI、KeyBindingPageUI 執行時讀這一份；
    /// 頁面標題、按鈕上的固定文字與按鈕顏色由 PauseMenuBuilder 建立時寫進場景，改了要重跑 Tools > UI > Build Pause Menu。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Pause Menu Data", fileName = "PauseMenuData")]
    public class PauseMenuData : ScriptableObject
    {
        /// <summary>改鍵頁的一列。</summary>
        [Serializable]
        public class BindingEntry
        {
            [Tooltip("動作路徑，例如 Player/Attack")]
            public string action;
            [Tooltip("組合鍵的部分（Move 的 up／down／left／right）；一般動作留空")]
            public string compositePart;
            public LocText label;
            [Tooltip("出現在鍵鼠頁")]
            public bool keyboard = true;
            [Tooltip("出現在控制器頁")]
            public bool gamepad = true;
            [Tooltip("改鍵時和其他動作同鍵就互換；長按跳過開場本來就和跳躍同鍵、互動（休息區）和處決（Boss 戰）手把同鍵，不檢查")]
            public bool checkConflict = true;

            public BindingEntry() { }

            public BindingEntry(string action, string compositePart, LocText label, bool keyboard, bool gamepad, bool checkConflict)
            {
                this.action = action;
                this.compositePart = compositePart;
                this.label = label;
                this.keyboard = keyboard;
                this.gamepad = gamepad;
                this.checkConflict = checkConflict;
            }
        }

        [Header("改鍵清單（由上到下）")]
        public BindingEntry[] bindings =
        {
            new BindingEntry("Player/Move", "up", new LocText("ui_pause.bindings.player_move_up.label"), true, false, true),
            new BindingEntry("Player/Move", "down", new LocText("ui_pause.bindings.player_move_down.label"), true, false, true),
            new BindingEntry("Player/Move", "left", new LocText("ui_pause.bindings.player_move_left.label"), true, false, true),
            new BindingEntry("Player/Move", "right", new LocText("ui_pause.bindings.player_move_right.label"), true, false, true),
            new BindingEntry("Player/Attack", "", new LocText("ui_pause.bindings.player_attack.label"), true, true, true),
            new BindingEntry("Player/Block", "", new LocText("ui_pause.bindings.player_block.label"), true, true, true),
            new BindingEntry("Player/Roll", "", new LocText("ui_pause.bindings.player_roll.label"), true, true, true),
            new BindingEntry("Player/Jump", "", new LocText("ui_pause.bindings.player_jump.label"), true, true, true),
            new BindingEntry("Player/LockOn", "", new LocText("ui_pause.bindings.player_lock_on.label"), true, true, true),
            new BindingEntry("Player/Heal", "", new LocText("ui_pause.bindings.player_heal.label"), true, true, true),
            new BindingEntry("Player/Execute", "", new LocText("ui_pause.bindings.player_execute.label"), true, true, true),
            new BindingEntry("Player/Throw", "", new LocText("ui_pause.bindings.player_throw.label"), true, true, true),
            new BindingEntry("Player/Interact", "", new LocText("ui_pause.bindings.player_interact.label"), true, true, false),
            new BindingEntry("Player/SkipCutscene", "", new LocText("ui_pause.bindings.player_skip_cutscene.label"), true, true, false),
        };

        [Header("主選單")]
        public LocText pauseTitle = new LocText("ui_pause.pause_title");
        public LocText resumeLabel = new LocText("ui_pause.resume_label");
        public LocText settingsLabel = new LocText("ui_pause.settings_label");
        public LocText retryLabel = new LocText("ui_pause.retry_label");
        public LocText returnToHubLabel = new LocText("ui_pause.return_to_hub_label");
        [Tooltip("返回標題畫面（T33，每個場景的主選單都有）")]
        public LocText returnToTitleLabel = new LocText("ui_pause.return_to_title_label");
        public LocText quitLabel = new LocText("ui_pause.quit_label");
        [Tooltip("主選單的按鈕與難度頁的標題")]
        public LocText difficultyLabel = new LocText("ui_pause.difficulty_label");

        [Header("設定")]
        public LocText controlsLabel = new LocText("ui_pause.controls_label");
        public LocText volumeLabel = new LocText("ui_pause.volume_label");
        public LocText displayLabel = new LocText("ui_pause.display_label");
        [Tooltip("{0} = onText／offText")]
        public LocText developerModeFormat = new LocText("ui_pause.developer_mode_format");
        public LocText onText = new LocText("ui_pause.on_text");
        public LocText offText = new LocText("ui_pause.off_text");
        public LocText backLabel = new LocText("ui_pause.back_label");
        [Tooltip("開發者模式開著時，開關下面多一個按鈕")]
        public LocText resetSaveLabel = new LocText("ui_pause.reset_save_label");
        [Tooltip("僅開發者模式顯示；不寫序章完成紀錄")]
        public LocText skipPrologueLabel = new LocText("ui_pause.skip_prologue_label");
        [Tooltip("僅開發者模式顯示；狂戰貓刀柄的鈴聲（試玩回饋 1）")]
        public LocText berserkerBellLabel = new LocText("ui_pause.berserker_bell_label");
        [Tooltip("每一頁下方的操作提示（用鍵鼠時）")]
        public LocText navigationHintKeyboard = new LocText("ui_pause.navigation_hint_keyboard");
        [Tooltip("每一頁下方的操作提示（用手把時）")]
        public LocText navigationHintGamepad = new LocText("ui_pause.navigation_hint_gamepad");

        [Header("按鍵設定")]
        public LocText keyboardLabel = new LocText("ui_pause.keyboard_label");
        public LocText gamepadLabel = new LocText("ui_pause.gamepad_label");
        public LocText resetLabel = new LocText("ui_pause.reset_label");
        public LocText actionHeader = new LocText("ui_pause.action_header");
        public LocText primaryHeader = new LocText("ui_pause.primary_header");
        public LocText secondaryHeader = new LocText("ui_pause.secondary_header");
        public LocText gamepadHeader = new LocText("ui_pause.gamepad_header");
        [Tooltip("鍵鼠頁固定不能改的操作")]
        public LocText keyboardFixedNote = new LocText("ui_pause.keyboard_fixed_note");
        [Tooltip("控制器頁固定不能改的操作")]
        public LocText gamepadFixedNote = new LocText("ui_pause.gamepad_fixed_note");
        public LocText keyboardHint = new LocText("ui_pause.keyboard_hint");
        public LocText gamepadHint = new LocText("ui_pause.gamepad_hint");
        [Tooltip("等待按鍵時格子裡的文字")]
        public LocText listeningText = new LocText("ui_pause.listening_text");
        public LocText keyboardListeningHint = new LocText("ui_pause.keyboard_listening_hint");
        public LocText keyboardListeningHintSecondary = new LocText("ui_pause.keyboard_listening_hint_secondary");
        public LocText gamepadListeningHint = new LocText("ui_pause.gamepad_listening_hint");
        [Tooltip("{0} = 另一個動作")]
        public LocText swappedFormat = new LocText("ui_pause.swapped_format");
        [Tooltip("次要欄原本空著、新鍵是另一個動作的次要鍵：{0} = 另一個動作")]
        public LocText movedFormat = new LocText("ui_pause.moved_format");
        [Tooltip("次要欄原本空著、新鍵是另一個動作的主要鍵：不換，{0} = 另一個動作")]
        public LocText inUseFormat = new LocText("ui_pause.in_use_format");
        public LocText resetDoneText = new LocText("ui_pause.reset_done_text");

        [Header("音量設定")]
        public LocText masterLabel = new LocText("ui_pause.master_label");
        public LocText musicLabel = new LocText("ui_pause.music_label");
        public LocText sfxLabel = new LocText("ui_pause.sfx_label");
        [Tooltip("{0} = 0..100")]
        public LocText percentFormat = new LocText("ui_pause.percent_format");
        [Tooltip("調音效音量時播的試聽音效（音效 ID）")]
        public SoundId sfxPreview = new SoundId("ui.menu.sfx_preview");
        [Tooltip("試聽最短間隔（秒，真實時間）：拖動滑桿時不會連續響")]
        [Min(0f)] public float sfxPreviewInterval = 0.2f;

        [Header("畫面與鏡頭")]
        public LocText lookSensitivityLabel = new LocText("ui_pause.look_sensitivity_label");
        public LocText cameraShakeLabel = new LocText("ui_pause.camera_shake_label");
        public LocText invertLookLabel = new LocText("ui_pause.invert_look_label");
        [Tooltip("{0} = 全螢幕／視窗")]
        public LocText windowModeFormat = new LocText("ui_pause.window_mode_format");
        public LocText fullScreenText = new LocText("ui_pause.full_screen_text");
        public LocText windowedText = new LocText("ui_pause.windowed_text");
        [Tooltip("{0} = 寬、{1} = 高")]
        public LocText resolutionFormat = new LocText("ui_pause.resolution_format");

        [Header("難度")]
        public LocText hardLabel = new LocText("ui_pause.hard_label");
        public LocText easyLabel = new LocText("ui_pause.easy_label");
        [Tooltip("目前難度的按鈕；{0} = hardLabel／easyLabel")]
        public LocText currentDifficultyFormat = new LocText("ui_pause.current_difficulty_format");
        [Tooltip("選了另一個難度時的確認訊息；{0} = hardLabel／easyLabel")]
        public LocText difficultyConfirmFormat = new LocText("ui_pause.difficulty_confirm_format");

        [Header("秘技：解鎖開發者模式")]
        [Tooltip("選單開著時依序輸入就會在「設定」顯示開發者模式開關（這次執行有效，不存檔）。輸入到第一個 A／B 之前，手把的 A、B 暫時不會按下按鈕或返回")]
        public MenuCodeInput[] developerUnlockCode =
        {
            MenuCodeInput.Up, MenuCodeInput.Up, MenuCodeInput.Down, MenuCodeInput.Down,
            MenuCodeInput.Left, MenuCodeInput.Left, MenuCodeInput.Right, MenuCodeInput.Right,
            MenuCodeInput.A, MenuCodeInput.B,
        };
        [Tooltip("解鎖時選單下方顯示的提示")]
        public LocText developerUnlockedText = new LocText("ui_pause.developer_unlocked_text");
        [Tooltip("提示顯示幾秒（真實時間），最後 noticeFadeTime 秒淡出")]
        [Min(0f)] public float noticeTime = 2.5f;
        [Min(0.01f)] public float noticeFadeTime = 0.5f;
        [Tooltip("解鎖時播的音效（音效 ID）")]
        public SoundId developerUnlockSound = new SoundId("ui.menu.developer_unlock");

        [Header("確認")]
        public LocText retryConfirm = new LocText("ui_pause.retry_confirm");
        public LocText quitConfirm = new LocText("ui_pause.quit_confirm");
        public LocText returnToHubConfirm = new LocText("ui_pause.return_to_hub_confirm");
        [Tooltip("返回標題畫面的確認訊息")]
        public LocText returnToTitleConfirm = new LocText("ui_pause.return_to_title_confirm");
        public LocText resetSaveConfirm = new LocText("ui_pause.reset_save_confirm");
        public LocText confirmYes = new LocText("ui_pause.confirm_yes");
        public LocText confirmNo = new LocText("ui_pause.confirm_no");

        [Header("顏色")]
        [Tooltip("選單後面的暗幕")]
        public Color dimColor = new Color(0f, 0f, 0f, 0.6f);
        public Color panelColor = new Color(0.08f, 0.08f, 0.11f, 1f);
        public Color titleColor = new Color(1f, 0.85f, 0.4f);
        public Color textColor = Color.white;
        [Tooltip("提示、表頭")]
        public Color hintColor = new Color(1f, 1f, 1f, 0.6f);
        public Color buttonColor = new Color(0.2f, 0.2f, 0.24f, 0.95f);
        [Tooltip("滑鼠移上去、鍵盤／手把選到")]
        public Color buttonHighlightColor = new Color(0.45f, 0.38f, 0.2f, 1f);
        public Color buttonPressedColor = new Color(0.7f, 0.58f, 0.25f, 1f);
        [Tooltip("等待按鍵中的格子文字")]
        public Color listeningColor = new Color(1f, 0.85f, 0.4f);
        [Tooltip("改鍵結果（互換、移過來、不換）")]
        public Color noticeColor = new Color(0.55f, 1f, 0.95f);
        public Color sliderFillColor = new Color(0.98f, 0.8f, 0.45f);
    }
}
