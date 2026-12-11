using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 跳劈追擊（Dec 11 使用者決定，取代企劃書「上斬命中擊飛不接攻擊」）：上斬命中擊飛（直接命中或破防）後立刻起跳，在空中追上被打飛的玩家往下劈，把玩家砸回地面（擊落 → 倒地）。
    /// 不可避：不可格擋、不可盾反、不理受擊後的無敵（翻滾無敵、F2 照常；被擊飛的玩家本來就不能翻滾）。不在權重表上，由選擇器照上斬的 followUpIfLaunched 直接出。
    /// 演出（Dec 11 試看後改）：上斬讓玩家在最高點滯空（BerserkerCatUpswingData.launchHangTime）→ Boss 起跳到比玩家高 → 在上方停一下舉刀 → 往下俯衝劈中玩家、把玩家砸回地面 → 落地。
    /// 時間：telegraphTime 是起跳追上的時間 + topPause 在上方停頓（都不套階段倍率、預兆倍率與簡單模式的加值，「立刻」）→ chopTime 俯衝劈下（chopHitDelay 秒後開判定）→ fallTime 落回地面 → recoveryTime。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "LaunchChase", menuName = "BossFight/Boss/Berserker Cat/Launch Chase")]
    public class BerserkerCatLaunchChaseData : BerserkerCatMoveData
    {
        [Header("時間（起跳追上 = telegraphTime）")]
        [Tooltip("追到玩家上方之後停在空中舉刀多久（秒）才劈下")]
        [Min(0f)] public float topPause = 0.15f;
        [Tooltip("俯衝劈下的時間（秒）：從玩家上方往下衝過玩家的高度")]
        [Min(0.01f)] public float chopTime = 0.15f;
        [Tooltip("俯衝開始後多久開判定（秒，刀揮到玩家的那一刻）；之後開到俯衝結束")]
        [Min(0f)] public float chopHitDelay = 0.06f;
        [Tooltip("俯衝結束時 Boss 腳底比玩家腳底高多少 (m)（可以是負的：衝過玩家）")]
        public float chopEndHeight = -0.4f;
        [Tooltip("劈完落回地面的時間（秒）；落地時強烈震動、裂痕與煙塵")]
        [Min(0.01f)] public float fallTime = 0.3f;

        [Header("追上的位置")]
        [Tooltip("追到玩家後方多遠 (m)（沿起跳時 Boss → 玩家的水平方向，Boss 在玩家靠自己這一側）")]
        [Min(0f)] public float backOffset = 1.0f;
        [Tooltip("追到時 Boss 腳底比玩家腳底高多少 (m)：比玩家高（玩家身高 1.4），刀從上方劈下")]
        public float heightAbove = 2.2f;
        [Tooltip("起跳的弧線額外拱起多高 (m)；0 = 直接升到玩家上方（拱太高會先衝過頭再往下沉）")]
        [Min(0f)] public float arcHeight = 0f;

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
