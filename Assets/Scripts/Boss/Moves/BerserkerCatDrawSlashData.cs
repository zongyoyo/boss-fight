using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 拔刃斬（T40，`docs/boss-berserker-cat.md`「10. 拔刃斬」）：取刀技（玩家在刀插點 2.7 m 內）。（快）四足衝刺到刀 →（小）停頓握柄 →（極快）上撩，白光可擋，結束架式上。
    /// 預兆 = 衝刺（到刀旁的距離 ÷ dashSpeed，已經在刀旁就省略）+ telegraphTime（握柄停頓）；地上以刀插點為圓心、半徑 areaRadius 的白圈從預兆一開始就畫、由中心往外填滿。
    /// 握柄時刀周圍的地面龜裂發光；上撩反應地面擊飛（T38），命中擊飛照上斬的規則改理毛或收刀（tauntIfLaunched）。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "DrawSlash", menuName = "BossFight/Boss/Berserker Cat/Draw Slash")]
    public class BerserkerCatDrawSlashData : BerserkerCatMoveData
    {
        [Header("衝刺")]
        [Tooltip("四足衝到刀旁的速度 (m/s)")]
        [Min(0.1f)] public float dashSpeed = 12f;
        [Tooltip("離握刀的位置不到這個距離 (m) 就不衝刺")]
        [Min(0f)] public float dashMinDistance = 0.3f;

        [Header("上撩")]
        [Tooltip("上撩的時間（秒）＝判定持續的時間")]
        [Min(0.01f)] public float swingTime = 0.12f;
        [Tooltip("判定半徑 (m)，以刀插點為圓心：2.5 身位 = 2.25")]
        [Min(0f)] public float areaRadius = 2.25f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 3f;

        [Header("受擊反應（T38）")]
        [Tooltip("打中玩家時的反應等級（企劃書：擊飛 1 個玩家身高 = 地面擊飛）")]
        public HitReaction reaction = HitReaction.Launch;
    }
}
