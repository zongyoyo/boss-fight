using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 上斬（T39）：（小）停頓（重踏揚起塵土、刀尖刮地拖出火花、尾巴豎直炸毛）→（極快）上斬，反應極大（格擋後滑 3.6 m、沒擋下擊飛 2.8 m 高）。
    /// 企劃書唯一開放畫面停頓的招（已確認事項）：被擋下停 0.10 秒；命中擊飛停 0.15 秒接 0.3 秒、0.3 倍速的慢動作（由被打方的 HitStop 播）。
    /// 被格擋時跳斬權重 +20、命中擊飛時改理毛或收刀，在 BerserkerCatMoveData 的派生欄位。
    /// </summary>
    [CreateAssetMenu(fileName = "Upswing", menuName = "BossFight/Boss/Berserker Cat/Upswing")]
    public class BerserkerCatUpswingData : BerserkerCatSwordData
    {
        [Header("上斬")]
        [Tooltip("被擋下時的畫面停頓（秒）；盾反照舊只有玩家自己的停頓")]
        [Min(0f)] public float blockedHitStop = 0.1f;
        [Tooltip("命中擊飛（直接命中或破防）時的畫面停頓（秒）")]
        [Min(0f)] public float launchHitStop = 0.15f;
        [Tooltip("命中停頓之後的慢動作倍速")]
        [Range(0.05f, 1f)] public float slowMotionScale = 0.3f;
        [Tooltip("慢動作持續（秒，真實時間）")]
        [Min(0f)] public float slowMotionTime = 0.3f;
        [Tooltip("命中擊飛而且接了追擊（followUpIfLaunched，跳劈追擊）時，玩家飛到最高點後停在空中幾秒（Dec 11）；被追擊打到就結束")]
        [Min(0f)] public float launchHangTime = 0.5f;
        [Tooltip("預兆期間刀尖每隔幾秒噴一次火花")]
        [Min(0.02f)] public float sparkInterval = 0.06f;

        /// <summary>跟著攻擊送給被打方的畫面停頓。</summary>
        public HitStopSpec HitStop => new HitStopSpec { blocked = blockedHitStop, hit = launchHitStop, slowMotionScale = slowMotionScale, slowMotionTime = slowMotionTime };
    }
}
