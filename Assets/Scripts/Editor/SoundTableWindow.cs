using System.Collections.Generic;
using System.Linq;
using BossFight.Core;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// Tools > Audio > Sound Table：音效對照表的表格。上方依分類篩選、搜尋、只看佔位、新增一列、檢查；
    /// 每列是試聽、ID、檔案（第一個與數量）、音量、佔位、被幾個資產用到；選一列後下方顯示全部欄位與用到它的資產（點了在 Project 裡定位）。
    /// </summary>
    public class SoundTableWindow : EditorWindow
    {
        static readonly string[] CategoryOptions = { "全部", "music", "sfx", "amb", "ui" };

        int category;
        string search = string.Empty;
        bool placeholderOnly;
        Vector2 listScroll, detailScroll;
        string selected;
        Dictionary<string, List<string>> usages;
        SerializedObject serialized;

        [MenuItem("Tools/Audio/Sound Table")]
        public static void OpenFromMenu() => Open(null);

        /// <summary>打開視窗並選到 id（可以是 null）。</summary>
        public static void Open(string id)
        {
            var window = GetWindow<SoundTableWindow>("Sound Table");
            window.minSize = new Vector2(640f, 420f);
            if (!string.IsNullOrEmpty(id))
            {
                window.selected = id;
                window.search = string.Empty;
                window.category = 0;
                window.placeholderOnly = false;
            }
            window.Show();
        }

        void OnEnable() => usages = null;
        void OnFocus() => usages = null;

        void OnGUI()
        {
            var table = SoundTableEditor.Table;
            if (serialized == null || serialized.targetObject != table) serialized = new SerializedObject(table);
            serialized.Update();
            if (usages == null) usages = SoundTableEditor.FindUsages();
            var entries = serialized.FindProperty("entries");

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                category = EditorGUILayout.Popup(category, CategoryOptions, EditorStyles.toolbarPopup, GUILayout.Width(70f));
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120f));
                placeholderOnly = GUILayout.Toggle(placeholderOnly, "只看佔位", EditorStyles.toolbarButton, GUILayout.Width(64f));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("新增", EditorStyles.toolbarButton, GUILayout.Width(40f)))
                {
                    entries.arraySize++;
                    var added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                    string id = "sfx.new.sound";
                    for (int n = 2; table.Entries.Any(e => e != null && e.id == id); n++) id = "sfx.new.sound_" + n;
                    added.FindPropertyRelative("id").stringValue = id;
                    added.FindPropertyRelative("clips").arraySize = 0;
                    added.FindPropertyRelative("volume").floatValue = 1f;
                    added.FindPropertyRelative("pitchMin").floatValue = 1f;
                    added.FindPropertyRelative("pitchMax").floatValue = 1f;
                    added.FindPropertyRelative("minDistance").floatValue = 1f;
                    added.FindPropertyRelative("maxDistance").floatValue = 40f;
                    added.FindPropertyRelative("placeholder").boolValue = false;
                    added.FindPropertyRelative("note").stringValue = string.Empty;
                    selected = id;
                }
                if (GUILayout.Button("重新整理", EditorStyles.toolbarButton, GUILayout.Width(60f))) usages = SoundTableEditor.FindUsages();
                if (GUILayout.Button("檢查", EditorStyles.toolbarButton, GUILayout.Width(40f))) SoundTableEditor.Validate(true);
            }

            var rows = new List<(int index, string id)>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                var e = entries.GetArrayElementAtIndex(i);
                string id = e.FindPropertyRelative("id").stringValue;
                if (category > 0 && SoundTable.CategoryOf(id) != CategoryOptions[category]) continue;
                if (!string.IsNullOrEmpty(search) && id.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (placeholderOnly && !e.FindPropertyRelative("placeholder").boolValue) continue;
                rows.Add((i, id));
            }
            rows.Sort((a, b) => string.CompareOrdinal(a.id, b.id));

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("", GUILayout.Width(22f));
                GUILayout.Label("ID", EditorStyles.miniBoldLabel, GUILayout.MinWidth(200f));
                GUILayout.Label("檔案", EditorStyles.miniBoldLabel, GUILayout.Width(190f));
                GUILayout.Label("音量", EditorStyles.miniBoldLabel, GUILayout.Width(110f));
                GUILayout.Label("佔位", EditorStyles.miniBoldLabel, GUILayout.Width(32f));
                GUILayout.Label("用到", EditorStyles.miniBoldLabel, GUILayout.Width(34f));
            }

            int removeIndex = -1;
            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.ExpandHeight(true));
            foreach (var (index, id) in rows)
            {
                var e = entries.GetArrayElementAtIndex(index);
                var clips = e.FindPropertyRelative("clips");
                bool isSelected = id == selected;
                var rowRect = EditorGUILayout.BeginHorizontal();
                if (isSelected) EditorGUI.DrawRect(rowRect, new Color(0.24f, 0.48f, 0.9f, 0.25f));
                var entry = table.Entries.ElementAtOrDefault(index);
                using (new EditorGUI.DisabledScope(entry == null || !entry.HasClip))
                {
                    if (GUILayout.Button("▶", EditorStyles.miniButton, GUILayout.Width(22f))) SoundTableEditor.Preview(entry);
                }
                if (GUILayout.Button(id, isSelected ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.MinWidth(200f))) selected = id;
                var first = clips.arraySize > 0 ? clips.GetArrayElementAtIndex(0) : null;
                if (first != null)
                {
                    EditorGUILayout.PropertyField(first, GUIContent.none, GUILayout.Width(clips.arraySize > 1 ? 160f : 190f));
                    if (clips.arraySize > 1) GUILayout.Label($"+{clips.arraySize - 1}", GUILayout.Width(26f));
                }
                else
                {
                    var color = GUI.color;
                    GUI.color = new Color(1f, 0.85f, 0.5f);
                    GUILayout.Label("（沒有檔案）", GUILayout.Width(190f));
                    GUI.color = color;
                }
                var volume = e.FindPropertyRelative("volume");
                volume.floatValue = EditorGUILayout.Slider(volume.floatValue, 0f, 1f, GUILayout.Width(110f));
                var placeholder = e.FindPropertyRelative("placeholder");
                placeholder.boolValue = EditorGUILayout.Toggle(placeholder.boolValue, GUILayout.Width(32f));
                int count = usages.TryGetValue(id, out var list) ? list.Count : 0;
                GUILayout.Label(count.ToString(), count == 0 ? EditorStyles.centeredGreyMiniLabel : EditorStyles.miniLabel, GUILayout.Width(34f));
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            // 選到的那一列：全部欄位與用到它的資產
            int selectedIndex = -1;
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == selected) { selectedIndex = i; break; }
            if (selectedIndex >= 0)
            {
                EditorGUILayout.Space(4f);
                detailScroll = EditorGUILayout.BeginScrollView(detailScroll, EditorStyles.helpBox, GUILayout.Height(240f));
                var e = entries.GetArrayElementAtIndex(selectedIndex);
                var idProp = e.FindPropertyRelative("id");
                EditorGUI.BeginChangeCheck();
                string newId = EditorGUILayout.DelayedTextField("ID", idProp.stringValue);
                if (EditorGUI.EndChangeCheck() && newId != idProp.stringValue)
                {
                    if (!SoundTableEditor.IsValidId(newId)) Debug.LogWarning($"[Sound] ID 不合規則「{newId}」（小寫英數與底線、用 . 分段、至少三段，第一段是 music／sfx／amb／ui）");
                    else if (usages.ContainsKey(idProp.stringValue)) Debug.LogWarning($"[Sound] {idProp.stringValue} 已經被用到，改 ID 會讓那些資產找不到；先把引用改掉再改名。");
                    else { idProp.stringValue = newId; selected = newId; }
                }
                foreach (string name in new[] { "clips", "volume", "pitchMin", "pitchMax", "minDistance", "maxDistance", "placeholder", "note" })
                    EditorGUILayout.PropertyField(e.FindPropertyRelative(name), true);
                EditorGUILayout.LabelField("用到的資產", EditorStyles.boldLabel);
                if (usages.TryGetValue(selected, out var users))
                {
                    foreach (string path in users)
                        if (GUILayout.Button(path, EditorStyles.linkLabel)) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                }
                else EditorGUILayout.LabelField("（沒有）", EditorStyles.miniLabel);
                if (GUILayout.Button("刪除這一列", GUILayout.Width(90f)) &&
                    EditorUtility.DisplayDialog("刪除音效 ID", $"刪除「{selected}」？（檔案不會刪）", "刪除", "取消"))
                    removeIndex = selectedIndex;
                EditorGUILayout.EndScrollView();
            }

            if (removeIndex >= 0)
            {
                entries.DeleteArrayElementAtIndex(removeIndex);
                selected = null;
            }
            if (serialized.ApplyModifiedProperties()) Repaint();
        }
    }
}
