using System;
using System.Collections.Generic;
using System.Linq;
using BossFight.Core;
using BossFight.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 場景的固定文字接上 JSON：Builder 建介面時把資產的文字寫進 uGUI Text，這裡把「內容剛好等於某個 key 的文字」的 Text 掛上 LocalizedText，
    /// 之後改 JSON 或換語言不用重跑 Builder。沒有被任何程式欄位直接引用的 Text 才掛（被引用的是介面程式自己寫的字）；
    /// 程式透過按鈕改子物件文字的情況由 LocalizedText 自己避開（字被改過就不動）。
    /// Build Settings 裡的場景存檔時自動跑（Builder 存檔時也會），也可以用 Tools > Text > Link Scene Labels 對目前的場景跑。
    /// </summary>
    [InitializeOnLoad]
    public static class SceneTextLinker
    {
        static SceneTextLinker()
        {
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        static void OnSceneSaving(Scene scene, string path)
        {
            if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == path)) return;
            try { Link(scene); }
            catch (Exception e) { Debug.LogException(e); }
        }

        [MenuItem("Tools/Text/Link Scene Labels")]
        static void LinkActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            int changed = Link(scene);
            if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[GameText] {scene.name}：{changed} 個固定文字接上 key（存檔後生效）");
        }

        /// <summary>掛上或更新場景裡固定文字的 LocalizedText，回傳改了幾個。</summary>
        public static int Link(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return 0;
            var byText = BuildLookup();
            var roots = scene.GetRootGameObjects();
            var referenced = ReferencedTexts(roots);
            int changed = 0;
            foreach (var root in roots)
            {
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                {
                    if (referenced.Contains(label)) continue;
                    string content = label.text;
                    var localized = label.GetComponent<LocalizedText>();
                    if (localized != null)
                    {
                        // 已經掛了：內容就是這個 key 的字時只更新 authored；不是的話保留（可能是手動接的）
                        if (!localized.Value.IsEmpty && content == GameTextEditor.GetText(localized.Value.Key) && localized.Authored != content)
                        {
                            localized.Set(localized.Value);
                            EditorUtility.SetDirty(localized);
                            changed++;
                        }
                        continue;
                    }
                    if (string.IsNullOrEmpty(content) || !byText.TryGetValue(content, out string key)) continue;
                    localized = label.gameObject.AddComponent<LocalizedText>();
                    localized.Set(new LocText(key));
                    EditorUtility.SetDirty(localized);
                    changed++;
                }
            }
            if (changed > 0) Debug.Log($"[GameText] {scene.name}：{changed} 個固定文字接上 LocalizedText");
            return changed;
        }

        // 文字 → key（同一段文字有多個 key 時優先介面的檔案、再取最短的）；有 {0} 的格式字串與 debug 不接
        static Dictionary<string, string> BuildLookup()
        {
            var lookup = new Dictionary<string, string>();
            foreach (var group in GameTextEditor.ReadAll(GameTextEditor.DefaultLanguage)
                         .Where(p => !string.IsNullOrEmpty(p.Value.text) && !p.Value.text.Contains("{") && p.Value.file != "debug")
                         .GroupBy(p => p.Value.text))
            {
                lookup[group.Key] = group
                    .OrderBy(p => p.Value.file.StartsWith("ui_", StringComparison.Ordinal) ? 0 : 1)
                    .ThenBy(p => p.Key.Length)
                    .ThenBy(p => p.Key, StringComparer.Ordinal)
                    .First().Key;
            }
            return lookup;
        }

        // 被程式欄位直接引用的 Text（介面程式在執行時寫字）
        static HashSet<Text> ReferencedTexts(GameObject[] roots)
        {
            var result = new HashSet<Text>();
            foreach (var root in roots)
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour is Graphic || behaviour is LocalizedText) continue;
                    var so = new SerializedObject(behaviour);
                    var it = so.GetIterator();
                    while (it.Next(true))
                    {
                        if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Text text)
                            result.Add(text);
                    }
                }
            }
            return result;
        }
    }
}
