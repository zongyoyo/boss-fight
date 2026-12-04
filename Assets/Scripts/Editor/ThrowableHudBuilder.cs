using BossFight.Core;
using BossFight.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 投擲物的 HUD（Dec 4）：Tools > UI > Build Throwable HUD 在目前的場景（重新）建一個 ThrowableHud Canvas——
    /// 左下玩家 HUD 上方的圖示（冷卻遮罩與秒數）、按鍵、剩餘次數的小圓點與休息區的補滿倒數（ThrowableHudUI）。
    /// PlayerSpawnerBuilder.Wire 在有 PlayerSpawner、還沒有這個 Canvas 的場景會先呼叫 Ensure，所以 Boss 戰、序章、休息區重建後都會有；
    /// 接收玩家（IPlayerBinding）照樣由 Wire 收集。
    /// </summary>
    public static class ThrowableHudBuilder
    {
        public const string CanvasName = "ThrowableHud";
        const string InputNamesPath = "Assets/ScriptableObjects/UI/InputNameData.asset";
        // 版面（純視覺）：玩家 HUD 在 (48, 44)、420×130，這組放在它上方
        static readonly Vector2 PanelPosition = new Vector2(48f, 186f);
        const float IconSize = 72f;

        [MenuItem("Tools/UI/Build Throwable HUD")]
        public static void BuildFromMenu()
        {
            Build();
            PlayerSpawnerBuilder.Wire();
        }

        /// <summary>場景裡還沒有投擲物 HUD 時建立（PlayerSpawnerBuilder.Wire 呼叫；不會再呼叫 Wire）。</summary>
        public static void Ensure()
        {
            if (Object.FindAnyObjectByType<ThrowableHudUI>(FindObjectsInactive.Include) == null) Build();
        }

        /// <summary>重建目前場景的投擲物 HUD。</summary>
        public static ThrowableHudUI Build()
        {
            foreach (var old in Object.FindObjectsByType<ThrowableHudUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var canvasRoot = old.GetComponentInParent<Canvas>(true);
                Undo.DestroyObjectImmediate(canvasRoot != null ? canvasRoot.gameObject : old.gameObject);
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var root = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Undo.RegisterCreatedObjectUndo(root, "Build Throwable HUD");
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // 跟戰鬥 UI 同一層；演出字卡（10）、ESC 選單（200）蓋在上面
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var host = Node("Hud", root.transform);
            Stretch(host);
            var panel = Node("Panel", host);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = PanelPosition;
            panel.sizeDelta = new Vector2(260f, IconSize);

            var frame = Img("Frame", panel, round, new Color(0f, 0f, 0f, 0.6f));
            frame.type = Image.Type.Sliced;
            Place(frame.rectTransform, Vector2.zero, Vector2.zero, new Vector2(IconSize, IconSize));
            var icon = Img("Icon", frame.transform, null, Color.white);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, 6f);
            var mask = Img("Cooldown", frame.transform, knob, new Color(0f, 0f, 0f, 0.65f));
            mask.type = Image.Type.Filled;
            mask.fillMethod = Image.FillMethod.Radial360;
            mask.fillOrigin = (int)Image.Origin360.Top;
            mask.fillClockwise = false;
            mask.fillAmount = 0f;
            Stretch(mask.rectTransform, 2f);
            var cooldownText = Label("Seconds", frame.transform, font, "", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(cooldownText.rectTransform, 0f);

            var key = Img("Key", panel, round, new Color(0f, 0f, 0f, 0.75f));
            key.type = Image.Type.Sliced;
            Place(key.rectTransform, new Vector2(IconSize - 18f, -8f), new Vector2(0f, 0f), new Vector2(40f, 30f));
            var keyText = Label("Text", key.transform, font, "Q", 20, Color.white, TextAnchor.MiddleCenter);
            Stretch(keyText.rectTransform, 0f);

            var charges = Node("Charges", panel); // 只放圓點：ThrowableHudUI 依次數上限複製
            charges.anchorMin = charges.anchorMax = charges.pivot = Vector2.zero;
            charges.anchoredPosition = new Vector2(IconSize + 34f, IconSize * 0.5f + 4f);
            charges.sizeDelta = new Vector2(120f, 20f);
            var pip = Img("Charge", charges, knob, new Color(1f, 0.82f, 0.35f, 1f));
            Place(pip.rectTransform, Vector2.zero, new Vector2(0f, 0.5f), new Vector2(16f, 16f));

            var refill = Label("Refill", panel, font, "", 18, new Color(0.85f, 0.9f, 1f), TextAnchor.MiddleLeft);
            Place(refill.rectTransform, new Vector2(IconSize + 30f, 6f), Vector2.zero, new Vector2(160f, 24f));

            var options = Object.FindAnyObjectByType<GameOptions>(FindObjectsInactive.Include);
            var hintDevice = options != null ? DaoDunDogBuilder.GetOrAdd<InputHintDevice>(options.gameObject) : null;

            var ui = host.gameObject.AddComponent<ThrowableHudUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("cooldownMask").objectReferenceValue = mask;
            so.FindProperty("cooldownText").objectReferenceValue = cooldownText;
            so.FindProperty("keyText").objectReferenceValue = keyText;
            so.FindProperty("refillText").objectReferenceValue = refill;
            so.FindProperty("chargeTemplate").objectReferenceValue = pip;
            so.FindProperty("inputNames").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputNameData>(InputNamesPath);
            so.FindProperty("hintDevice").objectReferenceValue = hintDevice;
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false); // 裝了投擲物、輸入沒鎖住時才出現
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            return ui;
        }

        static RectTransform Node(string name, Transform parent, params System.Type[] components)
        {
            var types = new System.Collections.Generic.List<System.Type> { typeof(RectTransform) };
            types.AddRange(components);
            var go = new GameObject(name, types.ToArray());
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = Node(name, parent, typeof(CanvasRenderer), typeof(Image));
            var image = rt.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(string name, Transform parent, Font font, string text, int size, Color color, TextAnchor align)
        {
            var rt = Node(name, parent, typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var t = rt.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var outline = rt.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        // 左下錨點：pos 是左下角的位置；pivot 另外指定
        static void Place(RectTransform rt, Vector2 pos, Vector2 pivot, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
