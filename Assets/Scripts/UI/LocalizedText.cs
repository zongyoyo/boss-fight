using BossFight.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// 場景裡固定不變的文字（按鈕名稱、頁面標題）：啟用時與換語言時把 key 的文字套到同物件的 Text 上。
    /// 只在字還沒被程式改過時才換：掛上時記下 Text 原本的字（authored），執行時內容不是它（也不是上一次套用的字）就不動，
    /// 所以介面程式自己寫的字（清單列、說明、數值）不會被蓋掉。
    /// 場景存檔時 SceneTextLinker 自動掛上（內容剛好等於某個 key 的文字、沒有被程式欄位直接引用的 Text），也可以手動掛。
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class LocalizedText : MonoBehaviour
    {
        [Tooltip("顯示的文字")]
        [SerializeField] LocText text;
        [Tooltip("掛上時 Text 的內容；執行時內容還是這個才換成 key 的文字（被程式改過就不動）")]
        [SerializeField] string authored;

        Text target;
        string applied;
        bool hasApplied;
        bool subscribed;

        public LocText Value => text;
        public string Authored => authored;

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

        /// <summary>設定 key，並把目前 Text 的內容記成 authored（編輯器工具用）。</summary>
        public void Set(LocText value)
        {
            text = value;
            if (target == null) target = GetComponent<Text>();
            authored = target != null ? target.text : string.Empty;
        }

        void Apply()
        {
            if (text.IsEmpty) return;
            if (target == null) target = GetComponent<Text>();
            if (target == null) return;
            string current = target.text;
            bool untouched = hasApplied ? current == applied : current == authored;
            if (!untouched) return;
            applied = text.Text;
            hasApplied = true;
            target.text = applied;
        }
    }
}
