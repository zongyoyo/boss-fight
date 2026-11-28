using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂嵐旋斬（T43，`docs/boss-berserker-cat.md`「14. 狂嵐旋斬」，招牌技）：第二階段，落地或右後啟動 → 上，白光可擋，每圈都要格擋。
    /// 預兆 telegraphTime =（中）刀拖地後拉蓄力 chargeTime ＋（小）停頓：刀尖火花、尾巴豎直炸毛、鈴鐺連響。
    /// 出招：旋轉 spinCount 圈，每圈 spinTime 秒、往前推進 spinAdvance（共約 4 m）；每圈的方向在前一圈開始時決定（往玩家轉，但一圈最多轉 turnSpeed × spinTime 度），
    /// 地上的白圈也在那時畫在那一圈的落點、填滿那一刻（那一圈的最後 hitWindow 秒）開判定——橫向繞開可以避開後兩圈。
    /// 每圈：半徑 spinRadius 的圓，傷害 基準 × damageMultiplier（0.8）、反應中、格擋只推 blockPushDistance（小）、被格擋失衡 blockImbalance（8）。
    /// 收尾上撩同上斬：扇形 finisherReach、finisherArc，傷害 × finisherMultiplier（1.6）、反應極大、失衡 finisherImbalance（20），扇形在第三圈開始時畫、收尾那一刻填滿；不加畫面停頓（只有上斬開放）。
    /// 收尾後沒派生時頭暈搖晃 dizzyIfNoFollowUp（1.2）秒（選擇器處理，懲罰窗口）。冷卻 BossMoveData.cooldown（20 秒）。數值是第二階段的，不套階段倍率。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "Whirlwind", menuName = "BossFight/Boss/Berserker Cat/Whirlwind Slash")]
    public class BerserkerCatWhirlwindData : BerserkerCatMoveData
    {
        [Header("預兆")]
        [Tooltip("刀拖地後拉蓄力的時間（秒）；預兆剩下的是停頓")]
        [Min(0f)] public float chargeTime = 0.45f;
        [Tooltip("蓄力時刀尖刮地的火花每隔幾秒噴一次")]
        [Min(0.02f)] public float sparkInterval = 0.08f;

        [Header("旋轉")]
        [Tooltip("轉幾圈")]
        [Min(1)] public int spinCount = 3;
        [Tooltip("每圈的時間（秒）")]
        [Min(0.05f)] public float spinTime = 0.35f;
        [Tooltip("每圈往前推進多遠 (m)：1.5 身位 = 1.35")]
        [Min(0f)] public float spinAdvance = 1.35f;
        [Tooltip("每圈的判定在那一圈最後幾秒開（秒）；之前是推進")]
        [Min(0.01f)] public float hitWindow = 0.1f;
        [Tooltip("每圈判定的半徑 (m)，以那一圈的落點為圓心")]
        [Min(0f)] public float spinRadius = 2.4f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 3f;
        [Tooltip("轉向受限：每秒最多轉幾度（每圈的方向在前一圈開始時決定）")]
        [Min(0f)] public float turnSpeed = 60f;
        [Tooltip("推進到離玩家身體多遠就停 (m)（Boss 本體不會壓進玩家）")]
        [Min(0f)] public float stopGap = 0.3f;
        [Tooltip("每圈打中玩家的反應等級（企劃書：中）")]
        public HitReaction spinReaction = HitReaction.Medium;
        [Tooltip("每圈被格擋時的推開距離 (m)（企劃書：格擋時只推小 = 0.45）")]
        [Min(0f)] public float blockPushDistance = 0.45f;

        [Header("收尾上撩（同上斬）")]
        [Tooltip("上撩的時間（秒）＝判定持續")]
        [Min(0.01f)] public float finisherTime = 0.12f;
        [Tooltip("扇形的半徑 (m)，從 Boss 中心量")]
        [Min(0f)] public float finisherReach = 3.8f;
        [Tooltip("扇形的張角（度）")]
        [Range(0f, 360f)] public float finisherArc = 60f;
        [Tooltip("收尾的傷害倍率（斜砍 = 1.0）；每圈用 damageMultiplier")]
        [Min(0f)] public float finisherMultiplier = 1.6f;
        [Tooltip("收尾被格擋時的失衡值；每圈用 blockImbalance")]
        [Min(0f)] public float finisherImbalance = 20f;
        [Tooltip("收尾打中玩家的反應等級（企劃書：同上斬，極大）")]
        public HitReaction finisherReaction = HitReaction.Extreme;
    }
}
