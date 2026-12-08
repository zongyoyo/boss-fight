using System;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 遊戲文字的清單：每個語言一個資料夾（`Assets/Text/&lt;語言&gt;/*.json`），列出那個語言的所有 JSON。
    /// 由編輯器的 GameTextEditor 在 Assets/Text 有變動時自動重建（`Assets/Text/Resources/GameTextManifest.asset`），不要手動改。
    /// GameText 用 Resources.Load 讀它，所以不用場景引用。
    /// </summary>
    public class GameTextManifest : ScriptableObject
    {
        /// <summary>Resources.Load 的路徑（不含副檔名）。</summary>
        public const string ResourcePath = "GameTextManifest";

        [Serializable]
        public class Language
        {
            [Tooltip("語言代碼 = Assets/Text 底下的資料夾名稱，例如 zh_tw")]
            public string code;
            [Tooltip("這個語言的所有 JSON（檔名 = key 的第一段）")]
            public TextAsset[] files = new TextAsset[0];
        }

        [Tooltip("預設語言：找不到 key 時退回這個語言；編輯器的 Inspector 也顯示這個語言的文字")]
        public string defaultLanguage = "zh_tw";
        public Language[] languages = new Language[0];

        public Language Find(string code)
        {
            foreach (Language language in languages)
                if (language != null && language.code == code) return language;
            return null;
        }
    }
}
