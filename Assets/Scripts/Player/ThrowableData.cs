using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Player
{
    /// <summary>
    /// 一種投擲物的數值與外觀（Dec 4，使用者決定：被捕捉的 OIIA）：出手的時間、次數與冷卻、飛行、命中的傷害、軀幹值與硬直、特效與音效。
    /// 裝備 EquipmentData 的效果 ThrowableEffect 引用這份；穿上後角色身上的 PlayerThrow 照這份丟（Player/Throw：Q、手把 RT）。
    /// 資產在 ScriptableObjects/Progression/Throwables/，由 ThrowableBuilder（Tools > Progression > Build Throwables）建立，之後在資產調。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Player/Throwable", fileName = "Throwable")]
    public class ThrowableData : ScriptableObject
    {
        [Header("介面")]
        [Tooltip("HUD 上的名稱")]
        public LocText displayName;
        [Tooltip("HUD 上的圖示")]
        public Sprite icon;

        [Header("出手")]
        [Tooltip("整個投擲動作（秒）：期間不能移動，出手後可以舉盾取消")]
        [Min(0.05f)] public float throwDuration = 0.45f;
        [Tooltip("動作開始後幾秒放手（之前被打斷就退回這次的次數）")]
        [Min(0f)] public float releaseTime = 0.2f;
        [Tooltip("放手的位置：角色腳底往上 (m)")]
        [Min(0f)] public float releaseHeight = 1.1f;
        [Tooltip("放手的位置：角色往前 (m)")]
        [Min(0f)] public float releaseForward = 0.7f;

        [Header("次數與冷卻")]
        [Tooltip("一場戰鬥可以丟幾次")]
        [Min(1)] public int charges = 3;
        [Tooltip("每次丟出後的冷卻（秒）")]
        [Min(0f)] public float cooldown = 5f;
        [Tooltip("休息區（PlayerSpawner 的 refillThrowables）丟完之後幾秒補滿")]
        [Min(0f)] public float refillDelay = 10f;

        [Header("飛行")]
        [Tooltip("飛行速度 (m/s)，朝玩家面向的水平方向直線飛")]
        [Min(0.1f)] public float speed = 18f;
        [Tooltip("最多飛多遠 (m)：超過就當成飛出場地，爆炸消失（沒有傷害）")]
        [Min(1f)] public float maxDistance = 22f;
        [Tooltip("命中判定的半徑 (m)：碰到敵人的受擊範圍就爆炸")]
        [Min(0.05f)] public float hitRadius = 0.9f;
        [Tooltip("撞牆判定的半徑 (m)：碰到牆、樹、場景物件就爆炸消失（沒有傷害）")]
        [Min(0.05f)] public float wallRadius = 0.35f;
        [Tooltip("撞牆判定的 Layer（Default 與 ArenaWall）")]
        public LayerMask wallMask = (1 << 0) | (1 << 8);

        [Header("命中")]
        [Tooltip("傷害")]
        [Min(0f)] public float damage = 40f;
        [Tooltip("軀幹值（失衡值）= 輕攻擊第 1 段的失衡值 × 這個次數；狂戰貓的懲罰窗口加值也照這個次數加")]
        [Min(1)] public int imbalanceStrikes = 2;
        [Tooltip("打中 Boss 時的硬直（秒，打斷目前的招式）")]
        [Min(0f)] public float flinchTime = 1f;

        [Header("外觀（視覺）")]
        [Tooltip("飛出去的物件（被捕捉的 OIIA：躺平的佔位模型）")]
        public ThrownProjectile projectilePrefab;
        [Tooltip("飛行時繞飛行方向自轉（度/秒）")]
        public float spinSpeed = 900f;
        [Tooltip("消失時的爆炸（打中敵人、撞牆、飛太遠都用這個）")]
        public TimedFx explosionFx;
        [ColorUsage(false, true)] public Color explosionColor = new Color(4f, 1.8f, 0.5f, 1f);
        [Min(0f)] public float explosionSize = 1.4f;

        [Header("音效與震動")]
        public FeedbackCue throwCue = new FeedbackCue("sfx.throwable.throw", 0f);
        public FeedbackCue explodeCue = new FeedbackCue("sfx.throwable.explode", 0.35f);
    }
}
