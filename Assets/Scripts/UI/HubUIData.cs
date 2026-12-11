using BossFight.Core;
using System;
using BossFight.Hub;
using BossFight.Progression;
using UnityEngine;

namespace BossFight.UI
{
    /// <summary>
    /// 休息區介面的文字與顏色（T20）：互動提示、站點面板、營火（T21）與技能樹（T23）、鐵匠鋪（T22）、傳送門的挑戰清單、村長的對話框與頭上的標記（T24）。
    /// HubUIBuilder 建立介面時用版面與顏色，執行時的文字（提示、站點名稱、確認訊息）直接讀資產。資產在 Assets/ScriptableObjects/Hub/HubUIData.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "HubUIData", menuName = "BossFight/Hub/Hub UI Data")]
    public class HubUIData : ScriptableObject
    {
        [Serializable]
        public class StationText
        {
            public HubStationKind kind;
            [Tooltip("互動提示的動詞（按 [E] 之後的字）")]
            public LocText verb;
            [Tooltip("站點面板的標題")]
            public LocText title;
        }

        [Header("互動提示")]
        [Tooltip("{0} = 互動鍵，{1} = 站點的動詞")]
        public LocText promptFormat = new LocText("ui_hub.prompt_format");
        public StationText[] stations =
        {
            new StationText { kind = HubStationKind.Chief, verb = new LocText("ui_hub.stations.chief.verb"), title = new LocText("ui_hub.stations.chief.title") },
            new StationText { kind = HubStationKind.Blacksmith, verb = new LocText("ui_hub.stations.blacksmith.verb"), title = new LocText("ui_hub.stations.blacksmith.title") },
            new StationText { kind = HubStationKind.Campfire, verb = new LocText("ui_hub.stations.campfire.verb"), title = new LocText("ui_hub.stations.campfire.title") },
            new StationText { kind = HubStationKind.Portal, verb = new LocText("ui_hub.stations.portal.verb"), title = new LocText("ui_hub.stations.portal.title") },
        };
        [Tooltip("村長有任務可接時，提示改用這個動詞（「按 [E] 接任務」）")]
        public LocText chiefNewQuestVerb = new LocText("ui_hub.chief_new_quest_verb");
        [Tooltip("村長有任務可回報時，提示改用這個動詞")]
        public LocText chiefTurnInVerb = new LocText("ui_hub.chief_turn_in_verb");
        public Color promptColor = Color.white;
        [Range(10, 80)] public int promptFontSize = 34;
        [Tooltip("提示離畫面下緣多高（Canvas 單位，參考解析度 1920×1080）")]
        public float promptY = 150f;

        [Header("站點面板")]
        [Tooltip("面板下方的返回提示（返回讀的是 UI/Cancel，顯示不出鍵名，所以寫成文字）")]
        public LocText closeHintKeyboard = new LocText("ui_hub.close_hint_keyboard");
        public LocText closeHintGamepad = new LocText("ui_hub.close_hint_gamepad");
        public Color panelColor = new Color(0.08f, 0.07f, 0.06f, 0.92f);
        public Color titleColor = new Color(1f, 0.85f, 0.6f);
        public Color textColor = Color.white;
        public Color hintColor = new Color(1f, 1f, 1f, 0.6f);
        public Color buttonColor = new Color(0.22f, 0.2f, 0.18f, 1f);
        public Color buttonHighlightColor = new Color(0.45f, 0.36f, 0.24f, 1f);

        [Header("營火")]
        [Tooltip("頁籤的字")]
        public LocText campfireCharactersTab = new LocText("ui_hub.campfire_characters_tab");
        public LocText campfireSkillTreeTab = new LocText("ui_hub.campfire_skill_tree_tab");
        [Tooltip("角色清單裡目前角色那一列：{0} = 角色名稱")]
        public LocText currentCharacterFormat = new LocText("ui_hub.current_character_format");
        [Tooltip("目前角色那一列的字色")]
        public Color currentCharacterColor = new Color(1f, 0.85f, 0.6f);
        [Tooltip("目前這一頁的頁籤底色")]
        public Color tabActiveColor = new Color(0.62f, 0.45f, 0.24f, 1f);
        [Tooltip("角色清單每列的間距（Canvas 單位）")]
        [Min(0f)] public float characterRowSpacing = 14f;

