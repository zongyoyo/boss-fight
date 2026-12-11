using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 跳劈追擊（Dec 11 使用者決定，取代企劃書「上斬命中擊飛不接攻擊」）：上斬命中擊飛（直接命中或破防）後立刻起跳，在空中追上被打飛的玩家往下劈，把玩家砸回地面（擊落 → 倒地）。
    /// 不可避：不可格擋、不可盾反、不理受擊後的無敵（翻滾無敵、F2 照常；被擊飛的玩家本來就不能翻滾）。不在權重表上，由選擇器照上斬的 followUpIfLaunched 直接出。
    /// 時間：telegraphTime 是起跳追上的時間（不套階段倍率、預兆倍率與簡單模式的加值，「立刻」）→ chopTime 劈下（判定）→ fallTime 落回地面 → recoveryTime。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "LaunchChase", menuName = "BossFight/Boss/Berserker Cat/Launch Chase")]
    public class BerserkerCatLaunchChaseData : BerserkerCatMoveData
    {
        [Header("時間（起跳追上 = telegraphTime）")]
        [Tooltip("劈下來的時間（秒）；這段開著判定")]
        [Min(0.01f)] public float chopTime = 0.12f;
        [Tooltip("劈完落回地面的時間（秒）；落地時強烈震動、裂痕與煙塵")]
        [Min(0.01f)] public float fallTime = 0.3f;

        [Header("追上的位置")]
        [Tooltip("追到玩家後方多遠 (m)（沿起跳時 Boss → 玩家的水平方向，Boss 在玩家靠自己這一側）")]
        [Min(0f)] public float backOffset = 1.4f;
        [Tooltip("追到時 Boss 腳底比玩家腳底高多少 (m)：刀從上方劈下")]
        public float heightAbove = 0.6f;
        [Tooltip("起跳的弧線額外拱起多高 (m)")]
        [Min(0f)] public float arcHeight = 1.2f;

        [Header("判定")]
        [Tooltip("判定是套在玩家身上的直立圓柱：半徑 (m)")]
        [Min(0.1f)] public float hitRadius = 1.4f;
        [Tooltip("判定圓柱的高度 (m)，以玩家腳底上方 0.7 m 為中心")]
        [Min(0.1f)] public float hitHeight = 3f;
        [Tooltip("打中玩家的反應（使用者決定：在空中砸回地面倒地 = 擊落）")]
        public HitReaction reaction = HitReaction.Slam;
        [Tooltip("不理受擊後的 0.5 秒無敵（上斬剛打中，追擊落在無敵裡；翻滾無敵、F2 照常）")]
        public bool ignoreHitInvulnerability = true;
    }
}
