using System;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Player
{
    /// <summary>投擲物的狀態（HUD 用）：時間都是 Time.time（遊戲時間），HUD 自己用目前時間算進度。</summary>
    public readonly struct ThrowStatus
    {
        /// <summary>裝著的投擲物；沒有時 null（HUD 藏起來）。</summary>
        public readonly ThrowableData data;
        public readonly int charges, maxCharges;
        /// <summary>這次冷卻的開始與結束；end ≤ 現在 = 不在冷卻。</summary>
        public readonly float cooldownStart, cooldownEnd;
        /// <summary>休息區「丟完後補滿」的開始與結束；沒有在等時 end &lt; 0。</summary>
        public readonly float refillStart, refillEnd;

        public ThrowStatus(ThrowableData data, int charges, int maxCharges, float cooldownStart, float cooldownEnd, float refillStart, float refillEnd)
        {
            this.data = data;
            this.charges = charges;
            this.maxCharges = maxCharges;
            this.cooldownStart = cooldownStart;
            this.cooldownEnd = cooldownEnd;
            this.refillStart = refillStart;
            this.refillEnd = refillEnd;
        }
    }

    /// <summary>
    /// 角色的投擲物（Dec 4，使用者決定）：裝備的效果（Progression 的 ThrowableEffect）穿上時 SetThrowable、卸下時 Clear；沒裝時什麼都不做。
    /// 按 Player/Throw（Q、手把 RT）由 PlayerController 判斷能不能出手（站在地上、沒有其他動作、沒鎖輸入），可以就 Begin：
    /// 扣一次、開始冷卻；動作到 releaseTime 放手（Release）生成 ThrownProjectile，之前被打斷（Cancel）就退回這次。
    /// 次數只活在這隻角色身上：換場景（每場戰鬥）重新生成角色就補滿；休息區（SetRefillWhenEmpty）丟完之後 refillDelay 秒補滿。
    /// 狀態用 OnStatusChanged 送給 HUD；投擲物消失時（投擲物的 OnFinished）在這裡播爆炸的特效與音效——打中敵人、撞牆、飛太遠都一樣爆炸（使用者決定，Dec 4），只有打中才有傷害。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerThrow : MonoBehaviour
    {
        [Tooltip("出手的動作與面向；輕攻擊的失衡值讀它的數值")]
        [SerializeField] PlayerController controller;
        [Tooltip("投擲與爆炸的音效與震動")]
        [SerializeField] FeedbackEmitter emitter;

        /// <summary>次數、冷卻、補滿或裝備有變化時送出。</summary>
        public event Action<ThrowStatus> OnStatusChanged;
        /// <summary>丟出去的投擲物結束：(有沒有打中敵人, 位置)。</summary>
        public event Action<bool, Vector3> OnProjectileFinished;

        public ThrowableData Equipped { get; private set; }
        public int Charges { get; private set; }
        public int MaxCharges => Equipped != null ? Equipped.charges : 0;
        public float CooldownRemaining => Mathf.Max(0f, cooldownEnd - Time.time);
        /// <summary>休息區補滿還要幾秒；沒有在等時 −1。</summary>
        public float RefillRemaining => refillEnd >= 0f ? Mathf.Max(0f, refillEnd - Time.time) : -1f;
        /// <summary>這一次投擲已經放手（之後可以舉盾取消、被打斷也不退回）。</summary>
        public bool Released { get; private set; }
        public float Duration => Equipped != null ? Equipped.throwDuration : 0f;
        public float ReleaseTime => Equipped != null ? Equipped.releaseTime : 0f;
        /// <summary>現在按投擲能不能出手（還要 PlayerController 的動作允許）。</summary>
        public bool CanBegin => Equipped != null && Equipped.projectilePrefab != null && Charges > 0 && Time.time >= cooldownEnd && !pending;
        public bool RefillWhenEmpty { get; private set; }

        object owner;
        ThrowableData lastData;
        bool pending;
        float cooldownStart, cooldownEnd = float.NegativeInfinity, refillStart, refillEnd = -1f;
        float savedCooldownStart, savedCooldownEnd;
        bool cooldownAnnounced = true;

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (emitter == null) emitter = GetComponent<FeedbackEmitter>();
        }

        void Start() => Publish();

        /// <summary>
        /// 裝上投擲物（ownerToken：裝的人，Clear 時對得上才卸下；重新套用數值時新的效果先裝、舊的後拆，不會互相蓋掉）。
        /// 跟上一次是同一種時次數與冷卻照舊（重新套用數值不補滿），第一次或換了種類時補滿。
        /// </summary>
        public void SetThrowable(ThrowableData data, object ownerToken)
        {
            owner = ownerToken;
            if (data == Equipped) return;
            if (data != null && data != lastData)
            {
                Charges = data.charges;
                cooldownEnd = float.NegativeInfinity;
                refillEnd = -1f;
                lastData = data;
            }
            Equipped = data;
            if (data == null) CancelPending();
            Publish();
        }

        /// <summary>卸下 ownerToken 裝的投擲物；已經被別的效果換掉時不做事。</summary>
        public void Clear(object ownerToken)
        {
            if (owner != ownerToken) return;
            owner = null;
            SetThrowable(null, null);
        }

        /// <summary>丟完之後 refillDelay 秒補滿（休息區，PlayerSpawner 設定）。</summary>
        public void SetRefillWhenEmpty(bool on)
        {
            RefillWhenEmpty = on;
            if (!on && refillEnd >= 0f)
            {
                refillEnd = -1f;
                Publish();
            }
        }

        /// <summary>PlayerController 開始投擲動作時呼叫：扣一次、開始冷卻（放手前被打斷會退回）。</summary>
        internal void Begin()
        {
            if (!CanBegin) return;
            pending = true;
            Released = false;
            Charges--;
            savedCooldownStart = cooldownStart;
            savedCooldownEnd = cooldownEnd;
            cooldownStart = Time.time;
            cooldownEnd = Time.time + Equipped.cooldown;
            cooldownAnnounced = false;
            Publish();
        }

        /// <summary>投擲動作每幀（elapsed = 動作開始後的秒數）：到 releaseTime 放手。</summary>
        internal void Tick(float elapsed)
        {
            if (pending && !Released && Equipped != null && elapsed >= Equipped.releaseTime) Release();
        }

        /// <summary>投擲動作結束（做完、被打斷或取消）：還沒放手就退回這次。</summary>
        internal void End()
        {
            if (pending && !Released) CancelPending();
            pending = false;
        }

        void CancelPending()
        {
            if (!pending || Released) return;
            pending = false;
            Charges = Mathf.Min(Charges + 1, MaxCharges > 0 ? MaxCharges : Charges + 1);
            cooldownStart = savedCooldownStart;
            cooldownEnd = savedCooldownEnd;
            cooldownAnnounced = true;
            Publish();
        }

        void Release()
        {
            Released = true;
            var data = Equipped;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            Vector3 position = transform.position + Vector3.up * data.releaseHeight + forward * data.releaseForward;

            var stats = controller != null ? controller.Stats : null;
            float strike = stats != null && stats.lightCombo != null && stats.lightCombo.Length > 0 ? stats.lightCombo[0].imbalance : 0f;
            var damage = new DamageInfo(data.damage, false, false, strike * data.imbalanceStrikes).WithFlinch(data.flinchTime, data.imbalanceStrikes);

            var projectile = Instantiate(data.projectilePrefab, position, Quaternion.LookRotation(forward));
            projectile.OnFinished += HandleFinished;
            projectile.Fire(new ThrownProjectile.Launch
            {
                owner = transform,
                direction = forward,
                speed = data.speed,
                maxDistance = data.maxDistance,
                hitRadius = data.hitRadius,
                wallRadius = data.wallRadius,
                wallMask = data.wallMask,
                damage = damage,
                spinSpeed = data.spinSpeed,
            });
            if (emitter != null) emitter.Play(data.throwCue, position);
        }

        void HandleFinished(ThrownProjectile projectile, bool hitTarget, Vector3 position)
        {
            projectile.OnFinished -= HandleFinished;
            var data = lastData;
            if (data != null)
            {
                TimedFx.Spawn(data.explosionFx, position, Quaternion.identity, data.explosionColor, data.explosionSize);
                if (emitter != null) emitter.Play(data.explodeCue, position);
            }
            OnProjectileFinished?.Invoke(hitTarget, position);
        }

        void Update()
        {
            if (Equipped == null) return;
            if (!cooldownAnnounced && Time.time >= cooldownEnd)
            {
                cooldownAnnounced = true;
                Publish();
            }
            if (!RefillWhenEmpty || pending) return;
            if (Charges > 0)
            {
                if (refillEnd >= 0f)
                {
                    refillEnd = -1f;
                    Publish();
                }
                return;
            }
            if (refillEnd < 0f)
            {
                refillStart = Time.time;
                refillEnd = Time.time + Equipped.refillDelay;
                Publish();
            }
            else if (Time.time >= refillEnd)
            {
                Charges = Equipped.charges;
                refillEnd = -1f;
                Publish();
            }
        }

        void Publish() =>
            OnStatusChanged?.Invoke(new ThrowStatus(Equipped, Charges, MaxCharges, cooldownStart, cooldownEnd, refillStart, refillEnd));
    }
}
