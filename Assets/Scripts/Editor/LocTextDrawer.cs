using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using BossFight.Core;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// LocText 在 Inspector 的樣子：第一行是 key，下面是預設語言的文字（可以直接改，離開欄位或按「寫入」時寫回 JSON）。
    /// key 空的時候有「產生 key」：照同一個物件其他文字的檔名、物件名稱與欄位路徑產生一個。
    /// 同一個 key 可能被好幾個地方共用，改文字會一起變。
    /// </summary>
    [CustomPropertyDrawer(typeof(LocText))]
    public class LocTextDrawer : PropertyDrawer
    {
        const float ButtonWidth = 64f;
        static readonly Dictionary<string, string> pending = new Dictionary<string, string>();
        static readonly GUIStyle area = new GUIStyle(EditorStyles.textArea) { wordWrap = true };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            SerializedProperty key = property.FindPropertyRelative("key");
            if (key.hasMultipleDifferentValues || string.IsNullOrEmpty(key.stringValue)) return line;
            float width = EditorGUIUtility.currentViewWidth - EditorGUIUtility.labelWidth - ButtonWidth - 40f;
            string text = Current(key.stringValue) ?? string.Empty;
            return line + Mathf.Max(EditorGUIUtility.singleLineHeight, area.CalcHeight(new GUIContent(text), Mathf.Max(60f, width))) + EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty key = property.FindPropertyRelative("key");
            EditorGUI.BeginProperty(position, label, property);
            Rect row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            Rect field = EditorGUI.PrefixLabel(row, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            if (string.IsNullOrEmpty(key.stringValue) && !key.hasMultipleDifferentValues)
            {
                Rect keyRect = new Rect(field.x, field.y, field.width - ButtonWidth - 4f, field.height);
                EditorGUI.PropertyField(keyRect, key, GUIContent.none);
                if (GUI.Button(new Rect(keyRect.xMax + 4f, field.y, ButtonWidth, field.height), "產生 key"))
                {
                    string suggested = Suggest(property);
                    key.stringValue = suggested;
                    if (GameTextEditor.GetText(suggested) == null) GameTextEditor.SetText(suggested, string.Empty);
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                string newKey = EditorGUI.DelayedTextField(field, key.stringValue);
                if (EditorGUI.EndChangeCheck()) key.stringValue = newKey.Trim();
            }

            if (!key.hasMultipleDifferentValues && !string.IsNullOrEmpty(key.stringValue))
            {
                string k = key.stringValue;
                bool valid = GameTextEditor.IsValidKey(k);
                string saved = GameTextEditor.GetText(k);
                string shown = pending.TryGetValue(k, out string edit) ? edit : saved ?? string.Empty;
                float y = row.yMax + EditorGUIUtility.standardVerticalSpacing;
                Rect textRect = new Rect(field.x, y, field.width - ButtonWidth - 4f, position.yMax - y - EditorGUIUtility.standardVerticalSpacing);
                string control = "LocText:" + property.serializedObject.targetObject.GetInstanceID() + ":" + property.propertyPath;
                GUI.SetNextControlName(control);
                using (new EditorGUI.DisabledScope(!valid))
                {
                    EditorGUI.BeginChangeCheck();
                    string typed = EditorGUI.TextArea(textRect, shown, area);
                    if (EditorGUI.EndChangeCheck()) pending[k] = typed;
                }
                Rect buttonRect = new Rect(textRect.xMax + 4f, y, ButtonWidth, EditorGUIUtility.singleLineHeight);
                bool hasEdit = pending.ContainsKey(k) && pending[k] != (saved ?? string.Empty);
                if (!valid) EditorGUI.LabelField(buttonRect, "key 不合規則", EditorStyles.miniLabel);
                else if (saved == null && !hasEdit) EditorGUI.LabelField(buttonRect, "沒有文字", EditorStyles.miniLabel);
                else if (hasEdit && (GUI.Button(buttonRect, "寫入") || GUI.GetNameOfFocusedControl() != control)) Commit(k);
                else if (!hasEdit) pending.Remove(k);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        static string Current(string key) => pending.TryGetValue(key, out string edit) ? edit : GameTextEditor.GetText(key);

        static void Commit(string key)
        {
            if (!pending.TryGetValue(key, out string text)) return;
            pending.Remove(key);
            GameTextEditor.SetText(key, text);
            GUI.FocusControl(null);
        }

        /// <summary>檔名：同一個物件裡第一個有 key 的文字的檔名，沒有就 misc；接物件名稱與欄位路徑。</summary>
        static string Suggest(SerializedProperty property)
        {
            string file = "misc";
            SerializedProperty it = property.serializedObject.GetIterator();
            while (it.Next(true))
            {
                if (it.type != nameof(LocText)) continue;
                string other = it.FindPropertyRelative("key")?.stringValue;
                if (!string.IsNullOrEmpty(other)) { file = GameTextEditor.FileOf(other); break; }
            }
            string owner = Snake(property.serializedObject.targetObject.name);
            string path = Snake(property.propertyPath.Replace(".Array.data[", ".").Replace("]", ""));
            return $"{file}.{owner}.{path}";
        }

        public static string Snake(string text)
        {
            var builder = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '.') { builder.Append('.'); continue; }
                if (char.IsUpper(c))
                {
                    char before = i > 0 ? text[i - 1] : '.';
                    char after = i + 1 < text.Length ? text[i + 1] : '.';
                    bool boundary = char.IsLower(before) || char.IsDigit(before) || (char.IsUpper(before) && char.IsLower(after));
                    if (boundary) builder.Append('_');
                    builder.Append(char.ToLowerInvariant(c));
                }
                else if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) builder.Append(c);
                else builder.Append('_');
            }
            string result = Regex.Replace(builder.ToString(), "_+", "_");
            result = Regex.Replace(result, @"_*\._*", ".");
            return result.Trim('_', '.');
        }
    }
}
