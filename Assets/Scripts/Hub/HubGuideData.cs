using BossFight.Progression;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 休息區的功能引導（Dec 11，使用者決定）：HubGuide 與 GuideTrail 讀。
    /// 回報 triggerQuest 時開始（整個存檔一次，guideId 記在 ProfileStore.guidesSeen）：地上的光點路徑先帶去營火，
    /// 營火的「技能樹」頁籤與 skillNodeId 節點、鐵匠鋪的 equipment 各加一個黃色「!」（存在存檔，點過才拿掉）；
    /// 節點的「!」點過、離開營火後路徑改帶去鐵匠鋪，打開鐵匠鋪時路徑結束。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Hub Guide", fileName = "HubGuide")]
    public class HubGuideData : ScriptableObject
    {
        [Header("引導")]
        [Tooltip("記在存檔的引導 id（開始過就不再出現）")]
        public string guideId = "throwable_intro";
        [Tooltip("回報這個任務時開始引導")]
        public QuestData triggerQuest;
        [Tooltip("營火技能樹裡要加「!」的節點 id（點過這個「!」並離開營火後，路徑改帶去鐵匠鋪）")]
        public string skillNodeId = "throwable";
        [Tooltip("鐵匠鋪裡要加「!」的裝備（沒解鎖時不加）")]
        public EquipmentData equipment;

        [Header("光點路徑")]
        [Tooltip("光點之間的距離 (m)")]
        [Min(0.1f)] public float dotSpacing = 0.7f;
        [Tooltip("光點往目標流動的速度 (m/s)")]
        [Min(0f)] public float flowSpeed = 1.6f;
        [Tooltip("光點的直徑 (m)")]
        [Min(0.01f)] public float dotSize = 0.5f;
        [Tooltip("光點大小一閃一閃的幅度（比例）與每秒次數")]
        [Min(0f)] public float dotPulse = 0.2f;
        [Min(0f)] public float dotPulseRate = 1.2f;
        [Tooltip("光點的顏色（加算，alpha 是亮度；整體再乘材質 Fx_GuideDot 的 HDR 底色）")]
        public Color dotColor = new Color(1f, 0.8f, 0.2f, 1f);
        [Tooltip("光點離地的高度 (m)")]
        [Min(0f)] public float heightOffset = 0.06f;
        [Tooltip("玩家腳下這段不畫 (m)")]
        [Min(0f)] public float startGap = 0.9f;
        [Tooltip("目標站位點前這段不畫 (m)")]
        [Min(0f)] public float endGap = 0.3f;
        [Tooltip("兩端淡入淡出的長度 (m)")]
        [Min(0.01f)] public float fadeLength = 1.5f;
        [Tooltip("最多畫多長 (m)；更遠的部分不畫")]
        [Min(1f)] public float maxLength = 60f;
        [Tooltip("整條路徑出現、消失的時間 (s)")]
        [Min(0.01f)] public float showTime = 0.4f;
    }
}
