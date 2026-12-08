using BossFight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// 場景裡固定不變的文字（按鈕名稱、頁面標題）：啟用時與換語言時把 key 的文字套到同物件的 Text 上。
    /// 程式執行時會改掉內容的 Text 不要掛（由那個介面自己查 GameText）。Builder 建介面時加上，Tools > Text > Attach Scene Labels 也會補。
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class LocalizedText : MonoBehaviour
    {
        [Tooltip("顯示的文字")]
        [SerializeField] LocText text;

        Text target;
        bool subscribed;

        public LocText Value => text;

        void Awake()
        {
            target = GetComponent<Text>();
        }

        void OnEnable()
        {
            Apply();
            if (!subscribed)
            {
                GameText.OnLanguageChanged += Apply;
                subscribed = true;
            }
        }

        void OnDisable()
        {
            if (!subscribed) return;
            GameText.OnLanguageChanged -= Apply;
            subscribed = false;
        }

        /// <summary>換成另一個 key（Builder 用）。</summary>
        public void Set(LocText value)
        {
            text = value;
            if (target == null) target = GetComponent<Text>();
            Apply();
        }

        void Apply()
        {
            if (text.IsEmpty) return;
            if (target == null) target = GetComponent<Text>();
            if (target != null) target.text = text;
        }
    }
}
