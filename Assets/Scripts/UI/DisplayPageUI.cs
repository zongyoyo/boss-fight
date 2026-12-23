using System;
using System.Collections.Generic;
using BossFight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// ESC 選單「畫面與鏡頭」頁：視角靈敏度、鏡頭震動強度、上下反轉（存在 GameOptions），顯示模式與解析度。
    /// 顯示模式與解析度直接讀寫 Screen，打包版由 Unity 自己記住（PlayerPrefs 的 Screenmanager）；編輯器裡按了沒有作用。
    /// Screen 的改變下一幀才生效、也可能來自 Alt+Enter，所以兩顆按鈕的文字每幀比對 Screen，有變才重寫。
    /// </summary>
    [DisallowMultipleComponent]
    public class DisplayPageUI : MonoBehaviour
    {
        [SerializeField] PauseMenuData data;
        [SerializeField] GameOptions options;
        [SerializeField] Slider sensitivitySlider;
        [SerializeField] Text sensitivityValue;
        [SerializeField] Slider shakeSlider;
        [SerializeField] Text shakeValue;
        [SerializeField] Toggle invertToggle;
        [SerializeField] Button windowModeButton;
        [Tooltip("按一下換成下一個較小的解析度，最小的之後回到最大")]
        [SerializeField] Button resolutionButton;
        [SerializeField] Button backButton;

        public event Action OnBack;

        public Selectable FirstSelectable => sensitivitySlider;

        // 由大到小、不重複（同一個大小有好幾種更新率）
        readonly List<Vector2Int> sizes = new List<Vector2Int>();
        Text windowModeText, resolutionText;
        Vector2Int shownSize;
        bool shownFullScreen;

        void Awake()
        {
            windowModeText = windowModeButton.GetComponentInChildren<Text>(true);
            resolutionText = resolutionButton.GetComponentInChildren<Text>(true);
            sensitivitySlider.minValue = options.MinLookSensitivity;
            sensitivitySlider.maxValue = options.MaxLookSensitivity;
            Refresh();
            sensitivitySlider.onValueChanged.AddListener(options.SetLookSensitivity);
            shakeSlider.onValueChanged.AddListener(options.SetCameraShake);
            invertToggle.onValueChanged.AddListener(options.SetInvertLookY);
            windowModeButton.onClick.AddListener(ToggleWindowMode);
            resolutionButton.onClick.AddListener(NextResolution);
            backButton.onClick.AddListener(() => OnBack?.Invoke());
        }

        void OnEnable()
        {
            options.OnViewOptionsChanged += Refresh;
            Refresh();
            ShowScreen();
        }

        void OnDisable() => options.OnViewOptionsChanged -= Refresh;

        void Update()
        {
            if (shownFullScreen != Screen.fullScreen || shownSize != ScreenSize) ShowScreen();
        }

        void Refresh()
        {
            sensitivitySlider.SetValueWithoutNotify(options.LookSensitivity);
            sensitivityValue.text = Percent(options.LookSensitivity);
            shakeSlider.SetValueWithoutNotify(options.CameraShake);
            shakeValue.text = Percent(options.CameraShake);
            invertToggle.SetIsOnWithoutNotify(options.InvertLookY);
        }

        string Percent(float ratio) => string.Format(data.percentFormat, Mathf.RoundToInt(ratio * 100f));

        static Vector2Int ScreenSize => new Vector2Int(Screen.width, Screen.height);
        static Vector2Int NativeSize => new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);

        void ShowScreen()
        {
            shownFullScreen = Screen.fullScreen;
            shownSize = ScreenSize;
            windowModeText.text = string.Format(data.windowModeFormat, shownFullScreen ? data.fullScreenText : data.windowedText);
            resolutionText.text = string.Format(data.resolutionFormat, shownSize.x, shownSize.y);
        }

        // 全螢幕用螢幕原本的大小；換成視窗時如果跟螢幕一樣大，縮一級，標題列才不會跑到畫面外
        void ToggleWindowMode()
        {
            if (!Screen.fullScreen) Apply(NativeSize, true);
            else Apply(ScreenSize == NativeSize ? NextSmaller(ScreenSize) : ScreenSize, false);
        }

        void NextResolution() => Apply(NextSmaller(ScreenSize), Screen.fullScreen);

        static void Apply(Vector2Int size, bool fullScreen) =>
            Screen.SetResolution(size.x, size.y, fullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);

        // 比目前小的最大一個；已經是最小的就回到最大的
        Vector2Int NextSmaller(Vector2Int current)
        {
            sizes.Clear();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            if (sizes.Count == 0) return current;
            sizes.Sort((a, b) => Compare(b, a));
            foreach (var size in sizes)
                if (Compare(size, current) < 0) return size;
            return sizes[0];
        }

        static int Compare(Vector2Int a, Vector2Int b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
    }
}
