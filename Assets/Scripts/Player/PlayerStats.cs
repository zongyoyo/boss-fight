using UnityEngine;

namespace BossFight.Player
{
    /// <summary>
    /// 一刀的數值：傷害、失衡值、時間軸與判定範圍。時間都從出手那一刻算（秒）。
    /// </summary>
    [System.Serializable]
    public struct AttackSpec
    {
        [Min(0f)] public float damage;
        [Tooltip("命中時給目標的失衡值")]
        [Min(0f)] public float imbalance;
        [Tooltip("整個動作的時間（秒）")]
        [Min(0.05f)] public float duration;
        [Tooltip("攻擊判定開始（秒）")]
        [Min(0f)] public float hitStart;
        [Tooltip("攻擊判定結束（秒）")]
        [Min(0f)] public float hitEnd;
        [Tooltip("從這個時間起可以接下一段，或用翻滾、舉盾取消後搖（秒）")]
        [Min(0f)] public float cancelTime;
        [Tooltip("往前踏步的距離 (m)，0 = 不踏步")]
        [Min(0f)] public float lungeDistance;
        [Tooltip("踏步開始（秒）")]
        [Min(0f)] public float lungeStart;
        [Tooltip("踏步結束（秒）")]
        [Min(0f)] public float lungeEnd;
        [Tooltip("判定往前的距離 (m)，從角色中心量起")]
        [Min(0f)] public float reach;
        [Tooltip("判定的寬度 (m)")]
        [Min(0f)] public float width;
    }

    /// <summary>
    /// 刀盾狗的玩法數值（企劃書「玩家角色」一節）。PlayerController、PlayerStamina、PlayerHealth、PlayerAttack、CameraController 都讀這一份。
    /// 執行期只讀不寫；調平衡改角色的基礎數值（刀盾狗：Assets/ScriptableObjects/Progression/Characters/DaoDunDogStats.asset）。
    /// T19 起角色身上用的是 PlayerLoadout 依 CharacterDefinition.baseStats 建出的複本（加上裝備、技能的修正）。
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerStats", menuName = "BossFight/Player Stats")]
    public class PlayerStats : ScriptableObject
    {
        [Header("移動")]
        [Tooltip("跑速 (m/s)，方向相對鏡頭")]
        [Min(0f)] public float moveSpeed = 5f;
        [Tooltip("加減速 (m/s²)")]
        [Min(0.1f)] public float acceleration = 40f;
        [Tooltip("轉身速度 (度/秒)")]
        [Min(0f)] public float turnSpeed = 720f;
        [Tooltip("舉盾時的移動速度倍率")]
        [Range(0f, 1f)] public float blockMoveSpeedMultiplier = 0.4f;
        [Tooltip("重力加速度 (m/s²)，負值往下")]
        public float gravity = -25f;

        [Header("跳躍")]
        [Tooltip("跳躍高度 (m)；只能在地面起跳，空中可以移動，但不能攻擊、舉盾、翻滾")]
        [Min(0f)] public float jumpHeight = 1.2f;
        [Tooltip("跳躍消耗的耐力；0 = 不耗耐力")]
        [Min(0f)] public float jumpStaminaCost = 0f;

