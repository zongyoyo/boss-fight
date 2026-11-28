using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 貓爪連擊（T41，`docs/boss-berserker-cat.md`「8. 貓爪連擊」）：丟出啟動的空手動作，（快）左爪 →（快）右爪 →（小）停頓 →（快）撲抓，都可格擋（白），結束仍在丟出（之後必定取刀）。
    /// 每一下：蓄力（第一下用 BossMoveData.telegraphTime，之後是 secondWindup、pounceWindup）中轉向玩家、地上的扇形從 Boss 往外填滿 → 判定 swipeTime／pounceTime 秒，同時往前踏。
    /// 三下往前加起來約 2 身位（0.45 + 0.45 + 0.9 = 1.8 m），踏到玩家身前就停、不出場地。每下傷害 = 基準傷害 × damageMultiplier（0.4），反應 小、小、中。
    /// 撲抓後的懲罰窗口是 recoveryTime（0.5 秒）。執行期只讀不寫；資產在 ScriptableObjects/Boss/BerserkerCat/Moves/Phase1/ClawCombo.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "ClawCombo", menuName = "BossFight/Boss/Berserker Cat/Claw Combo")]
    public class BerserkerCatClawComboData : BerserkerCatMoveData
    {
        [Header("時間（第一下的蓄力是 telegraphTime）")]
        [Tooltip("左爪、右爪的判定時間（秒），從地上的扇形填滿那一刻開始")]
        [Min(0.01f)] public float swipeTime = 0.1f;
        [Tooltip("右爪的蓄力（秒）：轉向玩家、扇形填滿；招式中途的預兆，不吃簡單模式的加成")]
        [Min(0.01f)] public float secondWindup = 0.2f;
        [Tooltip("撲抓前的停頓（秒）：身體壓低、扇形填滿（企劃書：小停頓，第三下前的閃避或反擊時機）")]
        [Min(0.01f)] public float pounceWindup = 0.25f;
        [Tooltip("撲抓的判定時間（秒）")]
        [Min(0.01f)] public float pounceTime = 0.15f;

        [Header("範圍（從 Boss 中心量，扇形）")]
        [Tooltip("左爪、右爪的半徑 (m)")]
        [Min(0f)] public float swipeReach = 2.4f;
        [Tooltip("左爪、右爪的張角（度）")]
        [Range(0f, 360f)] public float swipeArc = 100f;
        [Tooltip("撲抓的半徑 (m)")]
        [Min(0f)] public float pounceReach = 2.7f;
        [Tooltip("撲抓的張角（度）")]
        [Range(0f, 360f)] public float pounceArc = 80f;
        [Tooltip("判定的高度 (m)，從腳底往上")]
        [Min(0.1f)] public float hitHeight = 2.2f;

        [Header("往前踏（每下小幅前進，共約 2 身位）")]
        [Tooltip("左爪、右爪各往前多遠 (m)")]
        [Min(0f)] public float swipeLunge = 0.45f;
        [Tooltip("撲抓往前多遠 (m)")]
        [Min(0f)] public float pounceLunge = 0.9f;
        [Tooltip("每下踏步的時間（秒），從判定開始，先快後慢")]
        [Min(0.01f)] public float lungeDuration = 0.12f;
        [Tooltip("踏到離玩家中心只剩 Boss 身體半徑 + 玩家身體半徑 + 這個空隙 (m) 就停")]
        [Min(0f)] public float lungeStopGap = 0.4f;

        [Header("受擊反應（T38）")]
        [Tooltip("左爪、右爪打中玩家時的反應等級（企劃書：小）")]
        public HitReaction swipeReaction = HitReaction.Light;
        [Tooltip("撲抓打中玩家時的反應等級（企劃書：中）")]
        public HitReaction pounceReaction = HitReaction.Medium;

        [Header("連擊（T46）")]
        [Tooltip("第 2、3 下不理會玩家受擊後的 0.5 秒無敵：第一下直接命中後，後兩下也打得到（翻滾無敵、F2 照常）")]
        public bool followUpsIgnoreHitInvulnerability;
    }
}
