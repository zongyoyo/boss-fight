using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BossFight.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 音效對照表的編輯器工具（Dec 9）：
    /// - 讀寫 `Assets/Audio/Resources/SoundTable.asset`；Builder 用 `Ensure`（那一列已經有檔案就不動）登記一列、用 `Synth` 寫合成的佔位音。
    /// - 檔案位置照 ID：`Assets/Audio/&lt;分類&gt;/&lt;系統&gt;/&lt;其餘&gt;.wav`（sfx.player.swing 的 3 個變化版是 `Sfx/Player/swing_1..3.wav`）。
    ///   `Synth` 只在檔案不存在，或引用這個檔案的列全都還是「佔位」時才寫，換成正式音效（取消勾選佔位）後重跑 Builder 不會蓋掉。
    /// - Tools > Audio > Validate（打包前也會跑）：ID 格式、重複、用到但表裡沒有的 ID = 錯誤；沒有檔案的列、沒被用到的列、Assets/Audio 裡不在表上的音檔 = 警告。
    /// - 試聽（`Preview`）：編輯模式用一個隱藏的 AudioSource 播。
    /// </summary>
    public static class SoundTableEditor
    {
        public const string AudioRoot = "Assets/Audio";
        public const string TablePath = AudioRoot + "/Resources/SoundTable.asset";

        static readonly Regex IdPattern = new Regex(@"^(music|sfx|amb|ui)(\.[a-z0-9_]+){2,}$");
        static readonly Regex SerializedIdPattern = new Regex(@"^\s*(?:- )?id: ((?:music|sfx|amb|ui)\.[a-z0-9_.]+)\s*$", RegexOptions.Multiline);
        static readonly Regex CodeIdPattern = new Regex("\"((?:music|sfx|amb|ui)(?:\\.[a-z0-9_]+){2,})\"");
        static readonly string[] AudioExtensions = { ".wav", ".ogg", ".mp3", ".aif", ".aiff", ".flac" };

        /// <summary>ID 合規則：小寫英數與底線、用 . 分段、至少三段（分類.系統.名稱），第一段是 music／sfx／amb／ui。</summary>
        public static bool IsValidId(string id) => !string.IsNullOrEmpty(id) && IdPattern.IsMatch(id);

        // ---------- 讀寫表 ----------

        /// <summary>對照表資產；不存在時建立。</summary>
        public static SoundTable Table
        {
            get
            {
                var table = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
                if (table != null) return table;
                DaoDunDogBuilder.EnsureFolder(Path.GetDirectoryName(TablePath).Replace('\\', '/'));
                table = ScriptableObject.CreateInstance<SoundTable>();
                AssetDatabase.CreateAsset(table, TablePath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Sound] 已建立 {TablePath}");
                return table;
            }
        }

        /// <summary>依 ID 找一列（不警告）；找不到回傳 null。</summary>
        public static SoundEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
            return table != null ? table.Entries.FirstOrDefault(e => e != null && e.id == id) : null;
        }

        /// <summary>
        /// Builder 登記一列：表裡沒有時用給的檔案與音量新增（init 可以再改其他欄位）；已經有、但沒有檔案時只補檔案；已經有檔案就不動（資產調過的不會被蓋掉）。
        /// 回傳這個 ID 的 SoundId。
        /// </summary>
        public static SoundId Ensure(string id, AudioClip[] clips, float volume = 1f, Action<SoundEntry> init = null)
        {
            if (!IsValidId(id)) throw new ArgumentException($"[Sound] 音效 ID 不合規則：{id}");
            var table = Table;
            var entries = table.EditorEntries;
            var entry = entries.FirstOrDefault(e => e != null && e.id == id);
            clips = clips?.Where(c => c != null).ToArray() ?? new AudioClip[0];
            if (entry == null)
            {
                entry = new SoundEntry { id = id, clips = clips, volume = volume };
                init?.Invoke(entry);
                entries.Add(entry);
                EditorUtility.SetDirty(table);
            }
            else if (!entry.HasClip && clips.Length > 0)
            {
                entry.clips = clips;
                EditorUtility.SetDirty(table);
            }
            return new SoundId(id);
        }

        public static SoundId Ensure(string id, AudioClip clip, float volume = 1f, Action<SoundEntry> init = null) =>
            Ensure(id, clip != null ? new[] { clip } : null, volume, init);

        /// <summary>把元件或資產上的 SoundId 欄位設成 id（field 是欄位名稱，可以是 a.b 的巢狀路徑）。</summary>
        public static void SetSound(UnityEngine.Object target, string field, string id)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field + ".id");
            if (prop == null) throw new ArgumentException($"[Sound] {target.GetType().Name} 沒有 SoundId 欄位 {field}");
            prop.stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>改表之後存檔（Builder 結束時呼叫；Ensure 只標 dirty）。</summary>
        public static void Save()
        {
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
            if (table == null) return;
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssetIfDirty(table);
        }

        // ---------- 檔案 ----------

        /// <summary>ID 對應的預設檔案路徑（count &gt; 1 時加 _1.._n）。</summary>
        public static string DefaultPath(string id, int variant = 0, int count = 1)
        {
            var parts = id.Split('.');
            string folder = CategoryFolder(parts[0]);
            string system = Pascal(parts[1]);
            string name = string.Join("_", parts.Skip(2));
            if (count > 1) name += "_" + (variant + 1);
            return $"{AudioRoot}/{folder}/{system}/{name}.wav";
        }

        public static string CategoryFolder(string category)
        {
            switch (category)
            {
                case "music": return "Music";
                case "amb": return "Ambient";
                case "ui": return "Ui";
                default: return "Sfx";
            }
        }

        static string Pascal(string snake) =>
            string.Concat(snake.Split('_').Where(s => s.Length > 0).Select(s => char.ToUpperInvariant(s[0]) + s.Substring(1)));

        /// <summary>
        /// 寫一個合成的佔位音（單聲道 16-bit PCM WAV）並回傳 AudioClip。路徑：這個 ID 那一列已經有第 variant 個檔案就用它的路徑，否則用 DefaultPath。
        /// 只在檔案不存在，或 overwrite 而且引用這個檔案的列全都還是佔位時才寫（正式音效不會被蓋掉）。
        /// </summary>
        public static AudioClip Synth(string id, float[] samples, int rate, int variant = 0, int count = 1, bool overwrite = true) =>
            Synth(id, () => samples, rate, variant, count, overwrite);

        /// <summary>同上；make 只在真的要寫檔時才呼叫（合成比較花時間的用這個）。</summary>
        public static AudioClip Synth(string id, Func<float[]> make, int rate, int variant = 0, int count = 1, bool overwrite = true)
        {
            string path = DefaultPath(id, variant, count);
            var entry = Get(id);
            if (entry != null && entry.clips != null && variant < entry.clips.Length && entry.clips[variant] != null)
                path = AssetDatabase.GetAssetPath(entry.clips[variant]);
            bool exists = File.Exists(path);
            if (!exists || (overwrite && OnlyPlaceholdersUse(path)))
            {
                DaoDunDogBuilder.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                WriteWav(path, make(), rate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            else if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        /// <summary>引用這個檔案的列全都是佔位（或沒有列引用它）。</summary>
        public static bool OnlyPlaceholdersUse(string path)
        {
            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
            if (table == null) return true;
            foreach (var e in table.Entries)
            {
                if (e == null || e.placeholder || e.clips == null) continue;
                if (e.clips.Any(c => c != null && AssetDatabase.GetAssetPath(c) == path)) return false;
            }
            return true;
        }

        public static void WriteWav(string path, float[] samples, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int dataBytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);      // PCM
                w.Write((short)1);      // 單聲道
                w.Write(rate);
                w.Write(rate * 2);      // byte rate
                w.Write((short)2);      // block align
                w.Write((short)16);     // bits
                w.Write(new[] { 'd', 'a', 't', 'a' });
                w.Write(dataBytes);
                foreach (float v in samples) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * short.MaxValue));
            }
        }

        // ---------- 試聽 ----------

        static AudioSource previewSource;

        /// <summary>試聽一列（隨機挑一個檔案，照音量與音高）。</summary>
        public static void Preview(SoundEntry entry)
        {
            var clip = entry?.PickClip();
            if (clip == null) return;
            if (previewSource == null)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags("SoundPreview", HideFlags.HideAndDontSave, typeof(AudioSource));
                previewSource = go.GetComponent<AudioSource>();
                previewSource.playOnAwake = false;
                previewSource.spatialBlend = 0f;
            }
            previewSource.Stop();
            previewSource.clip = clip;
            previewSource.volume = entry.volume;
            previewSource.pitch = entry.PickPitch();
            previewSource.Play();
        }

        public static void Preview(string id) => Preview(Get(id));

        public static void StopPreview()
        {
            if (previewSource != null) previewSource.Stop();
        }

        // ---------- 誰在用 ----------

        /// <summary>
        /// 用到的 ID → 用到它的資產路徑：資產、場景、prefab、Timeline 裡序列化的 SoundId（`id: sfx.…`），以及執行期程式裡寫的 ID 字串（預設值）。
        /// 編輯器工具（Scripts/Editor）不算。
        /// </summary>
        public static Dictionary<string, List<string>> FindUsages()
        {
            var used = new Dictionary<string, List<string>>();
            void Add(string id, string path)
            {
                if (!used.TryGetValue(id, out var list)) used[id] = list = new List<string>();
                if (!list.Contains(path)) list.Add(path);
            }
            foreach (string file in Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".asset" && ext != ".unity" && ext != ".prefab" && ext != ".playable" && ext != ".cs") continue;
                string path = file.Replace('\\', '/');
                if (path == TablePath) continue;
                string content = File.ReadAllText(file);
                if (ext == ".cs")
                {
                    if (path.Contains("/Editor/")) continue;
                    foreach (Match m in CodeIdPattern.Matches(content)) Add(m.Groups[1].Value, path);
                }
                else
                {
                    if (!content.Contains("id: ")) continue;
                    foreach (Match m in SerializedIdPattern.Matches(content)) Add(m.Groups[1].Value, path);
                }
            }
            return used;
        }

        // ---------- 檢查 ----------

        [MenuItem("Tools/Audio/Validate")]
        static void ValidateFromMenu() => Validate(true);

        class BuildCheck : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;

            public void OnPreprocessBuild(BuildReport report)
            {
                List<string> errors = Validate(true);
                if (errors.Count > 0) throw new BuildFailedException($"[Sound] 有 {errors.Count} 個錯誤，停止打包（Console 有清單）。");
            }
        }

        /// <summary>檢查並回傳錯誤（見類別說明）。</summary>
        public static List<string> Validate(bool log)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            void Error(string text) { errors.Add(text); if (log) Debug.LogError("[Sound] " + text); }
            void Warn(string text) { warnings.Add(text); if (log) Debug.LogWarning("[Sound] " + text); }

            var table = AssetDatabase.LoadAssetAtPath<SoundTable>(TablePath);
            if (table == null)
            {
                Error($"找不到音效對照表 {TablePath}");
                return errors;
            }

            var ids = new HashSet<string>();
            var referencedFiles = new HashSet<string>();
            foreach (var e in table.Entries)
            {
                if (e == null) continue;
                if (!IsValidId(e.id)) Error($"ID 不合規則「{e.id}」（小寫英數與底線、用 . 分段、至少三段，第一段是 music／sfx／amb／ui）");
                if (!ids.Add(e.id)) Error($"ID 重複：{e.id}");
                if (!e.HasClip) Warn($"{e.id} 沒有檔案（這個聲音不會播）");
                else if (e.clips.Any(c => c == null)) Warn($"{e.id} 的檔案清單裡有空格");
                if (e.pitchMin > e.pitchMax) Warn($"{e.id} 的音高範圍 {e.pitchMin} > {e.pitchMax}");
                if (e.clips != null)
                    foreach (var c in e.clips)
                        if (c != null) referencedFiles.Add(AssetDatabase.GetAssetPath(c));
            }

            var used = FindUsages();
            foreach (var pair in used)
                if (!ids.Contains(pair.Key)) Error($"{pair.Value[0]} 用到的音效 ID「{pair.Key}」在對照表裡找不到");
            foreach (var id in ids)
                if (!used.ContainsKey(id)) Warn($"{id} 沒有被用到");

            foreach (string file in Directory.GetFiles(AudioRoot, "*.*", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (!AudioExtensions.Contains(Path.GetExtension(path).ToLowerInvariant())) continue;
                if (!referencedFiles.Contains(path)) Warn($"{path} 不在對照表上");
            }

            if (log && errors.Count == 0)
                Debug.Log($"[Sound] 檢查通過：{ids.Count} 個音效 ID、{referencedFiles.Count} 個檔案、用到 {used.Count} 個（警告 {warnings.Count} 個）");
            return errors;
        }
    }
}
