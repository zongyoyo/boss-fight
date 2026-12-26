using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// OIIA 貓的連招規則：每招之後可以接哪些招、接招時破綻縮到幾秒、什麼時候甩尾巴、轉幾次會暈、待機時怎麼繞著玩家走。
    /// OiiaCatMoveSelector 讀它；一輪連幾招、接招的機率與快慢、一輪之間的喘息在 BossPhaseData，招式自己的距離、冷卻、傷害在 BossMoveData。
    /// 資產在 Assets/ScriptableObjects/Boss/OiiaCatCombos.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "OiiaCatCombos", menuName = "BossFight/Boss/OIIA Cat Combos")]
    public class OiiaCatComboData : ScriptableObject
    {
        /// <summary>可以接的下一招。</summary>
        [Serializable]
        public class Follow
        {
            public BossMoveData move;
            [Min(0f)] public float weight = 1f;
        }

        /// <summary>一招在連招裡的規則。</summary>
        [Serializable]
        public class Rule
        {
            public BossMoveData move;
            [Tooltip("當一輪的第一招的權重（乘在招式的權重上）；0 = 只當接招")]
            [Min(0f)] public float opener = 1f;
            [Tooltip("算進一輪的招數；沒有傷害的動作（炸毛後跳）不算，而且一定會接下一招")]
            public bool counts = true;
            [Tooltip("接下一招時破綻縮到幾秒；省下的時間會加在這一輪最後一招的破綻上")]
            [Min(0f)] public float linkRecovery = 0.35f;
            [Tooltip("可以接的招；空的 = 出完一定收招（撞牆、龍捲風這種破綻大的招）")]
            public Follow[] follows = Array.Empty<Follow>();
        }

        /// <summary>一組招式（第一階段、第二階段各一組；狂暴用第二階段那組）。</summary>
        [Serializable]
        public class Pool
        {
            public Rule[] rules = Array.Empty<Rule>();
        }

        [Tooltip("順序照 BossPhaseData.movePool：第一階段、第二階段（狂暴也用第二階段那組）")]
        public Pool[] pools = Array.Empty<Pool>();

        [Header("一輪的第一招")]
        [Tooltip("上一輪的第一招這次再當第一招時，權重乘上這個值（不要老是同一招起手）")]
        [Range(0f, 1f)] public float openerRepeatScale = 0.25f;

        [Header("接招")]
        [Tooltip("接招時玩家比那一招的最小距離再近這麼多 (m) 以內也接得上（玩家會一直追上來，照原本的距離落雷、衝撞幾乎接不到）")]
        [Min(0f)] public float linkSlack = 1.2f;

        [Header("玩家在背後或側面")]
        [Tooltip("這時優先出的招（甩尾橫掃）")]
        public BossMoveData rearMove;
        [Tooltip("玩家的方向離正前方超過幾度算背後或側面")]
        [Range(0f, 180f)] public float rearAngle = 75f;
        [Tooltip("一輪開始時玩家在背後、又在距離內：直接出那一招（不先繞圈）的機率")]
        [Range(0f, 1f)] public float rearChance = 0.5f;
        [Tooltip("接招時玩家在背後：那一招的權重乘幾倍")]
        [Min(0f)] public float rearLinkScale = 2.5f;

        [Header("需要拉開距離時")]
        [Tooltip("開場序列的下一招要更遠的距離時，先出這一招拉開（炸毛後跳），不要倒退著走")]
        public BossMoveData retreatMove;

        [Header("轉太多會暈")]
        [Tooltip("一輪裡轉了幾次以上，最後一招結束時自己轉暈")]
        [Min(1)] public int dizzySpins = 2;
        [Tooltip("轉暈的破綻至少幾秒")]
        [Min(0f)] public float dizzyTime = 2.2f;

        [Header("待機：壓低身體繞著玩家走")]
        [Tooltip("走速是階段走位速度的幾倍")]
        [Min(0f)] public float prowlSpeed = 0.8f;
        [Tooltip("想維持的距離 (m)，以及差多少以內不調整")]
        [Min(0f)] public float prowlDistance = 4.2f;
        [Min(0f)] public float prowlSlack = 1.2f;
        [Tooltip("每隔幾秒可能換方向（隨機範圍）")]
        [Min(0.1f)] public float prowlTurnMin = 1.1f;
        [Min(0.1f)] public float prowlTurnMax = 2.4f;

        /// <summary>這個階段的招式組。</summary>
        public Pool PoolOf(BossPhaseData phase) => phase != null && phase.movePool <= pools.Length ? pools[phase.movePool - 1] : null;
    }
}
