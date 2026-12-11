using System;
using System.Collections.Generic;
using BossFight.Core;
using BossFight.Progression;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 休息區的功能引導（Dec 11，使用者決定；數值在 HubGuideData）：
    /// 村長回報 HubGuideData.triggerQuest 的那一刻開始（ProfileStore.BeginGuide：記下開始過，並把黃色「!」加進存檔），整個存檔只有這一次。
    /// 地上的光點路徑（GuideTrail 訂閱 OnTargetChanged）先帶去營火；節點的「!」點過、而且離開營火之後改帶去鐵匠鋪；打開鐵匠鋪時結束。
    /// 路徑只活在這次進休息區：離開（例如直接去打 Boss）就沒了，下次回來也不會再出現。
    /// 黃色「!」跟路徑無關：存在存檔，介面（CampfireUI、BlacksmithUI 訂閱 OnBadgesChanged）的按鈕被點了才呼叫 Acknowledge 拿掉，沒點過的下次回來還在。
    /// 「!」的 id 由 SkillTreeTabBadge、SkillNodeBadge、EquipmentBadge 算。由 HubGuideBuilder 建立與接線。
    /// </summary>
    [DisallowMultipleComponent]
    public class HubGuide : MonoBehaviour
    {
        /// <summary>營火「技能樹」頁籤的「!」。</summary>
        public const string SkillTreeTabBadge = "campfire.skill_tree_tab";
        /// <summary>技能樹節點的「!」。</summary>
        public static string SkillNodeBadge(string nodeId) => "skill." + nodeId;
        /// <summary>鐵匠鋪一件裝備的「!」。</summary>
        public static string EquipmentBadge(string equipmentId) => "equipment." + equipmentId;

        [SerializeField] HubGuideData data;
        [SerializeField] HubManager hub;
        [SerializeField] VillageChief chief;
        [SerializeField] Campfire campfire;
        [SerializeField] Blacksmith blacksmith;

        /// <summary>路徑要帶去的站點；null = 沒有路徑（Start 時也送一次）。</summary>
        public event Action<Interactable> OnTargetChanged;
        /// <summary>還沒點過的「!」（id；Start、開始引導、點過一個時送出；同一份集合重複使用，收到後不要留著）。</summary>
        public event Action<IReadOnlyCollection<string>> OnBadgesChanged;

        enum Step { None, Campfire, Blacksmith }

        readonly HashSet<string> badges = new HashSet<string>();
        Step step;

        /// <summary>目前路徑要帶去的站點（Debug、背景驗收讀）。</summary>
        public Interactable Target => step == Step.Campfire ? campfire : step == Step.Blacksmith ? blacksmith : null;

        void OnEnable()
        {
            if (chief != null) chief.OnQuestTurnedIn += HandleQuestTurnedIn;
            if (hub != null)
            {
                hub.OnStationOpened += HandleStationOpened;
                hub.OnStationClosed += HandleStationClosed;
            }
        }

        void OnDisable()
        {
            if (chief != null) chief.OnQuestTurnedIn -= HandleQuestTurnedIn;
            if (hub != null)
            {
                hub.OnStationOpened -= HandleStationOpened;
                hub.OnStationClosed -= HandleStationClosed;
            }
        }

        void Start()
        {
            SendBadges();
            OnTargetChanged?.Invoke(Target);
        }

        /// <summary>介面的按鈕被點了：拿掉那個「!」並存檔；沒有這個「!」時不做事。</summary>
        public void Acknowledge(string badge)
        {
            if (!ProfileStore.ClearGuideBadge(badge)) return;
            SendBadges();
        }

        void HandleQuestTurnedIn(QuestData quest)
        {
            if (data == null || quest == null || quest != data.triggerQuest) return;
            var list = new List<string> { SkillTreeTabBadge };
            if (!string.IsNullOrEmpty(data.skillNodeId)) list.Add(SkillNodeBadge(data.skillNodeId));
            if (data.equipment != null && ProfileStore.IsEquipmentUnlocked(data.equipment.id)) list.Add(EquipmentBadge(data.equipment.id));
            if (!ProfileStore.BeginGuide(data.guideId, list)) return;
            SendBadges();
            SetStep(Step.Campfire);
        }

        void HandleStationOpened(Interactable target)
        {
            if (step == Step.Blacksmith && target == blacksmith) SetStep(Step.None);
        }

        // 節點的「!」點過了才換到鐵匠鋪（使用者決定：不管有沒有學）
        void HandleStationClosed(Interactable target)
        {
            if (step != Step.Campfire || target != campfire || data == null) return;
            if (!string.IsNullOrEmpty(data.skillNodeId) && ProfileStore.HasGuideBadge(SkillNodeBadge(data.skillNodeId))) return;
            SetStep(Step.Blacksmith);
        }

        void SetStep(Step next)
        {
            if (next == step) return;
            step = next;
            OnTargetChanged?.Invoke(Target);
        }

        void SendBadges()
        {
            badges.Clear();
            foreach (var badge in ProfileStore.GuideBadges) badges.Add(badge);
            OnBadgesChanged?.Invoke(badges);
        }
    }
}
