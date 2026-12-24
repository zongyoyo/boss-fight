using System.Collections.Generic;
using System.IO;
using BossFight.Core;
using BossFight.Hub;
using BossFight.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.EditorTools
{
    /// <summary>
    /// Tools > UI > Build Hub UI：休息區的介面（T20），HubBuilder 結束前會呼叫。
    /// 資產 ScriptableObjects/Hub/HubUIData.asset（沒有才建）；HubUI Canvas（每次重建，sortingOrder 5，在 ESC 選單與黑幕下面）：
    /// 下方的互動提示（InteractionPromptUI）、右邊的傳送門面板（HubStationUI：標題、挑戰清單的樣板列、Boss 說明、返回提示、確認框；T24 起只剩傳送門）、
    /// 村長的對話框（DialogueUI，T24：畫面下方，說話者、內文、繼續記號、接任務的選項）與頭上的「!」「?」（QuestMarkerUI，投影用 Main Camera）、
    /// 營火面板（CampfireUI，T21：「角色」「技能樹」頁籤、角色清單的樣板列；T23 起跟鐵匠鋪一樣大，技能樹頁有節點〔SkillNodeCellUI 樣板〕、
    /// 連線樣板、剩餘點數、重置與確認框、說明與「學習」、Debug 的「給技能點」）、
    /// 較大的鐵匠鋪面板（BlacksmithUI，T22：左邊裝備欄、右邊裝備格子〔EquipmentCellUI 樣板〕、下方說明與數值差異、右上角 Debug 的「解鎖全部裝備」）。
    /// 接上 HubManager、InteractionScanner、Campfire、Blacksmith、VillageChief、Portal、EventSystem、GameOptions 物件上的 InputHintDevice 與按鍵名稱。版面、顏色在建立時照 HubUIData 寫進場景，改了要重跑。
    /// T34：挑戰清單的樣板列上多一層鎖（PortalLockUI：中央金色鎖、四條鎖鏈拉到四個角、碎片樣板）；鎖、鎖鏈、碎片的佔位圖在 Models/UI（Ui_Padlock、Ui_ChainLink、Ui_Shard，只在不存在時產生）。
    /// </summary>
    public static class HubUIBuilder
    {
        const string DataPath = HubBuilder.DataDir + "/HubUIData.asset";
        const string InputNamesPath = "Assets/ScriptableObjects/UI/InputNameData.asset";
        const string CanvasName = "HubUI";
        const string UiArtDir = "Assets/Models/UI";
        const string PadlockPath = UiArtDir + "/Ui_Padlock.png";
        const string ChainPath = UiArtDir + "/Ui_ChainLink.png";
        const string ShardPath = UiArtDir + "/Ui_Shard.png";
        const string GuideBadgePath = UiArtDir + "/Ui_GuideBadge.png";

        // 版面（Canvas 單位，參考解析度 1920×1080）
        static readonly Vector2 PanelSize = new Vector2(760f, 640f); // Dec 4：清單固定三列（OIIA 貓、狂戰貓、大樹守衛），說明放在第三列下面
        static readonly Vector2 PanelPosition = new Vector2(-80f, 0f);
        static readonly Vector2 ButtonSize = new Vector2(440f, 76f);
        static readonly Vector2 TabSize = new Vector2(220f, 64f);
        static readonly Vector2 RowSize = new Vector2(440f, 70f);
        // 鐵匠鋪（T22）：面板比較大，仍在畫面右邊
        static readonly Vector2 SmithPanelSize = new Vector2(980f, 760f);
        static readonly Vector2 SmithPanelPosition = new Vector2(-60f, 0f);
        static readonly Vector2 SlotCellSize = new Vector2(300f, 84f); // Dec 4：刀盾狗有三格（項圈、護符、投擲物），三格要放在說明框上面
        const float SlotSpacing = 10f;
        const int SlotRows = 3;
        static readonly Vector2 ItemCellSize = new Vector2(132f, 150f);
        // 營火（T23 起跟鐵匠鋪一樣大：技能樹頁要放節點、說明與按鈕）
        static readonly Vector2 CampfirePanelSize = SmithPanelSize;
        static readonly Vector2 CampfirePanelPosition = SmithPanelPosition;
        static readonly Vector2 SkillTopButtonSize = new Vector2(160f, 52f);
        static readonly Vector2 SkillDebugButtonSize = new Vector2(300f, 52f);
        static readonly Vector2 SkillAreaSize = new Vector2(440f, 423f);
        static readonly Vector2 SkillDetailSize = new Vector2(444f, 423f);
        const float SkillAreaTop = -72f;

        static Font font;
        static Sprite roundSprite;
        static HubUIData data;

        [MenuItem("Tools/UI/Build Hub UI")]
        public static void BuildFromMenu()
        {
            var hub = Object.FindAnyObjectByType<HubManager>();
            var scanner = Object.FindAnyObjectByType<InteractionScanner>();
            if (hub == null || scanner == null)
            {
                Debug.LogError("[HubUI] 需要場景裡的 HubManager 與 InteractionScanner（Tools > Hub > Build Hub）。");
                return;
            }
            var go = Build(hub, scanner);
            if (go != null) Selection.activeGameObject = go;
        }

        public static GameObject Build(HubManager hub, InteractionScanner scanner)
        {
            data = AssetDatabase.LoadAssetAtPath<HubUIData>(DataPath);
            if (data == null)
            {
                DaoDunDogBuilder.EnsureFolder(HubBuilder.DataDir);
                data = ScriptableObject.CreateInstance<HubUIData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }
            var inputNames = AssetDatabase.LoadAssetAtPath<InputNameData>(InputNamesPath);
            var options = Object.FindAnyObjectByType<GameOptions>();
            var hintDevice = options != null ? DaoDunDogBuilder.GetOrAdd<InputHintDevice>(options.gameObject) : null;
            var eventSystem = BattleUIBuilder.EnsureEventSystem();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // 內建字型會借用系統字型顯示中文
            roundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            var old = GameObject.Find(CanvasName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(root, "Build Hub UI");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // 在 ESC 選單（200）與黑幕（1000）下面
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // ---------- 互動提示 ----------
            var prompt = Label("InteractionPrompt", root.transform, string.Format(data.promptFormat, "E", "對話"), data.promptFontSize, FontStyle.Bold,
                               data.promptColor, TextAnchor.MiddleCenter);
            Place(prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, data.promptY), new Vector2(1200f, 60f));
            var shadow = prompt.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            var promptUi = prompt.gameObject.AddComponent<InteractionPromptUI>();
            var promptSo = new SerializedObject(promptUi);
            promptSo.FindProperty("data").objectReferenceValue = data;
            promptSo.FindProperty("scanner").objectReferenceValue = scanner;
            promptSo.FindProperty("hub").objectReferenceValue = hub;
            promptSo.FindProperty("inputNames").objectReferenceValue = inputNames;
            promptSo.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            promptSo.FindProperty("label").objectReferenceValue = prompt;
            promptSo.FindProperty("chief").objectReferenceValue = Object.FindAnyObjectByType<VillageChief>();
            promptSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- 鎖定標記（Dec 4：靶場的靶可以被鎖定）----------
            // 跟 Boss 戰同一個 LockOnMarkerUI 與外觀（BattleUIData）；放在站點面板前面，介面打開時蓋在上面（打開站點時也會解除鎖定）
            var battleData = AssetDatabase.LoadAssetAtPath<BattleUIData>(BattleUIBuilder.DataPath);
            if (battleData != null) BattleUIBuilder.BuildLockMarker(root.GetComponent<RectTransform>(), battleData, Camera.main);
            else Debug.LogWarning("[HubUI] 找不到 BattleUIData，沒有建鎖定標記。");

            // ---------- 站點面板 ----------
            var panel = Img("StationPanel", root.transform, roundSprite, data.panelColor);
            panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;
            Place(panel.rectTransform, new Vector2(1f, 0.5f), PanelPosition, PanelSize); // 畫面右邊：左半留給站點鏡頭
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var title = Label("Title", panel.transform, "", 56, FontStyle.Bold, data.titleColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(PanelSize.x - 80f, 80f));
            var hint = Label("Hint", panel.transform, data.closeHintKeyboard, 24, FontStyle.Normal, data.hintColor, TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 29f), new Vector2(PanelSize.x - 80f, 30f));

            // 傳送門：挑戰清單（GameDatabase.bosses 一隻一列，樣板列複製）、選到的 Boss 的說明，與確認框
            var list = Rect("PortalList", panel.transform);
            Place(list, new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);
            var bossRows = Rect("Rows", list, typeof(VerticalLayoutGroup));
            Place(bossRows, new Vector2(0.5f, 1f), new Vector2(0f, -125f), new Vector2(ButtonSize.x, 330f));
            var bossLayout = bossRows.GetComponent<VerticalLayoutGroup>();
            bossLayout.spacing = data.bossRowSpacing;
            bossLayout.childAlignment = TextAnchor.UpperCenter;
            bossLayout.childControlWidth = bossLayout.childControlHeight = false;
            bossLayout.childForceExpandWidth = bossLayout.childForceExpandHeight = false;
            var bossTemplate = MenuButton("RowTemplate", bossRows, "", Vector2.zero, ButtonSize);
            BuildPortalLock(bossTemplate.transform, ButtonSize);
            bossTemplate.gameObject.SetActive(false);
            var description = Label("Description", list, "", 28, FontStyle.Normal, data.textColor, TextAnchor.UpperCenter);
            Place(description.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(PanelSize.x - 100f, 110f));
            description.rectTransform.pivot = new Vector2(0.5f, 0f);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            var confirm = Rect("Confirm", panel.transform);
            Place(confirm, new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);
            var message = Label("Message", confirm, "", 38, FontStyle.Normal, data.textColor, TextAnchor.MiddleCenter);
            Place(message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(PanelSize.x - 80f, 120f));
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            var yes = MenuButton("Yes", confirm, data.departYes, new Vector2(-130f, -90f), new Vector2(220f, 76f));
            var no = MenuButton("No", confirm, data.departNo, new Vector2(130f, -90f), new Vector2(220f, 76f));
            list.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);

            var stationUi = panel.gameObject.AddComponent<HubStationUI>();
            var so = new SerializedObject(stationUi);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("portal").objectReferenceValue = Object.FindAnyObjectByType<Portal>();
            so.FindProperty("eventSystem").objectReferenceValue = eventSystem;
            so.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("closeHint").objectReferenceValue = hint;
            so.FindProperty("portalList").objectReferenceValue = list.gameObject;
            so.FindProperty("rowTemplate").objectReferenceValue = bossTemplate;
            so.FindProperty("rowContainer").objectReferenceValue = bossRows;
            so.FindProperty("descriptionText").objectReferenceValue = description;
            so.FindProperty("confirmBox").objectReferenceValue = confirm.gameObject;
            so.FindProperty("confirmText").objectReferenceValue = message;
            so.FindProperty("confirmYesButton").objectReferenceValue = yes;
            so.FindProperty("confirmNoButton").objectReferenceValue = no;
            so.ApplyModifiedPropertiesWithoutUndo();

            var campfire = Object.FindAnyObjectByType<Campfire>();
            if (campfire != null) BuildCampfirePanel(root.transform, hub, campfire, eventSystem, hintDevice);
            else Debug.LogWarning("[HubUI] 場景裡沒有 Campfire，沒有建營火面板（Tools > Hub > Build Hub）。");
            BuildPhotoMode(root.transform, hintDevice, inputNames);
            var blacksmith = Object.FindAnyObjectByType<Blacksmith>();
            if (blacksmith != null) BuildBlacksmithPanel(root.transform, hub, blacksmith, eventSystem, hintDevice);
            else Debug.LogWarning("[HubUI] 場景裡沒有 Blacksmith，沒有建鐵匠鋪面板（Tools > Hub > Build Hub）。");
            var chief = Object.FindAnyObjectByType<VillageChief>();
            if (chief != null)
            {
                BuildQuestMarker(root.transform, hub, chief);
                BuildDialogue(root.transform, hub, chief, eventSystem);
            }
            else Debug.LogWarning("[HubUI] 場景裡沒有 VillageChief，沒有建對話框（Tools > Hub > Build Hub）。");

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[HubUI] 休息區介面已建立：{DataPath}" + (hintDevice == null ? "；場景裡沒有 GameOptions，按鍵提示一律顯示鍵鼠" : ""));
            return root;
        }

        // 村長頭上的「!」「?」（T24）：全螢幕的範圍裡一個字，位置每幀由 QuestMarkerUI 投影
        static void BuildQuestMarker(Transform root, HubManager hub, VillageChief chief)
        {
            var area = Rect("QuestMarker", root);
            Stretch(area);
            var label = Label("Mark", area, data.newQuestMarker, data.markerFontSize, FontStyle.Bold, data.newQuestMarkerColor, TextAnchor.LowerCenter);
            Place(label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 200f));
            label.rectTransform.pivot = new Vector2(0.5f, 0f); // 字的下緣在村長頭上
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(3f, -3f);
            var ui = area.gameObject.AddComponent<QuestMarkerUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("chief").objectReferenceValue = chief;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("viewCamera").objectReferenceValue = Camera.main;
            so.FindProperty("area").objectReferenceValue = area;
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (Camera.main == null) Debug.LogWarning("[HubUI] 場景裡沒有 Main Camera，村長頭上的標記不會顯示。");
        }

        // 村長的對話框（T24）：畫面下方；說話者、內文、繼續記號；選項那一步換成任務資訊與「接受／再想想」
        static void BuildDialogue(Transform root, HubManager hub, VillageChief chief, UnityEngine.EventSystems.EventSystem eventSystem)
        {
            var size = data.dialogueSize;
            var box = Img("Dialogue", root, roundSprite, data.dialogueBoxColor);
            box.type = Image.Type.Sliced;
            box.raycastTarget = true;
            Place(box.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, data.dialogueY), size);
            var group = box.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var speaker = Label("Speaker", box.transform, "", 36, FontStyle.Bold, data.speakerColor, TextAnchor.MiddleLeft);
            Place(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -16f), new Vector2(size.x - 100f, 50f));
            var body = Label("Body", box.transform, "", 36, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -74f), new Vector2(size.x - 140f, size.y - 100f));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.15f;
            var mark = Label("Continue", box.transform, data.dialogueContinueMark, 30, FontStyle.Normal, data.speakerColor, TextAnchor.MiddleCenter);
            Place(mark.rectTransform, new Vector2(1f, 0f), new Vector2(-50f, 34f), new Vector2(40f, 40f));

            var choice = Rect("Choice", box.transform);
            Stretch(choice);
            var quest = Label("Quest", choice, "", 32, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(quest.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -74f), new Vector2(size.x - 460f, size.y - 100f));
            quest.horizontalOverflow = HorizontalWrapMode.Wrap;
            quest.lineSpacing = 1.15f;
            var accept = MenuButton("Accept", choice, data.acceptQuestLabel, Vector2.zero, new Vector2(280f, 70f));
            Place(accept.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-190f, 5f), new Vector2(280f, 70f));
            var decline = MenuButton("Decline", choice, data.declineQuestLabel, Vector2.zero, new Vector2(280f, 70f));
            Place(decline.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-190f, -80f), new Vector2(280f, 70f));
            choice.gameObject.SetActive(false);

            WireDialogue(box.gameObject, hub, chief, eventSystem, data);
        }

        /// <summary>T27 升級既有對話框，不重建休息區或改站點外觀。</summary>
        public static void WireDialogue(GameObject box, HubManager hub, VillageChief chief, UnityEngine.EventSystems.EventSystem eventSystem, HubUIData style)
        {
            var ui = DaoDunDogBuilder.GetOrAdd<DialogueUI>(box);
            var session = DaoDunDogBuilder.GetOrAdd<BossFight.Core.DialogueSession>(box);
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = style;
            so.FindProperty("session").objectReferenceValue = session;
            so.FindProperty("pause").objectReferenceValue = Object.FindAnyObjectByType<BossFight.Core.GamePause>();
            so.FindProperty("group").objectReferenceValue = box.GetComponent<CanvasGroup>();
            so.FindProperty("speakerText").objectReferenceValue = box.transform.Find("Speaker").GetComponent<Text>();
            so.FindProperty("bodyText").objectReferenceValue = box.transform.Find("Body").GetComponent<Text>();
            so.FindProperty("continueMark").objectReferenceValue = box.transform.Find("Continue").GetComponent<Text>();
            so.ApplyModifiedPropertiesWithoutUndo();
            var adapter = DaoDunDogBuilder.GetOrAdd<HubDialogueUI>(box);
            so = new SerializedObject(adapter);
            so.FindProperty("data").objectReferenceValue = style;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("chief").objectReferenceValue = chief;
            so.FindProperty("session").objectReferenceValue = session;
            so.FindProperty("eventSystem").objectReferenceValue = eventSystem;
            so.FindProperty("choiceCanvas").objectReferenceValue = box.GetComponent<CanvasGroup>();
            so.FindProperty("choiceGroup").objectReferenceValue = box.transform.Find("Choice").gameObject;
            so.FindProperty("questText").objectReferenceValue = box.transform.Find("Choice/Quest").GetComponent<Text>();
            so.FindProperty("acceptButton").objectReferenceValue = box.transform.Find("Choice/Accept").GetComponent<Button>();
            so.FindProperty("declineButton").objectReferenceValue = box.transform.Find("Choice/Decline").GetComponent<Button>();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ui);
            EditorUtility.SetDirty(adapter);
            ChiefBuilder.WireSession(chief, session); // 村長的嘴巴與手勢
        }

        // 營火面板（T21）：T23 起跟鐵匠鋪同樣大小與位置
        static void BuildCampfirePanel(Transform root, HubManager hub, Campfire campfire, UnityEngine.EventSystems.EventSystem eventSystem, InputHintDevice hintDevice)
        {
            var size = CampfirePanelSize;
            var panel = Img("CampfirePanel", root, roundSprite, data.panelColor);
            panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;
            Place(panel.rectTransform, new Vector2(1f, 0.5f), CampfirePanelPosition, size);
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var station = data.Get(HubStationKind.Campfire);
            var title = Label("Title", panel.transform, station != null ? station.title : "", 56, FontStyle.Bold, data.titleColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(size.x - 80f, 80f));
            var charactersTab = MenuButton("Tab_Characters", panel.transform, data.campfireCharactersTab, Vector2.zero, TabSize);
            Place(charactersTab.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(-120f, -125f), TabSize);
            var skillTreeTab = MenuButton("Tab_SkillTree", panel.transform, data.campfireSkillTreeTab, Vector2.zero, TabSize);
            Place(skillTreeTab.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(120f, -125f), TabSize);
            var skillTreeTabBadge = GuideBadge(skillTreeTab.transform);
            var hint = Label("Hint", panel.transform, data.closeHintKeyboard, 24, FontStyle.Normal, data.hintColor, TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 29f), new Vector2(size.x - 80f, 30f));
            var pageSize = new Vector2(size.x - 80f, size.y - 265f);

            // 角色頁：一列一個按鈕，由上往下排
            var charactersPage = Rect("CharactersPage", panel.transform);
            Place(charactersPage, new Vector2(0.5f, 1f), new Vector2(0f, -195f), pageSize);
            var rows = Rect("Rows", charactersPage, typeof(VerticalLayoutGroup));
            Stretch(rows);
            var layout = rows.GetComponent<VerticalLayoutGroup>();
            layout.spacing = data.characterRowSpacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var template = MenuButton("RowTemplate", rows, "", Vector2.zero, RowSize);
            template.gameObject.SetActive(false);

            // 技能樹頁（T23）：上方一排（重置、Debug、剩餘點數），左邊節點，右邊說明；確認框蓋在整頁上面
            var skillTreePage = Rect("SkillTreePage", panel.transform);
            Place(skillTreePage, new Vector2(0.5f, 1f), new Vector2(0f, -195f), pageSize);
            var tree = Rect("Tree", skillTreePage, typeof(CanvasGroup));
            Stretch(tree);
            var reset = MenuButton("Reset", tree, data.resetSkillsLabel, Vector2.zero, SkillTopButtonSize);
            Place(reset.GetComponent<RectTransform>(), new Vector2(0f, 1f), Vector2.zero, SkillTopButtonSize);
            reset.GetComponentInChildren<Text>().fontSize = 28;
            var debug = MenuButton("Debug_GivePoints", tree, string.Format(data.debugGiveSkillPointsFormat, 10), Vector2.zero, SkillDebugButtonSize);
            Place(debug.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(SkillTopButtonSize.x + 16f, 0f), SkillDebugButtonSize);
            debug.GetComponentInChildren<Text>().fontSize = 22;
            debug.gameObject.SetActive(false);
            var points = Label("Points", tree, string.Format(data.skillPointsFormat, 0), 30, FontStyle.Bold, data.titleColor, TextAnchor.MiddleRight);
            Place(points.rectTransform, new Vector2(1f, 1f), Vector2.zero, new Vector2(360f, SkillTopButtonSize.y));

            var area = Rect("Area", tree);
            Place(area, new Vector2(0f, 1f), new Vector2(0f, SkillAreaTop), SkillAreaSize);
            var lineContainer = Rect("Lines", area);
            Stretch(lineContainer);
            var line = Img("LineTemplate", lineContainer, null, data.skillLineColor);
            CenterOnTopLeft(line.rectTransform, new Vector2(10f, data.skillLineWidth));
            line.gameObject.SetActive(false);
            var nodeContainer = Rect("Nodes", area);
            Stretch(nodeContainer);
            var nodeTemplate = SkillNodeCell("NodeTemplate", nodeContainer);
            var noTree = Label("NoTree", area, "", 30, FontStyle.Normal, data.hintColor, TextAnchor.MiddleCenter);
            Stretch(noTree.rectTransform);
            noTree.gameObject.SetActive(false);

            var detail = Img("Detail", tree, roundSprite, new Color(0f, 0f, 0f, 0.3f));
            detail.type = Image.Type.Sliced;
            Place(detail.rectTransform, new Vector2(1f, 1f), new Vector2(0f, SkillAreaTop), SkillDetailSize);
            float textWidth = SkillDetailSize.x - 48f;
            var detailName = Label("Name", detail.transform, "", 30, FontStyle.Bold, data.titleColor, TextAnchor.UpperLeft);
            Place(detailName.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(textWidth, 40f));
            var detailStatus = Label("Status", detail.transform, "", 24, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(detailStatus.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -62f), new Vector2(textWidth, 32f));
            detailStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            var detailBody = Label("Body", detail.transform, "", 24, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(detailBody.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -104f), new Vector2(textWidth, 90f));
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            var detailDiff = Label("Diff", detail.transform, "", 24, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(detailDiff.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -204f), new Vector2(textWidth, 110f));
            detailDiff.horizontalOverflow = HorizontalWrapMode.Wrap;
            var learnSize = new Vector2(220f, 64f);
            var learn = MenuButton("Learn", detail.transform, data.learnButtonLabel, Vector2.zero, learnSize);
            Place(learn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 18f), learnSize);
            learn.gameObject.SetActive(false);

            var confirmColor = data.panelColor;
            confirmColor.a = 1f; // 不透明：蓋住底下的節點
            var confirm = Img("ResetConfirm", skillTreePage, roundSprite, confirmColor);
            confirm.type = Image.Type.Sliced;
            confirm.raycastTarget = true; // 擋住底下的節點
            Stretch(confirm.rectTransform);
            var confirmText = Label("Message", confirm.transform, "", 36, FontStyle.Normal, data.textColor, TextAnchor.MiddleCenter);
            Place(confirmText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(pageSize.x - 80f, 140f));
            confirmText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var yes = MenuButton("Yes", confirm.transform, data.resetSkillsYes, new Vector2(-130f, -90f), new Vector2(220f, 76f));
            var no = MenuButton("No", confirm.transform, data.resetSkillsNo, new Vector2(130f, -90f), new Vector2(220f, 76f));
            confirm.gameObject.SetActive(false);
            skillTreePage.gameObject.SetActive(false);

            var ui = panel.gameObject.AddComponent<CampfireUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("campfire").objectReferenceValue = campfire;
            so.FindProperty("eventSystem").objectReferenceValue = eventSystem;
            so.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            so.FindProperty("inputNames").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputNameData>(InputNamesPath); // 技能說明裡的 {Throw}
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("closeHint").objectReferenceValue = hint;
            so.FindProperty("charactersTab").objectReferenceValue = charactersTab;
            so.FindProperty("skillTreeTab").objectReferenceValue = skillTreeTab;
            so.FindProperty("skillTreeTabBadge").objectReferenceValue = skillTreeTabBadge;
            so.FindProperty("guide").objectReferenceValue = Object.FindAnyObjectByType<HubGuide>();
            so.FindProperty("charactersPage").objectReferenceValue = charactersPage.gameObject;
            so.FindProperty("skillTreePage").objectReferenceValue = skillTreePage.gameObject;
            so.FindProperty("rowTemplate").objectReferenceValue = template;
            so.FindProperty("rowContainer").objectReferenceValue = rows;
            so.FindProperty("treeGroup").objectReferenceValue = tree.GetComponent<CanvasGroup>();
            so.FindProperty("pointsText").objectReferenceValue = points;
            so.FindProperty("noTreeText").objectReferenceValue = noTree;
            so.FindProperty("nodeTemplate").objectReferenceValue = nodeTemplate;
            so.FindProperty("nodeContainer").objectReferenceValue = nodeContainer;
            so.FindProperty("lineTemplate").objectReferenceValue = line;
            so.FindProperty("lineContainer").objectReferenceValue = lineContainer;
            so.FindProperty("detailName").objectReferenceValue = detailName;
            so.FindProperty("detailStatus").objectReferenceValue = detailStatus;
            so.FindProperty("detailBody").objectReferenceValue = detailBody;
            so.FindProperty("detailDiff").objectReferenceValue = detailDiff;
            so.FindProperty("learnButton").objectReferenceValue = learn;
            so.FindProperty("resetButton").objectReferenceValue = reset;
            so.FindProperty("resetConfirm").objectReferenceValue = confirm.gameObject;
            so.FindProperty("resetConfirmText").objectReferenceValue = confirmText;
            so.FindProperty("resetYesButton").objectReferenceValue = yes;
            so.FindProperty("resetNoButton").objectReferenceValue = no;
            so.FindProperty("debugPointsButton").objectReferenceValue = debug;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 技能樹的一個節點（停用的樣板）：底色、可學的外框、不能學時變暗的 CanvasGroup、左邊的圖示（有才顯示）、名稱與花費
        static SkillNodeCellUI SkillNodeCell(string name, Transform parent)
        {
            var image = Img(name, parent, roundSprite, Color.white);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            CenterOnTopLeft(image.rectTransform, data.skillNodeSize);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = data.buttonColor;
            colors.highlightedColor = colors.selectedColor = data.buttonHighlightColor;
            colors.pressedColor = data.buttonHighlightColor * 0.8f;
            button.colors = colors;
            var frame = image.gameObject.AddComponent<Outline>();
            frame.effectDistance = new Vector2(4f, 4f);
            frame.effectColor = data.skillAvailableFrameColor;
            frame.enabled = false;
            var canvasGroup = image.gameObject.AddComponent<CanvasGroup>();
            var icon = Img("Icon", image.transform, null, Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(56f, 56f));
            icon.enabled = false;
            var label = Label("Label", image.transform, "", 26, FontStyle.Normal, data.textColor, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(6f, 0f);
            label.rectTransform.offsetMax = new Vector2(-6f, 0f);
            label.supportRichText = true;

            var cell = image.gameObject.AddComponent<SkillNodeCellUI>();
            var so = new SerializedObject(cell);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("frame").objectReferenceValue = frame;
            so.FindProperty("group").objectReferenceValue = canvasGroup;
            so.FindProperty("guideBadge").objectReferenceValue = GuideBadge(image.transform);
            so.ApplyModifiedPropertiesWithoutUndo();
            image.gameObject.SetActive(false);
            return cell;
        }

        // 錨點在父物件左上、中心當支點（CampfireUI 用 anchoredPosition 擺節點與連線的中心）
        static void CenterOnTopLeft(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        // 鐵匠鋪面板（T22）：左邊欄位、右邊裝備格子、下方說明與差異
        static void BuildBlacksmithPanel(Transform root, HubManager hub, Blacksmith blacksmith, UnityEngine.EventSystems.EventSystem eventSystem, InputHintDevice hintDevice)
        {
            var panel = Img("BlacksmithPanel", root, roundSprite, data.panelColor);
            panel.type = Image.Type.Sliced;
            panel.raycastTarget = true;
            Place(panel.rectTransform, new Vector2(1f, 0.5f), SmithPanelPosition, SmithPanelSize);
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var station = data.Get(HubStationKind.Blacksmith);
            var title = Label("Title", panel.transform, station != null ? station.title : "", 56, FontStyle.Bold, data.titleColor, TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(SmithPanelSize.x - 80f, 80f));
            var hint = Label("Hint", panel.transform, data.closeHintKeyboard, 24, FontStyle.Normal, data.hintColor, TextAnchor.MiddleCenter);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 29f), new Vector2(SmithPanelSize.x - 80f, 30f));

            // Debug（開發者模式）：右上角
            var debugSize = new Vector2(300f, 48f);
            var debug = MenuButton("Debug_UnlockAll", panel.transform, data.debugUnlockAllLabel, Vector2.zero, debugSize);
            Place(debug.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-24f, -24f), debugSize);
            debug.GetComponentInChildren<Text>().fontSize = 22;
            debug.gameObject.SetActive(false);

            // 左：目前角色的欄位
            var characterLabel = Label("Character", panel.transform, "", 28, FontStyle.Bold, data.titleColor, TextAnchor.MiddleLeft);
            Place(characterLabel.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -115f), new Vector2(SlotCellSize.x, 40f));
            var slots = Rect("Slots", panel.transform, typeof(VerticalLayoutGroup));
            Place(slots, new Vector2(0f, 1f), new Vector2(40f, -160f), new Vector2(SlotCellSize.x, SlotRows * SlotCellSize.y + (SlotRows - 1) * SlotSpacing));
            var slotLayout = slots.GetComponent<VerticalLayoutGroup>();
            slotLayout.spacing = SlotSpacing;
            slotLayout.childAlignment = TextAnchor.UpperLeft;
            slotLayout.childControlWidth = slotLayout.childControlHeight = false;
            slotLayout.childForceExpandWidth = slotLayout.childForceExpandHeight = false;
            var slotTemplate = Cell("SlotTemplate", slots, SlotCellSize, false);

            // 右：所有裝備（一列 4 格）
            var items = Rect("Items", panel.transform, typeof(GridLayoutGroup));
            Place(items, new Vector2(0f, 1f), new Vector2(370f, -115f), new Vector2(4f * ItemCellSize.x + 3f * 14f, 2f * ItemCellSize.y + 14f));
            var grid = items.GetComponent<GridLayoutGroup>();
            grid.cellSize = ItemCellSize;
            grid.spacing = new Vector2(14f, 14f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            var itemTemplate = Cell("ItemTemplate", items, ItemCellSize, true);

            // 下：說明與數值差異
            var detail = Img("Detail", panel.transform, roundSprite, new Color(0f, 0f, 0f, 0.3f));
            detail.type = Image.Type.Sliced;
            Place(detail.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(SmithPanelSize.x - 80f, 250f));
            float textWidth = SmithPanelSize.x - 128f;
            var detailName = Label("Name", detail.transform, "", 30, FontStyle.Bold, data.titleColor, TextAnchor.UpperLeft);
            Place(detailName.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(textWidth, 40f));
            var detailBody = Label("Body", detail.transform, "", 24, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(detailBody.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -58f), new Vector2(textWidth, 60f));
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            var detailDiff = Label("Diff", detail.transform, "", 24, FontStyle.Normal, data.textColor, TextAnchor.UpperLeft);
            Place(detailDiff.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -118f), new Vector2(textWidth, 120f));
            detailDiff.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailDiff.supportRichText = true;

            var ui = panel.gameObject.AddComponent<BlacksmithUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("blacksmith").objectReferenceValue = blacksmith;
            so.FindProperty("eventSystem").objectReferenceValue = eventSystem;
            so.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("closeHint").objectReferenceValue = hint;
            so.FindProperty("characterLabel").objectReferenceValue = characterLabel;
            so.FindProperty("slotTemplate").objectReferenceValue = slotTemplate;
            so.FindProperty("slotContainer").objectReferenceValue = slots;
            so.FindProperty("itemTemplate").objectReferenceValue = itemTemplate;
            so.FindProperty("itemContainer").objectReferenceValue = items;
            so.FindProperty("detailName").objectReferenceValue = detailName;
            so.FindProperty("detailBody").objectReferenceValue = detailBody;
            so.FindProperty("detailDiff").objectReferenceValue = detailDiff;
            so.FindProperty("debugUnlockButton").objectReferenceValue = debug;
            so.FindProperty("guide").objectReferenceValue = Object.FindAnyObjectByType<HubGuide>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 鐵匠鋪的一格（停用的樣板）：item = 右邊的裝備（圖示在上、名稱在下、「新」與「裝備中」），否則左邊的欄位（圖示在左、兩行字）
        static EquipmentCellUI Cell(string name, Transform parent, Vector2 size, bool item)
        {
            var image = Img(name, parent, roundSprite, Color.white);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            Place(image.rectTransform, new Vector2(0f, 1f), Vector2.zero, size);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = data.buttonColor;
            colors.highlightedColor = colors.selectedColor = data.buttonHighlightColor;
            colors.pressedColor = data.buttonHighlightColor * 0.8f;
            button.colors = colors;
            var frame = image.gameObject.AddComponent<Outline>();
            frame.effectDistance = new Vector2(4f, 4f);
            frame.effectColor = data.equippedColor;
            frame.enabled = false;

            var icon = Img("Icon", image.transform, null, Color.white);
            icon.preserveAspect = true;
            Text label;
            GameObject badge = null, equipped = null, guideBadge = null;
            if (item)
            {
                Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(88f, 88f));
                label = Label("Label", image.transform, "", 22, FontStyle.Normal, data.textColor, TextAnchor.MiddleCenter);
                Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(size.x - 4f, 36f));
                var newBadge = Img("New", image.transform, roundSprite, data.newBadgeColor);
                newBadge.type = Image.Type.Sliced;
                Place(newBadge.rectTransform, new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(44f, 30f));
                var newText = Label("Text", newBadge.transform, data.newBadgeText, 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                Stretch(newText.rectTransform);
                badge = newBadge.gameObject;
                var tag = Label("Equipped", image.transform, data.equippedTagText, 18, FontStyle.Bold, data.equippedColor, TextAnchor.MiddleLeft);
                Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(80f, 26f));
                tag.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
                equipped = tag.gameObject;
                badge.SetActive(false);
                equipped.SetActive(false);
                guideBadge = GuideBadge(image.transform);
            }
            else
            {
                Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(64f, 64f));
                label = Label("Label", image.transform, "", 26, FontStyle.Normal, data.textColor, TextAnchor.MiddleLeft);
                Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(90f, 0f), new Vector2(size.x - 100f, size.y - 6f));
            }

            var cell = image.gameObject.AddComponent<EquipmentCellUI>();
            var so = new SerializedObject(cell);
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("newBadge").objectReferenceValue = badge;
            so.FindProperty("equippedTag").objectReferenceValue = equipped;
            so.FindProperty("frame").objectReferenceValue = frame;
            so.FindProperty("guideBadge").objectReferenceValue = guideBadge;
            so.ApplyModifiedPropertiesWithoutUndo();
            image.gameObject.SetActive(false);
            return cell;
        }

        // 功能引導的黃色「!」（Dec 11，停用）：圓心在按鈕右上角往外 guideBadgeOffset，蓋在按鈕內容上面；開關由介面程式決定
        static GameObject GuideBadge(Transform button)
        {
            var sprite = GetUiSprite(GuideBadgePath, 64, 64, DrawGuideBadge);
            var circle = Img("GuideBadge", button, sprite, data.guideBadgeColor);
            Place(circle.rectTransform, new Vector2(1f, 1f), data.guideBadgeOffset, Vector2.one * data.guideBadgeSize);
            circle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            circle.rectTransform.anchoredPosition = data.guideBadgeOffset;
            var shadow = circle.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(2f, -2f);
            var mark = Label("Text", circle.transform, data.guideBadgeText, data.guideBadgeFontSize, FontStyle.Bold, data.guideBadgeTextColor, TextAnchor.MiddleCenter);
            Stretch(mark.rectTransform);
            var pulse = circle.gameObject.AddComponent<GuideBadgeUI>();
            DaoDunDogBuilder.SetReference(pulse, "data", data);
            circle.gameObject.SetActive(false);
            return circle.gameObject;
        }

        static Color DrawGuideBadge(Vector2 p)
        {
            float d = (p - new Vector2(32f, 32f)).magnitude - 30f;
            return new Color(1f, 1f, 1f, Edge(d));
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ---------- 傳送門的鎖（T34） ----------

        // 樣板列上的鎖：Lock（PortalLockUI，蓋滿整列）底下 Shake（震動的容器：四條鎖鏈、中央的鎖）與停用的碎片樣板
        static void BuildPortalLock(Transform row, Vector2 rowSize)
        {
            var root = Rect("Lock", row);
            Stretch(root);
            var shake = Rect("Shake", root);
            Stretch(shake);
            var chainSprite = GetUiSprite(ChainPath, 32, 16, DrawChainLink);
            var chains = new RectTransform[4];
            var corners = new[] { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(-1f, -1f), new Vector2(1f, -1f) };
            for (int i = 0; i < corners.Length; i++)
            {
                var corner = Vector2.Scale(corners[i], rowSize * 0.5f);
                var chain = Img("Chain" + i, shake, chainSprite, data.chainColor);
                chain.type = Image.Type.Tiled;
                chain.pixelsPerUnitMultiplier = chainSprite.rect.height / data.chainWidth; // 一節的高度 = 鏈子的粗細
                var rt = chain.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(corner.magnitude, data.chainWidth);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(corner.y, corner.x) * Mathf.Rad2Deg);
                chains[i] = rt;
            }
            var padlock = Img("Padlock", shake, GetUiSprite(PadlockPath, 64, 76, DrawPadlock), data.lockColor);
            Place(padlock.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, data.lockSize);
            var shard = Img("ShardTemplate", root, GetUiSprite(ShardPath, 24, 24, DrawShard), data.lockColor);
            Place(shard.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
            shard.gameObject.SetActive(false);
            shake.gameObject.SetActive(false);

            var ui = root.gameObject.AddComponent<PortalLockUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("shakeRoot").objectReferenceValue = shake;
            so.FindProperty("padlock").objectReferenceValue = padlock.rectTransform;
            var list = so.FindProperty("chains");
            list.arraySize = chains.Length;
            for (int i = 0; i < chains.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = chains[i];
            so.FindProperty("shardTemplate").objectReferenceValue = shard;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 白色系的 UI 佔位圖（Image 的顏色上色）；只在不存在時產生。draw 收像素中心的座標（左下 0,0）
        static Sprite GetUiSprite(string path, int width, int height, System.Func<Vector2, Color> draw)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            DaoDunDogBuilder.EnsureFolder(UiArtDir);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = draw(new Vector2(x + 0.5f, y + 0.5f));
            tex.SetPixels(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Repeat; // 鎖鏈用 Tiled
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float Edge(float distance) => Mathf.Clamp01(0.5f - distance); // 距離（像素，裡面為負）→ 覆蓋率

        static float RoundBox(Vector2 p, Vector2 center, Vector2 half, float radius)
        {
            var q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + Vector2.one * radius;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        // 鎖（64×76）：上半是 U 形鎖環，下半是圓角鎖身，中間深色鑰匙孔；邊緣暗一點
        static Color DrawPadlock(Vector2 p)
        {
            var bodyCenter = new Vector2(32f, 24f);
            float body = RoundBox(p, bodyCenter, new Vector2(28f, 22f), 6f);
            var arcCenter = new Vector2(32f, 50f);
            float ring = p.y >= arcCenter.y
                ? Mathf.Abs((p - arcCenter).magnitude - 17f) - 5f
                : Mathf.Abs(Mathf.Abs(p.x - 32f) - 17f) - 5f; // 鎖環往下直直插進鎖身
            float hole = Mathf.Min((p - new Vector2(32f, 28f)).magnitude - 5f, RoundBox(p, new Vector2(32f, 18f), new Vector2(2.5f, 8f), 1f));
            float shackle = p.y > 30f ? Edge(ring) : 0f;
            float b = Edge(body);
            float alpha = Mathf.Max(shackle, b);
            if (alpha <= 0f) return Color.clear;
            float shade = b > 0f ? Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(-body / 4f)) : 0.88f;
            shade = Mathf.Lerp(shade, 0.22f, Edge(hole) * b);
            return new Color(shade, shade, shade, alpha);
        }

        // 一節鎖鏈（32×16，Tiled 重複）：左邊是正面看的橢圓環，右邊是側面看的扁環
        static Color DrawChainLink(Vector2 p)
        {
            var c = new Vector2(12f, 8f);
            var d = new Vector2((p.x - c.x) / 11f, (p.y - c.y) / 6.5f);
            float oval = Mathf.Abs(d.magnitude - 0.72f) * 7f - 2f;
            float side = RoundBox(p, new Vector2(27f, 8f), new Vector2(6f, 2.2f), 2f);
            float a = Mathf.Max(Edge(oval), Edge(side));
            if (a <= 0f) return Color.clear;
            float shade = Edge(side) > Edge(oval) ? 0.8f : Mathf.Lerp(0.75f, 1f, p.y / 16f);
            return new Color(shade, shade, shade, a);
        }

        // 碎片（24×24）：不規則的三角形，亮邊
        static Color DrawShard(Vector2 p)
        {
            Vector2 a = new Vector2(3f, 4f), b = new Vector2(21f, 7f), c = new Vector2(9f, 21f);
            float inside = Mathf.Max(Side(p, a, b), Mathf.Max(Side(p, b, c), Side(p, c, a)));
            float alpha = Edge(inside);
            if (alpha <= 0f) return Color.clear;
            float shade = Mathf.Lerp(1f, 0.7f, Mathf.Clamp01(-inside / 4f));
            return new Color(shade, shade, shade, alpha);
        }

        // 到 a→b 這條邊的有號距離（逆時針的三角形裡面為負）
        static float Side(Vector2 p, Vector2 a, Vector2 b)
        {
            var e = (b - a).normalized;
            var n = new Vector2(e.y, -e.x);
            return Vector2.Dot(p - a, n);
        }

        // ---------- 營火的拍照模式（Dec 4）----------

        /// <summary>只重建 HubUI 裡的拍照模式（Tools > Hub > Build Photo Mode 用），不動其他介面。</summary>
        public static void BuildPhotoModeInScene()
        {
            var canvas = GameObject.Find(CanvasName);
            if (canvas == null)
            {
                Debug.LogError("[HubUI] 場景裡沒有 HubUI（Tools > UI > Build Hub UI）。");
                return;
            }
            data = AssetDatabase.LoadAssetAtPath<HubUIData>(DataPath);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            roundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var options = Object.FindAnyObjectByType<GameOptions>();
            var hintDevice = options != null ? options.GetComponent<InputHintDevice>() : null;
            BuildPhotoMode(canvas.transform, hintDevice, AssetDatabase.LoadAssetAtPath<InputNameData>(InputNamesPath));
            EditorSceneManager.MarkSceneDirty(canvas.scene);
        }

        // 右下角的「拍照模式」按鈕（左邊是按鍵圖示）與左上角的按鍵說明；營火面板接上 PhotoMode（開著時藏起來）
        static void BuildPhotoMode(Transform root, InputHintDevice hintDevice, InputNameData inputNames)
        {
            var old = root.Find("PhotoMode");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var photoMode = Object.FindAnyObjectByType<PhotoMode>();
            if (photoMode == null)
            {
                Debug.LogWarning("[HubUI] 場景裡沒有 PhotoMode，沒有建拍照模式的介面（Tools > Hub > Build Photo Mode）。");
                return;
            }
            var group = Rect("PhotoMode", root);
            Stretch(group);

            // 按鈕：滑鼠點也能進入；不參與鍵盤、手把的導覽（手把按 View）
            var buttonRoot = Rect("Button", group, typeof(CanvasGroup));
            Place(buttonRoot, new Vector2(1f, 0f), new Vector2(-data.photoButtonMargin.x, data.photoButtonMargin.y), data.photoButtonSize);
            var button = MenuButton("Button", buttonRoot, data.photoButtonLabel, Vector2.zero, data.photoButtonSize);
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            float keySize = data.photoButtonSize.y - 20f;
            var labelRt = button.transform.Find("Label").GetComponent<RectTransform>();
            labelRt.offsetMin = new Vector2(keySize * 1.6f + 16f, 0f);
            var key = Img("Key", button.transform, roundSprite, data.photoKeyColor);
            key.type = Image.Type.Sliced;
            Place(key.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(keySize * 1.6f, keySize)); // 「View」放得下
            var keyText = Label("Text", key.transform, "T", 28, FontStyle.Bold, data.photoKeyTextColor, TextAnchor.MiddleCenter);
            Stretch(keyText.rectTransform);

            // 按鍵說明
            var hints = data.photoHints ?? new HubUIData.PhotoHint[0];
            float lineHeight = data.photoHintLineHeight, labelWidth = 330f, pad = 24f;
            var panelSize = new Vector2(pad * 2f + data.photoHintKeyWidth + labelWidth, pad * 2f + lineHeight * (hints.Length + 1) + 8f);
            var panel = Img("Hints", group, roundSprite, data.photoHintPanelColor);
            panel.type = Image.Type.Sliced;
            panel.gameObject.AddComponent<CanvasGroup>();
            Place(panel.rectTransform, new Vector2(0f, 1f), new Vector2(data.photoHintMargin.x, -data.photoHintMargin.y), panelSize);
            var title = Label("Title", panel.transform, data.photoHintTitle, data.photoHintFontSize + 6, FontStyle.Bold, data.titleColor, TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(pad, -pad), new Vector2(panelSize.x - pad * 2f, lineHeight));
            var keyTexts = new List<Text>();
            var labelTexts = new List<Text>();
            for (int i = 0; i < hints.Length; i++)
            {
                float y = -pad - lineHeight * (i + 1) - 8f;
                var k = Label($"Key{i}", panel.transform, hints[i].keyboard, data.photoHintFontSize, FontStyle.Bold, data.photoKeyColor, TextAnchor.MiddleLeft);
                Place(k.rectTransform, new Vector2(0f, 1f), new Vector2(pad, y), new Vector2(data.photoHintKeyWidth, lineHeight));
                var l = Label($"Label{i}", panel.transform, hints[i].label, data.photoHintFontSize, FontStyle.Normal, data.textColor, TextAnchor.MiddleLeft);
                Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(pad + data.photoHintKeyWidth, y), new Vector2(labelWidth, lineHeight));
                keyTexts.Add(k);
                labelTexts.Add(l);
            }

            var ui = group.gameObject.AddComponent<PhotoModeUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("photoMode").objectReferenceValue = photoMode;
            so.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            so.FindProperty("inputNames").objectReferenceValue = inputNames;
            so.FindProperty("buttonGroup").objectReferenceValue = buttonRoot.GetComponent<CanvasGroup>();
            so.FindProperty("enterButton").objectReferenceValue = button;
            so.FindProperty("enterKeyText").objectReferenceValue = keyText;
            so.FindProperty("hintsGroup").objectReferenceValue = panel.GetComponent<CanvasGroup>();
            IntroCutsceneBuilder.SetArray(so.FindProperty("hintKeyTexts"), keyTexts);
            IntroCutsceneBuilder.SetArray(so.FindProperty("hintLabelTexts"), labelTexts);
            so.ApplyModifiedPropertiesWithoutUndo();

            var campfireUi = root.GetComponentInChildren<CampfireUI>(true);
            if (campfireUi != null) DaoDunDogBuilder.SetReference(campfireUi, "photoMode", photoMode);
        }

        // ---------- 工具 ----------

        static Button MenuButton(string name, Transform parent, string label, Vector2 pos, Vector2 size)
        {
            var image = Img(name, parent, roundSprite, Color.white);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            Place(image.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = data.buttonColor;
            colors.highlightedColor = colors.selectedColor = data.buttonHighlightColor;
            colors.pressedColor = data.buttonHighlightColor * 0.8f;
            button.colors = colors;
            var text = Label("Label", image.transform, label, 34, FontStyle.Normal, data.textColor, TextAnchor.MiddleCenter);
            var rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return button;
        }

        static RectTransform Rect(string name, Transform parent, params System.Type[] components)
        {
            var types = new List<System.Type> { typeof(RectTransform) };
            types.AddRange(components);
            var go = new GameObject(name, types.ToArray());
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = Rect(name, parent, typeof(CanvasRenderer), typeof(Image));
            var image = rt.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(string name, Transform parent, string text, int size, FontStyle style, Color color, TextAnchor align)
        {
            var rt = Rect(name, parent, typeof(CanvasRenderer), typeof(Text));
            var t = rt.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }
    }
}
