using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂戰貓一刀的數值（T39，`docs/boss-berserker-cat.md`「攻擊招式」）：反手斬直接用這份，斜砍、上斬、水平斬是子類別。
    /// 預兆（BossMoveData.telegraphTime，含抬手與停頓）→ 揮刀 swingTime 秒（整段都是判定窗，地上的範圍在預兆結束時填滿）→ 後搖 recoveryTime。
    /// 判定是以 Boss 中心為圓心、往前張開 arcAngle 度、半徑 reach 的扇形柱（360 = 整圈）；揮刀的同時沿攻擊方向往前踏 lungeDistance，踏到玩家身前就停。
    /// 傷害 = BerserkerCatData.baseDamage × damageMultiplier，受擊反應等級照 reaction（T38）。執行期只讀不寫；資產在 ScriptableObjects/Boss/BerserkerCat/Moves/Phase1/。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCatSword", menuName = "BossFight/Boss/Berserker Cat/Sword Move")]
    public class BerserkerCatSwordData : BerserkerCatMoveData
    {
        [Header("揮刀")]
        [Tooltip("揮刀的時間（秒）＝判定持續的時間；預兆結束、地上範圍填滿的那一刻開始")]
        [Min(0.01f)] public float swingTime = 0.2f;

        [Header("範圍（從 Boss 中心量）")]
        [Tooltip("扇形的半徑 (m)")]
        [Min(0f)] public float reach = 3.6f;
        [Tooltip("扇形的張角（度）；360 = 整圈")]
        [Range(0f, 360f)] public float arcAngle = 120f;
        [Tooltip("大於 0 = 改成往前的長方形：長是 reach、寬是這個 (m)，不看 arcAngle（突刺、躍肩劈，Dec 25）")]
        [Min(0f)] public float lineWidth;
        [Tooltip("判定的高度 (m)，從腳底往上")]
        [Min(0.1f)] public float hitHeight = 3f;

        [Header("往前踏")]
        [Tooltip("揮刀時沿攻擊方向往前滑的距離 (m)；企劃書「向前位移：小」")]
        [Min(0f)] public float lungeDistance = 0.45f;
        [Tooltip("踏步時間（秒），從揮刀那一刻開始，先快後慢")]
        [Min(0.01f)] public float lungeDuration = 0.15f;
        [Tooltip("踏到離玩家中心只剩 Boss 身體半徑加上這個空隙 (m) 就停（含玩家的身體半徑）")]
        [Min(0f)] public float lungeStopGap = 0.6f;

        [Header("受擊反應（T38）")]
        [Tooltip("打中玩家時的反應等級")]
        public HitReaction reaction = HitReaction.Light;
        [Tooltip("被格擋時的推開距離 (m)；0 = 照玩家那個等級的預設")]
        [Min(0f)] public float blockPushDistance;

        [Header("肢體提示")]
        [Tooltip("預兆時尾巴豎直炸毛（重招：上斬、水平斬）")]
        public bool bristleTail;
    }
}
