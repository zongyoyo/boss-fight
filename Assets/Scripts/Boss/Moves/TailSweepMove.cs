using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 甩尾橫掃：根物件在預兆中不轉，只有地上的扇形跟著玩家；出手時根物件直接面向玩家，模型從原本的角度繞遠的那一邊甩過來（OiiaCatPoser.Whip），尾巴掃過扇形。
    /// 數值讀 TailSweepData；可擋、可盾反（白光）。
    /// </summary>
    [DisallowMultipleComponent]
    public class TailSweepMove : OiiaCatMove
    {
        [Tooltip("尾巴掃過的弧光")]
        [SerializeField] TimedFx sweepPrefab;
        [SerializeField] [ColorUsage(true, true)] Color sweepColor = new Color(2.4f, 2.3f, 2.2f, 1f);
        [Tooltip("弧光離地高度 (m)")]
        [SerializeField] float sweepHeight = 0.75f;
        [Tooltip("腳下甩起來的塵土（可留空）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.32f, 0.29f, 0.30f, 0.6f);
        [Tooltip("預兆時先往反方向扭幾度")]
        [SerializeField] float coilAngle = 34f;
        [Tooltip("甩一圈花幾秒（純視覺，比判定長一點才看得到）")]
        [Min(0.05f)] [SerializeField] float whipTime = 0.3f;

        TailSweepData sweep;
        Vector3 dir;

        protected override void Awake()
        {
            base.Awake();
            sweep = Data as TailSweepData;
            if (sweep == null) Debug.LogError($"[Boss] {name} 的資料不是 TailSweepData。", this);
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            dir = ToTarget;
            poser.SetAct(OiiaCatAct.TailReady);
            poser.SetHeading(Side * coilAngle);
            area.ShowSector(Here, dir, sweep.reach, sweep.angle, area.ColorFor(Data.canBlock));
        }

        // 玩家在右邊是 1；正後方也算右邊
        float Side => Vector3.SignedAngle(Facing, dir, Vector3.up) >= 0f ? 1f : -1f;

        public override void TickTelegraph(float dt)
        {
            Tick(dt);
            if (!Locked(sweep.lockTime)) dir = Vector3.RotateTowards(dir, ToTarget, sweep.trackSpeed * Mathf.Deg2Rad * dt, 0f);
            area.MoveSector(Here, dir, sweep.reach, sweep.angle);
        }

        public override void BeginActive()
        {
            timer = 0f;
            float turn = Vector3.SignedAngle(Facing, dir, Vector3.up), side = turn >= 0f ? 1f : -1f;
            // 根物件立刻面向玩家；模型先留在原來的角度，再從玩家那一側的另一邊繞過來，尾巴才會掃過玩家
            float from = poser.Heading - turn + 360f * side;
            Boss.transform.rotation = Quaternion.LookRotation(dir);
            poser.SetAct(OiiaCatAct.TailWhip);
            poser.Whip(from, whipTime);
            Boss.SetBodyCollision(false); // 甩過去的屁股不把玩家推走
            hitbox.SetSector(new Vector3(0f, sweep.hitHeight * 0.5f, 0f), sweep.reach, sweep.hitHeight, sweep.angle);
            hitbox.Activate(CreateDamage());
            area.Strike();
            area.Hide();
            var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, side * 6f);
            TimedFx.Spawn(sweepPrefab, Here + Vector3.up * sweepHeight, rot, sweepColor, sweep.reach);
            TimedFx.Spawn(dustPrefab, Here + dir * (sweep.reach * 0.55f), rot, dustColor, 1.6f);
            Impact(BossImpactKind.OiiaTailSweep, Here + dir * (sweep.reach * 0.5f));
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            return timer >= sweep.sweepTime;
        }

        public override void BeginRecovery()
        {
            timer = 0f;
            hitbox.Deactivate();
            settled = false;
        }

        bool settled;

        // 甩完才擋人、才換動作
        public override void TickRecovery(float dt)
        {
            timer += dt;
            if (settled || timer < whipTime - sweep.sweepTime) return;
            settled = true;
            Boss.SetBodyCollision(true);
            poser.SetAct(NextInCombo != null ? OiiaCatAct.None : OiiaCatAct.LookBack);
        }
    }
}
