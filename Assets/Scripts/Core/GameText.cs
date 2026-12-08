using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 遊戲文字庫（第三個 static 例外，使用者決定）：所有顯示給玩家與開發者看的文字都在 `Assets/Text/&lt;語言&gt;/*.json`，
    /// 這裡用 key 查字。只放從 JSON 讀進來的字串，不放元件引用；第一次用到時載入，進 Play 模式時清空。
    /// key 的第一段是檔名（`ui_hub.blacksmith.title` 在 `ui_hub.json`）。找不到時先退回預設語言，還是沒有就顯示 `[key]` 並警告一次。
    /// 資料資產的文字欄位用 LocText（只存 key），場景裡的固定文字用 UI 的 LocalizedText，程式裡的文字用 Get／Format。
    /// </summary>
    public static class GameText
    {
        /// <summary>沒有清單時用的預設語言。</summary>
        public const string FallbackLanguage = "zh_tw";

        static Dictionary<string, string> table;
        static Dictionary<string, string> fallback;
        static readonly HashSet<string> warned = new HashSet<string>();
        static string language;
        static string defaultLanguage = FallbackLanguage;

        /// <summary>換語言或重新讀 JSON 之後送出（LocalizedText 與會自己顯示文字的介面訂閱）。</summary>
        public static event Action OnLanguageChanged;

        /// <summary>目前的語言代碼。</summary>
        public static string Language
        {
            get { EnsureLoaded(); return language; }
        }

        /// <summary>預設語言代碼（清單的 defaultLanguage）。</summary>
        public static string DefaultLanguage
        {
            get { EnsureLoaded(); return defaultLanguage; }
        }

        /// <summary>key 對應的文字；key 空的回傳空字串。</summary>
        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            EnsureLoaded();
            if (table.TryGetValue(key, out string text)) return text;
            if (fallback != null && fallback.TryGetValue(key, out text)) return text;
            if (warned.Add(key)) Debug.LogWarning($"[GameText] 找不到 key：{key}（語言 {language}）");
            return "[" + key + "]";
        }

        /// <summary>key 的文字當作格式字串套值（string.Format）；格式錯誤時回傳原文並警告。</summary>
        public static string Format(string key, params object[] args)
        {
            string format = Get(key);
            if (args == null || args.Length == 0) return format;
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException)
            {
                if (warned.Add("format:" + key)) Debug.LogWarning($"[GameText] 格式錯誤：{key} = \"{format}\"");
                return format;
            }
        }

        /// <summary>有沒有這個 key（目前語言或預設語言）。</summary>
        public static bool Has(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            EnsureLoaded();
            return table.ContainsKey(key) || (fallback != null && fallback.ContainsKey(key));
        }

        /// <summary>只查目前語言，不退回、不警告。</summary>
        public static bool TryGet(string key, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key)) return false;
            EnsureLoaded();
            return table.TryGetValue(key, out text);
        }

        /// <summary>換語言（清單裡沒有的語言照樣換，查不到的字退回預設語言）。</summary>
        public static void SetLanguage(string code)
        {
            if (string.IsNullOrEmpty(code)) return;
            EnsureLoaded();
            if (code == language) return;
            Load(code);
            OnLanguageChanged?.Invoke();
        }

        /// <summary>重新讀 JSON（編輯器在 Assets/Text 有變動時呼叫）。</summary>
        public static void Reload()
        {
            string current = language;
            table = null;
            fallback = null;
            Load(current);
            OnLanguageChanged?.Invoke();
        }

        static void EnsureLoaded()
        {
            if (table == null) Load(language);
        }

        static void Load(string code)
        {
            warned.Clear();
            GameTextManifest manifest = Resources.Load<GameTextManifest>(GameTextManifest.ResourcePath);
            defaultLanguage = manifest != null && !string.IsNullOrEmpty(manifest.defaultLanguage) ? manifest.defaultLanguage : FallbackLanguage;
            language = string.IsNullOrEmpty(code) ? defaultLanguage : code;
            if (manifest == null) Debug.LogWarning($"[GameText] 找不到 Resources/{GameTextManifest.ResourcePath}（在 Assets/Text 底下）");
            table = Read(manifest, language);
            fallback = language == defaultLanguage ? null : Read(manifest, defaultLanguage);
        }

        static Dictionary<string, string> Read(GameTextManifest manifest, string code)
        {
            var result = new Dictionary<string, string>();
            GameTextManifest.Language entry = manifest != null ? manifest.Find(code) : null;
            if (entry == null) return result;
            foreach (TextAsset file in entry.files)
            {
                if (file == null) continue;
                Dictionary<string, string> values;
                try
                {
                    values = JsonConvert.DeserializeObject<Dictionary<string, string>>(file.text);
                }
                catch (JsonException e)
                {
                    Debug.LogError($"[GameText] {code}/{file.name}.json 讀取失敗：{e.Message}");
                    continue;
                }
                if (values == null) continue;
                foreach (KeyValuePair<string, string> pair in values)
                {
                    if (result.ContainsKey(pair.Key)) Debug.LogWarning($"[GameText] key 重複：{pair.Key}（{code}/{file.name}.json）");
                    result[pair.Key] = pair.Value ?? string.Empty;
                }
            }
            return result;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            table = null;
            fallback = null;
            language = null;
            warned.Clear();
            OnLanguageChanged = null;
        }
    }
}
