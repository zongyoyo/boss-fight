using System;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// 玩家丟出去的投擲物（Dec 4：被捕捉的 OIIA）：直線飛，身上的 Hitbox（球形）碰到敵人的 Hurtbox 就結算傷害、送 OnFinished(true) 後消失；
    /// 碰到牆、樹、場景物件（wallMask 的實心碰撞，丟的人自己不算）或飛超過 maxDistance 就送 OnFinished(false) 後消失。
    /// 撞到的實心碰撞屬於可以被打的目標（Boss 本體、靶場的稻草人）時不算撞牆：停在那裡讓 Hitbox 這一幀結算，沒打到（例如對方已經倒下）才算撞牆。
    /// 傷害一律走 Hitbox → Hurtbox（攻擊方是丟的人，格擋方向與受擊後仰以丟的人為來源）。特效與音效由丟的人（PlayerThrow）訂閱 OnFinished 播。
    /// 用 Fire 發射；數值來自 ThrowableData（Player），這裡只照參數飛。
    /// </summary>
    [DisallowMultipleComponent]
    public class ThrownProjectile : MonoBehaviour
    {
        /// <summary>發射參數。</summary>
        public struct Launch
        {
            /// <summary>丟的人的根物件：它底下的碰撞與受擊範圍都不算。</summary>
            public Transform owner;
            public Vector3 direction;
            public float speed, maxDistance, hitRadius, wallRadius;
            public LayerMask wallMask;
            public DamageInfo damage;
            /// <summary>自轉（度/秒，繞飛行方向）。</summary>
            public float spinSpeed;
        }

        [Tooltip("命中判定（Sphere，掃 Hurtbox 層）")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("自轉的模型（繞自己的前方 = 飛行方向轉）")]
        [SerializeField] Transform visual;

        /// <summary>結束：(這個物件, 有沒有打中敵人, 結束的位置)。之後物件就會被刪掉。</summary>
        public event Action<ThrownProjectile, bool, Vector3> OnFinished;

        Launch launch;
        float traveled;
        bool flying, stuck;
        int stuckFrames;
        readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>發射：從目前的位置往 direction（只看水平）飛。</summary>
        public void Fire(in Launch value)
        {
            launch = value;
            Vector3 dir = launch.direction;
            dir.y = 0f;
            launch.direction = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(launch.direction);
            traveled = 0f;
            stuck = false;
            flying = true;
            if (hitbox != null)
            {
                hitbox.SetAttacker(launch.owner);
                hitbox.SetSphere(Vector3.zero, launch.hitRadius);
                hitbox.OnHit += HandleHit;
                hitbox.Activate(launch.damage);
            }
        }

        void OnDestroy()
        {
            if (hitbox != null) hitbox.OnHit -= HandleHit;
        }

        void Update()
        {
            if (!flying) return;
            float dt = Time.deltaTime;
            if (visual != null && dt > 0f) visual.Rotate(Vector3.forward, launch.spinSpeed * dt, Space.Self);
            if (stuck)
            {
                // 停在目標身上等 Hitbox 結算；兩幀都沒打到（對方倒下、無敵物件）就當成撞牆
                if (++stuckFrames > 2) Finish(false);
                return;
            }
            if (dt <= 0f) return;

            float step = launch.speed * dt;
            if (WallAhead(step, out RaycastHit hit))
            {
                transform.position += launch.direction * Mathf.Max(0f, hit.distance);
                if (hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    stuck = true;
                    stuckFrames = 0;
                    return;
                }
                Finish(false);
                return;
            }
            transform.position += launch.direction * step;
            traveled += step;
            if (traveled >= launch.maxDistance) Finish(false);
        }

        // 往前掃一段；略過觸發器（Hurtbox 另外由 Hitbox 處理）與丟的人自己的碰撞，回傳最近的一個
        bool WallAhead(float distance, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.SphereCastNonAlloc(transform.position, launch.wallRadius, launch.direction, hits, distance,
                                                   launch.wallMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (launch.owner != null && h.collider.transform.IsChildOf(launch.owner)) continue;
                // 一開始就重疊的碰撞（distance 0、point 零向量）：出手點貼著東西也算撞到
                if (h.distance < best)
                {
                    best = h.distance;
                    nearest = h;
                }
            }
            return best < float.PositiveInfinity;
        }

        void HandleHit(HitReport report)
        {
            if (!flying || report.result == DamageResult.Ignored) return;
            Finish(true);
        }

        void Finish(bool hitTarget)
        {
            if (!flying) return;
            flying = false;
            if (hitbox != null) hitbox.Deactivate();
            OnFinished?.Invoke(this, hitTarget, transform.position);
            Destroy(gameObject);
        }
    }
}
