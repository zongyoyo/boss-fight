using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>頭槌：預兆低頭後縮並轉向玩家，地上一條直線；出手時整隻往前撞，撞完滑一小段、甩甩頭。數值讀 HeadButtData；可擋、可盾反（白光）。</summary>
    [DisallowMultipleComponent]
    public class HeadButtMove : OiiaCatMove
    {
        [Tooltip("撞到人的衝擊環")]
        [SerializeField] TimedFx impactPrefab;
        [SerializeField] [ColorUsage(true, true)] Color impactColor = new Color(2.6f, 2.5f, 2.2f, 1f);
        [Tooltip("蹬地的塵土（可留空）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.32f, 0.29f, 0.30f, 0.6f);

        HeadButtData butt;
        Vector3 dir;
        float planned, travelled;

        protected override void Awake()
        {
            base.Awake();
            butt = Data as HeadButtData;
            if (butt == null) Debug.LogError($"[Boss] {name} 的資料不是 HeadButtData。", this);
        }

        float Lane(Vector3 d) => RoomInArena(Here, d, butt.dashDistance) + butt.hitReach;

        public override void BeginTelegraph()
        {
            timer = 0f;
            poser.SetAct(OiiaCatAct.RamReady);
            area.ShowRect(Here, Facing, Lane(Facing), butt.hitWidth, Data.canBlock);
        }

        public override void TickTelegraph(float dt)
        {
            Tick(dt);
            if (!Locked(butt.lockTime)) Boss.FaceTarget(dt);
            area.MoveRect(Here, Facing, Lane(Facing), butt.hitWidth);
        }

        public override void BeginActive()
        {
            timer = travelled = 0f;
            dir = Facing;
            planned = RoomInArena(Here, dir, butt.dashDistance);
            poser.SetAct(OiiaCatAct.Ram);
            hitbox.SetBox(new Vector3(0f, butt.hitHeight * 0.5f, butt.hitReach * 0.5f), new Vector3(butt.hitWidth, butt.hitHeight, butt.hitReach));
            hitbox.Activate(CreateDamage());
            area.Strike();
            area.Hide();
            TimedFx.Spawn(dustPrefab, Here - dir * 0.6f, Quaternion.LookRotation(-dir), dustColor, 1.3f);
            Impact(BossImpactKind.OiiaDash, Here);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            Slide(planned * Mathf.Clamp01(timer / butt.dashTime), butt.stopGap);
            return timer >= butt.dashTime + butt.hitLinger;
        }

        // 沿撞的方向走到總共 total 公尺；碰到玩家就停
        void Slide(float total, float gap)
        {
            float step = Mathf.Min(total - travelled, RoomToTarget(dir, gap));
            travelled = total;
            if (step > 0f) Boss.transform.position = Boss.ClampToArena(Boss.transform.position + dir * step);
        }

        protected override void HandleHit(HitReport report)
        {
            base.HandleHit(report);
            if (report.result == DamageResult.Evaded || report.result == DamageResult.Ignored) return;
            Vector3 at = report.hurtbox != null ? report.hurtbox.Center : Here + dir * butt.hitReach;
            TimedFx.Spawn(impactPrefab, at, Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f), impactColor, 1.1f);
            Impact(BossImpactKind.OiiaHeadButt, at);
        }

        public override void BeginRecovery()
        {
            timer = travelled = 0f;
            hitbox.Deactivate();
            poser.SetAct(OiiaCatAct.Skid);
        }

        public override void TickRecovery(float dt)
        {
            float before = timer;
            timer += dt;
            if (before >= butt.skidTime) return;
            float t = Mathf.Clamp01(timer / butt.skidTime);
            Slide(butt.skidDistance * (1f - (1f - t) * (1f - t)), butt.stopGap);
            if (t >= 1f) poser.SetAct(NextInCombo != null ? OiiaCatAct.None : OiiaCatAct.Shake);
        }
    }
}
