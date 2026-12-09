using System.Collections.Generic;
using System.Linq;
using BossFight.Core;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// SoundId 的 Inspector：一顆下拉按鈕（可以搜尋，依分類與系統分組；表裡找不到的 ID 顯示紅色），旁邊是試聽鈕與「在表裡顯示」。
    /// </summary>
    [CustomPropertyDrawer(typeof(SoundId))]
    public class SoundIdDrawer : PropertyDrawer
    {
        const float ButtonWidth = 24f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var idProp = property.FindPropertyRelative("id");
            EditorGUI.BeginProperty(position, label, property);
            var field = EditorGUI.PrefixLabel(position, label);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;

            var dropRect = new Rect(field.x, field.y, field.width - ButtonWidth * 2 - 4f, field.height);
            var playRect = new Rect(dropRect.xMax + 2f, field.y, ButtonWidth, field.height);
            var showRect = new Rect(playRect.xMax + 2f, field.y, ButtonWidth, field.height);

            string id = idProp.hasMultipleDifferentValues ? "—" : idProp.stringValue;
            var entry = SoundTableEditor.Get(id);
            bool missing = !string.IsNullOrEmpty(id) && entry == null && !idProp.hasMultipleDifferentValues;
            var content = new GUIContent(string.IsNullOrEmpty(id) ? "（沒有聲音）" : id,
                missing ? "音效對照表裡沒有這個 ID" : entry != null && !entry.HasClip ? "這一列還沒有檔案" : id);
            var color = GUI.color;
            if (missing) GUI.color = new Color(1f, 0.55f, 0.55f);
            else if (entry != null && !entry.HasClip) GUI.color = new Color(1f, 0.85f, 0.5f);
            if (EditorGUI.DropdownButton(dropRect, content, FocusType.Keyboard))
            {
                var dropdown = new SoundIdDropdown(new AdvancedDropdownState(), picked =>
                {
                    idProp.serializedObject.Update();
                    idProp.stringValue = picked;
                    idProp.serializedObject.ApplyModifiedProperties();
                });
                dropdown.Show(dropRect);
            }
            GUI.color = color;

            using (new EditorGUI.DisabledScope(entry == null || !entry.HasClip))
            {
                if (GUI.Button(playRect, new GUIContent("▶", "試聽"), EditorStyles.miniButton)) SoundTableEditor.Preview(entry);
            }
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(id)))
            {
                if (GUI.Button(showRect, new GUIContent("≡", "在音效對照表裡顯示"), EditorStyles.miniButton)) SoundTableWindow.Open(id);
            }

            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }

        /// <summary>音效 ID 的搜尋下拉：分類 → 系統 → 名稱，最上面是「（沒有聲音）」。</summary>
        class SoundIdDropdown : AdvancedDropdown
        {
            readonly System.Action<string> onPicked;
            readonly Dictionary<int, string> idsByItem = new Dictionary<int, string>();

            public SoundIdDropdown(AdvancedDropdownState state, System.Action<string> onPicked) : base(state)
            {
                this.onPicked = onPicked;
                minimumSize = new Vector2(320f, 400f);
            }

            protected override AdvancedDropdownItem BuildRoot()
            {
                var root = new AdvancedDropdownItem("音效 ID");
                int next = 1;
                var none = new AdvancedDropdownItem("（沒有聲音）") { id = next++ };
                idsByItem[none.id] = string.Empty;
                root.AddChild(none);
                var table = AssetDatabase.LoadAssetAtPath<SoundTable>(SoundTableEditor.TablePath);
                if (table == null) return root;
                foreach (var category in table.Entries.Where(e => e != null && !string.IsNullOrEmpty(e.id)).GroupBy(e => e.Category).OrderBy(g => g.Key))
                {
                    var categoryItem = new AdvancedDropdownItem(category.Key);
                    root.AddChild(categoryItem);
                    foreach (var system in category.GroupBy(e => e.id.Split('.').ElementAtOrDefault(1) ?? "").OrderBy(g => g.Key))
                    {
                        var systemItem = new AdvancedDropdownItem(system.Key);
                        categoryItem.AddChild(systemItem);
                        foreach (var e in system.OrderBy(e => e.id))
                        {
                            // 搜尋時顯示整個 ID（AdvancedDropdown 的搜尋看 name）
                            var item = new AdvancedDropdownItem(e.id) { id = next++ };
                            idsByItem[item.id] = e.id;
                            systemItem.AddChild(item);
                        }
                    }
                }
                return root;
            }

            protected override void ItemSelected(AdvancedDropdownItem item)
            {
                if (idsByItem.TryGetValue(item.id, out var picked)) onPicked(picked);
            }
        }
    }
}
