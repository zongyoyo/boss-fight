using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 跳斬（T40，`docs/boss-berserker-cat.md`「5. 跳斬」）：（快）起跳 →（小）停頓 →（快）劈砍並落地，不可格擋（紅），結束架式落地（之後落地 0.5 秒 → 拔刀 1.0 秒 → 右後由選擇器處理）。
    /// 預兆 telegraphTime（起跳 + 停頓 + 劈砍，預設 1.1 秒）：前 trackTime 秒落點圈跟著玩家，之後鎖住；整段從圈心往外填滿，填滿 = 落地 = 判定。
    /// 公平性（已確認事項）：鎖定 0.5 秒用跑的出不了 2.25 m 的圈（要 0.54 秒），一次翻滾可以脫離。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "JumpSlash", menuName = "BossFight/Boss/Berserker Cat/Jump Slash")]
    public class BerserkerCatJumpSlashData : BerserkerCatMoveData
    {
        [Header("時間（加起來是 telegraphTime）")]
        [Tooltip("落點圈跟著玩家的時間（秒，從起跳開始；企劃書：起跳 + 停頓的前半 = 0.6）；之後到落地是鎖定")]
        [Min(0f)] public float trackTime = 0.6f;
        [Tooltip("第二階段從落地接著跳（連續跳斬的第二次）時，落點圈跟著玩家的時間（秒）；鎖定時間不變，所以整段預兆少 trackTime − 這個值（T43）")]
        [Min(0f)] public float chainTrackTime = 0.4f;
        [Tooltip("起跳到最高點的時間（秒）")]
        [Min(0.01f)] public float riseTime = 0.3f;
        [Tooltip("劈下來到落地的時間（秒，預兆的最後一段）")]
        [Min(0.01f)] public float chopTime = 0.2f;
        [Tooltip("落地後判定持續（秒）")]
        [Min(0.01f)] public float hitTime = 0.1f;

        [Header("跳躍與落點")]
        [Tooltip("起跳高度 (m)：兩個 Boss 身高 = 6.2")]
        [Min(0f)] public float jumpHeight = 6.2f;
        [Tooltip("落點圈半徑 (m)：2.5 身位 = 2.25")]
        [Min(0f)] public float areaRadius = 2.25f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 3f;
        [Tooltip("Boss 落在圈心前方多遠 (m)：刀砍在圈心，Boss 不直接壓在玩家身上（落地架式的刀尖距離）")]
        [Min(0f)] public float landOffset = 1.6f;

        [Header("受擊反應（T38）")]
        [Tooltip("打中玩家時的反應等級（企劃書：大）")]
        public HitReaction reaction = HitReaction.Heavy;
    }
}