        [Header("技能樹")]
        [Tooltip("右上的剩餘點數：{0} = 技能點池")]
        public LocText skillPointsFormat = new LocText("ui_hub.skill_points_format");
        [Tooltip("目前角色沒有技能樹：{0} = 角色名稱")]
        public LocText noSkillTreeFormat = new LocText("ui_hub.no_skill_tree_format");
        [Tooltip("節點上的花費：{0} = 點數")]
        public LocText skillCostFormat = new LocText("ui_hub.skill_cost_format");
        [Tooltip("學過的節點上的字（取代花費）")]
        public LocText skillLearnedTag = new LocText("ui_hub.skill_learned_tag");
        [Tooltip("說明框的狀態列")]
        public LocText skillLearnedText = new LocText("ui_hub.skill_learned_text");
        [Tooltip("可以學：{0} = 花費")]
        public LocText skillAvailableFormat = new LocText("ui_hub.skill_available_format");
        [Tooltip("前置沒學：{0} = 前置節點的名稱（用 skillNameSeparator 隔開）")]
        public LocText skillMissingPrerequisiteFormat = new LocText("ui_hub.skill_missing_prerequisite_format");
        public LocText skillNameSeparator = new LocText("ui_hub.skill_name_separator");
        [Tooltip("點數不夠：{0} = 花費，{1} = 剩餘點數")]
        public LocText skillNotEnoughPointsFormat = new LocText("ui_hub.skill_not_enough_points_format");
        [Tooltip("差異預覽的開頭")]
        public LocText learnPreviewHeader = new LocText("ui_hub.learn_preview_header");
        [Tooltip("沒選節點時說明框的字")]
        public LocText skillSelectHint = new LocText("ui_hub.skill_select_hint");
        public LocText learnButtonLabel = new LocText("ui_hub.learn_button_label");
        public LocText resetSkillsLabel = new LocText("ui_hub.reset_skills_label");
        [Tooltip("重置確認：{0} = 角色名稱，{1} = 退回的點數")]
        public LocText resetSkillsConfirmFormat = new LocText("ui_hub.reset_skills_confirm_format");
        public LocText resetSkillsYes = new LocText("ui_hub.reset_skills_yes");
        public LocText resetSkillsNo = new LocText("ui_hub.reset_skills_no");
        [Tooltip("Debug（開發者模式）按鈕：{0} = 一次給的點數")]
        public LocText debugGiveSkillPointsFormat = new LocText("ui_hub.debug_give_skill_points_format");
        [Tooltip("節點的大小與格子間距（Canvas 單位；gridPosition 一格 = 間距）")]
        public Vector2 skillNodeSize = new Vector2(190f, 84f);
        public Vector2 skillNodeSpacing = new Vector2(220f, 140f);
        [Tooltip("前置連線的粗細")]
        [Min(1f)] public float skillLineWidth = 6f;
        [Tooltip("學過的節點的底色與字色")]
        public Color skillLearnedColor = new Color(0.86f, 0.64f, 0.28f, 1f);
        public Color skillLearnedTextColor = new Color(0.12f, 0.08f, 0.04f, 1f);
        [Tooltip("可以學的節點的外框")]
        public Color skillAvailableFrameColor = new Color(1f, 0.85f, 0.6f, 1f);
        [Tooltip("不能學的節點的不透明度")]
        [Range(0f, 1f)] public float skillLockedAlpha = 0.4f;
        [Tooltip("前置連線：還沒學、前置學過了")]
        public Color skillLineColor = new Color(1f, 1f, 1f, 0.25f);
        public Color skillLineLearnedColor = new Color(0.86f, 0.64f, 0.28f, 1f);

        [Serializable]
        public class StatLabel
        {
            public PlayerStatId stat;
            [Tooltip("顯示名稱")]
            public LocText label;
            [Tooltip("數字格式（ToString）")]
            public string format = "0.##";
            [Tooltip("數值變小才是變好（例如翻滾耐力消耗）")]
            public bool lowerIsBetter;
        }

