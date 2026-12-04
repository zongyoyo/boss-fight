using System;
using UnityEngine.InputSystem;

namespace BossFight.UI
{
    /// <summary>
    /// 找 Input Action 的綁定與顯示名稱（改鍵頁、按鍵提示共用）。控制組名稱照 InputSystem_Actions 的 Control Scheme。
    /// 只讀 InputSystem.actions，不存任何狀態。
    /// </summary>
    public static class BindingText
    {
        public const string KeyboardGroup = "Keyboard&Mouse";
        public const string GamepadGroup = "Gamepad";

        /// <summary>按鍵提示用的控制組：手把或鍵鼠（InputHintDevice.OnDeviceChanged 的參數）。</summary>
        public static string Group(bool gamepad) => gamepad ? GamepadGroup : KeyboardGroup;

        /// <summary>
        /// 動作在 group 裡第 slot 個綁定（0 = 主要、1 = 次要）的索引；compositePart 不是空的時找組合鍵裡同名的部分（Move 的 up／down／left／right）。
        /// 找不到時回傳 -1。
        /// </summary>
        public static int FindBinding(InputAction action, string group, string compositePart, int slot)
        {
            bool part = !string.IsNullOrEmpty(compositePart);
            var bindings = action.bindings;
            int count = 0;
            for (int i = 0; i < bindings.Count; i++)
            {
                var b = bindings[i];
                if (b.isComposite || b.isPartOfComposite != part || !InGroup(b, group)) continue;
                if (part && !string.Equals(b.name, compositePart, StringComparison.OrdinalIgnoreCase)) continue;
                if (count++ == slot) return i;
            }
            return -1;
        }

        public static bool InGroup(InputBinding binding, string group)
        {
            if (string.IsNullOrEmpty(binding.groups)) return false;
            foreach (var g in binding.groups.Split(';'))
            {
                if (g == group) return true;
            }
            return false;
        }

        /// <summary>某個綁定的顯示名稱：先查 names 的對照表，沒有就用 Input System 的名稱；沒有綁定時是 names.emptyLabel。</summary>
        public static string Display(InputAction action, int bindingIndex, InputNameData names)
        {
            string empty = names != null ? names.emptyLabel : string.Empty;
            if (action == null || bindingIndex < 0) return empty;
            string path = action.bindings[bindingIndex].effectivePath;
            if (string.IsNullOrEmpty(path)) return empty;
            if (names != null && names.TryGet(path, out var label)) return label;
            return action.GetBindingDisplayString(bindingIndex, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        /// <summary>
        /// 把文字裡的 {動作名稱}（Player map 的動作，例如 {Throw}）換成 group 裡第一個綁定的按鍵名稱（技能說明這類資產裡的文字用）；
        /// 大括號裡不是 Player 的動作時原樣留著。
        /// </summary>
        public static string ReplaceActionTokens(string text, string group, InputNameData names)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            var builder = new System.Text.StringBuilder(text.Length + 8);
            int i = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('{', i);
                int close = open >= 0 ? text.IndexOf('}', open + 1) : -1;
                if (open < 0 || close < 0)
                {
                    builder.Append(text, i, text.Length - i);
                    break;
                }
                builder.Append(text, i, open - i);
                string name = text.Substring(open + 1, close - open - 1);
                string path = "Player/" + name;
                var action = InputSystem.actions != null && name.Length > 0 ? InputSystem.actions.FindAction(path, false) : null;
                if (action != null) builder.Append(FirstDisplay(path, group, names));
                else builder.Append(text, open, close - open + 1);
                i = close + 1;
            }
            return builder.ToString();
        }

        /// <summary>動作在 group 裡第一個有綁定的按鍵名稱（按鍵提示用）；actionPath 找不到或都沒有綁定時是 names.emptyLabel。</summary>
        public static string FirstDisplay(string actionPath, string group, InputNameData names)
        {
            var action = InputSystem.actions != null ? InputSystem.actions.FindAction(actionPath, false) : null;
            if (action != null)
            {
                var bindings = action.bindings;
                for (int i = 0; i < bindings.Count; i++)
                {
                    var b = bindings[i];
                    if (!b.isComposite && InGroup(b, group) && !string.IsNullOrEmpty(b.effectivePath)) return Display(action, i, names);
                }
            }
            return names != null ? names.emptyLabel : string.Empty;
        }
    }
}
