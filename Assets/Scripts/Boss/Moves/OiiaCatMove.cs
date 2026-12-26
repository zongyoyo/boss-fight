using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// OIIA 貓新招（連招那一批）的基底：一個攻擊判定、一份地面提示、命中回報，與預兆的計時、鎖定方向。
    /// 子類別在 BeginTelegraph 顯示範圍，TickTelegraph 用 Tick 往前走、用 Locked 判斷還要不要跟著玩家轉。
    /// </summary>
    public abstract class OiiaCatMove : BossMove
    {
        [Tooltip("攻擊判定，attacker 指向 Boss 根物件（沒有傷害的動作可留空）")]
        [SerializeField] protected Hitbox hitbox;
        [SerializeField] protected OiiaCatPoser poser;
        [Tooltip("地面範圍提示（執行時生成一份；沒有傷害的動作可留空）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        protected GroundTelegraph area;
        /// <summary>進入預兆或出招後過了幾秒。</summary>
        protected float timer;

        protected virtual void Awake()
        {
            if (telegraphPrefab == null) return;
            area = Instantiate(telegraphPrefab);
            area.name = $"{name}_Telegraph";
        }

        protected virtual void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
        }

        protected virtual void OnEnable()
        {
            if (hitbox != null) hitbox.OnHit += HandleHit;
        }

        protected virtual void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= HandleHit;
        }

        protected virtual void HandleHit(HitReport report) => ReportHit(report);

        /// <summary>預兆往前走 dt 秒，地上的範圍跟著填滿。</summary>
        protected void Tick(float dt)
        {
            timer += dt;
            if (area != null) area.SetFill(TelegraphTime > 0f ? timer / TelegraphTime : 1f);
        }

        /// <summary>預兆剩不到 lockTime 秒：方向鎖住，不再跟著玩家。</summary>
        protected bool Locked(float lockTime) => timer >= TelegraphTime - lockTime;

        protected Vector3 Here => OnGround(Boss.transform.position);
        protected Vector3 Facing => Flat(Boss.transform.forward).normalized;

        /// <summary>往玩家的水平方向；沒有目標時是正前方。</summary>
        protected Vector3 ToTarget
        {
            get
            {
                if (Boss.Target == null) return Facing;
                Vector3 to = Flat(Boss.Target.position - Boss.transform.position);
                return to.sqrMagnitude > 1e-4f ? to.normalized : Facing;
            }
        }

        /// <summary>從 from 往 dir 走 distance，走到場地邊緣（扣掉本體）就停：實際能走多遠。</summary>
        protected float RoomInArena(Vector3 from, Vector3 dir, float distance) =>
            Flat(RayToArenaEdge(from, dir, distance, Boss.WallMargin) - from).magnitude;

        public override void End()
        {
            if (hitbox != null) hitbox.Deactivate();
            if (area != null) area.HideImmediate();
            Boss.SetBodyCollision(true);
            poser.ResetPose();
        }
    }
}
