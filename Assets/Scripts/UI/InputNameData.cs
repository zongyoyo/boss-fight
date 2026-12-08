using BossFight.Core;
using System;
using UnityEngine;

namespace BossFight.UI
{
    /// <summary>
    /// 按鍵的顯示名稱：改鍵頁、頭暈提示（按 F 處決）、跳過提示（長按 Space 跳過）共用。
    /// 綁定路徑（例如 &lt;Mouse&gt;/leftButton、&lt;Gamepad&gt;/buttonSouth）在對照表裡就用表上的名稱，沒列到的用 Input System 的名稱。
    /// 手把用 Xbox 的按鍵名稱。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Input Name Data", fileName = "InputNameData")]
    public class InputNameData : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("綁定路徑，大小寫不拘，例如 <Mouse>/leftButton")]
            public string path;
            public LocText label;

            public Entry(string path, LocText label)
            {
                this.path = path;
                this.label = label;
            }
        }

        [Tooltip("綁定路徑 → 顯示名稱")]
        public Entry[] names =
        {
            new Entry("<Mouse>/leftButton", new LocText("ui_input.names.mouse_left_button.label")),
            new Entry("<Mouse>/rightButton", new LocText("ui_input.names.mouse_right_button.label")),
            new Entry("<Mouse>/middleButton", new LocText("ui_input.names.mouse_middle_button.label")),
            new Entry("<Mouse>/forwardButton", new LocText("ui_input.names.mouse_forward_button.label")),
            new Entry("<Mouse>/backButton", new LocText("ui_input.names.mouse_back_button.label")),
            new Entry("<Keyboard>/upArrow", new LocText("ui_input.names.keyboard_up_arrow.label")),
            new Entry("<Keyboard>/downArrow", new LocText("ui_input.names.keyboard_down_arrow.label")),
            new Entry("<Keyboard>/leftArrow", new LocText("ui_input.names.keyboard_left_arrow.label")),
            new Entry("<Keyboard>/rightArrow", new LocText("ui_input.names.keyboard_right_arrow.label")),
            new Entry("<Gamepad>/buttonSouth", new LocText("ui_input.names.gamepad_button_south.label")),
            new Entry("<Gamepad>/buttonEast", new LocText("ui_input.names.gamepad_button_east.label")),
            new Entry("<Gamepad>/buttonWest", new LocText("ui_input.names.gamepad_button_west.label")),
            new Entry("<Gamepad>/buttonNorth", new LocText("ui_input.names.gamepad_button_north.label")),
            new Entry("<Gamepad>/leftShoulder", new LocText("ui_input.names.gamepad_left_shoulder.label")),
            new Entry("<Gamepad>/rightShoulder", new LocText("ui_input.names.gamepad_right_shoulder.label")),
            new Entry("<Gamepad>/leftTrigger", new LocText("ui_input.names.gamepad_left_trigger.label")),
            new Entry("<Gamepad>/rightTrigger", new LocText("ui_input.names.gamepad_right_trigger.label")),
            new Entry("<Gamepad>/leftStickPress", new LocText("ui_input.names.gamepad_left_stick_press.label")),
            new Entry("<Gamepad>/rightStickPress", new LocText("ui_input.names.gamepad_right_stick_press.label")),
            new Entry("<Gamepad>/dpad/up", new LocText("ui_input.names.gamepad_dpad_up.label")),
            new Entry("<Gamepad>/dpad/down", new LocText("ui_input.names.gamepad_dpad_down.label")),
            new Entry("<Gamepad>/dpad/left", new LocText("ui_input.names.gamepad_dpad_left.label")),
            new Entry("<Gamepad>/dpad/right", new LocText("ui_input.names.gamepad_dpad_right.label")),
            new Entry("<Gamepad>/select", new LocText("ui_input.names.gamepad_select.label")),
        };
        [Tooltip("沒有綁定時顯示")]
        public LocText emptyLabel = new LocText("ui_input.empty_label");

        public bool TryGet(string path, out string label)
        {
            foreach (var entry in names)
            {
                if (string.Equals(entry.path, path, StringComparison.OrdinalIgnoreCase))
                {
                    label = entry.label;
                    return true;
                }
            }
            label = null;
            return false;
        }
    }
}
