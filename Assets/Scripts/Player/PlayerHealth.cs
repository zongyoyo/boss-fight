using System;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Player
{
    /// <summary>玩家結算一次攻擊後的紀錄，給 PlayerController（中斷蓄力、破防）、Debug 顯示，以及之後的 UI 與音效。</summary>
    public readonly struct PlayerDamageReport
    {
        public readonly DamageInfo info;
        public readonly DamageResult result;
        /// <summary>實際扣掉的血量。</summary>
        public readonly float healthLost;
        /// <summary>格擋實際扣掉的耐力。</summary>
        public readonly float staminaLost;
        /// <summary>命中時已經舉盾多久（秒）；沒舉盾為 -1。</summary>
        public readonly float blockHeldTime;

        public PlayerDamageReport(in DamageInfo info, DamageResult result, float healthLost, float staminaLost, float blockHeldTime)
        {
            this.info = info;
            this.result = result;
            this.healthLost = healthLost;
            this.staminaLost = staminaLost;
            this.blockHeldTime = blockHeldTime;
        }
    }

    /// <summary>
    /// 刀盾狗的血量、受傷結算與骨頭次數。數值讀 PlayerStats；目前血量、無敵時間、剩餘骨頭存在元件自己身上。
    /// 身上的 Hurtbox 把攻擊轉到 TakeDamage，依序判斷：
    /// 無敵（強制無敵、翻滾前段、受擊後、倒地）→ 盾反（舉盾、正面、可盾反、舉盾不到 parryWindow，加上難度修正、乘連按懲罰）→ 格擋（舉盾、正面、可擋）→ 直接命中。
    /// 後判定（TryLateBlock）：可以後判定的直接命中先不扣血，lateBlockWindow 秒內按舉盾就改算格擋，過了才扣（CommitLateBlock）；回報的 lost 是預定要扣的量。
    /// 格擋（含破防）不扣血，原傷害 × (1 − blockDamageReduction) 變成內傷、耐力扣原傷害 × blockStaminaPerDamage × 攻擊的 blockStaminaMultiplier，扣到 0 就破防；
    /// 內傷（InternalInjury，0..目前血量）：有內傷時受到任何傷害（直接命中、場地傷害）就連同全部內傷一起扣，內傷歸零（LoseHealth）；盾反消除血量上限 × parryInjuryRecovery；啃骨頭先消內傷、剩下的才回血（RecoverWithBone），其他回血（Heal）不影響內傷。
    /// 盾反完全免傷、畫面停頓 parryHitStop 秒並送出 OnParry；給攻擊方的失衡值 parryImbalance 放在回傳的 DamageOutcome，
    /// 經 Hitbox 的 HitReport 回到攻擊方（Boss 的 BossStagger 從 BossController.OnMoveHit 拿）；
    /// 只有直接命中會給 hitInvulnerableTime 的無敵。
    /// 骨頭：開場 boneCount 根，也是上限。刀命中（PlayerAttack.OnAttackHit 結果是 Hit）累積 boneGainPerHit、處決命中 boneGainPerExecution，
    /// 被打中、格擋、破防累積 boneGainWhenHurt；湊滿 1 根就加一根骨頭（OnBoneEarned），滿上限時多的丟掉，倒下後不再累積。
    /// 事件順序：OnHealthChanged → OnDamageTaken → 骨頭（OnBoneProgressChanged／OnBonesChanged／OnBoneEarned）→ OnParry／OnGuardBreak → OnDied。
    /// 成功閃避（IDodgeable）也在這裡結算，是唯一的來源：翻滾無敵中被打到（Evaded），或攻擊方回報翻滾時在範圍裡、判定窗結束沒打中（NotifyNearMiss）；
    /// 強制無敵、受擊後無敵、倒下時不算，同一次翻滾只送一次 OnDodgeSucceeded（教學計次、綠色回饋都訂閱它）。
    /// 壓制（IPinnable，T38）：被壓住時受擊後無敵不擋攻擊（攻擊方的連抓、踢開間隔比它短），強制無敵照常；狀態本身在 PlayerController。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHealth : MonoBehaviour, IDamageable, IDodgeable, IPinnable
    {
        [SerializeField] PlayerStats stats;

        /// <summary>(目前血量, 上限)。</summary>
        public event Action<float, float> OnHealthChanged;
        /// <summary>(目前內傷, 血量上限)。</summary>
        public event Action<float, float> OnInternalInjuryChanged;
        public event Action<PlayerDamageReport> OnDamageTaken;
        /// <summary>盾反成功；參數是 (被盾反的攻擊（來源在 info.source）, 給攻擊方的失衡值 PlayerStats.parryImbalance)。給玩家自己的演出用，攻擊方從 HitReport 拿失衡值。</summary>
        public event Action<DamageInfo, float> OnParry;
        /// <summary>舉盾時耐力被打到 0。</summary>
        public event Action OnGuardBreak;
        public event Action OnDied;
        /// <summary>(剩餘骨頭, 上限)。</summary>
        public event Action<int, int> OnBonesChanged;
        /// <summary>下一根骨頭的累積進度 0..1（滿上限時為 0）。</summary>
        public event Action<float> OnBoneProgressChanged;
        /// <summary>累積湊滿、多了一根骨頭（音效用；啃掉不會送）。</summary>
        public event Action OnBoneEarned;
        /// <summary>真正的成功閃避（同一次翻滾只送一次）；參數是被閃過的攻擊。</summary>
        public event Action<DamageInfo> OnDodgeSucceeded;
        /// <summary>
        /// 後判定（試玩回饋 4）：剛被直接打中的 lateBlockWindow 秒內按舉盾，那一下改算格擋（變成內傷）；結果是 Blocked、lost 是 0。
        /// 那一下直接命中的血本來就等窗口過了才扣，所以不會先扣再退；PlayerController 取消受擊反應、PlayerFeedback 播格擋回饋。攻擊方收到的仍是 Hit（失衡值、派生不重算）。
        /// </summary>
        public event Action<PlayerDamageReport> OnLateBlock;

        public float Current { get; private set; }
        public float Max => stats.maxHealth;
        /// <summary>內傷：下一次受到傷害時一起扣掉的血量（0..目前血量；跟目前血量一樣多時，下一次受傷就倒下）。</summary>
        public float InternalInjury { get; private set; }
        public bool IsDead => Current <= 0f;
        public int BonesLeft { get; private set; }
        public int BonesMax => stats.boneCount;
        /// <summary>下一根骨頭的累積進度 0..1。</summary>
        public float BoneProgress { get; private set; }
        /// <summary>被直接打中後的無敵時間內。</summary>
        public bool IsHitInvulnerable => Time.time < hitInvulnerableUntil;
        public float HitInvulnerableRemaining => Mathf.Max(0f, hitInvulnerableUntil - Time.time);
        /// <summary>強制無敵（Debug F2，之後的演出也可以用）：所有攻擊都當成閃過。</summary>
        public bool ForcedInvulnerable { get; set; }
        /// <summary>正在翻滾，而且這次翻滾還能算成功閃避。</summary>
        public bool IsDodging => controller != null && controller.IsRolling && !ForcedInvulnerable && !IsHitInvulnerable && !IsDead;
        /// <summary>被壓制中（T38，狀態在 PlayerController）。</summary>
        public bool IsPinned => controller != null && controller.IsPinned;

        /// <summary>壓制的攻擊方放手：直接起身（PlayerController.ReleasePin）。</summary>
        public void ReleasePin()
        {
            if (controller != null) controller.ReleasePin();
        }

        PlayerController controller;
        PlayerStamina stamina;
        PlayerAttack attack;
        HitStop hitStop;
        float hitInvulnerableUntil = float.NegativeInfinity;
        bool boneGainEnabled = true;
        // 第幾次翻滾、哪一次已經算過成功閃避：翻滾結束後才收到的回報仍算在最後一次翻滾上
        int rollCount, creditedRoll;
        // 後判定：還沒扣血、可以改算格擋的直接命中與截止時間
        bool lateBlockPending;
        DamageInfo lateBlockInfo;
        float lateBlockUntil;

        /// <summary>設定暫時持有量；教學與開戰補給共用，不改 SO 或存檔。</summary>
        public void SetBones(int count, bool clearProgress = true)
        {
            BonesLeft = Mathf.Clamp(count, 0, BonesMax);
            if (clearProgress || BonesLeft >= BonesMax) BoneProgress = 0f;
            OnBonesChanged?.Invoke(BonesLeft, BonesMax);
            OnBoneProgressChanged?.Invoke(BoneProgress);
        }

        /// <summary>暫停／恢復戰鬥累積；預設開啟，教學只發指定補給。</summary>
        public void SetBoneGainEnabled(bool value) => boneGainEnabled = value;

        // 難度修正的盾反判定加長（PlayerController.Difficulty）
        float ParryWindowBonus => controller != null ? controller.Difficulty.parryWindowBonus : 0f;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            stamina = GetComponent<PlayerStamina>();
            attack = GetComponent<PlayerAttack>();
            hitStop = GetComponent<HitStop>();
            Current = stats.maxHealth;
            BonesLeft = stats.boneCount;
        }

        void OnEnable()
        {
            if (attack != null) attack.OnAttackHit += HandleAttackHit;
            if (controller != null) controller.OnRollStarted += HandleRollStarted;
        }

        void OnDisable()
        {
            if (attack != null) attack.OnAttackHit -= HandleAttackHit;
            if (controller != null) controller.OnRollStarted -= HandleRollStarted;
        }

        void HandleRollStarted(Vector3 direction) => rollCount++;

        public void NotifyNearMiss(in DamageInfo info)
        {
            if (ForcedInvulnerable || IsHitInvulnerable || IsDead) return;
            CreditDodge(info);
        }

        void CreditDodge(in DamageInfo info)
        {
            if (rollCount == 0 || creditedRoll == rollCount) return;
            creditedRoll = rollCount;
            OnDodgeSucceeded?.Invoke(info);
        }

        void Start()
        {
            // 讓先訂閱的 UI 拿到初始值
            OnHealthChanged?.Invoke(Current, Max);
            OnInternalInjuryChanged?.Invoke(InternalInjury, Max);
            OnBonesChanged?.Invoke(BonesLeft, BonesMax);
            OnBoneProgressChanged?.Invoke(BoneProgress);
        }

        /// <summary>
        /// 換成另一份數值（PlayerRig.ApplyStats 呼叫）：refill 時補滿血量與骨頭、清掉內傷（倒下了就不補），否則只把目前值夾到新上限以內。
        /// 上限可能變了，所以血量與骨頭的事件都重送一次。
        /// </summary>
        public void SetStats(PlayerStats value, bool refill)
        {
            if (value == null) return;
            stats = value;
            if (refill && !IsDead)
            {
                Current = Max;
                InternalInjury = 0f;
                BonesLeft = BonesMax;
            }
            else
            {
                Current = Mathf.Min(Current, Max);
                InternalInjury = Mathf.Min(InternalInjury, Current);
                BonesLeft = Mathf.Min(BonesLeft, BonesMax);
            }
            if (BonesLeft >= BonesMax) BoneProgress = 0f;
            OnHealthChanged?.Invoke(Current, Max);
            OnInternalInjuryChanged?.Invoke(InternalInjury, Max);
            OnBonesChanged?.Invoke(BonesLeft, BonesMax);
            OnBoneProgressChanged?.Invoke(BoneProgress);
        }

        public DamageOutcome TakeDamage(in DamageInfo info)
        {
            if (IsDead) return DamageResult.Ignored;

            bool blocking = controller.IsBlocking;
            float held = blocking ? controller.BlockHeldTime : -1f;
            bool guarded = !info.ignoreDefense && blocking && IsInFront(info.sourcePosition);

            DamageResult result;
            float injury = 0f, staminaLoss = 0f;
            // 被壓住時受擊後無敵不算（T38）：壓制的連抓與踢開都要打得到
            // 一招裡指定不理會受擊後無敵的那幾下也打得到（T46：貓爪連擊）
            bool hitInvulnerable = IsHitInvulnerable && !controller.IsPinned && !info.ignoreHitInvulnerability;
            if (!info.ignoreInvulnerability && (ForcedInvulnerable || controller.IsInvulnerable || hitInvulnerable))
            {
                result = DamageResult.Evaded;
                // 翻滾無敵閃過才算成功閃避；強制無敵、受擊後無敵不算
                if (controller.IsRolling && !ForcedInvulnerable && !hitInvulnerable) CreditDodge(info);
            }
            else if (guarded && info.canParry && held <= (stats.parryWindow + ParryWindowBonus) * controller.ParryWindowScale)
            {
                result = DamageResult.Parried;
            }
            else if (guarded && info.canBlock)
            {
                staminaLoss = stamina.Drain(info.damage * stats.blockStaminaPerDamage * info.blockStaminaMultiplier);
                injury = BlockInjury(info);
                result = stamina.Current <= 0f ? DamageResult.GuardBroken : DamageResult.Blocked;
            }
            else
            {
                result = DamageResult.Hit;
                hitInvulnerableUntil = Time.time + stats.hitInvulnerableTime;
            }

            // 還在等後判定的上一下：新的攻擊（不是閃過）結算前先扣掉；那一下就倒下時（OnDied 已經送過）這一下不算
            if (result != DamageResult.Evaded) CommitLateBlock();
            if (IsDead) return DamageResult.Ignored;
            if (injury > 0f) SetInternalInjury(InternalInjury + injury);
            else if (result == DamageResult.Parried) SetInternalInjury(InternalInjury - Max * stats.parryInjuryRecovery);
            float lost = 0f;
            if (result == DamageResult.Hit && CanLateBlock(info))
            {
                // 後判定：這一下的血等 lateBlockWindow 過了才扣（Update → CommitLateBlock），期間按舉盾就改算格擋、不扣；回報的是預定要扣的量
                lateBlockPending = true;
                lateBlockInfo = info;
                lateBlockUntil = Time.time + stats.lateBlockWindow;
                lost = info.damage > 0f ? Mathf.Min(info.damage + InternalInjury, Current) : 0f;
            }
            else if (result == DamageResult.Hit) lost = LoseHealth(info.damage);
            OnDamageTaken?.Invoke(new PlayerDamageReport(info, result, lost, staminaLoss, held));
            if (result == DamageResult.Hit || result == DamageResult.Blocked || result == DamageResult.GuardBroken)
                AddBoneProgress(stats.boneGainWhenHurt);
            if (result == DamageResult.Parried)
            {
                if (hitStop != null) hitStop.Play(stats.parryHitStop);
                OnParry?.Invoke(info, stats.parryImbalance);
            }
            else if (result == DamageResult.GuardBroken)
            {
                OnGuardBreak?.Invoke();
            }
            PlayAttackHitStop(info.hitStop, result);
            if (IsDead) OnDied?.Invoke();
            return new DamageOutcome(result, result == DamageResult.Parried ? stats.parryImbalance : 0f);
        }

        // 後判定只給「站在地上、正面、可格擋、反應是沒指定／小／中／大」的直接命中：
        // 擊飛、壓制、擊落會讓攻擊方接後續（跳劈追擊、連抓），倒回去會跟攻擊方的狀態對不上
        bool CanLateBlock(in DamageInfo info)
        {
            if (stats.lateBlockWindow <= 0f || IsDead || info.ignoreDefense || !info.canBlock) return false;
            if (controller == null || !controller.IsGrounded || controller.IsPinned || controller.IsExecuting) return false;
            switch (info.reaction)
            {
                case HitReaction.Default:
                case HitReaction.Light:
                case HitReaction.Medium:
                case HitReaction.Heavy:
                    return IsInFront(info.sourcePosition);
                default:
                    return false;
            }
        }

        /// <summary>
        /// 舉盾按下的那一幀（PlayerController）呼叫：直接命中還在 lateBlockWindow 內（血還沒扣）就把那一下改算格擋——不扣血、改成格擋的內傷與耐力消耗、清掉受擊後無敵，送 OnLateBlock。
        /// 扣完耐力會破防時不改，馬上照被打中扣血。回傳有沒有改。
        /// </summary>
        public bool TryLateBlock()
        {
            if (!lateBlockPending || IsDead) return false;
            if (Time.time > lateBlockUntil) { CommitLateBlock(); return false; }
            var info = lateBlockInfo;
            float cost = info.damage * stats.blockStaminaPerDamage * info.blockStaminaMultiplier;
            if (stamina.Current - cost <= 0f) { CommitLateBlock(); return false; }
            lateBlockPending = false;
            float staminaLoss = stamina.Drain(cost);
            SetInternalInjury(InternalInjury + BlockInjury(info));
            hitInvulnerableUntil = float.NegativeInfinity;
            OnLateBlock?.Invoke(new PlayerDamageReport(info, DamageResult.Blocked, 0f, staminaLoss, 0f));
            return true;
        }

        // 格擋的這一下變成多少內傷
        float BlockInjury(in DamageInfo info) => info.damage * (1f - stats.blockDamageReduction);

        // 後判定的窗口過了（或要結算下一下、按舉盾但耐力不夠）：扣掉那一下直接命中的血
        void CommitLateBlock()
        {
            if (!lateBlockPending) return;
            lateBlockPending = false;
            if (IsDead) return;
            LoseHealth(lateBlockInfo.damage);
            if (IsDead) OnDied?.Invoke();
        }

        void Update()
        {
            if (lateBlockPending && Time.time > lateBlockUntil) CommitLateBlock();
        }

        // 攻擊要求的畫面停頓（T39 狂戰貓上斬）：擋下停 blocked；直接命中或破防停 hit 再接慢動作。盾反只播自己的 parryHitStop
        void PlayAttackHitStop(in HitStopSpec spec, DamageResult result)
        {
            if (hitStop == null || spec.IsNone) return;
            if (result == DamageResult.Blocked) hitStop.Play(spec.blocked);
            else if (result == DamageResult.Hit || result == DamageResult.GuardBroken) hitStop.Play(spec.hit, spec.slowMotionScale, spec.slowMotionTime);
        }

        /// <summary>還有骨頭、沒倒下、需要恢復（沒滿血或有內傷）就扣一根並回傳 true；恢復由 PlayerController 在動作期間呼叫 RecoverWithBone。</summary>
        public bool TryUseBone()
        {
            if (IsDead || BonesLeft <= 0 || (Current >= Max && InternalInjury <= 0f)) return false;
            BonesLeft--;
            OnBonesChanged?.Invoke(BonesLeft, BonesMax);
            return true;
        }

        /// <summary>啃骨頭的恢復量：先消內傷，內傷消完剩下的才回血。</summary>
        public void RecoverWithBone(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float injury = Mathf.Min(amount, InternalInjury);
            SetInternalInjury(InternalInjury - injury);
            Heal(amount - injury);
        }

        /// <summary>只回血，不動內傷。</summary>
        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            SetHealth(Current + amount);
        }

        /// <summary>
        /// 場地造成的傷害（掉進虛空）：不經過格擋、翻滾無敵與受擊後無敵，不推開、不播受擊回饋、不累積骨頭；
        /// F2／強制無敵照樣擋住（Debug 方便）。內傷照樣一起扣。扣到 0 就倒下。回傳實際扣掉的血量。
        /// </summary>
        public float TakeEnvironmentDamage(float amount)
        {
            if (IsDead || amount <= 0f || ForcedInvulnerable) return 0f;
            float lost = LoseHealth(amount);
            if (IsDead) OnDied?.Invoke();
            return lost;
        }

        /// <summary>給一段受擊後無敵（掉進虛空傳送回來時用），已經比較長就不縮短。</summary>
        public void GrantInvulnerability(float seconds)
        {
            if (seconds <= 0f) return;
            hitInvulnerableUntil = Mathf.Max(hitInvulnerableUntil, Time.time + seconds);
        }

        // 刀打中有效果才算（Boss 無敵時是 Evaded）；處決那一刀只算處決的量
        void HandleAttackHit(HitReport report)
        {
            if (report.result != DamageResult.Hit) return;
            AddBoneProgress(report.info.isExecution ? stats.boneGainPerExecution : stats.boneGainPerHit);
        }

        /// <summary>累積骨頭（單位：根）。湊滿 1 根就加一根；滿上限時進度歸零、多的丟掉。</summary>
        void AddBoneProgress(float amount)
        {
            if (!boneGainEnabled || IsDead || amount <= 0f || BonesLeft >= BonesMax) return;

            // 0.05 累加 20 次會停在 0.99999，留一點誤差
            const float epsilon = 1e-4f;
            float progress = BoneProgress + amount;
            int earned = 0;
            while (progress >= 1f - epsilon && BonesLeft + earned < BonesMax)
            {
                earned++;
                progress = Mathf.Max(0f, progress - 1f);
            }
            if (BonesLeft + earned >= BonesMax) progress = 0f;

            BoneProgress = progress;
            OnBoneProgressChanged?.Invoke(BoneProgress);
            if (earned == 0) return;
            BonesLeft += earned;
            OnBonesChanged?.Invoke(BonesLeft, BonesMax);
            OnBoneEarned?.Invoke();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
        /// <summary>Debug 用：直接設定血量（F7 設 0 測失敗）。不會觸發 OnDamageTaken；設到 0 會倒下。</summary>
        public void DebugSetHealth(float value)
        {
            if (IsDead) return;
            SetHealth(value);
            if (IsDead) OnDied?.Invoke();
        }
#endif

        // 攻擊來源在面向左右 blockAngle / 2 以內；貼在身上分不出方向時算正面
        bool IsInFront(Vector3 source)
        {
            Vector3 to = source - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return true;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            return Vector3.Angle(forward, to) <= stats.blockAngle * 0.5f;
        }

        // 受到傷害：連同全部內傷一起扣，內傷歸零。傷害 0 的攻擊（怒吼推開、墜月衝擊波）不引爆內傷。回傳實際扣掉的血量
        float LoseHealth(float damage)
        {
            if (damage <= 0f) return 0f;
            float total = damage + InternalInjury;
            SetInternalInjury(0f);
            return -SetHealth(Current - total);
        }

        // 浮點誤差的容許值（HP），不是玩法數值
        const float InjuryEpsilon = 0.001f;

        void SetInternalInjury(float value)
        {
            value = Mathf.Clamp(value, 0f, Current);
            // 啃骨頭是每幀一點一點消的，浮點誤差會剩下看不見的一點點，滿血時還能再啃一根
            if (value < InjuryEpsilon) value = 0f;
            if (value == InternalInjury) return;
            InternalInjury = value;
            OnInternalInjuryChanged?.Invoke(InternalInjury, Max);
        }

        /// <returns>血量的變化量（扣血為負）。</returns>
        float SetHealth(float value)
        {
            value = Mathf.Clamp(value, 0f, Max);
            // 啃骨頭是每幀一點一點加的，浮點誤差會停在 99.99999，看起來滿血卻還能再啃一根
            if (Mathf.Approximately(value, Max)) value = Max;
            float delta = value - Current;
            if (delta == 0f) return 0f;
            Current = value;
            OnHealthChanged?.Invoke(Current, Max);
            if (InternalInjury > Current) SetInternalInjury(Current);
            return delta;
        }
    }
}