        [Header("鐵匠鋪")]
        [Tooltip("左邊欄位上方：{0} = 角色名稱")]
        public LocText blacksmithCharacterFormat = new LocText("ui_hub.blacksmith_character_format");
        [Tooltip("欄位空著時的字")]
        public LocText emptySlotText = new LocText("ui_hub.empty_slot_text");
        [Tooltip("選到空欄位時下方的說明")]
        public LocText emptySlotHint = new LocText("ui_hub.empty_slot_hint");
        [Tooltip("未解鎖裝備的名稱")]
        public LocText lockedEquipmentName = new LocText("ui_hub.locked_equipment_name");
        [Tooltip("未解鎖裝備的來源提示：{0} = EquipmentData.sourceHint")]
        public LocText equipmentSourceFormat = new LocText("ui_hub.equipment_source_format");
        [Tooltip("目前角色沒有放得下的欄位：{0} = 角色名稱，{1} = 欄位種類")]
        public LocText noSlotFormat = new LocText("ui_hub.no_slot_format");
        [Tooltip("放得下的欄位要學技能才有（Dec 4：投擲物欄）：{0} = 技能名稱，{1} = 欄位種類")]
        public LocText slotLockedFormat = new LocText("ui_hub.slot_locked_format");
        public LocText newBadgeText = new LocText("ui_hub.new_badge_text");
        public LocText equippedTagText = new LocText("ui_hub.equipped_tag_text");
        [Tooltip("差異預覽的開頭")]
        public LocText equipPreviewHeader = new LocText("ui_hub.equip_preview_header");
        public LocText unequipPreviewHeader = new LocText("ui_hub.unequip_preview_header");
        public LocText noStatChangeText = new LocText("ui_hub.no_stat_change_text");
        [Tooltip("數值差異的一行：{0} = 名稱，{1} = 換裝前，{2} = 換裝後")]
        public LocText statChangeFormat = new LocText("ui_hub.stat_change_format");
        [Tooltip("加上、拿掉的效果：{0} = PlayerEffect.displayName")]
        public LocText effectAddedFormat = new LocText("ui_hub.effect_added_format");
        public LocText effectRemovedFormat = new LocText("ui_hub.effect_removed_format");
        [Tooltip("Debug（開發者模式）按鈕")]
        public LocText debugUnlockAllLabel = new LocText("ui_hub.debug_unlock_all_label");
        [Tooltip("數值變好、變差的顏色")]
        public Color betterColor = new Color(0.45f, 0.95f, 0.45f);
        public Color worseColor = new Color(1f, 0.42f, 0.38f);
        [Tooltip("未解鎖裝備的剪影顏色")]
        public Color lockedIconColor = new Color(0f, 0f, 0f, 0.85f);
        [Tooltip("目前角色穿不了的裝備：圖示與名稱的不透明度")]
        [Range(0f, 1f)] public float unavailableAlpha = 0.35f;
        public Color newBadgeColor = new Color(0.9f, 0.25f, 0.2f, 1f);
        [Tooltip("裝備中的格子邊框與標籤顏色")]
        public Color equippedColor = new Color(1f, 0.85f, 0.6f);
        [Tooltip("差異預覽的數值名稱；沒列的用 PlayerStatId 的名字")]
        public StatLabel[] statLabels =
        {
            new StatLabel { stat = PlayerStatId.MaxHealth, label = new LocText("ui_hub.stat_labels.max_health.label"), format = "0" },
            new StatLabel { stat = PlayerStatId.MaxStamina, label = new LocText("ui_hub.stat_labels.max_stamina.label"), format = "0" },
            new StatLabel { stat = PlayerStatId.StaminaRegen, label = new LocText("ui_hub.stat_labels.stamina_regen.label"), format = "0.#" },
            new StatLabel { stat = PlayerStatId.MoveSpeed, label = new LocText("ui_hub.stat_labels.move_speed.label"), format = "0.##" },
            new StatLabel { stat = PlayerStatId.RollStaminaCost, label = new LocText("ui_hub.stat_labels.roll_stamina_cost.label"), format = "0.#", lowerIsBetter = true },
            new StatLabel { stat = PlayerStatId.BlockDamageReduction, label = new LocText("ui_hub.stat_labels.block_damage_reduction.label"), format = "0%" },
            new StatLabel { stat = PlayerStatId.ParryWindow, label = new LocText("ui_hub.stat_labels.parry_window.label"), format = "0.00" },
            new StatLabel { stat = PlayerStatId.ParryImbalance, label = new LocText("ui_hub.stat_labels.parry_imbalance.label"), format = "0.#" },
            new StatLabel { stat = PlayerStatId.BoneCapacity, label = new LocText("ui_hub.stat_labels.bone_capacity.label"), format = "0" },
            new StatLabel { stat = PlayerStatId.BoneHealAmount, label = new LocText("ui_hub.stat_labels.bone_heal_amount.label"), format = "0.#" },
            new StatLabel { stat = PlayerStatId.LightAttackDamage, label = new LocText("ui_hub.stat_labels.light_attack_damage.label"), format = "0.#" },
            new StatLabel { stat = PlayerStatId.HeavyAttackDamage, label = new LocText("ui_hub.stat_labels.heavy_attack_damage.label"), format = "0.#" },
            new StatLabel { stat = PlayerStatId.ExecutionDamage, label = new LocText("ui_hub.stat_labels.execution_damage.label"), format = "0.#" },
        };

