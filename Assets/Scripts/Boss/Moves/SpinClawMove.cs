using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>陀螺連爪：預兆原地加速旋轉並走出第一步，之後每 beat 秒選好下一步的落點、畫圈、走過去、抓一下。數值讀 SpinClawData；每一下可擋、可盾反（白光）。</summary>
    [DisallowMultipleComponent]
    public class SpinClawMove : OiiaCatMove
    {
        [Tooltip("每一圈的爪光")]
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(3f, 2.6f, 2.5f, 1f);
        [Tooltip("爪光離地高度 (m)")]
        [SerializeField] float slashHeight = 1.05f;
        [Tooltip("腳下的塵土（可留空）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.34f, 0.27f, 0.28f, 0.6f);
        [Tooltip("抓的時候的轉速（度/秒）")]
        [SerializeField] float spinSpeed = 1500f;

        SpinClawData spin;
        Vector3 from, to, dir;
        float startSpin, untilHit;
        int left;
        bool hitOpen;

        public override bool Spins => true;

        protected override void Awake()
        {
            base.Awake();
            spin = Data as SpinClawData;
            if (spin == null) Debug.LogError($"[Boss] {name} 的資料不是 SpinClawData。", this);
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            startSpin = poser.SpinSpeed;
            poser.SetAct(OiiaCatAct.SpinClaw);
            dir = ToTarget;
            untilHit = TelegraphTime;
            Plan();
            area.ShowCircle(to, spin.radius, Data.canBlock);
        }

        // 這一步的落點：沿 dir 走，碰到玩家、場地邊緣就停
        void Plan()
        {
            from = Here;
            float step = Mathf.Min(RoomInArena(from, dir, spin.stepDistance), RoomToTarget(dir, spin.stopGap));
            to = from + dir * step;
        }

        // 離這一下出手還有 rest 秒：最後 stepTime 秒走過去
        void Walk(float rest) => Boss.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(rest / spin.stepTime)));

        public override void TickTelegraph(float dt)
        {
            Tick(dt);
            float t = TelegraphTime > 0f ? Mathf.Clamp01(timer / TelegraphTime) : 1f;
            poser.SetSpinImmediate(Mathf.Lerp(startSpin, spinSpeed, t));
            if (!Locked(spin.lockTime))
            {
                Boss.FaceTarget(dt);
                dir = ToTarget;
                Plan();
                area.MoveCircle(to, spin.radius);
            }
            Walk(TelegraphTime - timer);
        }

        public override void BeginActive()
        {
            left = Random.Range(spin.turnsMin, Mathf.Max(spin.turnsMin, spin.turnsMax) + 1);
            Strike();
        }

        void Strike()
        {
            timer = 0f;
            left--;
            Boss.transform.position = to;
            hitOpen = true;
            hitbox.SetCylinder(new Vector3(0f, spin.hitHeight * 0.5f, 0f), spin.radius, spin.hitHeight);
            hitbox.Activate(CreateDamage());
            area.Strike();
            float yaw = Random.Range(0f, 360f);
            for (int i = 0; i < 2; i++)
                TimedFx.Spawn(slashPrefab, to + Vector3.up * (slashHeight + i * 0.35f), Quaternion.Euler(i == 0 ? 7f : -9f, yaw + i * 170f, 0f), slashColor, spin.radius);
            TimedFx.Spawn(dustPrefab, to, Quaternion.identity, dustColor, 1.3f);
            Impact(BossImpactKind.OiiaSpinClaw, to);
            if (left <= 0)
            {
                area.Hide();
                return;
            }
            // 下一步：往玩家轉，最多 turnLimit 度
            dir = Vector3.RotateTowards(dir, ToTarget, spin.turnLimit * Mathf.Deg2Rad, 0f);
            Plan();
            untilHit = spin.beat;
            area.ShowCircle(to, spin.radius, Data.canBlock);
            Telegraph(Data.canBlock, spin.beat);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            if (hitOpen && timer >= spin.hitWindow)
            {
                hitOpen = false;
                hitbox.Deactivate();
            }
            if (left <= 0) return !hitOpen;
            Boss.FaceTarget(dt);
            area.SetFill(timer / untilHit);
            Walk(untilHit - timer);
            if (timer >= untilHit) Strike();
            return false;
        }

        public override void BeginRecovery()
        {
            timer = 0f;
            hitbox.Deactivate();
            bool more = NextInCombo != null && NextInCombo.Spins;
            if (more) return; // 接的也是旋轉：不停下來
            poser.SetSpin(0f);
            poser.SetAct(OiiaCatAct.Skid);
        }

        public override void TickRecovery(float dt)
        {
            float before = timer;
            timer += dt;
            if (before < SkidTime && timer >= SkidTime && poser.SpinSpeed <= 0f) poser.SetAct(NextInCombo != null ? OiiaCatAct.None : OiiaCatAct.Shake);
        }

        const float SkidTime = 0.4f; // 轉完撐著腳煞車多久（純視覺）
    }
}
