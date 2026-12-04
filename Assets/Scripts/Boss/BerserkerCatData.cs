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

        [Header("預兆（試玩回饋 1）")]
        [Tooltip("所有招式每一段前搖的倍率（跟第二階段的階段倍率相乘）；墜月流程出的招（歸位、三裂、升月）不套")]
        [Min(0.1f)] public float telegraphScale = 1f;

        [Header("失衡（T42，企劃書「失衡與暈眩」）")]
        [Tooltip("懲罰窗口內被玩家的輕攻擊打中：加這麼多失衡值（窗口外 0）")]
        [Min(0f)] public float punishLightImbalance = 5f;
        [Tooltip("懲罰窗口內被玩家的重擊打中：加這麼多失衡值")]
        [Min(0f)] public float punishHeavyImbalance = 15f;
        [Tooltip("普通格擋（藍）：招式的被格擋失衡值 × 這個倍率（1.1.1 試玩回饋：0.3；盾反不乘這個）")]
        [Min(0f)] public float blockImbalanceMultiplier = 0.3f;
        [Tooltip("盾反（完美格擋）：招式的被格擋失衡值 × 這個倍率")]
        [Min(0f)] public float parryImbalanceMultiplier = 1.75f;
        [Tooltip("刀不在手上時（擲刃的刀插地後到取刀技握柄前），所有累積 × 這個倍率（擲刃本身被格擋不算）")]
        [Min(0f)] public float unarmedImbalanceMultiplier = 1.2f;

        [Header("轉階段（T43，企劃書「轉階段演出」）")]
        [Tooltip("咆哮推開的半徑 (m)：同怒吼，4 身位 = 3.6")]
        [Min(0f)] public float transitionPushRadius = 3.6f;
        [Tooltip("推開判定的高度 (m)，從腳底往上")]
        [Min(0.1f)] public float transitionPushHeight = 3f;
        [Tooltip("推開判定開多久（秒）")]
        [Min(0.01f)] public float transitionPushTime = 0.1f;
        [Tooltip("推開的反應等級（同怒吼：大）；沒有傷害")]
        public Core.HitReaction transitionPushReaction = Core.HitReaction.Heavy;
        [Tooltip("從第幾個階段起是第二階段的外觀（全身炸毛、細瞳、刀身裂紋；BossController.PhaseIndex + 1）")]
        [Min(1)] public int enragedFromPhase = 2;

        [Header("受擊回饋")]
        [Tooltip("傷害數字出現的高度 (m)，頭頂上方")]
        [Min(0f)] public float damageNumberHeight = 3.5f;
        [Tooltip("命中火花的高度 (m)")]
        [Min(0f)] public float hitSparkHeight = 1.6f;

        [Header("鈴鐺（T40，3D 音效）")]
        [Tooltip("刀柄鈴鐺的聲音；BerserkerCatBell 在世界座標播（已確認事項：鈴鐺與刀的飛行聲是 3D）")]
        public AudioClip bellClip;
        [Tooltip("鈴鐺音量")]
        [Range(0f, 1f)] public float bellVolume = 0.8f;
        [Tooltip("音高的隨機範圍（±，1 = 原音高）")]
        [Range(0f, 0.5f)] public float bellPitchJitter = 0.08f;
        [Tooltip("3D 音效：這個距離 (m) 內不衰減")]
        [Min(0.01f)] public float bellMinDistance = 4f;
        [Tooltip("3D 音效：這個距離 (m) 外不再變小聲")]
        [Min(0.1f)] public float bellMaxDistance = 40f;
        [Tooltip("刀尖速度超過這個值 (m/s) 就響（刀快速移動時會響）")]
        [Min(0f)] public float bellSpeedThreshold = 9f;
        [Tooltip("揮刀時兩次鈴響至少隔幾秒")]
        [Min(0.02f)] public float bellMinInterval = 0.22f;
        [Tooltip("急響（擲刃後仰時）每隔幾秒響一次")]
        [Min(0.02f)] public float bellRattleInterval = 0.08f;
        [Tooltip("刀飛行時每隔幾秒在刀的位置響一次（標示刀的位置）")]
        [Min(0.02f)] public float bellFlightInterval = 0.12f;

        [Header("低沉呼嚕（T45，2D 音效）")]
        [Tooltip("踱步、理毛、喘息、登場睡覺、月巡時每隔幾秒呼嚕一次（BerserkerCatPurr）")]
        [Min(0.1f)] public float purrInterval = 2.5f;
    }
}
