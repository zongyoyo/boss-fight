using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 飛撲壓制（T41，`docs/boss-berserker-cat.md`「9. 飛撲壓制」）：丟出啟動的空手動作，（中）伏低搖臀 →（小）停頓 →（極快）飛撲，不可格擋（紅），結束仍在丟出（之後必定取刀）。
    /// 預兆 telegraphTime（0.7）：前 wiggleTime 秒伏低搖臀、方向跟著玩家；之後是停頓，停頓開始時鎖定方向，飛機耳、紅眼閃、哈氣聲（簡單模式多的預兆時間加在停頓）。
    /// 地上紅色的撲擊路線（寬 pathWidth、到鎖定時玩家的位置，最遠 pounceDistance）整段預兆從 Boss 往外填滿，填滿那一刻起撲。
    /// 飛撲 leapTime 秒沿路線掃過；撲中（壓制）後每 rakeInterval 秒連抓一下、共 rakeCount 下，再 kickDelay 秒踢開（kickReaction：大）。
    /// 傷害：撲中 = 基準 × damageMultiplier（0.4）、連抓每下 × rakeMultiplier（0.4）、踢開 × kickMultiplier（0.6），總計 2.2 倍。
    /// 撲空：落地後往前滑 whiffSlideDistance，後搖 recoveryTime（1.0 秒，懲罰窗口）；撲中踢開後的後搖是 pinnedRecovery。不累積失衡。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "PouncePin", menuName = "BossFight/Boss/Berserker Cat/Pounce Pin")]
    public class BerserkerCatPounceData : BerserkerCatMoveData
    {
        [Header("預兆（加起來是 telegraphTime）")]
        [Tooltip("伏低搖臀的時間（秒，方向跟著玩家）；telegraphTime 剩下的是停頓（方向鎖定）")]
        [Min(0f)] public float wiggleTime = 0.45f;

        [Header("飛撲")]
        [Tooltip("飛撲的時間（秒，極快）")]
        [Min(0.01f)] public float leapTime = 0.15f;
        [Tooltip("撲向鎖定時玩家的位置，最遠多遠 (m)：6 身位 = 5.4")]
        [Min(0f)] public float pounceDistance = 5.4f;
        [Tooltip("撲擊路線的寬度 (m)：地上的紅色路線與判定一樣寬")]
        [Min(0.1f)] public float pathWidth = 1.4f;
        [Tooltip("判定的高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 2f;
        [Tooltip("飛撲弧線的最高點 (m)，貼地低撲")]
        [Min(0f)] public float leapArcHeight = 0.5f;

        [Header("壓制（撲中後）")]
        [Tooltip("壓在玩家身上時，Boss 中心在玩家後方多遠 (m)（沿撲的方向）")]
        [Min(0f)] public float pinStandOff = 1f;
        [Tooltip("連抓幾下")]
        [Min(0)] public int rakeCount = 3;
        [Tooltip("撲中到第一下、每下連抓之間的間隔（秒）；要比玩家的受擊後無敵短沒關係，被壓住時不吃受擊後無敵")]
        [Min(0.01f)] public float rakeInterval = 0.35f;
        [Tooltip("連抓每下的傷害倍率")]
        [Min(0f)] public float rakeMultiplier = 0.4f;
        [Tooltip("最後一下連抓到踢開的間隔（秒）")]
        [Min(0.01f)] public float kickDelay = 0.35f;
        [Tooltip("踢開的傷害倍率")]
        [Min(0f)] public float kickMultiplier = 0.6f;
        [Tooltip("踢開的反應等級（企劃書：踢開 3 身位、倒地 = 大）")]
        public HitReaction kickReaction = HitReaction.Heavy;
        [Tooltip("踢開之後的後搖（秒）；撲空的後搖是 recoveryTime")]
        [Min(0f)] public float pinnedRecovery = 0.5f;

        [Header("撲空")]
        [Tooltip("撲空落地後往前滑多遠 (m)，在 recoveryTime 內先快後慢")]
        [Min(0f)] public float whiffSlideDistance = 1.5f;
    }
}