        [Header("傳送門（T34 起有上鎖的列與自訂底色）")]
        [Tooltip("挑戰清單裡擊敗過的 Boss：{0} = BossDefinition.displayName")]
        public LocText defeatedBossFormat = new LocText("ui_hub.defeated_boss_format");
        [Tooltip("挑戰清單每列的間距（Canvas 單位）")]
        [Min(0f)] public float bossRowSpacing = 14f;
        [Tooltip("確認訊息：{0} = Boss 名稱")]
        public LocText departConfirmFormat = new LocText("ui_hub.depart_confirm_format");
        public LocText departYes = new LocText("ui_hub.depart_yes");
        public LocText departNo = new LocText("ui_hub.depart_no");
        [Tooltip("自訂底色（BossDefinition.portalRowColor）的列：選到時往白色混多少")]
        [Range(0f, 1f)] public float customRowHighlightBlend = 0.3f;
        [Tooltip("上鎖的列：底色乘上這個顏色（不能選）")]
        public Color lockedRowTint = new Color(0.6f, 0.6f, 0.6f, 1f);
        [Tooltip("沒有鎖鏈的上鎖列（BossDefinition.portalLockChains 關）的名稱顏色")]
        public Color lockedRowTextColor = new Color(0.55f, 0.55f, 0.55f, 1f);

        [Header("傳送門解鎖（T34）")]
        [Tooltip("鎖與鎖鏈的顏色")]
        public Color lockColor = new Color(1f, 0.8f, 0.25f, 1f);
        public Color chainColor = new Color(0.9f, 0.68f, 0.18f, 1f);
        [Tooltip("鎖的大小、鎖鏈的粗細（Canvas 單位；HubUIBuilder 建立時用）")]
        public Vector2 lockSize = new Vector2(56f, 66f);
        [Min(1f)] public float chainWidth = 12f;
        [Tooltip("打開清單後等多久才開始震（秒，真實時間）")]
        [Min(0f)] public float portalUnlockDelay = 0.4f;
        [Tooltip("震動多久後碎裂（秒）")]
        [Min(0.01f)] public float portalUnlockShakeTime = 0.9f;
        [Tooltip("震動幅度（Canvas 單位，結尾最大）、一開始是最大的幾成、每秒抖幾下、鎖左右搖的角度")]
        [Min(0f)] public float portalUnlockShakeAmplitude = 7f;
        [Range(0f, 1f)] public float portalUnlockShakeStart = 0.2f;
        [Min(0f)] public float portalUnlockShakeFrequency = 22f;
        [Min(0f)] public float portalUnlockShakeTilt = 10f;
        [Tooltip("碎片數量：鎖、每條鎖鏈")]
        [Min(0)] public int portalLockShards = 12;
        [Min(0)] public int portalChainShards = 6;
        [Tooltip("碎片的大小倍率（最小、最大）")]
        public Vector2 portalShardScale = new Vector2(0.5f, 1.1f);
        [Tooltip("碎片往外噴的速度（最小、最大，Canvas 單位/秒）、往上加的速度、旋轉（度/秒）")]
        public Vector2 portalShardSpeed = new Vector2(120f, 420f);
        [Min(0f)] public float portalShardLift = 380f;
        [Min(0f)] public float portalShardSpin = 540f;
        [Tooltip("重力（Canvas 單位/秒²）")]
        [Min(0f)] public float portalShardGravity = 2600f;
        [Tooltip("掉到這一列下方多遠就收掉（Canvas 單位；要超過畫面下緣，參考解析度 1080 高）")]
        [Min(0f)] public float portalShardFallDistance = 1300f;
        [Tooltip("碎片最多存在多久（秒），到了就算演出結束")]
        [Min(0.1f)] public float portalShardLifetime = 2.5f;

