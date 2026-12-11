using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 攻擊要求被打方播的畫面停頓（T39，只有狂戰貓的上斬用；企劃書只開放這招）：被擋下時停 blocked 秒；
    /// 直接命中（含破防）時停 hit 秒，接著 slowMotionScale 倍速的慢動作 slowMotionTime 秒（真實時間）。全 0 = 不停頓（預設）。
    /// 盾反照舊只播被打方自己的停頓（PlayerStats.parryHitStop），不疊加這裡的值。數值來自攻擊方 SO。
    /// </summary>
    [System.Serializable]
    public struct HitStopSpec
    {
        [Tooltip("被擋下（Blocked）時的停頓（秒）")]
        [Min(0f)] public float blocked;
        [Tooltip("直接命中或破防時的停頓（秒）")]
        [Min(0f)] public float hit;
        [Tooltip("命中停頓之後的慢動作倍速；1 = 不放慢")]
        [Range(0.05f, 1f)] public float slowMotionScale;
        [Tooltip("慢動作持續（秒，真實時間）；0 = 沒有慢動作")]
        [Min(0f)] public float slowMotionTime;

        public bool IsNone => blocked <= 0f && hit <= 0f && slowMotionTime <= 0f;
    }

    /// <summary>
    /// 一次攻擊的內容：攻擊方從 ScriptableObject 讀出數值填好，交給被打方的 IDamageable 結算。
    /// 格擋與盾反要看攻擊從哪個方向來，所以帶著來源位置；經過 Hitbox 時由 Hitbox 填入攻擊方的位置。
    /// 失衡值只是跟著攻擊送過去，累積與頭暈由 Boss 端處理（BossStagger）。
    /// </summary>
    public readonly struct DamageInfo
    {
        /// <summary>原始傷害（減傷前）。</summary>
        public readonly float damage;
        /// <summary>可以用盾擋下（預兆白光）。</summary>
        public readonly bool canBlock;
        /// <summary>可以盾反。</summary>
        public readonly bool canParry;
        /// <summary>命中時給目標累積的失衡值。</summary>
        public readonly float imbalance;
        /// <summary>攻擊來源的世界座標，判斷是不是從正面打來。</summary>
        public readonly Vector3 sourcePosition;
        /// <summary>出手的物件，可為 null。</summary>
        public readonly GameObject source;
        /// <summary>被格擋時耐力扣除量的額外倍率（例如迴旋衝撞「可擋但耗耐力大」）；一般攻擊為 1。</summary>
        public readonly float blockStaminaMultiplier;
        /// <summary>處決（頭暈時按 F）：固定傷害，不吃頭暈的受傷倍率，打到就結束頭暈。</summary>
        public readonly bool isExecution;
        /// <summary>劇情攻擊可繞過翻滾、受擊與強制無敵；一般攻擊維持 false。</summary>
        public readonly bool ignoreInvulnerability;
        /// <summary>劇情攻擊可繞過格擋與盾反；一般攻擊維持 false。</summary>
        public readonly bool ignoreDefense;
        /// <summary>直接命中時的水平擊退距離與時間；0 距離不推動。數值來自攻擊方 SO。</summary>
        public readonly float pushDistance, pushDuration;
        /// <summary>受擊反應等級（T38）；Default 照被打方原本的被打退規則。</summary>
        public readonly HitReaction reaction;
        /// <summary>被格擋時的推開距離 (m)，覆寫被打方的預設（例如上斬格擋後滑 3.6 m）；0 = 不覆寫。數值來自攻擊方 SO。</summary>
        public readonly float blockPushDistance;
        /// <summary>要被打方播的畫面停頓（T39）；預設不停頓。</summary>
        public readonly HitStopSpec hitStop;
        /// <summary>重攻擊（T42：玩家的重擊；狂戰貓的失衡規則分輕重）。一般攻擊為 false。</summary>
        public readonly bool heavy;
        /// <summary>不理會受擊後的無敵（T46：貓爪連擊第 2、3 下，一招裡每一下都要打得到）；翻滾、強制無敵照常。一般攻擊為 false。</summary>
        public readonly bool ignoreHitInvulnerability;
        /// <summary>打中 Boss 時要它硬直幾秒（打斷目前的招式；被捕捉的 OIIA 等投擲物）；0 = 不硬直。數值來自攻擊方 SO。</summary>
        public readonly float flinchTime;
        /// <summary>這一下算幾次普攻（失衡規則的懲罰窗口加值照這個倍數加；投擲物是 2）。一般攻擊為 1。</summary>
        public readonly int strikes;
        /// <summary>打死時灰飛煙滅（狂戰貓的墜月：模型化成灰，被打方的外觀自己處理）。一般攻擊為 false。</summary>
        public readonly bool disintegrate;
        /// <summary>擊飛（極大、地面擊飛）時在最高點停在空中幾秒（Dec 11：狂戰貓上斬接跳劈追擊時讓玩家滯空）；被別的攻擊打到就結束。一般攻擊為 0。</summary>
        public readonly float airHangTime;

        public DamageInfo(float damage, bool canBlock, bool canParry, float imbalance,
                          Vector3 sourcePosition = default, GameObject source = null, float blockStaminaMultiplier = 1f,
                          bool isExecution = false, bool ignoreInvulnerability = false, bool ignoreDefense = false,
                          float pushDistance = 0f, float pushDuration = 0f,
                          HitReaction reaction = HitReaction.Default, float blockPushDistance = 0f, HitStopSpec hitStop = default,
                          bool heavy = false, bool ignoreHitInvulnerability = false, float flinchTime = 0f, int strikes = 1,
                          bool disintegrate = false, float airHangTime = 0f)
        {
            this.damage = damage;
            this.canBlock = canBlock;
            this.canParry = canParry;
            this.imbalance = imbalance;
            this.sourcePosition = sourcePosition;
            this.source = source;
            this.blockStaminaMultiplier = blockStaminaMultiplier;
            this.isExecution = isExecution;
            this.ignoreInvulnerability = ignoreInvulnerability;
            this.ignoreDefense = ignoreDefense;
            this.pushDistance = pushDistance;
            this.pushDuration = pushDuration;
            this.reaction = reaction;
            this.blockPushDistance = blockPushDistance;
            this.hitStop = hitStop;
            this.heavy = heavy;
            this.ignoreHitInvulnerability = ignoreHitInvulnerability;
            this.flinchTime = flinchTime;
            this.strikes = Mathf.Max(1, strikes);
            this.disintegrate = disintegrate;
            this.airHangTime = Mathf.Max(0f, airHangTime);
        }

        /// <summary>換掉來源位置與物件，其他不變。</summary>
        public DamageInfo WithSource(Vector3 position, GameObject sourceObject) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, position, sourceObject, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, ignoreHitInvulnerability, flinchTime, strikes, disintegrate, airHangTime);

        /// <summary>換掉受擊反應等級與格擋推開距離（0 = 不覆寫），其他不變。</summary>
        public DamageInfo WithReaction(HitReaction value, float blockPush = 0f) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, value, blockPush, hitStop, heavy, ignoreHitInvulnerability, flinchTime, strikes, disintegrate, airHangTime);

        /// <summary>換掉要被打方播的畫面停頓，其他不變。</summary>
        public DamageInfo WithHitStop(in HitStopSpec value) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, value, heavy, ignoreHitInvulnerability, flinchTime, strikes, disintegrate, airHangTime);

        /// <summary>改成不理會受擊後的無敵，其他不變。</summary>
        public DamageInfo WithIgnoreHitInvulnerability(bool value) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, value, flinchTime, strikes, disintegrate, airHangTime);

        /// <summary>換掉打中 Boss 的硬直秒數與「算幾次普攻」，其他不變。</summary>
        public DamageInfo WithFlinch(float seconds, int strikeCount) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, ignoreHitInvulnerability,
                           seconds, strikeCount, disintegrate, airHangTime);

        /// <summary>改成打死時灰飛煙滅，其他不變。</summary>
        public DamageInfo WithDisintegrate(bool value) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, ignoreHitInvulnerability,
                           flinchTime, strikes, value, airHangTime);

        /// <summary>換掉擊飛時在最高點滯空的秒數，其他不變。</summary>
        public DamageInfo WithAirHang(float seconds) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, blockStaminaMultiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, ignoreHitInvulnerability,
                           flinchTime, strikes, disintegrate, seconds);

        /// <summary>換掉格擋時的耐力倍率，其他不變。</summary>
        public DamageInfo WithBlockStaminaMultiplier(float multiplier) =>
            new DamageInfo(damage, canBlock, canParry, imbalance, sourcePosition, source, multiplier, isExecution,
                           ignoreInvulnerability, ignoreDefense, pushDistance, pushDuration, reaction, blockPushDistance, hitStop, heavy, ignoreHitInvulnerability, flinchTime, strikes, disintegrate, airHangTime);
    }

    /// <summary>被打方結算一次攻擊的結果，會回報給攻擊方（例如 Boss 被盾反時加失衡）。</summary>
    public enum DamageResult
    {
        /// <summary>沒有作用（目標已經倒下等）。</summary>
        Ignored,
        /// <summary>無敵中（翻滾前段、受擊後），沒有受傷。</summary>
        Evaded,
        /// <summary>直接命中。</summary>
        Hit,
        /// <summary>被盾擋下，只吃到部分傷害。</summary>
        Blocked,
        /// <summary>擋下了，但耐力歸零而破防。</summary>
        GuardBroken,
        /// <summary>被盾反，完全免傷。</summary>
        Parried,
    }

    /// <summary>
    /// IDamageable.TakeDamage 的回傳：結算結果，加上要回給攻擊方的失衡值（例如玩家盾反時的 PlayerStats.parryImbalance）。
    /// 失衡值由被打方決定、跟著 HitReport 回到攻擊方，攻擊方（Boss）就不用引用被打方（Player）。
    /// 可以直接用 DamageResult 隱含轉換（失衡值 0）。
    /// </summary>
    public readonly struct DamageOutcome
    {
        public readonly DamageResult result;
        /// <summary>要加到攻擊方身上的失衡值；沒有為 0。</summary>
        public readonly float counterImbalance;

        public DamageOutcome(DamageResult result, float counterImbalance = 0f)
        {
            this.result = result;
            this.counterImbalance = counterImbalance;
        }

        public static implicit operator DamageOutcome(DamageResult result) => new DamageOutcome(result);
    }

    /// <summary>Hitbox 打到一個目標後的回報。</summary>
    public readonly struct HitReport
    {
        public readonly Hurtbox hurtbox;
        public readonly IDamageable target;
        /// <summary>實際送出的攻擊（已填入來源位置）。</summary>
        public readonly DamageInfo info;
        public readonly DamageResult result;
        /// <summary>被打方要回給攻擊方的失衡值（盾反時 &gt; 0），見 DamageOutcome。</summary>
        public readonly float counterImbalance;

        public HitReport(Hurtbox hurtbox, IDamageable target, in DamageInfo info, in DamageOutcome outcome)
        {
            this.hurtbox = hurtbox;
            this.target = target;
            this.info = info;
            result = outcome.result;
            counterImbalance = outcome.counterImbalance;
        }
    }
}
