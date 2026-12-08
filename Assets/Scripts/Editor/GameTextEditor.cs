using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BossFight.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 遊戲文字（`Assets/Text/&lt;語言&gt;/*.json`）的編輯器工具：
    /// 讀寫 JSON（保留原本的順序、新的 key 加在最後、中文不跳脫）、Assets/Text 有變動時重建清單 `Assets/Text/Resources/GameTextManifest.asset` 並重新讀字、
    /// 給 Builder 用的 Ensure（沒有這個 key 才寫入）、Tools > Text > Validate 與打包前的檢查（有錯就停止打包）。
    /// key 的第一段是檔名：`ui_hub.blacksmith.title` 寫在 `ui_hub.json`。
    /// </summary>
    public static class GameTextEditor
    {
        public const string Root = "Assets/Text";
        public const string ManifestPath = Root + "/Resources/GameTextManifest.asset";

        static readonly Regex KeyPattern = new Regex(@"^[a-z0-9_]+(\.[a-z0-9_]+)+$");
        static readonly Regex PlaceholderPattern = new Regex(@"(?<!\{)\{(\d+)(?:[,:][^}]*)?\}");

        // 編輯器裡的 JSON 快取（檔案路徑 → 內容），寫檔或匯入時清掉。
        static readonly Dictionary<string, JObject> cache = new Dictionary<string, JObject>();

        public static string DefaultLanguage
        {
            get
            {
                GameTextManifest manifest = AssetDatabase.LoadAssetAtPath<GameTextManifest>(ManifestPath);
                return manifest != null && !string.IsNullOrEmpty(manifest.defaultLanguage) ? manifest.defaultLanguage : GameText.FallbackLanguage;
            }
        }

        /// <summary>key 合不合規則（小寫英數與底線，至少兩段）。</summary>
        public static bool IsValidKey(string key) => !string.IsNullOrEmpty(key) && KeyPattern.IsMatch(key);

        /// <summary>key 的檔名（第一段）。</summary>
        public static string FileOf(string key)
        {
            int dot = key.IndexOf('.');
            return dot > 0 ? key.Substring(0, dot) : key;
        }

        public static string FilePath(string language, string file) => $"{Root}/{language}/{file}.json";

        /// <summary>讀某個語言裡 key 的文字；沒有時回傳 null。</summary>
        public static string GetText(string key, string language = null)
        {
            if (string.IsNullOrEmpty(key)) return null;
            JObject json = Load(FilePath(language ?? DefaultLanguage, FileOf(key)));
            return json != null && json.TryGetValue(key, out JToken token) ? (string)token : null;
        }

        /// <summary>寫入（或改）一個 key 的文字並匯入。</summary>
        public static void SetText(string key, string text, string language = null)
        {
            if (!IsValidKey(key)) throw new ArgumentException($"key 不合規則：{key}");
            string path = FilePath(language ?? DefaultLanguage, FileOf(key));
            JObject json = Load(path) ?? new JObject();
            if (json.TryGetValue(key, out JToken old) && (string)old == text) return;
            json[key] = text ?? string.Empty;
            Save(path, json);
        }

        /// <summary>
        /// Builder 用：key 還沒有文字時寫入 text（已經有就不動，資產調過的字不會被蓋掉），回傳 LocText；text 是空的回傳空的 LocText。
        /// 一次寫很多個時包在 BeginBatch／EndBatch 之間，最後才寫檔。
        /// </summary>
        public static LocText Ensure(string key, string text)
        {
            if (!IsValidKey(key)) throw new ArgumentException($"key 不合規則：{key}");
            if (string.IsNullOrEmpty(text)) return default; // 空字串不建 key（欄位留空 = 不顯示）
            if (GetText(key) == null)
            {
                string path = FilePath(DefaultLanguage, FileOf(key));
                JObject json = Load(path) ?? new JObject();
                json[key] = text ?? string.Empty;
                if (batchDepth > 0)
                {
                    cache[path] = json;
                    dirty.Add(path);
                }
                else Save(path, json);
            }
            return new LocText(key);
        }

        /// <summary>Boss 類資產（招式、階段）的 key 從這個資料夾往下算路徑。</summary>
        public const string BossAssetRoot = "Assets/ScriptableObjects/Boss";

        static string creatingAssetPath;

        /// <summary>
        /// Builder 建立新資產時把 init 包起來：資產還沒存檔、沒有路徑，init 裡的 EnsureForAsset 就用這個路徑算 key。
        /// </summary>
        public static void CreatingAsset(string path, Action init)
        {
            string previous = creatingAssetPath;
            creatingAssetPath = path;
            try { init(); }
            finally { creatingAssetPath = previous; }
        }

        /// <summary>
        /// 依資產路徑算 key 再 Ensure：key = 檔名.相對 root 的路徑（每段 snake_case）.field，
        /// 例如 Boss/Moves/Phase1/PawSwipe.asset 的 display_name = boss.moves.phase1.paw_swipe.display_name（跟搬移時匯出的一致）。
        /// </summary>
        public static LocText EnsureForAsset(UnityEngine.Object asset, string file, string root, string field, string text)
        {
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            if (string.IsNullOrEmpty(path)) path = creatingAssetPath;
            string owner;
            if (string.IsNullOrEmpty(path)) owner = asset != null ? asset.name : "unnamed";
            else
            {
                owner = path.StartsWith(root + "/") ? path.Substring(root.Length + 1) : System.IO.Path.GetFileName(path);
                int dot = owner.LastIndexOf('.');
                if (dot > 0) owner = owner.Substring(0, dot);
            }
            string ownerKey = string.Join(".", owner.Split('/').Select(LocTextDrawer.Snake));
            return Ensure($"{file}.{ownerKey}.{field}", text);
        }

        /// <summary>Boss 招式、階段的顯示名稱（boss.＜路徑＞.display_name）。</summary>
        public static LocText BossName(UnityEngine.Object asset, string text) =>
            EnsureForAsset(asset, "boss", BossAssetRoot, "display_name", text);

        static int batchDepth;
        static readonly HashSet<string> dirty = new HashSet<string>();

        public static void BeginBatch() => batchDepth++;

        public static void EndBatch()
        {
            if (batchDepth == 0) return;
            if (--batchDepth > 0) return;
            foreach (string path in dirty.ToList())
                if (cache.TryGetValue(path, out JObject json)) Save(path, json);
            dirty.Clear();
        }

        /// <summary>某個語言所有檔案的 key → 文字（照檔案、再照檔內順序）。</summary>
        public static Dictionary<string, (string file, string text)> ReadAll(string language)
        {
            var result = new Dictionary<string, (string, string)>();
            string folder = $"{Root}/{language}";
            if (!Directory.Exists(folder)) return result;
            foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string assetPath = path.Replace('\\', '/');
                JObject json = Load(assetPath);
                if (json == null) continue;
                string file = Path.GetFileNameWithoutExtension(assetPath);
                foreach (JProperty property in json.Properties())
                    result[property.Name] = (file, (string)property.Value);
            }
            return result;
        }

        public static IEnumerable<string> Languages()
        {
            if (!Directory.Exists(Root)) yield break;
            foreach (string folder in Directory.GetDirectories(Root).OrderBy(p => p, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(folder);
                if (name == "Resources") continue;
                yield return name;
            }
        }

        static JObject Load(string path)
        {
            if (cache.TryGetValue(path, out JObject cached)) return cached;
            if (!File.Exists(path)) return null;
            try
            {
                using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path, Encoding.UTF8))) { DateParseHandling = DateParseHandling.None })
                {
                    JObject json = JObject.Load(reader);
                    cache[path] = json;
                    return json;
                }
            }
            catch (JsonException e)
            {
                Debug.LogError($"[GameText] {path} 讀取失敗：{e.Message}");
                return null;
            }
        }

        static void Save(string path, JObject json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var builder = new StringBuilder();
            using (var writer = new JsonTextWriter(new StringWriter(builder)) { Formatting = Formatting.Indented, Indentation = 2 })
                json.WriteTo(writer);
            File.WriteAllText(path, builder.ToString().Replace("\r\n", "\n") + "\n", new UTF8Encoding(false));
            cache[path] = json;
            AssetDatabase.ImportAsset(path);
        }

        /// <summary>清掉快取（JSON 在外面被改過時）。</summary>
        public static void ClearCache() => cache.Clear();

        /// <summary>照 Assets/Text 底下的資料夾重建清單（每個資料夾一個語言），再讓 GameText 重新讀。</summary>
        [MenuItem("Tools/Text/Reload")]
        public static void RebuildManifest()
        {
            ClearCache();
            Directory.CreateDirectory(Path.GetDirectoryName(ManifestPath));
            GameTextManifest manifest = AssetDatabase.LoadAssetAtPath<GameTextManifest>(ManifestPath);
            if (manifest == null)
            {
                manifest = ScriptableObject.CreateInstance<GameTextManifest>();
                AssetDatabase.CreateAsset(manifest, ManifestPath);
            }
            var languages = new List<GameTextManifest.Language>();
            foreach (string code in Languages())
            {
                var files = Directory.GetFiles($"{Root}/{code}", "*.json")
                    .OrderBy(p => p, StringComparer.Ordinal)
                    .Select(p => AssetDatabase.LoadAssetAtPath<TextAsset>(p.Replace('\\', '/')))
                    .Where(a => a != null)
                    .ToArray();
                languages.Add(new GameTextManifest.Language { code = code, files = files });
            }
            bool changed = manifest.languages == null || manifest.languages.Length != languages.Count;
            for (int i = 0; !changed && i < languages.Count; i++)
                changed = manifest.languages[i].code != languages[i].code || !manifest.languages[i].files.SequenceEqual(languages[i].files);
            if (changed)
            {
                manifest.languages = languages.ToArray();
                EditorUtility.SetDirty(manifest);
                AssetDatabase.SaveAssetIfDirty(manifest);
            }
            GameText.Reload();
        }

        /// <summary>Assets/Text 有 JSON 新增、刪除、搬移或修改時，下一幀重建清單並重新讀字。</summary>
        class Postprocessor : AssetPostprocessor
        {
            static bool scheduled;

            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                bool Touches(string path) => path.StartsWith(Root + "/", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                if (!imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(Touches)) return;
                foreach (string path in imported.Concat(deleted).Concat(movedFrom))
                    if (Touches(path) && !dirty.Contains(path)) cache.Remove(path);
                if (scheduled) return;
                scheduled = true;
                EditorApplication.delayCall += () =>
                {
                    scheduled = false;
                    RebuildManifest();
                };
            }
        }

        // ───────────── 檢查 ─────────────

        [MenuItem("Tools/Text/Validate")]
        static void ValidateFromMenu() => Validate(true);

        class BuildCheck : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;

            public void OnPreprocessBuild(BuildReport report)
            {
                RebuildManifest();
                List<string> errors = Validate(true);
                if (errors.Count > 0) throw new BuildFailedException($"[GameText] 有 {errors.Count} 個錯誤，停止打包（Console 有清單）。");
            }
        }

        static readonly Regex SerializedKeyPattern = new Regex(@"^\s*(?:- )?key: ([A-Za-z0-9_.]+)\s*$", RegexOptions.Multiline);
        static readonly Regex CodeKeyPattern = new Regex("\"([a-z0-9_]+(?:\\.[a-z0-9_]+)+)\"");

        /// <summary>
        /// 檢查並回傳錯誤：JSON 讀不了、key 不合規則或不在自己的檔案、同一個 key 在兩個檔案、
        /// 資產／場景／prefab 的 LocText 與程式裡寫的 key 在預設語言裡找不到、其他語言的 {n} 跟預設語言不同。
        /// 沒被用到的 key 與其他語言缺的 key 只警告。
        /// </summary>
        public static List<string> Validate(bool log)
        {
            ClearCache();
            var errors = new List<string>();
            var warnings = new List<string>();
            void Error(string text) { errors.Add(text); if (log) Debug.LogError("[GameText] " + text); }
            void Warn(string text) { warnings.Add(text); if (log) Debug.LogWarning("[GameText] " + text); }

            string defaultLanguage = DefaultLanguage;
            var tables = new Dictionary<string, Dictionary<string, (string file, string text)>>();
            foreach (string language in Languages())
            {
                var table = new Dictionary<string, (string, string)>();
                foreach (string path in Directory.GetFiles($"{Root}/{language}", "*.json"))
                {
                    string assetPath = path.Replace('\\', '/');
                    string file = Path.GetFileNameWithoutExtension(assetPath);
                    JObject json;
                    try { json = JObject.Parse(File.ReadAllText(assetPath, Encoding.UTF8)); }
                    catch (JsonException e) { Error($"{assetPath} 讀取失敗：{e.Message}"); continue; }
                    foreach (JProperty property in json.Properties())
                    {
                        string key = property.Name;
                        if (property.Value.Type != JTokenType.String) Error($"{assetPath}：{key} 的值不是字串");
                        if (!IsValidKey(key)) Error($"{assetPath}：key 不合規則「{key}」（小寫英數與底線，用 . 分段）");
                        else if (FileOf(key) != file) Error($"{assetPath}：{key} 應該放在 {FileOf(key)}.json");
                        if (table.TryGetValue(key, out var other)) Error($"{language}：{key} 同時在 {other.Item1}.json 與 {file}.json");
                        table[key] = (file, property.Value.Type == JTokenType.String ? (string)property.Value : string.Empty);
                    }
                }
                tables[language] = table;
            }
            if (!tables.TryGetValue(defaultLanguage, out var main))
            {
                Error($"沒有預設語言的資料夾 {Root}/{defaultLanguage}");
                return errors;
            }
            var files = new HashSet<string>(main.Values.Select(v => v.file));

            // 用到的 key：資產、場景、prefab 裡序列化的 LocText（`key: ...`）與程式裡寫的字串。
            var used = new Dictionary<string, string>();
            foreach (string path in Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".asset" && ext != ".unity" && ext != ".prefab" && ext != ".cs") continue;
                string assetPath = path.Replace('\\', '/');
                if (assetPath.StartsWith(Root + "/", StringComparison.Ordinal)) continue;
                string content = File.ReadAllText(path);
                if (ext == ".cs")
                {
                    // 編輯器工具不查：Builder 的 key 由 Ensure 寫入，程式裡也有拼 key 用的前綴（quest.spin_the_cat.offer_lines.N）
                    if (assetPath.Contains("/Editor/")) continue;
                    foreach (Match m in CodeKeyPattern.Matches(content))
                        if (files.Contains(FileOf(m.Groups[1].Value)) && !used.ContainsKey(m.Groups[1].Value)) used[m.Groups[1].Value] = assetPath;
                }
                else
                {
                    if (!content.Contains("key: ")) continue;
                    foreach (Match m in SerializedKeyPattern.Matches(content))
                        if (files.Contains(FileOf(m.Groups[1].Value)) && !used.ContainsKey(m.Groups[1].Value)) used[m.Groups[1].Value] = assetPath;
                }
            }
            foreach (var pair in used)
                if (!main.ContainsKey(pair.Key)) Error($"{pair.Value} 用到的 key「{pair.Key}」在 {defaultLanguage} 裡找不到");
            foreach (var pair in main)
                if (!used.ContainsKey(pair.Key)) Warn($"{defaultLanguage}/{pair.Value.file}.json：{pair.Key} 沒有被用到");

            foreach (var language in tables)
            {
                if (language.Key == defaultLanguage) continue;
                int missing = 0;
                foreach (var pair in main)
                {
                    if (!language.Value.TryGetValue(pair.Key, out var translated)) { missing++; continue; }
                    string a = string.Join(",", Placeholders(pair.Value.text));
                    string b = string.Join(",", Placeholders(translated.text));
                    if (a != b) Error($"{language.Key}：{pair.Key} 的 {{n}} 是 [{b}]，{defaultLanguage} 是 [{a}]");
                }
                if (missing > 0) Warn($"{language.Key} 缺 {missing} 個 key（會退回 {defaultLanguage}）");
            }

            if (log && errors.Count == 0) Debug.Log($"[GameText] 檢查通過：{main.Count} 個 key、{files.Count} 個檔案、用到 {used.Count} 個（警告 {warnings.Count} 個）");
            return errors;
        }

        static IEnumerable<int> Placeholders(string text) =>
            PlaceholderPattern.Matches(text ?? string.Empty).Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).Distinct().OrderBy(i => i);
    }
}
