using System;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// 毛球（OIIA 貓的吐毛球）：直線飛出去，打到人、被擋下、飛到底就破掉；被翻滾閃過的照樣往前飛。
    /// 被盾反時掉頭飛回吐它的 Boss，只打 Boss 自己（returnDamage：傷害、失衡、硬直）。數值由招式傳進來，這裡只有外觀的參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class HairballShot : Hazard
    {
        [Tooltip("毛球的外觀，邊飛邊滾")]
        [SerializeField] Transform ball;
        [Tooltip("外觀的半徑是 1 時對應的縮放倍率（乘判定半徑）")]
        [Min(0.01f)] [SerializeField] float visualScale = 1f;
        [Tooltip("滾動（度/秒）")]
        [SerializeField] float roll = 720f;
        [Tooltip("上下起伏 (m) 與每秒幾次")]
        [Min(0f)] [SerializeField] float bob = 0.08f;
        [Min(0f)] [SerializeField] float bobRate = 3f;
        [Tooltip("破掉的毛屑")]
        [SerializeField] TimedFx burstPrefab;
        [SerializeField] Color burstColor = new Color(0.42f, 0.36f, 0.30f, 0.9f);
        [Min(0f)] [SerializeField] float burstSize = 1.1f;
        [Tooltip("被盾反飛回去時的拖尾（可留空）")]
        [SerializeField] TrailRenderer returnTrail;

        /// <summary>破掉了（位置）。</summary>
        public event Action<Vector3> OnBurst;

        Transform owner;
        DamageInfo returnDamage;
        Vector3 dir;
        float speed, returnSpeed, left, radius, height, time;
        bool returning, launched;

        /// <summary>往 direction 飛 distance 公尺；owner 是吐它的 Boss，被盾反時用 onReturn 打回去。</summary>
        public void Launch(in DamageInfo damage, Vector3 direction, float flySpeed, float distance, float hitRadius,
                           Transform boss, in DamageInfo onReturn, float backSpeed)
        {
            dir = direction.normalized;
            speed = flySpeed;
            left = distance;
            radius = hitRadius;
            height = transform.position.y;
            owner = boss;
            returnDamage = onReturn;
            returnSpeed = backSpeed;
            launched = true;
            if (ball != null) ball.localScale = Vector3.one * (hitRadius * visualScale);
            if (returnTrail != null) returnTrail.emitting = false;
            hitbox.SetSphere(Vector3.zero, hitRadius);
            hitbox.Activate(damage);
        }

        void Update()
        {
            if (!launched) return;
            float dt = Time.deltaTime;
            time += dt;
            if (returning)
            {
                Vector3 to = owner.position - transform.position;
                to.y = 0f;
                if (to.magnitude <= returnSpeed * dt + radius)
                {
                    Burst(); // 已經到 Boss 身體中心：判定早就掃到了
                    return;
                }
                dir = to.normalized;
                transform.position += dir * (returnSpeed * dt);
            }
            else
            {
                float step = Mathf.Min(left, speed * dt);
                left -= step;
                transform.position += dir * step;
                if (left <= 0f)
                {
                    Burst();
                    return;
                }
            }
            if (ball == null) return;
            ball.position = new Vector3(transform.position.x, height + Mathf.Sin(time * bobRate * Mathf.PI * 2f) * bob, transform.position.z);
            ball.Rotate(Vector3.Cross(Vector3.up, dir), roll * dt, Space.World);
        }

        protected override void HandleHit(HitReport report)
        {
            if (returning)
            {
                Burst(); // 打在 Boss 自己身上：不當成 Boss 的命中回報
                return;
            }
            base.HandleHit(report);
            if (report.result == DamageResult.Parried) TurnBack();
            else if (report.result != DamageResult.Evaded && report.result != DamageResult.Ignored) Burst();
        }

        void TurnBack()
        {
            returning = true;
            hitbox.SetAttacker(transform); // 攻擊方換成毛球自己，才打得到 Boss
            hitbox.Filter = col => owner != null && col.transform.IsChildOf(owner);
            hitbox.Activate(returnDamage);
            if (returnTrail != null) returnTrail.emitting = true;
        }

        void Burst()
        {
            if (!launched) return;
            launched = false;
            hitbox.Deactivate();
            TimedFx.Spawn(burstPrefab, transform.position, Quaternion.identity, burstColor, burstSize);
            OnBurst?.Invoke(transform.position);
            Finish();
        }
    }
}