        [Header("村長的對話框（T24）")]
        [Tooltip("逐字出現的速度（字/秒）")]
        [Min(1f)] public float dialogueCharsPerSecond = 30f;
        [Tooltip("一句顯示完時右下角的記號")]
        public LocText dialogueContinueMark = new LocText("ui_hub.dialogue_continue_mark");
        [Tooltip("記號上下跳動的幅度（Canvas 單位）與每秒次數")]
        [Min(0f)] public float dialogueContinueBob = 6f;
        [Min(0f)] public float dialogueContinueRate = 2f;
        public Color dialogueBoxColor = new Color(0.06f, 0.05f, 0.04f, 0.9f);
        public Color speakerColor = new Color(1f, 0.85f, 0.6f);
        [Tooltip("對話框離畫面下緣多高、大小（Canvas 單位）")]
        public float dialogueY = 60f;
        public Vector2 dialogueSize = new Vector2(1400f, 250f);
        [Tooltip("接任務的選項：任務名稱、獎勵；{0} = 任務名稱或獎勵")]
        public LocText questTitleFormat = new LocText("ui_hub.quest_title_format");
        public LocText questRewardsFormat = new LocText("ui_hub.quest_rewards_format");
        [Tooltip("獎勵之間的分隔、技能點的寫法（{0} = 點數）")]
        public LocText rewardSeparator = new LocText("ui_hub.reward_separator");
        public LocText rewardSkillPointsFormat = new LocText("ui_hub.reward_skill_points_format");
        public LocText acceptQuestLabel = new LocText("ui_hub.accept_quest_label");
        public LocText declineQuestLabel = new LocText("ui_hub.decline_quest_label");

        [Header("村長頭上的標記（T24）")]
        [Tooltip("有可接的任務、有可回報的任務")]
        public LocText newQuestMarker = new LocText("ui_hub.new_quest_marker");
        public LocText turnInMarker = new LocText("ui_hub.turn_in_marker");
        public Color newQuestMarkerColor = new Color(1f, 0.85f, 0.2f);
        public Color turnInMarkerColor = new Color(0.55f, 0.9f, 1f);
        [Range(20, 200)] public int markerFontSize = 96;
        [Tooltip("上下浮動的幅度（Canvas 單位）與每秒次數")]
        [Min(0f)] public float markerBob = 10f;
        [Min(0f)] public float markerBobRate = 1.2f;

        [Serializable]
        public class PhotoHint
        {
            [Tooltip("鍵鼠的按鍵（拍照模式的鍵固定、不能改，所以寫成文字）")]
            public LocText keyboard;
            [Tooltip("手把的按鍵")]
            public LocText gamepad;
            [Tooltip("做什麼")]
            public LocText label;
            [Tooltip("相機移動啟用時改顯示這段字；空的 = 一直用 label")]
            public LocText cameraOnLabel;
            [Tooltip("要先啟用相機移動才有作用（停止時這一列變淡）")]
            public bool needsCamera;
            public PhotoHint(LocText keyboard, LocText gamepad, LocText label, bool needsCamera = false, LocText cameraOnLabel = default)
            {
                this.keyboard = keyboard; this.gamepad = gamepad; this.label = label; this.needsCamera = needsCamera; this.cameraOnLabel = cameraOnLabel;
            }
        }

