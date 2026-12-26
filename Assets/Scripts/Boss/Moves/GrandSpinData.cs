using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// OIIA 大迴旋（終極技，狂暴 BossPhaseData.entryMove）的數值。規則是「搶椅子」：zoneCount 個安全圈跟著魔法陣一起轉，O、I、I 每拍一開始碎掉一個，
    /// 每拍結尾站在圈外扣 beatDamage；音樂停一瞬間之後的 A 是全場衝擊波，圈外 damage 並擊飛。
    /// 時間：停住 stareTime → 升空 telegraphTime（加簡單模式的預兆加值）→ 每圈一拍 → 安靜 silenceTime → 砸下 fallTime → 衝擊波 waveTime → 頭暈 landingStunTime。
    /// 停住到衝擊波結束 Boss 無敵。資產在 Assets/ScriptableObjects/Boss/Moves/Phase2/。
    /// </summary>
    [CreateAssetMenu(fileName = "GrandSpin", menuName = "BossFight/Boss/Moves/Grand Spin")]
    public class GrandSpinData : BossMoveData
    {
        [Header("停住、升空（升空的秒數是上面的預兆時間）")]
        [Tooltip("突然停下來看著玩家（秒）")]
        [Min(0f)] public float stareTime = 1f;
        [Tooltip("浮空高度 (m)，腳底離地")]
        [Min(0f)] public float floatHeight = 5f;

        [Header("安全圈（跟著魔法陣轉）")]
        [Tooltip("一開始幾個圈，等於幾拍；每拍碎掉一個，剩最後一個時不再碎")]
        [Range(1, 3)] public int zoneCount = 3;
        [Tooltip("圈的半徑 (m)；玩家的中心站在圈內才安全")]
        [Min(0.1f)] public float zoneRadius = 2f;
        [Tooltip("圈心離場地中心 (m)")]
        [Min(0f)] public float zoneOrbit = 5f;
        [Tooltip("第一拍圈的移動速度 (m/s)；要明顯比玩家的跑速慢")]
        [Min(0f)] public float zoneSpeedFirst = 1f;
        [Tooltip("最後一拍圈的移動速度 (m/s)")]
        [Min(0f)] public float zoneSpeedLast = 1.6f;

        [Header("三拍 O、I、I")]
        [Tooltip("一拍至少幾秒；簡單模式再加預兆加值")]
        [Min(0.1f)] public float beatTime = 2.2f;
        [Tooltip("一拍開始後幾秒，被選中的那一圈碎掉；不會早於上一拍的判定結束")]
        [Min(0f)] public float breakTime = 0.35f;
        [Tooltip("圈碎掉之後給玩家看懂的時間（秒）：先愣這麼久、再從原地追進別的圈裡，超過一拍時那一拍拉長。一般人約 0.6 秒，多的就是餘裕")]
        [Min(0f)] public float reactionTime = 1.3f;
        [Tooltip("踏進圈裡多深 (m) 才算跑到了：留一點餘裕，照著跑的玩家不會差半步")]
        [Min(0f)] public float reachInset = 0.5f;
        [Tooltip("一拍最長拉到幾秒")]
        [Min(0.1f)] public float maxBeatTime = 4.5f;
        [Tooltip("每拍結尾站在圈外的傷害（不可格擋、輕反應）")]
        [Min(0f)] public float beatDamage = 10f;

        [Header("安靜、砸下、衝擊波 A（傷害是上面的 damage）")]
        [Tooltip("聲音全停、貓定在空中（秒）")]
        [Min(0f)] public float silenceTime = 0.35f;
        [Tooltip("從空中砸到場地中央（秒）")]
        [Min(0.01f)] public float fallTime = 0.25f;
        [Tooltip("衝擊波從中央掃到場邊（秒）；掃到人的那一刻判定")]
        [Min(0.05f)] public float waveTime = 0.6f;
        [Tooltip("衝擊波的厚度 (m)")]
        [Min(0.1f)] public float waveWidth = 1f;
        [Tooltip("落地後的頭暈時間（秒）：受傷 ×1.5、可以處決")]
        [Min(0f)] public float landingStunTime = 3f;

        [Header("判定")]
        [Tooltip("全場判定的高度 (m)，從地面往上；跳起來也躲不掉")]
        [Min(0.1f)] public float hitHeight = 6f;
        [Tooltip("每拍結尾的判定持續時間（秒）")]
        [Min(0.01f)] public float hitWindow = 0.1f;

        /// <summary>第 beat 拍（0 起算）圈的移動速度 (m/s)：從第一拍到最後一拍平均加快。</summary>
        public float ZoneSpeed(int beat) => Mathf.Lerp(zoneSpeedFirst, zoneSpeedLast, zoneCount > 1 ? (float)beat / (zoneCount - 1) : 1f);
    }
}