        [Header("翻滾")]
        [Tooltip("翻滾距離 (m)")]
        [Min(0f)] public float rollDistance = 3f;
        [Tooltip("一次翻滾的總時間（秒）")]
        [Min(0.05f)] public float rollDuration = 0.5f;
        [Tooltip("翻滾開始後的無敵時間（秒）")]
        [Min(0f)] public float rollInvulnerableTime = 0.3f;
        [Tooltip("翻滾消耗的耐力；耐力不夠這個量就不能翻滾")]
        [Min(0f)] public float rollStaminaCost = 25f;
        [Tooltip("翻滾位移曲線：橫軸是時間比例 0..1，縱軸是已移動距離比例 0..1（終點須為 1）")]
        public AnimationCurve rollCurve = new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f));

        [Header("耐力")]
        [Tooltip("耐力上限；75 = 滿耐力剛好翻滾 3 次")]
        [Min(1f)] public float maxStamina = 75f;
        [Tooltip("每秒回復量（舉盾不到 blockRegenDelay 秒時也是這個速度）")]
        [Min(0f)] public float staminaRegen = 12f;
        [Tooltip("舉盾滿 blockRegenDelay 秒後的每秒回復量（加速回復）")]
        [Min(0f)] public float staminaRegenBlocking = 30f;
        [Tooltip("舉盾要持續多久（秒）才開始加速回復")]
        [Min(0f)] public float blockRegenDelay = 1f;

        [Header("血量")]
        [Min(1f)] public float maxHealth = 100f;
        [Tooltip("被直接打中（沒擋下）後的無敵時間（秒）；格擋、盾反不給無敵")]
        [Min(0f)] public float hitInvulnerableTime = 0.5f;

        [Header("輕攻擊（點擊左鍵，三段連擊）")]
        [Tooltip("依序是第 1、2、3 段；揮刀中再按左鍵，到 cancelTime 就接下一段，沒按就回到第 1 段")]
        public AttackSpec[] lightCombo =
        {
            new AttackSpec
            {
                damage = 10f, imbalance = 3f, duration = 0.5f, hitStart = 0.15f, hitEnd = 0.25f, cancelTime = 0.3f,
                reach = 1.8f, width = 1.6f,
            },
            new AttackSpec
            {
                damage = 10f, imbalance = 3f, duration = 0.5f, hitStart = 0.15f, hitEnd = 0.25f, cancelTime = 0.3f,
                reach = 1.8f, width = 1.6f,
            },
            new AttackSpec
            {
                damage = 16f, imbalance = 3f, duration = 0.7f, hitStart = 0.21f, hitEnd = 0.35f, cancelTime = 0.45f,
                lungeDistance = 0.8f, lungeStart = 0.05f, lungeEnd = 0.3f, reach = 1.8f, width = 1.6f,
            },
        };

        [Header("重攻擊（長按左鍵）")]
        [Tooltip("按住左鍵多久（秒）自動劈出重擊；在這之前放開就是輕攻擊。蓄力中被直接打中會中斷")]
        [Min(0.05f)] public float heavyChargeTime = 0.8f;
        [Tooltip("劈出時消耗的耐力；耐力大於 0 才能劈出，最低扣到 0")]
        [Min(0f)] public float heavyStaminaCost = 30f;
        [Tooltip("蓄滿後的劈砍。蓄力時刀已經舉好，蓄滿就馬上往下劈，hitStart 是刀砍到的時間；太長會覺得卡手")]
        public AttackSpec heavyAttack = new AttackSpec
        {
            damage = 35f, imbalance = 15f, duration = 0.7f, hitStart = 0.1f, hitEnd = 0.22f, cancelTime = 0.45f,
            reach = 2f, width = 2f,
        };

        [Header("攻擊判定")]
        [Tooltip("判定長方體的高度 (m)，從腳底往上")]
        [Min(0.1f)] public float attackHitboxHeight = 1.6f;

        [Header("舉盾")]
        [Tooltip("擋得住的正面角度（度），以角色面向為中心左右各一半")]
        [Range(0f, 360f)] public float blockAngle = 120f;
        [Tooltip("格擋（不是盾反）時減少的傷害比例；剩下的變成內傷，不直接扣血。0 = 原傷害全部變內傷")]
        [Range(0f, 1f)] public float blockDamageReduction;
        [Tooltip("格擋時耐力扣除量 = 原傷害 × 這個倍率")]
        [Min(0f)] public float blockStaminaPerDamage = 1f;
        [Tooltip("舉盾時耐力被打到 0 的破防硬直（秒），期間不能移動、舉盾、攻擊")]
        [Min(0f)] public float guardBreakDuration = 1f;
        [Tooltip("後判定：沒舉盾、正面被可格擋的攻擊直接打中（站在地上、小／中／大或沒指定的反應）後這麼多秒內按下舉盾，改算格擋（退回傷害、取消受擊反應）；0 = 關")]
        [Min(0f)] public float lateBlockWindow = 0.12f;

        [Header("盾反")]
        [Tooltip("命中前這麼多秒內舉盾，且攻擊可盾反，就算盾反")]
        [Min(0f)] public float parryWindow = 0.15f;
        [Tooltip("連按懲罰：這次舉盾跟上一次舉盾的間隔比這個短（秒）就算連按")]
        [Min(0f)] public float parrySpamInterval = 0.4f;
        [Tooltip("連按懲罰：每連按一次，盾反判定時間 × 這個倍率；盾反成功或間隔夠長就恢復")]
        [Range(0f, 1f)] public float parrySpamFactor = 0.6f;
        [Tooltip("盾反成功的畫面停頓（秒，真實時間）")]
        [Min(0f)] public float parryHitStop = 0.1f;
        [Tooltip("盾反成功時給攻擊方的失衡值（跟著 PlayerHealth.OnParry 送出）")]
        [Min(0f)] public float parryImbalance = 25f;
        [Tooltip("盾反成功消除的內傷 = 血量上限 × 這個比例")]
        [Range(0f, 1f)] public float parryInjuryRecovery = 0.1f;

        [Header("被打退（往遠離攻擊來源的方向，只算水平）")]
        [Tooltip("在空中被直接打中：被打飛的水平距離 (m)。期間不能操作、模型往後空翻一圈，時間到而且落地才結束")]
        [Min(0f)] public float airHitKnockback = 2.5f;
        [Tooltip("在空中被打飛時往上彈的高度 (m)")]
        [Min(0f)] public float airHitKnockbackLift = 0.6f;
        [Tooltip("在空中被打飛的水平位移時間，也是空翻一圈的時間（秒）")]
        [Min(0.05f)] public float airHitKnockbackTime = 0.5f;
        [Tooltip("在地上被直接打中（含破防）被推開的距離 (m)；攻擊自己帶擊退距離時（DamageInfo.pushDistance）改用攻擊的")]
        [Min(0f)] public float hitKnockback = 1.2f;
        [Tooltip("被直接打中的推開時間（秒），期間不能移動")]
        [Min(0.01f)] public float hitKnockbackTime = 0.25f;
        [Tooltip("格擋時被推開的距離 (m)")]
        [Min(0f)] public float blockKnockback = 0.6f;
        [Tooltip("格擋的推開時間（秒），期間照常操作")]
        [Min(0.01f)] public float blockKnockbackTime = 0.18f;
        [Tooltip("盾反時被推開的距離 (m)；盾反停頓結束後才開始推")]
        [Min(0f)] public float parryKnockback = 0.25f;
        [Tooltip("盾反的推開時間（秒），期間照常操作")]
        [Min(0.01f)] public float parryKnockbackTime = 0.12f;

        [Header("受擊反應（攻擊指定等級時，T38 狂戰貓起；沒指定照上面的被打退）")]
        [Tooltip("小：直接命中被推開的距離 (m)（0.5 身位）。推開期間不能移動，動作照常可以按")]
        [Min(0f)] public float lightReactionDistance = 0.45f;
        [Tooltip("小：推開時間（秒）")]
        [Min(0.01f)] public float lightReactionTime = 0.15f;
        [Tooltip("中：直接命中被推開的距離 (m)（1.5 身位）")]
        [Min(0f)] public float mediumReactionDistance = 1.35f;
        [Tooltip("中：推開時間（秒）")]
        [Min(0.01f)] public float mediumReactionTime = 0.25f;
        [Tooltip("中：硬直時間（秒），期間不能移動、不能出動作、不能舉盾")]
        [Min(0f)] public float mediumStaggerTime = 0.4f;
        [Tooltip("大：直接命中被推開的距離 (m)（3 身位），推開期間倒在地上滑出去")]
        [Min(0f)] public float heavyReactionDistance = 2.7f;
        [Tooltip("大：推開時間（秒）")]
        [Min(0.01f)] public float heavyReactionTime = 0.45f;
        [Tooltip("倒地：推開停下（或擊飛落地）後再躺多久才開始起身（秒）")]
        [Min(0f)] public float knockdownLieTime = 0.2f;
        [Tooltip("倒地：起身時間（秒），期間不能操作（起身中可以按舉盾中斷）")]
        [Min(0.05f)] public float knockdownGetUpTime = 0.8f;
        [Tooltip("倒地：從倒下（推開、躺著）到起身開始後這麼多秒內無敵，防止被壓起身；0 = 倒地不另外無敵")]
        [Min(0f)] public float getUpInvulnerableTime = 0.5f;
        [Tooltip("極大：被格擋時往後滑的距離 (m)（4 身位）；攻擊自己帶格擋推開距離時（DamageInfo.blockPushDistance）改用攻擊的")]
        [Min(0f)] public float extremeBlockSlide = 3.6f;
        [Tooltip("極大：格擋後滑的時間（秒），期間不能移動，動作照常可以按")]
        [Min(0.01f)] public float extremeBlockSlideTime = 0.5f;
        [Tooltip("極大：沒擋下時擊飛的高度 (m)（兩個玩家身高）；落地後倒地")]
        [Min(0f)] public float extremeLaunchHeight = 2.8f;
        [Tooltip("極大：擊飛的水平距離 (m)（4 身位），飛行時間由高度與重力算出")]
        [Min(0f)] public float extremeLaunchDistance = 3.6f;
        [Tooltip("地面擊飛：擊飛的高度 (m)（一個玩家身高）；落地後倒地")]
        [Min(0f)] public float groundLaunchHeight = 1.4f;
        [Tooltip("地面擊飛：擊飛的水平距離 (m)（3 身位）")]
        [Min(0f)] public float groundLaunchDistance = 2.7f;
        [Tooltip("壓制：攻擊方多久沒再打（壓制的攻擊）就自己起身（秒）；保險用，正常由攻擊方踢開或放手")]
        [Min(0.1f)] public float pinMaxTime = 3f;
        [Tooltip("擊落（Dec 11，狂戰貓的跳劈追擊）：在空中被打到時往下砸的初速 (m/s)，之後照重力加速；落地後倒地")]
        [Min(0f)] public float slamFallSpeed = 14f;
        [Tooltip("擊落：順便往遠離攻擊的方向推開的水平距離 (m)；推開時間照「大」")]
        [Min(0f)] public float slamPushDistance = 0.6f;

        [Header("處決（Boss 頭暈時按 F）")]
        [Tooltip("可以處決的水平距離 (m)，從角色中心量到目標中心")]
        [Min(0f)] public float executeRange = 3f;
        [Tooltip("處決這一刀：轉向目標、往前踏步後劈下，打到時造成固定傷害（不吃頭暈倍率）。整段不能取消，cancelTime 不使用")]
        public AttackSpec executeAttack = new AttackSpec
        {
            damage = 150f, imbalance = 0f, duration = 1f, hitStart = 0.4f, hitEnd = 0.5f, cancelTime = 1f,
            lungeDistance = 1f, lungeStart = 0.05f, lungeEnd = 0.3f, reach = 2.2f, width = 2f,
        };
        [Tooltip("處決動作整段無敵（場上殘留的落雷、衝擊波打不到）")]
        public bool executeInvulnerable = true;

        [Header("啃骨頭")]
        [Tooltip("開場的骨頭數，也是持有上限")]
        [Min(0)] public int boneCount = 3;
        [Tooltip("刀命中一次累積的骨頭（根）；處決那一刀改用 boneGainPerExecution。打到無敵的 Boss 不算")]
        [Min(0f)] public float boneGainPerHit = 0.05f;
        [Tooltip("處決命中累積的骨頭（根）")]
        [Min(0f)] public float boneGainPerExecution = 0.3f;
        [Tooltip("被打中、格擋、破防時累積的骨頭（根）；盾反與無敵中閃過不算")]
        [Min(0f)] public float boneGainWhenHurt = 0.02f;
        [Tooltip("一根骨頭的恢復量：先消內傷，剩下的才回血")]
        [Min(0f)] public float boneHealAmount = 40f;
        [Tooltip("動作時間（秒）：期間逐步回血，不能移動、不可取消，被打也不會中斷；滿血時不能用")]
        [Min(0.05f)] public float boneDuration = 1f;

        [Header("鎖定")]
        [Tooltip("按下鎖定時，只會選到這個水平距離 (m) 內的目標")]
        [Min(0f)] public float lockOnRange = 20f;

        [Header("視角")]
        [Tooltip("滑鼠靈敏度（度/像素）；玩家設定的倍率（GameOptions.LookSensitivity）再乘上去，搖桿同")]
        [Min(0f)] public float mouseSensitivity = 0.12f;
        [Tooltip("搖桿靈敏度（度/秒）")]
        [Min(0f)] public float stickSensitivity = 200f;
    }
}