        [Header("拍照模式（Dec 4）")]
        [Tooltip("坐在營火時右下角的按鈕")]
        public LocText photoButtonLabel = new LocText("ui_hub.photo_button_label");
        [Tooltip("按鈕的大小與離右下角的距離（Canvas 單位）")]
        public Vector2 photoButtonSize = new Vector2(300f, 72f);
        public Vector2 photoButtonMargin = new Vector2(48f, 48f);
        [Tooltip("按鈕左邊的按鍵圖示底色與字色")]
        public Color photoKeyColor = new Color(1f, 0.85f, 0.6f, 1f);
        public Color photoKeyTextColor = new Color(0.1f, 0.08f, 0.06f, 1f);
        [Tooltip("拍照模式的按鍵說明（左上角），E／Y 切換")]
        public LocText photoHintTitle = new LocText("ui_hub.photo_hint_title");
        public PhotoHint[] photoHints =
        {
            new PhotoHint(new LocText("ui_hub.photo_hints.0.keyboard"), new LocText("ui_hub.photo_hints.0.gamepad"), new LocText("ui_hub.photo_hints.0.label")),
            new PhotoHint(new LocText("ui_hub.photo_hints.1.keyboard"), new LocText("ui_hub.photo_hints.1.gamepad"), new LocText("ui_hub.photo_hints.1.label"), false, new LocText("ui_hub.photo_hints.1.camera_on_label")),
            new PhotoHint(new LocText("ui_hub.photo_hints.2.keyboard"), new LocText("ui_hub.photo_hints.2.gamepad"), new LocText("ui_hub.photo_hints.2.label")),
            new PhotoHint(new LocText("ui_hub.photo_hints.3.keyboard"), new LocText("ui_hub.photo_hints.3.gamepad"), new LocText("ui_hub.photo_hints.3.label")),
            new PhotoHint(new LocText("ui_hub.photo_hints.4.keyboard"), new LocText("ui_hub.photo_hints.4.gamepad"), new LocText("ui_hub.photo_hints.4.label")),
            new PhotoHint(new LocText("ui_hub.photo_hints.5.keyboard"), new LocText("ui_hub.photo_hints.5.gamepad"), new LocText("ui_hub.photo_hints.5.label"), true),
            new PhotoHint(new LocText("ui_hub.photo_hints.6.keyboard"), new LocText("ui_hub.photo_hints.6.gamepad"), new LocText("ui_hub.photo_hints.6.label"), true),
            new PhotoHint(new LocText("ui_hub.photo_hints.7.keyboard"), new LocText("ui_hub.photo_hints.7.gamepad"), new LocText("ui_hub.photo_hints.7.label"), true),
            new PhotoHint(new LocText("ui_hub.photo_hints.8.keyboard"), new LocText("ui_hub.photo_hints.8.gamepad"), new LocText("ui_hub.photo_hints.8.label"), true),
        };
        [Range(10, 60)] public int photoHintFontSize = 26;
        [Tooltip("說明的行高（Canvas 單位）與按鍵欄的寬度")]
        [Min(10f)] public float photoHintLineHeight = 38f;
        [Min(10f)] public float photoHintKeyWidth = 190f;
        public Vector2 photoHintMargin = new Vector2(40f, 40f);
        public Color photoHintPanelColor = new Color(0.08f, 0.07f, 0.06f, 0.7f);
        [Tooltip("相機移動停止時，要先啟用才有作用的那幾列的不透明度")]
        [Range(0f, 1f)] public float photoHintDisabledAlpha = 0.35f;

        [Header("功能引導的黃色「!」（Dec 11）")]
        [Tooltip("按鈕右上角的標記：點過就消失（營火的技能樹頁籤與節點、鐵匠鋪的裝備）")]
        public LocText guideBadgeText = new LocText("ui_hub.guide_badge_text");
        public Color guideBadgeColor = new Color(1f, 0.82f, 0.1f, 1f);
        public Color guideBadgeTextColor = new Color(0.15f, 0.1f, 0.02f, 1f);
        [Tooltip("圓的直徑（Canvas 單位）與「!」的字級")]
        [Min(8f)] public float guideBadgeSize = 38f;
        [Range(10, 80)] public int guideBadgeFontSize = 30;
        [Tooltip("圓心離按鈕右上角往外的偏移（Canvas 單位，往右上為正）")]
        public Vector2 guideBadgeOffset = new Vector2(-6f, -6f);
        [Tooltip("一閃一閃的放大幅度（0 = 不動）與每秒次數")]
        [Min(0f)] public float guideBadgePulse = 0.12f;
        [Min(0f)] public float guideBadgePulseRate = 1.5f;

        /// <summary>這項數值的顯示設定；沒列時 null。</summary>
        public StatLabel GetStat(PlayerStatId stat)
        {
            if (statLabels == null) return null;
            foreach (var s in statLabels)
            {
                if (s != null && s.stat == stat) return s;
            }
            return null;
        }

        /// <summary>這個站點的文字；沒有時 null。</summary>
        public StationText Get(HubStationKind kind)
        {
            if (stations == null) return null;
            foreach (var s in stations)
            {
                if (s != null && s.kind == kind) return s;
            }
            return null;
        }
    }
}
