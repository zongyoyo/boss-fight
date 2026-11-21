using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓本體的尺寸與鎖定構圖（T36，`docs/boss-berserker-cat.md`「已確認事項」：站立約 3.1 m = 玩家 1.4 m 的 2.2 倍）。
    /// Editor/BerserkerCatBuilder 照這份建實心碰撞、受擊範圍，並把構圖寫進 LockOnTarget；改了要重跑 Tools > Berserker Cat > Build Boss。
    /// 執行期只讀不寫；資產在 Assets/ScriptableObjects/Boss/BerserkerCat/BerserkerCat.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCat", menuName = "BossFight/Boss/Berserker Cat Data")]
    public class BerserkerCatData : ScriptableObject
    {
        [Header("身體")]
        [Tooltip("實心碰撞膠囊的高度 (m)：玩家與鏡頭被擋住、走位不出場地都用它")]
        [Min(0.1f)] public float bodyHeight = 3.1f;
        [Tooltip("實心碰撞膠囊的半徑 (m)")]
        [Min(0.05f)] public float bodyRadius = 0.75f;
        [Tooltip("受擊範圍比實心碰撞大多少 (m)")]
        [Min(0f)] public float hurtboxPadding = 0.12f;

        [Header("鎖定構圖")]
        [Tooltip("鎖定鏡頭看的點離腳底的高度 (m)")]
        [Min(0f)] public float aimHeight = 1.7f;
        [Tooltip("鎖定菱形與處決標記離腳底的高度 (m)（胸口）")]
        [Min(0f)] public float markerHeight = 1.95f;
        [Tooltip("鎖定鏡頭框住狂戰貓時用的半徑 (m)")]
        [Min(0f)] public float framingRadius = 1.8f;
        [Tooltip("鎖定時鏡頭的俯視角度（度）")]
        [Range(-10f, 60f)] public float lockOnPitch = 15f;
        [Tooltip("鎖定時鏡頭離玩家的距離 (m)；0 = 鎖定鏡頭原本的距離")]
        [Min(0f)] public float lockOnDistance;

        [Header("傷害（T39）")]
        [Tooltip("基準傷害：斜砍 1.0 倍（已確認事項：12）；每招的傷害 = 這個值 × 招式資料的 damageMultiplier")]
        [Min(0f)] public float baseDamage = 12f;

        [Header("受擊回饋")]
        [Tooltip("傷害數字出現的高度 (m)，頭頂上方")]
        [Min(0f)] public float damageNumberHeight = 3.5f;
        [Tooltip("命中火花的高度 (m)")]
        [Min(0f)] public float hitSparkHeight = 1.6f;
    }
}
