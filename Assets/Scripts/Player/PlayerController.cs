using System;
using System.Collections.Generic;
using BossFight.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.Player
{
    /// <summary>玩家目前在做的動作，同一時間只有一個。舉盾不算動作：沒有動作、站在地上時按住右鍵就是舉盾。</summary>
    public enum PlayerAction
    {
        None,
        Roll,
        /// <summary>揮刀（輕攻擊或重擊），細節在 PlayerAttack。</summary>
        Attack,
        /// <summary>按住左鍵蓄力，滿 heavyChargeTime 劈出重擊。</summary>
        Charge,
        /// <summary>啃骨頭回血。</summary>
        Heal,
        /// <summary>處決頭暈的目標（F），細節在 PlayerAttack（IsExecution）。</summary>
        Execute,
        GuardBreak,
        Dead,
        /// <summary>在空中被直接打中、被打飛：不能操作，往後空翻一圈，airHitKnockbackTime 到而且落地才結束。
        /// 攻擊指定極大或地面擊飛（T38）時也是這個：飛得更高更遠，落地後接倒地。</summary>
        Launched,
        /// <summary>被「中」的攻擊直接打中（T38）：mediumStaggerTime 內不能移動、不能出動作、不能舉盾。</summary>
        Staggered,
        /// <summary>倒地（T38，「大」、擊飛落地、壓制被踢開）：躺著被推開，停下後 knockdownLieTime，再起身 knockdownGetUpTime；倒下到起身開始後 getUpInvulnerableTime 無敵（試玩回饋 4）。</summary>
        KnockedDown,
        /// <summary>被壓制（T38，飛撲壓制）：躺在地上不能操作，由攻擊方接著打；換成別的等級的攻擊、攻擊方放手或 pinMaxTime 沒再被打才結束。</summary>
        Pinned,
        /// <summary>丟投擲物（Dec 4，PlayerThrow）：站著不動，到 releaseTime 放手，throwDuration 結束；放手後可以舉盾取消，放手前被打斷就退回這次。</summary>
        Throw,
    }

    /// <summary>
    /// 刀盾狗的移動、跳躍、翻滾、舉盾、攻擊、啃骨頭與處決。數值全部讀 PlayerStats；輸入讀 Project-wide Actions（Assets/InputSystem_Actions）的 Player map：
    /// Move 移動（相對鏡頭）、Jump 跳躍、Roll 翻滾、Block 舉盾、Attack 攻擊（點擊輕攻擊、長按重擊）、Heal 啃骨頭、Execute 處決、LockOn 鎖定。
    /// 鎖定由這裡決定（玩法的一部分）：LockOn 在 Inspector 列出的 LockOnTarget 裡，選 lockOnRange 內離鏡頭中心最近（鏡頭正前方與目標 AimPoint 的夾角最小）的一個
    /// （Dec 4 起；沒有鏡頭時選距離最近的），再按一次解除，目標不能鎖定時自動解除；
    /// 結果用 OnLockTargetChanged 送出，CameraController 訂閱它切換鎖定鏡頭。鎖定時角色面向目標，前後是靠近／遠離，左右是繞著目標走。
    /// 處決：Inspector 列出的 ExecutionTarget 裡，executeRange 內最近、可以處決的一個（Boss 頭暈中）；站在地上、沒有動作、蓄力中都可以按，
    /// 揮刀中按會先記下來，到可取消的時間才接。轉向目標劈出 executeAttack，整段不能取消，executeInvulnerable 時無敵。
    /// 揮刀交給 PlayerAttack；受傷結算在 PlayerHealth，這裡訂閱它的事件處理蓄力中斷、破防與倒地。
    /// 演出期間（開場、轉階段）由 CutsceneDirector 呼叫 SetInputLocked 鎖住輸入：不讀任何按鍵，只照 ScriptedMoveTo 給的位置走（重力照常）。
    /// 被打退：受傷結算後往遠離攻擊來源的水平方向推開，距離與時間讀 PlayerStats 的「被打退」（空中受擊 &gt; 受擊 &gt; 格擋 &gt; 盾反）。
    /// 地上被直接打中時推開的期間不能移動；在空中被直接打中改成擊飛（PlayerAction.Launched）：往上彈、不能操作，落地才結束。
    /// 受擊反應（T38）：攻擊指定 DamageInfo.reaction 時改照 PlayerStats「受擊反應」：小（推開、只鎖移動）、中（硬直 Staggered）、
    /// 大（倒地 KnockedDown → 起身）、極大（格擋後滑；沒擋下擊飛很高，落地倒地）、地面擊飛（擊飛，落地倒地）、壓制（Pinned，攻擊方驅動）。
    /// 在空中被小、中打到照原本的空中擊飛；Default 完全照原本的被打退，所以 OIIA 貓與序章不變。
    /// 動畫由 DaoDunDogAnimator 讀這裡的狀態來擺姿勢。
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerStamina))]
    [RequireComponent(typeof(PlayerHealth), typeof(PlayerAttack))]
    [DisallowMultipleComponent]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] PlayerStats stats;

        // 場景物件，由 PlayerSpawner 生成角色後經 PlayerRig.SetSceneReferences 填入（T18）
        Transform cameraTransform; // 移動方向以這個鏡頭為準（Main Camera）
        readonly List<LockOnTarget> lockTargets = new List<LockOnTarget>(); // 按鎖定時選 lockOnRange 內離鏡頭中心最近的一個
        readonly List<ExecutionTarget> executionTargets = new List<ExecutionTarget>(); // 按處決時選 executeRange 內最近、現在可以處決的一個

        /// <summary>翻滾開始；參數是翻滾方向（水平單位向量）。</summary>
        public event Action<Vector3> OnRollStarted;
        public event Action OnRollEnded;
        public event Action OnJumped;
        /// <summary>自由操作時實際走過的水平距離；不含翻滾、攻擊踏步、劇情移動或瞬移。</summary>
        public event Action<float> OnMoved;
        /// <summary>實際位置改變（含翻滾）；範圍觸發可訂閱，不必在上層輪詢玩家。</summary>
        public event Action<Vector3> OnPositionChanged;
        /// <summary>啃骨頭動作自然完成，參數為結算後血量與上限。</summary>
        public event Action<float, float> OnHealCompleted;
        /// <summary>鎖定目標改變；null 表示解除鎖定。</summary>
        public event Action<LockOnTarget> OnLockTargetChanged;
        /// <summary>動作改變；參數是新的動作。連擊接下一段不算改變（看 PlayerAttack.OnAttackStarted）。</summary>
        public event Action<PlayerAction> OnActionChanged;
        /// <summary>輸入鎖住或解除（SetInputLocked，有變化才送）；投擲物 HUD 鎖住時藏起來。</summary>
        public event Action<bool> OnInputLockChanged;

        public PlayerAction Action { get; private set; }
        public bool IsGrounded { get; private set; } = true;
        public bool IsBlocking { get; private set; }
        /// <summary>這次舉盾已經舉了多久（秒）；沒舉盾為 0。盾反判定用。</summary>
        public float BlockHeldTime => IsBlocking ? Time.time - blockStartTime : 0f;
        public bool IsRolling => Action == PlayerAction.Roll;
        public bool IsExecuting => Action == PlayerAction.Execute;
        public bool IsDead => Action == PlayerAction.Dead;
        /// <summary>
        /// 翻滾開始後的 rollInvulnerableTime（加上難度修正）秒內、處決中（executeInvulnerable）、倒地到起身開始後 getUpInvulnerableTime 秒內（試玩回饋 4：防止被壓起身）無敵；
        /// 受擊後的無敵在 PlayerHealth。
        /// </summary>
        public bool IsInvulnerable => (IsRolling && rollTime < stats.rollInvulnerableTime + Difficulty.rollInvulnerableBonus) || (IsExecuting && stats.executeInvulnerable)
                                      || (IsKnockedDown && (!gettingUp || knockdownTimer < stats.getUpInvulnerableTime) && stats.getUpInvulnerableTime > 0f);
        /// <summary>連按懲罰（試玩回饋 4）：盾反判定時間要乘的倍率，parrySpamFactor 的連按次數次方；盾反成功或間隔夠長歸 1。</summary>
        public float ParryWindowScale => parrySpamCount > 0 ? Mathf.Pow(stats.parrySpamFactor, parrySpamCount) : 1f;
        /// <summary>難度修正（BattleManager 開場前用 SetDifficulty 設定）；翻滾無敵與 PlayerHealth 的盾反判定讀數值時加上去。</summary>
        public DifficultyModifiers Difficulty { get; private set; } = DifficultyModifiers.None;
        /// <summary>正在處決的目標；沒有處決時為 null。</summary>
        public ExecutionTarget ExecutingTarget { get; private set; }
        /// <summary>目前這次翻滾的進度 0..1。</summary>
        public float RollProgress => IsRolling ? Mathf.Clamp01(rollTime / stats.rollDuration) : 0f;
        /// <summary>目前（或上一次）翻滾的方向，水平單位向量。</summary>
        public Vector3 RollDirection { get; private set; }
        /// <summary>蓄力進度 0..1；滿了就劈出重擊。</summary>
        public float ChargeProgress => Action == PlayerAction.Charge ? Mathf.Clamp01(actionTime / stats.heavyChargeTime) : 0f;
        /// <summary>啃骨頭進度 0..1。</summary>
        public float HealProgress => Action == PlayerAction.Heal ? Mathf.Clamp01(actionTime / stats.boneDuration) : 0f;
        /// <summary>投擲動作開始後的秒數（DaoDunDogAnimator 的丟出姿勢）；不在投擲時 0。</summary>
        public float ThrowElapsed => Action == PlayerAction.Throw ? actionTime : 0f;
        /// <summary>投擲物（沒有 PlayerThrow 時 null）。</summary>
        public PlayerThrow Throwing => throwing;
        public bool IsLaunched => Action == PlayerAction.Launched;
        /// <summary>擊飛的空翻進度 0..1（這次擊飛的時間走完為 1，之後等落地）。</summary>
        public float LaunchProgress => IsLaunched ? Mathf.Clamp01(actionTime / Mathf.Max(0.01f, launchDuration)) : 0f;
        /// <summary>中級硬直中（T38）。</summary>
        public bool IsStaggered => Action == PlayerAction.Staggered;
        /// <summary>倒地或起身中（T38）。</summary>
        public bool IsKnockedDown => Action == PlayerAction.KnockedDown;
        /// <summary>正在起身（倒地的後段）。</summary>
        public bool IsGettingUp => IsKnockedDown && gettingUp;
        /// <summary>被壓制中（T38）。</summary>
        public bool IsPinned => Action == PlayerAction.Pinned;
        /// <summary>躺在地上的程度 0..1：倒地、壓制為 1，起身時從 1 降到 0；動畫用。</summary>
        public float LyingWeight => IsPinned ? 1f : IsKnockedDown ? (gettingUp ? 1f - Mathf.Clamp01(knockdownTimer / stats.knockdownGetUpTime) : 1f) : 0f;
        /// <summary>還在被打退（推開的位移還沒走完）。</summary>
        public bool IsKnockbackActive => damagePushDistance > 0f;
        /// <summary>目前（或上一次）被打退的方向，水平單位向量。</summary>
        public Vector3 KnockbackDirection => damagePushDirection;
        /// <summary>地上被直接打中後推開的期間，不能移動。</summary>
        public bool IsHitStunned => hitStunTime > 0f;
        /// <summary>破防剩餘時間（秒）。</summary>
        public float GuardBreakRemaining => Action == PlayerAction.GuardBreak ? Mathf.Max(0f, stats.guardBreakDuration - actionTime) : 0f;
        public float MoveSpeed => stats.moveSpeed;
        /// <summary>目前讀的數值（PlayerSpawner 套用角色定義與修正後的複本，T19）。</summary>
        public PlayerStats Stats => stats;
        public float PlanarSpeed { get; private set; }
        public LockOnTarget LockTarget { get; private set; }
        /// <summary>演出中：不讀輸入，只照 ScriptedMoveTo 走。</summary>
        public bool InputLocked { get; private set; }

        CharacterController cc;
        PlayerStamina stamina;
        PlayerHealth health;
        PlayerAttack attack;
        PlayerThrow throwing;
        InputAction moveAction, jumpAction, rollAction, blockAction, attackAction, healAction, executeAction, lockOnAction, throwAction;
        Vector3 planarVelocity;
        float verticalVelocity;
        float airHangRemaining;
        float rollTime, rollTravelled;
        float blockStartTime = float.NegativeInfinity;
        int parrySpamCount;
        float actionTime, healed;
        bool jumpRequested, bufferedAttack, bufferedRoll, bufferedExecute;
        Vector3 scriptedTarget, scriptedFace;
        bool hasScriptedTarget;
        Vector3 damagePushDirection;
        float damagePushDistance, damagePushDuration, damagePushTime, damagePushTravelled;
        float hitStunTime;
        bool damagePushLinear; // 擊飛的水平位移照等速（跟著拋物線），被打退照先快後慢
        float launchDuration;  // 這次擊飛的空翻時間
        bool launchKnockdown;  // 這次擊飛落地後倒地（T38）
        bool gettingUp;        // 倒地：false = 躺著，true = 起身中
        float knockdownTimer, pinTimer;

        /// <summary>移動方向以這個鏡頭為準（Main Camera）；PlayerSpawner 生成後設定。</summary>
        public void SetCameraTransform(Transform value) => cameraTransform = value;

        /// <summary>可以被鎖定的目標（Boss）；PlayerSpawner 生成後設定。</summary>
        public void SetLockTargets(IEnumerable<LockOnTarget> targets) => Fill(lockTargets, targets);

        /// <summary>可以處決的目標（Boss）；PlayerSpawner 生成後設定。</summary>
        public void SetExecutionTargets(IEnumerable<ExecutionTarget> targets) => Fill(executionTargets, targets);

        static void Fill<T>(List<T> list, IEnumerable<T> items) where T : UnityEngine.Object
        {
            list.Clear();
            if (items == null) return;
            foreach (var item in items)
            {
                if (item != null) list.Add(item);
            }
        }

        /// <summary>換成另一份數值（PlayerRig.ApplyStats 呼叫；角色定義加上修正後的複本）。</summary>
        public void SetStats(PlayerStats value)
        {
            if (value != null) stats = value;
        }

        /// <summary>套用難度修正（不改 PlayerStats，讀數值時才加）；null = 不修正。</summary>
        public void SetDifficulty(DifficultyModifiers modifiers) => Difficulty = modifiers ?? DifficultyModifiers.None;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            stamina = GetComponent<PlayerStamina>();
            health = GetComponent<PlayerHealth>();
            attack = GetComponent<PlayerAttack>();
            throwing = GetComponent<PlayerThrow>();

            var actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("[Player] 找不到 Project-wide Input Actions，請在 Project Settings > Input System Package 指定 InputSystem_Actions。", this);
                enabled = false;
                return;
            }
            moveAction = actions.FindAction("Player/Move", true);
            jumpAction = actions.FindAction("Player/Jump", true);
            rollAction = actions.FindAction("Player/Roll", true);
            blockAction = actions.FindAction("Player/Block", true);
            attackAction = actions.FindAction("Player/Attack", true);
            healAction = actions.FindAction("Player/Heal", true);
            executeAction = actions.FindAction("Player/Execute", true);
            lockOnAction = actions.FindAction("Player/LockOn", true);
            throwAction = actions.FindAction("Player/Throw", false);
        }

        void OnEnable()
        {
            moveAction?.actionMap.Enable();
            health.OnDamageTaken += HandleDamageTaken;
            health.OnLateBlock += HandleLateBlock;
            health.OnDied += HandleDied;
        }

        void OnDisable()
        {
            damagePushDistance = 0f;
            hitStunTime = 0f;
            if (IsLaunched || IsStaggered || IsKnockedDown || IsPinned || Action == PlayerAction.Throw) SetAction(PlayerAction.None);
            health.OnDamageTaken -= HandleDamageTaken;
            health.OnLateBlock -= HandleLateBlock;
            health.OnDied -= HandleDied;
            ReleaseExecutionTarget();
        }

        /// <summary>解除鎖定（演出結束前把視角擺回玩家背後時用）。</summary>
        public void ClearLockTarget() => SetLockTarget(null);

        /// <summary>
        /// 鎖住或解除輸入（演出用）。鎖住時清掉預約的輸入、中斷蓄力；正在做的動作（翻滾、揮刀）照常做完。鎖住期間不能切換鎖定。
        /// 解除時停止照腳本走；照腳本走的速度（跳過演出時一幀被推開好幾公尺）不帶進操作，免得解除後繼續滑。
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            bool changed = InputLocked != locked;
            InputLocked = locked;
            jumpRequested = bufferedAttack = bufferedRoll = bufferedExecute = false;
            if (locked && Action == PlayerAction.Charge) SetAction(PlayerAction.None);
            if (!locked && hasScriptedTarget)
            {
                hasScriptedTarget = false;
                planarVelocity = Vector3.zero;
            }
            if (changed) OnInputLockChanged?.Invoke(locked);
        }

        /// <summary>輸入鎖住時，這一幀往 position（只看水平）走過去，面向前進方向；由 Timeline 每幀給。</summary>
        public void ScriptedMoveTo(Vector3 position) => ScriptedMoveTo(position, Vector3.zero);

        /// <summary>同上，但面向 face（水平方向；零向量 = 面向前進方向），例如被衝擊波推開時面向 Boss 往後滑。</summary>
        public void ScriptedMoveTo(Vector3 position, Vector3 face)
        {
            scriptedTarget = position;
            scriptedFace = Flat(face);
            hasScriptedTarget = true;
        }

        /// <summary>直接瞬移到 position、轉向 rotation（演出開始、跳過時用）。</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            damagePushDistance = 0f;
            hitStunTime = 0f;
            if (IsLaunched || IsStaggered || IsKnockedDown || IsPinned) SetAction(PlayerAction.None);
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
            scriptedTarget = position;
        }

        void Update()
        {
            UpdateLockOn();
            float dt = Time.deltaTime;
            Vector2 input = IsDead || InputLocked ? Vector2.zero : Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            GetMoveFrame(out Vector3 forward, out Vector3 right);
            Vector3 wishDir = forward * input.y + right * input.x;
            Vector3 scriptedDelta = Vector3.zero;
            if (InputLocked && hasScriptedTarget)
            {
                scriptedDelta = Flat(scriptedTarget - transform.position);
                wishDir = scriptedDelta.sqrMagnitude > 1e-6f ? scriptedDelta.normalized : Vector3.zero;
            }

            bool stunned = hitStunTime > 0f;
            if (!IsDead && !InputLocked) HandleActionInput(wishDir);
            bool blockPressed = !IsDead && !InputLocked && blockAction.WasPressedThisFrame();
            // 試玩回饋 4：剛被直接打中的小窗口內按舉盾 → 改算格擋（PlayerHealth 退回傷害、送 OnLateBlock，這裡的 HandleLateBlock 取消受擊反應）
            if (blockPressed) health.TryLateBlock();
            // 試玩回饋 1：按下舉盾的那一幀就能中斷大部分的動作與後搖（CanBlockCancel），盾反的計時從這一幀開始
            if (blockPressed && CanBlockCancel()) CancelForBlock();

            // 試玩回饋 1：空中也能舉盾（原本要站在地上）
            bool blocking = !InputLocked && Action == PlayerAction.None && blockAction.IsPressed();
            if (blocking && !IsBlocking)
            {
                // 連按懲罰：跟上一次舉盾的間隔太短就累計，盾反判定時間縮短（ParryWindowScale）
                parrySpamCount = Time.time - blockStartTime < stats.parrySpamInterval ? parrySpamCount + 1 : 0;
                blockStartTime = Time.time;
            }
            IsBlocking = blocking;
            stamina.Regenerate(dt, IsBlocking, BlockHeldTime);

            Vector3 delta;
            switch (Action)
            {
                case PlayerAction.None:
                    if (InputLocked)
                    {
                        // 演出：Timeline 已經算好這一幀該在哪，直接走過去
                        delta = scriptedDelta;
                        planarVelocity = dt > 0f ? scriptedDelta / dt : Vector3.zero;
                        break;
                    }
                    float speed = stats.moveSpeed * (IsBlocking ? stats.blockMoveSpeedMultiplier : 1f);
                    // 被直接打中、推開的期間不能移動
                    planarVelocity = stunned ? Vector3.zero : Vector3.MoveTowards(planarVelocity, wishDir * speed, stats.acceleration * dt);
                    delta = planarVelocity * dt;
                    if (LockTarget != null) delta = OrbitAroundTarget(delta);
                    break;
                case PlayerAction.Roll:
                    delta = RollStep(dt);
                    break;
                case PlayerAction.Attack:
                case PlayerAction.Execute:
                    planarVelocity = Vector3.zero;
                    delta = attack.Tick(dt);
                    break;
                default:
                    // 蓄力、啃骨頭、破防、倒地、擊飛、硬直、被壓制：自己不動（擊飛與倒地滑出去的位移在下面的擊退）
                    planarVelocity = Vector3.zero;
                    delta = Vector3.zero;
                    break;
            }

            UpdateFacing(stunned ? Vector3.zero : wishDir, dt);

            // 畫面停頓（timeScale = 0）時不動 CharacterController：Move 位移為 0 時 isGrounded 會變成 false，舉盾跟著掉
            if (dt > 0f)
            {
                // 擊退是傷害鏈的可選資料；鎖輸入時也照走，不改相機或別人的輸入鎖。
                Vector3 push = DamagePushStep(dt);
                delta += push;
                if (hitStunTime > 0f) hitStunTime = Mathf.Max(0f, hitStunTime - dt);
                if (InputLocked && hasScriptedTarget) scriptedTarget += push;
                // 重力：著地時歸零再加一幀的量，讓 CharacterController 持續貼地
                IsGrounded = cc.isGrounded;
                if (IsGrounded && verticalVelocity < 0f) verticalVelocity = 0f;
                if (jumpRequested)
                {
                    jumpRequested = false;
                    verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(stats.gravity) * stats.jumpHeight);
                    OnJumped?.Invoke();
                }
                // 擊飛的滯空（Dec 11）：到最高點後停在空中 airHangTime 秒（被別的攻擊打到換了動作就結束）
                if (airHangRemaining > 0f && Action == PlayerAction.Launched && !IsGrounded && verticalVelocity <= 0f)
                {
                    airHangRemaining = Mathf.Max(0f, airHangRemaining - dt);
                    verticalVelocity = 0f;
                }
                else verticalVelocity += stats.gravity * dt;

                Vector3 beforeMove = transform.position;
                cc.Move(delta + Vector3.up * (verticalVelocity * dt));

                if (transform.position != beforeMove) OnPositionChanged?.Invoke(transform.position);

                if (!InputLocked && !stunned && Action == PlayerAction.None && input.sqrMagnitude > 0f)
                {
                    float distance = Flat(transform.position - beforeMove).magnitude;
                    if (distance > 0f) OnMoved?.Invoke(distance);
                }

                Vector3 v = cc.velocity;
                PlanarSpeed = new Vector2(v.x, v.z).magnitude;
            }

            UpdateActionTimers(dt);
        }

        // 每個動作能接受的輸入。揮刀中的左鍵、翻滾、處決會先記下來，到 cancelTime 才執行
        void HandleActionInput(Vector3 wishDir)
        {
            bool attackPressed = attackAction.WasPressedThisFrame();
            bool rollPressed = rollAction.WasPressedThisFrame();
            bool executePressed = executeAction.WasPressedThisFrame();

            switch (Action)
            {
                case PlayerAction.None:
                    if (!IsGrounded) break; // 空中只能移動
                    if (executePressed && TryStartExecution()) break;
                    if (rollPressed) TryStartRoll(wishDir);
                    else if (jumpAction.WasPressedThisFrame()) TryJump();
                    else if (healAction.WasPressedThisFrame()) TryStartHeal();
                    else if (throwAction != null && throwAction.WasPressedThisFrame() && throwing != null && throwing.CanBegin) StartThrow(wishDir);
                    else if (attackPressed && !blockAction.IsPressed()) StartCharge(wishDir);
                    break;

                case PlayerAction.Charge:
                    // 處決、翻滾、舉盾取消蓄力；滿 heavyChargeTime 前放開左鍵就是輕攻擊第 1 段
                    if (executePressed && TryStartExecution()) break;
                    if (rollPressed)
                    {
                        SetAction(PlayerAction.None);
                        TryStartRoll(wishDir);
                    }
                    else if (blockAction.WasPressedThisFrame()) SetAction(PlayerAction.None);
                    else if (!attackAction.IsPressed()) StartLightAttack(0, wishDir);
                    break;

                case PlayerAction.Attack:
                    if (attackPressed) bufferedAttack = true;
                    if (rollPressed) bufferedRoll = true;
                    if (executePressed) bufferedExecute = true;
                    if (!attack.CanCancel) break;
                    if (bufferedExecute && TryStartExecution()) break;
                    if (bufferedRoll && stamina.Current >= stats.rollStaminaCost)
                    {
                        attack.Stop();
                        SetAction(PlayerAction.None);
                        TryStartRoll(wishDir);
                    }
                    else if (blockAction.IsPressed())
                    {
                        attack.Stop();
                        SetAction(PlayerAction.None);
                    }
                    else if (bufferedAttack && HasNextCombo) StartLightAttack(attack.ComboIndex + 1, wishDir);
                    break;
            }
        }

        /// <summary>
        /// 現在按舉盾能不能中斷目前的動作（試玩回饋 1，使用者決定）：揮刀判定結束後的後搖、翻滾的無敵段之後、啃骨頭（已回的血留著、骨頭照樣用掉）、
        /// 中硬直、倒地後的起身可以；揮刀前搖與判定中、處決、擊飛、倒地躺著、被壓制、破防不行。蓄力本來就能用舉盾取消（HandleActionInput）。
        /// </summary>
        bool CanBlockCancel()
        {
            switch (Action)
            {
                case PlayerAction.Attack:
                    return attack.IsAttacking && !attack.IsExecution && attack.Elapsed >= attack.Current.hitEnd;
                case PlayerAction.Roll:
                    return rollTime >= stats.rollInvulnerableTime + Difficulty.rollInvulnerableBonus;
                case PlayerAction.Heal:
                case PlayerAction.Staggered:
                    return true;
                case PlayerAction.KnockedDown:
                    return gettingUp;
                case PlayerAction.Throw:
                    return throwing != null && throwing.Released;
                default:
                    return false;
            }
        }

        void CancelForBlock()
        {
            if (Action == PlayerAction.Attack)
            {
                attack.Stop();
                bufferedAttack = bufferedRoll = bufferedExecute = false;
            }
            planarVelocity = Vector3.zero;
            SetAction(PlayerAction.None);
        }

        void UpdateActionTimers(float dt)
        {
            switch (Action)
            {
                case PlayerAction.Roll:
                    if (rollTime >= stats.rollDuration) EndRoll();
                    break;
                case PlayerAction.Attack:
                    if (!attack.IsFinished) break;
                    if (bufferedExecute && TryStartExecution()) break;
                    if (bufferedAttack && HasNextCombo) StartLightAttack(attack.ComboIndex + 1, Flat(transform.forward));
                    else
                    {
                        attack.Stop();
                        SetAction(PlayerAction.None);
                    }
                    break;
                case PlayerAction.Execute:
                    if (!attack.IsFinished) break;
                    attack.Stop();
                    SetAction(PlayerAction.None, true); // 完整播完才標記成功結束，放開目標在 SetAction
                    break;
                case PlayerAction.Charge:
                    actionTime += dt;
                    if (actionTime >= stats.heavyChargeTime) ReleaseHeavy();
                    break;
                case PlayerAction.Heal:
                    TickHeal(dt);
                    break;
                case PlayerAction.GuardBreak:
                    actionTime += dt;
                    if (actionTime >= stats.guardBreakDuration) SetAction(PlayerAction.None);
                    break;
                case PlayerAction.Throw:
                    actionTime += dt;
                    if (throwing != null) throwing.Tick(actionTime);
                    if (throwing == null || actionTime >= throwing.Duration) SetAction(PlayerAction.None);
                    break;
                case PlayerAction.Launched:
                    actionTime += dt;
                    if (actionTime < launchDuration || !IsGrounded) break;
                    if (launchKnockdown) BeginKnockdown();
                    else SetAction(PlayerAction.None);
                    break;
                case PlayerAction.Staggered:
                    actionTime += dt;
                    if (actionTime >= stats.mediumStaggerTime) SetAction(PlayerAction.None);
                    break;
                case PlayerAction.KnockedDown:
                    // 躺著：推開停下、落地後再躺 knockdownLieTime；之後起身 knockdownGetUpTime
                    if (!gettingUp)
                    {
                        if (damagePushDistance > 0f || !IsGrounded) break;
                        knockdownTimer += dt;
                        if (knockdownTimer < stats.knockdownLieTime) break;
                        gettingUp = true;
                        knockdownTimer = 0f;
                        break;
                    }
                    knockdownTimer += dt;
                    if (knockdownTimer >= stats.knockdownGetUpTime) SetAction(PlayerAction.None);
                    break;
                case PlayerAction.Pinned:
                    // 保險：攻擊方 pinMaxTime 沒再打（被打斷、沒放手）就自己起身
                    pinTimer += dt;
                    if (pinTimer >= stats.pinMaxTime) BeginGetUp();
                    break;
            }
        }

        void SetAction(PlayerAction next, bool executionCompleted = false)
        {
            actionTime = 0f;
            if (next == Action) return;
            var prev = Action;
            Action = next;
            if (next != PlayerAction.None) IsBlocking = false;
            if (prev == PlayerAction.Roll) OnRollEnded?.Invoke();
            if (prev == PlayerAction.Execute) ReleaseExecutionTarget(executionCompleted);
            if (prev == PlayerAction.Throw && throwing != null) throwing.End(); // 放手前被打斷就退回這次
            OnActionChanged?.Invoke(next);
        }

        // 鎖定時以「玩家 → 目標」為前方，否則以鏡頭的水平前方為準
        void GetMoveFrame(out Vector3 forward, out Vector3 right)
        {
            if (LockTarget != null) forward = Flat(LockTarget.transform.position - transform.position);
            else forward = cameraTransform != null ? Flat(cameraTransform.forward) : Vector3.zero;
            if (forward.sqrMagnitude < 1e-4f) forward = Flat(transform.forward);
            forward.Normalize();
            right = Vector3.Cross(Vector3.up, forward);
        }

        void TryJump()
        {
            if (stats.jumpStaminaCost > 0f && !stamina.TrySpend(stats.jumpStaminaCost)) return;
            jumpRequested = true;
        }

        void TryStartRoll(Vector3 wishDir)
        {
            // 耐力要夠一次的消耗才能滾（翻滾中照常回復，用「> 0 就能滾」會一直滾下去）
            if (!stamina.TrySpendFull(stats.rollStaminaCost)) return;

            // 沒有方向輸入時往角色面向翻滾
            Vector3 dir = wishDir.sqrMagnitude > 1e-4f ? Flat(wishDir) : Flat(transform.forward);
            RollDirection = dir.normalized;
            SetAction(PlayerAction.Roll);
            rollTime = 0f;
            rollTravelled = 0f;
            planarVelocity = Vector3.zero;

            // 沒鎖定時直接轉向翻滾方向；鎖定時保持面向目標（側滾、後滾）
            if (LockTarget == null) transform.rotation = Quaternion.LookRotation(RollDirection);
            OnRollStarted?.Invoke(RollDirection);
        }

        // 依位移曲線算出這一幀該走的距離，總和剛好是 rollDistance（沒撞到東西的話）
        Vector3 RollStep(float dt)
        {
            rollTime += dt;
            float t = Mathf.Clamp01(rollTime / stats.rollDuration);
            float travelled = stats.rollCurve.Evaluate(t) * stats.rollDistance;
            Vector3 delta = RollDirection * (travelled - rollTravelled);
            rollTravelled = travelled;
            return delta;
        }

        // OnRollEnded 在 SetAction 離開翻滾時送出
        void EndRoll() => SetAction(PlayerAction.None);

        void StartCharge(Vector3 wishDir)
        {
            FaceForAttack(wishDir);
            SetAction(PlayerAction.Charge);
        }

        bool HasNextCombo => !attack.IsHeavy && attack.ComboIndex + 1 < stats.lightCombo.Length;

        void StartLightAttack(int index, Vector3 wishDir)
        {
            if (stats.lightCombo == null || index >= stats.lightCombo.Length)
            {
                SetAction(PlayerAction.None);
                return;
            }
            FaceForAttack(wishDir);
            bufferedAttack = bufferedRoll = bufferedExecute = false;
            attack.Begin(stats.lightCombo[index], index, false);
            SetAction(PlayerAction.Attack);
        }

        // 蓄滿才扣耐力；耐力是 0 就不出招，要重新按左鍵
        void ReleaseHeavy()
        {
            if (!stamina.TrySpend(stats.heavyStaminaCost))
            {
                SetAction(PlayerAction.None);
                return;
            }
            bufferedAttack = bufferedRoll = bufferedExecute = false;
            attack.Begin(stats.heavyAttack, 0, true);
            SetAction(PlayerAction.Attack);
        }

        /// <summary>executeRange 內最近、現在可以處決的目標；沒有時為 null。</summary>
        public ExecutionTarget FindExecutionTarget()
        {
            ExecutionTarget best = null;
            float bestSqr = stats.executeRange * stats.executeRange;
            foreach (var target in executionTargets)
            {
                if (target == null || !target.IsExecutable || target.IsBeingExecuted) continue;
                float sqr = Flat(target.transform.position - transform.position).sqrMagnitude;
                if (sqr > bestSqr) continue;
                best = target;
                bestSqr = sqr;
            }
            return best;
        }

        // 轉向目標劈出處決；目標在處決動作結束前保持可被處決（Boss 的頭暈時間到也先不結束）
        bool TryStartExecution()
        {
            var target = FindExecutionTarget();
            if (target == null || !target.TryBeginExecution()) return false;

            Vector3 face = Flat(target.transform.position - transform.position);
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face);
            bufferedAttack = bufferedRoll = bufferedExecute = false;
            planarVelocity = Vector3.zero;
            attack.BeginExecution(stats.executeAttack);
            SetAction(PlayerAction.Execute);
            ExecutingTarget = target;
            return true;
        }

        // 處決動作結束（打完、倒地、元件停用）時通知目標
        void ReleaseExecutionTarget(bool completed = false)
        {
            var target = ExecutingTarget;
            ExecutingTarget = null;
            if (target != null) target.EndExecution(completed);
        }

        // 出手瞬間轉向：鎖定時對準目標，否則轉向輸入方向（沒輸入就維持面向）
        void FaceForAttack(Vector3 wishDir)
        {
            Vector3 face = LockTarget != null ? Flat(LockTarget.transform.position - transform.position) : Flat(wishDir);
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face);
        }

        // 丟投擲物：出手瞬間轉向（鎖定時對準目標，否則轉向輸入方向、沒輸入就維持面向），之後朝面向丟
        void StartThrow(Vector3 wishDir)
        {
            if (throwing == null || !throwing.CanBegin) return;
            FaceForAttack(wishDir);
            planarVelocity = Vector3.zero;
            SetAction(PlayerAction.Throw);
            throwing.Begin();
        }

        void TryStartHeal()
        {
            if (!health.TryUseBone()) return;
            healed = 0f;
            SetAction(PlayerAction.Heal);
        }

        // 恢復量隨時間線性增加，動作結束時剛好是 boneHealAmount；先消內傷、剩下的才回血
        void TickHeal(float dt)
        {
            actionTime += dt;
            float total = stats.boneHealAmount * Mathf.Clamp01(actionTime / stats.boneDuration);
            health.RecoverWithBone(total - healed);
            healed = total;
            if (actionTime >= stats.boneDuration)
            {
                SetAction(PlayerAction.None);
                OnHealCompleted?.Invoke(health.Current, health.Max);
            }
        }

        // 鎖定時把切線方向的位移換成繞目標的圓弧，半徑只隨前後分量改變；不然一直往側邊走會越繞越遠
        Vector3 OrbitAroundTarget(Vector3 delta)
        {
            Vector3 offset = Flat(transform.position - LockTarget.transform.position);
            float r = offset.magnitude;
            if (r < 1e-3f) return delta;

            Vector3 radialDir = offset / r;
            float radial = Vector3.Dot(delta, radialDir);
            Vector3 tangential = delta - radialDir * radial;
            Vector3 newDir = (offset + tangential).normalized;
            return newDir * Mathf.Max(0f, r + radial) - offset;
        }

        // 處決：面向處決的目標；鎖定：面向目標；翻滾：已在起滾時轉好；舉盾：面向鏡頭前方（可以側移）；移動、蓄力：面向輸入方向。
        // 揮刀時只有鎖定才會跟著目標轉；啃骨頭、破防、倒地都不轉
        void UpdateFacing(Vector3 wishDir, float dt)
        {
            bool canTurn = Action == PlayerAction.None || Action == PlayerAction.Roll || Action == PlayerAction.Charge
                           || (Action == PlayerAction.Attack && LockTarget != null) || IsExecuting;
            if (!canTurn) return;

            Vector3 face;
            if (IsExecuting) face = ExecutingTarget != null ? Flat(ExecutingTarget.transform.position - transform.position) : Vector3.zero;
            else if (LockTarget != null) face = Flat(LockTarget.transform.position - transform.position);
            else if (IsRolling) face = RollDirection;
            else if (InputLocked && hasScriptedTarget && scriptedFace.sqrMagnitude > 1e-4f) face = scriptedFace;
            else if (IsBlocking && cameraTransform != null) face = Flat(cameraTransform.forward);
            else face = wishDir;

            if (face.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), stats.turnSpeed * dt);
        }

        void HandleDamageTaken(PlayerDamageReport report)
        {
            if (IsDead) return;
            var info = report.info;
            var result = report.result;
            var reaction = info.reaction;
            bool hurt = result == DamageResult.Hit || result == DamageResult.GuardBroken;
            if (result == DamageResult.Parried) parrySpamCount = 0;

            // 壓制中：壓制的攻擊（連抓）只延長壓制；換成別的等級（踢開）就照下面那個等級放開
            if (IsPinned && reaction == HitReaction.Pin)
            {
                if (hurt) pinTimer = 0f;
                return;
            }

            // 大以上（T38）：在空中也照等級；破防也算沒擋下
            if (hurt)
            {
                switch (reaction)
                {
                    case HitReaction.Pin:
                        EnterPin(info);
                        return;
                    case HitReaction.Extreme:
                        LaunchByReaction(info, stats.extremeLaunchHeight, stats.extremeLaunchDistance);
                        return;
                    case HitReaction.Launch:
                        LaunchByReaction(info, stats.groundLaunchHeight, stats.groundLaunchDistance);
                        return;
                    case HitReaction.Slam:
                        // 擊落（Dec 11）：在空中就停止往上、往下砸，落地後倒地（倒地的躺著計時本來就等落地）；在地上等於大
                        if (!IsGrounded)
                        {
                            EnterKnockdown(info, stats.slamPushDistance, stats.heavyReactionTime);
                            verticalVelocity = -stats.slamFallSpeed;
                        }
                        else EnterKnockdown(info, stats.heavyReactionDistance, stats.heavyReactionTime);
                        return;
                    case HitReaction.Heavy:
                        // 攻擊自己帶擊退距離時用攻擊的（墜月的衝擊波：推到場地邊緣）
                        if (info.pushDistance > 0f)
                            EnterKnockdown(info, info.pushDistance, info.pushDuration > 0f ? info.pushDuration : stats.heavyReactionTime);
                        else
                            EnterKnockdown(info, stats.heavyReactionDistance, stats.heavyReactionTime);
                        return;
                }
            }

            // 壓制中被別的攻擊打到：放開、起身；倒地中被小、中、沒指定的攻擊打到只推開，繼續躺著或起身
            if (IsPinned) BeginGetUp();
            if (IsKnockedDown)
            {
                StartKnockback(info, result, false);
                return;
            }

            bool airborne = result == DamageResult.Hit && !IsGrounded;
            StartKnockback(info, result, airborne);
            if (airborne) Launch(stats.airHitKnockbackLift, stats.airHitKnockbackTime, false);
            else if (result == DamageResult.Hit && reaction == HitReaction.Medium) EnterStagger();
            else if (result == DamageResult.Hit && Action == PlayerAction.Charge) SetAction(PlayerAction.None); // 蓄力中被打會中斷
            else if (result == DamageResult.GuardBroken) SetAction(PlayerAction.GuardBreak);
        }

        // 後判定改算格擋（試玩回饋 4）：取消直接命中造成的反應（推開鎖移動、硬直、倒地），改成格擋的推開；接著這一幀照常舉盾
        void HandleLateBlock(PlayerDamageReport report)
        {
            if (IsDead || IsExecuting || IsPinned) return;
            if (Action == PlayerAction.Attack) attack.Stop();
            jumpRequested = bufferedAttack = bufferedRoll = bufferedExecute = false;
            planarVelocity = Vector3.zero;
            hitStunTime = 0f;
            damagePushDistance = 0f;
            SetAction(PlayerAction.None);
            StartKnockback(report.info, DamageResult.Blocked, false);
        }

        // 被打退：空中受擊 > 受擊（含破防）> 格擋 > 盾反；閃過、沒作用不推。攻擊自己帶擊退距離時，地上受擊改用攻擊的。
        // 攻擊指定小、中（T38）時受擊與破防改用那個等級的距離；格擋：攻擊帶 blockPushDistance 時用攻擊的，極大用 extremeBlockSlide（期間不能移動）
        void StartKnockback(in DamageInfo info, DamageResult result, bool airborne)
        {
            float distance, duration;
            bool lockMove = false;
            switch (result)
            {
                case DamageResult.Hit:
                case DamageResult.GuardBroken:
                    if (airborne) { distance = stats.airHitKnockback; duration = stats.airHitKnockbackTime; }
                    else if (info.reaction == HitReaction.Light) { distance = stats.lightReactionDistance; duration = stats.lightReactionTime; }
                    else if (info.reaction == HitReaction.Medium) { distance = stats.mediumReactionDistance; duration = stats.mediumReactionTime; }
                    else if (result == DamageResult.Hit && info.pushDistance > 0f) { distance = info.pushDistance; duration = info.pushDuration; }
                    else { distance = stats.hitKnockback; duration = stats.hitKnockbackTime; }
                    // 地上被直接打中：推開的期間不能移動
                    lockMove = result == DamageResult.Hit && !airborne;
                    break;
                case DamageResult.Blocked:
                    bool extreme = info.reaction == HitReaction.Extreme;
                    distance = info.blockPushDistance > 0f ? info.blockPushDistance : extreme ? stats.extremeBlockSlide : stats.blockKnockback;
                    duration = extreme ? stats.extremeBlockSlideTime : stats.blockKnockbackTime;
                    lockMove = extreme;
                    break;
                case DamageResult.Parried:
                    distance = stats.parryKnockback; duration = stats.parryKnockbackTime;
                    break;
                default:
                    return;
            }
            if (distance <= 0f) return;
            SetPush(info, distance, duration, false);
            if (lockMove) hitStunTime = damagePushDuration;
        }

        // 往遠離攻擊來源的水平方向推開；來源貼在身上分不出方向時往背後推
        void SetPush(in DamageInfo info, float distance, float duration, bool linear)
        {
            Vector3 away = Flat(transform.position - info.sourcePosition);
            damagePushDirection = away.sqrMagnitude > 1e-6f ? away.normalized : -Flat(transform.forward).normalized;
            damagePushDistance = distance;
            damagePushDuration = Mathf.Max(0f, duration);
            damagePushTime = damagePushTravelled = 0f;
            damagePushLinear = linear;
        }

        // 中以上的反應（T38）先中斷正在做的事：揮刀、預約的輸入、移動速度、推開期間的鎖移動
        void InterruptForReaction()
        {
            if (Action == PlayerAction.Attack || Action == PlayerAction.Execute) attack.Stop();
            jumpRequested = bufferedAttack = bufferedRoll = bufferedExecute = false;
            planarVelocity = Vector3.zero;
            hitStunTime = 0f;
        }

        // 面向攻擊來源（往後倒、往後飛）
        void FaceSource(in DamageInfo info)
        {
            Vector3 to = Flat(info.sourcePosition - transform.position);
            if (to.sqrMagnitude < 1e-6f) to = -damagePushDirection;
            if (to.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(to);
        }

        // 被打飛：面向攻擊來源往後飛、往上彈 lift，期間不能操作（模型的後空翻在 DaoDunDogAnimator）；knockdown 時落地後倒地
        void Launch(float lift, float duration, bool knockdown)
        {
            InterruptForReaction();
            if (damagePushDistance > 0f) transform.rotation = Quaternion.LookRotation(-damagePushDirection);
            if (lift > 0f)
                verticalVelocity = Mathf.Max(verticalVelocity, Mathf.Sqrt(2f * Mathf.Abs(stats.gravity) * lift));
            launchDuration = Mathf.Max(0.01f, duration);
            launchKnockdown = knockdown;
            airHangRemaining = 0f;
            SetAction(PlayerAction.Launched);
            actionTime = 0f; // 空中再被打飛時重新算空翻
        }

        // 極大、地面擊飛（T38）：彈到 height，飛行時間由高度與重力算出，水平位移照等速走完 distance，落地後倒地
        void LaunchByReaction(in DamageInfo info, float height, float distance)
        {
            float g = Mathf.Max(0.01f, Mathf.Abs(stats.gravity));
            float flight = height > 0f ? 2f * Mathf.Sqrt(2f * height / g) : stats.heavyReactionTime;
            SetPush(info, distance, flight, true);
            Launch(height, flight + info.airHangTime, true);
            airHangRemaining = info.airHangTime;
        }

        // 中（T38）：硬直 mediumStaggerTime，不能移動、不能出動作、不能舉盾；揮刀、蓄力、啃骨頭都中斷
        void EnterStagger()
        {
            float push = hitStunTime;
            InterruptForReaction();
            hitStunTime = push;
            SetAction(PlayerAction.Staggered);
            actionTime = 0f; // 硬直中再被打重新算
        }

        // 大（T38）：面向攻擊來源往後倒，躺著被推開 distance，停下後躺一下再起身
        void EnterKnockdown(in DamageInfo info, float distance, float duration)
        {
            InterruptForReaction();
            SetPush(info, distance, duration, false);
            FaceSource(info);
            BeginKnockdown();
        }

        // 從躺著那一段開始（擊飛落地時已經在地上）
        void BeginKnockdown()
        {
            SetAction(PlayerAction.KnockedDown);
            gettingUp = false;
            knockdownTimer = 0f;
        }

        // 不推開，直接起身（壓制放開）
        void BeginGetUp()
        {
            damagePushDistance = 0f;
            SetAction(PlayerAction.KnockedDown);
            gettingUp = true;
            knockdownTimer = 0f;
        }

        // 壓制（T38）：面向攻擊來源仰躺，不推開；攻擊方接著用壓制的攻擊打（不吃受擊後無敵，見 PlayerHealth）
        void EnterPin(in DamageInfo info)
        {
            InterruptForReaction();
            damagePushDistance = 0f;
            FaceSource(info);
            SetAction(PlayerAction.Pinned);
            pinTimer = 0f;
        }

        /// <summary>壓制的攻擊方放手（招式被打斷等，經 PlayerHealth 的 IPinnable）：不推開，直接起身。沒被壓住時不做事。</summary>
        public void ReleasePin()
        {
            if (IsPinned) BeginGetUp();
        }

        void HandleDied()
        {
            damagePushDistance = 0f;
            attack.Stop();
            SetAction(PlayerAction.Dead);
        }

        // 目標被停用或銷毀（例如 Boss 倒下）就自動解除；演出中不能切換
        void UpdateLockOn()
        {
            if (LockTarget != null && !LockTarget.IsLockable) SetLockTarget(null);
            if (!InputLocked && lockOnAction.WasPressedThisFrame()) SetLockTarget(LockTarget != null ? null : FindLockTarget());
        }

        /// <summary>
        /// 水平距離 lockOnRange 內、離鏡頭中心最近的可鎖定目標（鏡頭正前方與「鏡頭 → 目標的 AimPoint」夾角最小；休息區靶場有好幾個靶，Dec 4）；
        /// 沒有鏡頭時選距離最近的。沒有則為 null。只有一個目標的 Boss 戰結果跟以前一樣。
        /// </summary>
        LockOnTarget FindLockTarget()
        {
            LockOnTarget best = null;
            float rangeSqr = stats.lockOnRange * stats.lockOnRange;
            float bestScore = float.MaxValue;
            foreach (var t in lockTargets)
            {
                if (t == null || !t.IsLockable) continue;
                float sqr = Flat(t.transform.position - transform.position).sqrMagnitude;
                if (sqr > rangeSqr) continue;
                float score = sqr;
                if (cameraTransform != null)
                {
                    Vector3 toTarget = t.AimPoint.position - cameraTransform.position;
                    score = toTarget.sqrMagnitude > 1e-6f ? Vector3.Angle(cameraTransform.forward, toTarget) : 0f;
                }
                if (score >= bestScore) continue;
                best = t;
                bestScore = score;
            }
            return best;
        }

        void SetLockTarget(LockOnTarget target)
        {
            if (target == LockTarget) return;
            LockTarget = target;
            OnLockTargetChanged?.Invoke(target);
        }

        Vector3 DamagePushStep(float dt)
        {
            if (damagePushDistance <= 0f) return Vector3.zero;
            damagePushTime += dt;
            float t = damagePushDuration > 0f ? Mathf.Clamp01(damagePushTime / damagePushDuration) : 1f;
            // 先快後慢：被撞開的那一下最快，之後減速停下；擊飛照等速，跟著拋物線落地
            float travelled = damagePushDistance * (damagePushLinear ? t : 1f - (1f - t) * (1f - t));
            Vector3 step = damagePushDirection * (travelled - damagePushTravelled);
            damagePushTravelled = travelled;
            if (t >= 1f) damagePushDistance = 0f;
            return step;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
