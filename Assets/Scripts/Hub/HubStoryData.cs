using BossFight.Core;
using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 休息區的劇情（T24，企劃書「村長與任務」）：村長的名稱、第一次進休息區的開場對白、沒有任務可講時的閒聊、接任務與拿獎勵時村長補的一句，
    /// 以及開場時村長走過來的節奏。任務自己的對白在 QuestData。對白都是佔位文字（正式文本列在企劃書的待決議事項）。
    /// VillageChief 讀；資產在 Assets/ScriptableObjects/Hub/HubStory.asset（HubBuilder 沒有時建立）。
    /// </summary>
    [CreateAssetMenu(fileName = "HubStory", menuName = "BossFight/Hub/Hub Story Data")]
    public class HubStoryData : ScriptableObject
    {
        [Header("村長")]
        [Tooltip("對話框上的說話者名稱")]
        public LocText chiefName = new LocText("story_hub.chief_name");

        [Header("開場劇情（第一次進休息區）")]
        [Tooltip("沒有序章結果時（開發者略過序章）村長走過來後講的話，一行一句；講完直接接第一個任務的說明與「接受／再想想」")]
        [TextArea(1, 3)] public List<LocText> introLines = new List<LocText>
        {
            new LocText("story_hub.intro_lines.0"),
            new LocText("story_hub.intro_lines.1"),
        };
        [Tooltip("淡入後等幾秒村長才開始走過來")]
        [Min(0f)] public float introDelay = 0.6f;
        [Header("序章交接")]
        [Tooltip("被擊倒後的首次對白；最後一句引出任務，講完直接接任務說明")][TextArea(1, 3)] public List<LocText> knockdownLines = new List<LocText>
        {
            new LocText("story_hub.knockdown_lines.0"),
            new LocText("story_hub.knockdown_lines.1"),
            new LocText("story_hub.knockdown_lines.2"),
            new LocText("story_hub.knockdown_lines.3"),
        };
        [Tooltip("打贏之後的首次對白；最後一句引出任務，講完直接接任務說明")][TextArea(1, 3)] public List<LocText> victoryLines = new List<LocText>
        {
            new LocText("story_hub.victory_lines.0"),
            new LocText("story_hub.victory_lines.1"),
            new LocText("story_hub.victory_lines.2"),
            new LocText("story_hub.victory_lines.3"),
        };
        [Tooltip("村長走路的速度 (m/s)")]
        [Min(0.1f)] public float walkSpeed = 3.5f;
        [Tooltip("村長轉身的速度（度/秒）")]
        [Min(1f)] public float turnSpeed = 540f;
        [Tooltip("村長在原位、有任務可接或可回報時，玩家走進這個距離 (m) 就轉身面向玩家")]
        [Min(0f)] public float greetRadius = 6f;

        [Header("對話")]
        [Tooltip("沒有任務可講時（全部完成或還沒開放）的閒聊，一行一句")]
        [TextArea(1, 3)] public List<LocText> idleLines = new List<LocText>
        {
            new LocText("story_hub.idle_lines.0"),
        };
        [Tooltip("接下任務後村長補的一句：{0} = 任務名稱；之後接任務自己的 acceptedLines")]
        public LocText questAcceptedFormat = new LocText("story_hub.quest_accepted_format");
        [Tooltip("任務說明後選「再想想」（或按返回）時村長講的話，一行一句；講完頭上亮「!」")]
        [TextArea(1, 3)] public List<LocText> declineLines = new List<LocText>
        {
            new LocText("story_hub.decline_lines.0"),
        };
        [Tooltip("回報任務時最後一句拿到的獎勵：{0} = 獎勵（rewardSeparator 隔開）")]
        public LocText rewardLineFormat = new LocText("story_hub.reward_line_format");
        public LocText rewardSeparator = new LocText("story_hub.reward_separator");
        [Tooltip("技能點獎勵的寫法：{0} = 點數")]
        public LocText skillPointsFormat = new LocText("story_hub.skill_points_format");
    }
}
