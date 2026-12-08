#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using BossFight.Core;
using BossFight.Player;
using UnityEngine;

namespace BossFight.DebugTools
{
    /// <summary>
    /// 左上角的玩家狀態，方便驗收 T1、T2：血量、骨頭、耐力與回復速度、水平速度與跑速設定值（T19：含數值修正）、目前動作（含舉盾秒數、蓄力進度、受擊無敵）、
    /// 上一次翻滾的距離、時間與無敵時間、上一次受擊的結果（命中時已經舉盾幾秒）、上一次出手打到誰、鎖定目標與和 Boss 的水平距離，
    /// 範圍內有可以處決的目標時提示「按 F 處決」。
    /// 血量、耐力、骨頭、受擊、出手、鎖定、翻滾訂閱事件；速度、動作與無敵每幀讀 PlayerController／PlayerHealth。
    /// 量到的時間以影格為單位，會比設定值多出不到一幀。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerDebugOverlay : MonoBehaviour, IPlayerBinding
    {
        [Tooltip("顯示和這個物件的水平距離（Boss）")]
        [SerializeField] Transform distanceReference;
        [SerializeField] bool visible = true;

        float staminaCurrent, staminaMax, regenRate;
        float healthCurrent, healthMax;
        int bonesLeft, bonesMax;
        float boneProgress;
        bool regenBoosted;
        LockOnTarget lockTarget;
        Vector3 rollStartPos;
        float rollStartTime, lastRollDistance, lastRollDuration, lastInvulnerableTime;
        bool measuringInvulnerable;
        int rollCount;
        string lastDamageText = "—", lastAttackText = "—";
        int hitCount, blockCount, parryCount, guardBreakCount, evadeCount;
        GUIStyle style;
        // PlayerSpawner 交給 BindPlayer
        PlayerController player;
        PlayerStamina stamina;
        PlayerHealth health;
        PlayerAttack attack;
        bool subscribed;

        /// <summary>PlayerSpawner 生成（或換）角色時呼叫；已經訂閱就先退訂舊角色。</summary>
        public void BindPlayer(PlayerRig rig)
        {
            bool wasSubscribed = subscribed;
            if (wasSubscribed) OnDisable();
            player = rig != null ? rig.Controller : null;
            stamina = rig != null ? rig.Stamina : null;
            health = rig != null ? rig.Health : null;
            attack = rig != null ? rig.Attack : null;
            lockTarget = null;
            measuringInvulnerable = false;
            if (wasSubscribed) OnEnable();
        }

        void OnEnable()
        {
            subscribed = true;
            if (stamina != null)
            {
                stamina.OnStaminaChanged += HandleStaminaChanged;
                stamina.OnRegenBoostChanged += HandleRegenBoostChanged;
            }
            if (player != null) player.OnLockTargetChanged += HandleLockTargetChanged;
            if (player != null)
            {
                player.OnRollStarted += HandleRollStarted;
                player.OnRollEnded += HandleRollEnded;
            }
            if (health != null)
            {
                health.OnHealthChanged += HandleHealthChanged;
                health.OnBonesChanged += HandleBonesChanged;
                health.OnBoneProgressChanged += HandleBoneProgressChanged;
                health.OnDamageTaken += HandleDamageTaken;
            }
            if (attack != null) attack.OnAttackHit += HandleAttackHit;
        }

        void OnDisable()
        {
            subscribed = false;
            if (stamina != null)
            {
                stamina.OnStaminaChanged -= HandleStaminaChanged;
                stamina.OnRegenBoostChanged -= HandleRegenBoostChanged;
            }
            if (player != null) player.OnLockTargetChanged -= HandleLockTargetChanged;
            if (player != null)
            {
                player.OnRollStarted -= HandleRollStarted;
                player.OnRollEnded -= HandleRollEnded;
            }
            if (health != null)
            {
                health.OnHealthChanged -= HandleHealthChanged;
                health.OnBonesChanged -= HandleBonesChanged;
                health.OnBoneProgressChanged -= HandleBoneProgressChanged;
                health.OnDamageTaken -= HandleDamageTaken;
            }
            if (attack != null) attack.OnAttackHit -= HandleAttackHit;
        }

        void LateUpdate()
        {
            if (measuringInvulnerable && player != null && !player.IsInvulnerable)
            {
                lastInvulnerableTime = Time.time - rollStartTime;
                measuringInvulnerable = false;
            }
        }

        void HandleStaminaChanged(float current, float max)
        {
            // 只記沒碰到上限的回復，扣耐力和補到滿的那一幀不算
            if (current > staminaCurrent && current < max && Time.deltaTime > 0f)
                regenRate = (current - staminaCurrent) / Time.deltaTime;
            staminaCurrent = current;
            staminaMax = max;
        }

        void HandleHealthChanged(float current, float max)
        {
            healthCurrent = current;
            healthMax = max;
        }

        void HandleBonesChanged(int left, int max)
        {
            bonesLeft = left;
            bonesMax = max;
        }

        void HandleBoneProgressChanged(float progress) => boneProgress = progress;

        void HandleRegenBoostChanged(bool boosted) => regenBoosted = boosted;

        void HandleDamageTaken(PlayerDamageReport r)
        {
            string held = r.blockHeldTime >= 0f ? GameText.Format("debug.player_overlay.handle_damage_taken.0", r.blockHeldTime) : "";
            string source = r.info.source != null ? r.info.source.name : "?";
            switch (r.result)
            {
                case DamageResult.Parried:
                    parryCount++;
                    lastDamageText = GameText.Format("debug.player_overlay.handle_damage_taken.1", held);
                    break;
                case DamageResult.Blocked:
                    blockCount++;
                    lastDamageText = GameText.Format("debug.player_overlay.handle_damage_taken.2", r.healthLost, r.staminaLost, held);
                    break;
                case DamageResult.GuardBroken:
                    guardBreakCount++;
                    lastDamageText = GameText.Format("debug.player_overlay.handle_damage_taken.3", r.healthLost, r.staminaLost, held);
                    break;
                case DamageResult.Hit:
                    hitCount++;
                    lastDamageText = GameText.Format("debug.player_overlay.handle_damage_taken.4", r.healthLost, held);
                    break;
                case DamageResult.Evaded:
                    evadeCount++;
                    lastDamageText = GameText.Get("debug.player_overlay.handle_damage_taken.5");
                    break;
                default:
                    return;
            }
            lastDamageText += GameText.Format("debug.player_overlay.handle_damage_taken.8", source, r.info.damage, (r.info.canBlock ? GameText.Get("debug.player_overlay.handle_damage_taken.6") : GameText.Get("debug.player_overlay.handle_damage_taken.7")));
        }

        void HandleAttackHit(HitReport r)
        {
            string move = attack.IsExecution ? GameText.Get("debug.player_overlay.handle_attack_hit.0") : attack.IsHeavy ? GameText.Get("debug.player_overlay.handle_attack_hit.1") : GameText.Format("debug.player_overlay.handle_attack_hit.2", attack.ComboIndex + 1);
            string target = r.hurtbox != null ? r.hurtbox.transform.root.name : "?";
            lastAttackText = GameText.Format("debug.player_overlay.handle_attack_hit.3", move, target, r.info.damage, r.info.imbalance);
        }

        void HandleLockTargetChanged(LockOnTarget target) => lockTarget = target;

        void HandleRollStarted(Vector3 dir)
        {
            rollCount++;
            rollStartPos = player.transform.position;
            // 起滾那一幀的位移已經算進這一幀的 deltaTime
            rollStartTime = Time.time - Time.deltaTime;
            measuringInvulnerable = true;
        }

        void HandleRollEnded()
        {
            Vector3 d = player.transform.position - rollStartPos;
            lastRollDistance = new Vector2(d.x, d.z).magnitude;
            lastRollDuration = Time.time - rollStartTime;
        }

        string StateText()
        {
            string s;
            switch (player.Action)
            {
                case PlayerAction.Roll:
                    s = player.IsInvulnerable ? GameText.Get("debug.player_overlay.state_text.0") : GameText.Get("debug.player_overlay.state_text.1");
                    break;
                case PlayerAction.Attack:
                    s = attack.IsHeavy ? GameText.Get("debug.player_overlay.handle_attack_hit.1") : GameText.Format("debug.player_overlay.state_text.2", attack.ComboIndex + 1);
                    if (attack.CanCancel) s += GameText.Get("debug.player_overlay.state_text.3");
                    break;
                case PlayerAction.Charge:
                    s = GameText.Format("debug.player_overlay.state_text.4", player.ChargeProgress * 100f);
                    break;
                case PlayerAction.Heal:
                    s = GameText.Format("debug.player_overlay.state_text.5", player.HealProgress * 100f);
                    break;
                case PlayerAction.Execute:
                    s = player.IsInvulnerable ? GameText.Get("debug.player_overlay.state_text.6") : GameText.Get("debug.player_overlay.handle_attack_hit.0");
                    break;
                case PlayerAction.GuardBreak:
                    s = GameText.Format("debug.player_overlay.state_text.7", player.GuardBreakRemaining);
                    break;
                case PlayerAction.Launched:
                    s = GameText.Format("debug.player_overlay.state_text.8", player.LaunchProgress * 100f);
                    break;
                case PlayerAction.Staggered:
                    s = GameText.Get("debug.player_overlay.state_text.9");
                    break;
                case PlayerAction.KnockedDown:
                    s = player.IsGettingUp ? GameText.Format("debug.player_overlay.state_text.10", (1f - player.LyingWeight) * 100f) : GameText.Get("debug.player_overlay.state_text.11");
                    break;
                case PlayerAction.Pinned:
                    s = GameText.Get("debug.player_overlay.state_text.12");
                    break;
                case PlayerAction.Throw:
                    s = player.Throwing != null && player.Throwing.Released ? GameText.Get("debug.player_overlay.state_text.13") : GameText.Get("debug.player_overlay.state_text.14");
                    break;
                case PlayerAction.Dead:
                    s = GameText.Get("debug.player_overlay.state_text.15");
                    break;
                default:
                    if (!player.IsGrounded) s = GameText.Get("debug.player_overlay.state_text.16");
                    else s = player.IsBlocking ? GameText.Format("debug.player_overlay.state_text.17", player.BlockHeldTime) : "—";
                    break;
            }
            if (health != null && health.IsHitInvulnerable)
                s += GameText.Format("debug.player_overlay.state_text.18", health.HitInvulnerableRemaining);
            if (health != null && health.ForcedInvulnerable)
                s += GameText.Get("debug.player_overlay.state_text.19");
            if (!player.IsDead && !player.IsExecuting && player.FindExecutionTarget() != null)
                s += GameText.Get("debug.player_overlay.state_text.20");
            return s;
        }

        void OnGUI()
        {
            if (!visible || player == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };

            string lockText = lockTarget != null ? $"<color=#ff7070>{lockTarget.name}</color>" : GameText.Get("debug.player_overlay.on_gui.0");
            string dist = "—";
            if (distanceReference != null)
            {
                Vector3 d = distanceReference.position - player.transform.position;
                dist = $"{new Vector2(d.x, d.z).magnitude:0.00} m";
            }

            GUILayout.BeginArea(new Rect(10f, 10f, 620f, 330f), GUI.skin.box);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.1", healthCurrent, healthMax, bonesLeft, bonesMax, boneProgress), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.3", staminaCurrent, staminaMax, regenRate, (regenBoosted ? GameText.Get("debug.player_overlay.on_gui.2") : "")), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.4", player.PlanarSpeed, player.MoveSpeed), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.5", StateText()), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.6", lastDamageText), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.7", hitCount, blockCount, parryCount, guardBreakCount, evadeCount), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.8", lastAttackText), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.9", rollCount, lastRollDistance, lastRollDuration, lastInvulnerableTime), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.10", lockText), style);
            GUILayout.Label(GameText.Format("debug.player_overlay.on_gui.11", dist), style);
            GUILayout.EndArea();
        }
    }
}
#endif
