using BossFight.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// 營火拍照模式的介面（Dec 4）：只訂閱 PhotoMode 的事件。
    /// 坐在營火時右下角的「拍照模式」按鈕與按鍵圖示（PhotoMode/Enter 目前裝置的鍵：T、手把 View；滑鼠點按鈕也能進入），
    /// 拍照模式開著時左上角的按鍵說明（HubUIData.photoHints，依 InputHintDevice 換鍵鼠或手把的字；E／Y 藏起來；
    /// 相機移動停止時 needsCamera 的列變淡，R／A 那一列在啟用時改成 cameraOnLabel）。由 HubUIBuilder 建立。
    /// </summary>
    [DisallowMultipleComponent]
    public class PhotoModeUI : MonoBehaviour
    {
        [SerializeField] HubUIData data;
        [SerializeField] PhotoMode photoMode;
        [SerializeField] InputHintDevice hintDevice;
        [SerializeField] InputNameData inputNames;
        [Header("右下角的按鈕")]
        [SerializeField] CanvasGroup buttonGroup;
        [SerializeField] Button enterButton;
        [SerializeField] Text enterKeyText;
        [Header("左上角的按鍵說明")]
        [SerializeField] CanvasGroup hintsGroup;
        [SerializeField] Text[] hintKeyTexts;
        [SerializeField] Text[] hintLabelTexts;

        void Awake()
        {
            if (enterButton != null) enterButton.onClick.AddListener(() => { if (photoMode != null) photoMode.Enter(); });
            Show(buttonGroup, false);
            Show(hintsGroup, false);
        }

        void OnEnable()
        {
            if (photoMode != null)
            {
                photoMode.OnAvailableChanged += HandleAvailableChanged;
                photoMode.OnActiveChanged += HandleActiveChanged;
                photoMode.OnHintsVisibleChanged += HandleHintsChanged;
                photoMode.OnCameraEnabledChanged += HandleHintsChanged;
            }
            if (hintDevice != null) hintDevice.OnDeviceChanged += HandleDeviceChanged;
            Refresh();
        }

        void OnDisable()
        {
            if (photoMode != null)
            {
                photoMode.OnAvailableChanged -= HandleAvailableChanged;
                photoMode.OnActiveChanged -= HandleActiveChanged;
                photoMode.OnHintsVisibleChanged -= HandleHintsChanged;
                photoMode.OnCameraEnabledChanged -= HandleHintsChanged;
            }
            if (hintDevice != null) hintDevice.OnDeviceChanged -= HandleDeviceChanged;
        }

        void HandleAvailableChanged(bool _) => Refresh();
        void HandleActiveChanged(bool _) => Refresh();
        void HandleHintsChanged(bool _) => Refresh();

        void HandleDeviceChanged(bool _) => Refresh();

        void Refresh()
        {
            bool available = photoMode != null && photoMode.Available;
            bool active = photoMode != null && photoMode.Active;
            bool usingGamepad = hintDevice != null && hintDevice.UsingGamepad;
            Show(buttonGroup, available);
            Show(hintsGroup, active && photoMode.HintsVisible);
            if (enterKeyText != null) enterKeyText.text = BindingText.FirstDisplay("PhotoMode/Enter", BindingText.Group(usingGamepad), inputNames);
            if (data == null || data.photoHints == null) return;
            for (int i = 0; i < data.photoHints.Length; i++)
            {
                var hint = data.photoHints[i];
                if (hint == null) continue;
                bool cameraOn = photoMode != null && photoMode.CameraEnabled;
                float alpha = hint.needsCamera && !cameraOn ? data.photoHintDisabledAlpha : 1f;
                var key = hintKeyTexts != null && i < hintKeyTexts.Length ? hintKeyTexts[i] : null;
                var label = hintLabelTexts != null && i < hintLabelTexts.Length ? hintLabelTexts[i] : null;
                if (key != null)
                {
                    key.text = usingGamepad ? hint.gamepad : hint.keyboard;
                    SetAlpha(key, alpha);
                }
                if (label != null)
                {
                    label.text = cameraOn && !string.IsNullOrEmpty(hint.cameraOnLabel) ? hint.cameraOnLabel : hint.label;
                    SetAlpha(label, alpha);
                }
            }
        }

        static void SetAlpha(Text text, float alpha)
        {
            var c = text.color;
            c.a = alpha;
            text.color = c;
        }

        static void Show(CanvasGroup group, bool on)
        {
            if (group == null) return;
            group.alpha = on ? 1f : 0f;
            group.interactable = on;
            group.blocksRaycasts = on;
        }
    }
}
