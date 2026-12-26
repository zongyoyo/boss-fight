using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>吐毛球：預兆一下一下乾嘔並轉向玩家，地上一條直線；吐出 HairballShot，之後它自己飛。數值讀 HairballData；可擋、可盾反（白光）。</summary>
    [DisallowMultipleComponent]
    public class HairballMove : OiiaCatMove
    {
        [SerializeField] HairballShot shotPrefab;

        HairballData ball;
        int heaves;

        protected override void Awake()
        {
            base.Awake();
            ball = Data as HairballData;
            if (ball == null) Debug.LogError($"[Boss] {name} 的資料不是 HairballData。", this);
        }

        // 毛球能飛多遠：到場地邊緣為止
        float Range(Vector3 dir) => Flat(RayToArenaEdge(Here, dir, ball.maxDistance, ball.ballRadius) - Here).magnitude;

        public override void BeginTelegraph()
        {
            timer = 0f;
            heaves = 0;
            poser.SetAct(OiiaCatAct.Gag);
            area.ShowRect(Here, Facing, Range(Facing), ball.ballRadius * 2f, Data.canBlock);
        }

        public override void TickTelegraph(float dt)
        {
            Tick(dt);
            if (!Locked(ball.lockTime)) Boss.FaceTarget(dt);
            area.MoveRect(Here, Facing, Range(Facing), ball.ballRadius * 2f);
            // 跟著姿勢的節奏出聲
            if (timer * poser.gagRate < heaves + 0.2f) return;
            heaves++;
            Impact(BossImpactKind.OiiaGag, Here);
        }

        public override void BeginActive()
        {
            timer = 0f;
            Vector3 dir = Facing;
            poser.SetAct(OiiaCatAct.Spit);
            area.Strike();
            area.Hide();
            Vector3 from = Here + dir * ball.spawnForward + Vector3.up * ball.ballHeight;
            var shot = SpawnHazard(shotPrefab, from, Quaternion.LookRotation(dir));
            shot.OnBurst += at => Impact(BossImpactKind.OiiaHairballPop, at);
            var back = new DamageInfo(ball.returnDamage, false, false, ball.returnImbalance).WithFlinch(ball.returnFlinch, 1);
            shot.Launch(CreateDamage(), dir, ball.speed, Range(dir) - ball.spawnForward, ball.ballRadius, Boss.transform, back, ball.returnSpeed);
            Impact(BossImpactKind.OiiaSpit, from);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            return timer >= ball.spitTime;
        }

        public override void BeginRecovery() => poser.SetAct(NextInCombo != null ? OiiaCatAct.None : OiiaCatAct.Shake);
    }
}
