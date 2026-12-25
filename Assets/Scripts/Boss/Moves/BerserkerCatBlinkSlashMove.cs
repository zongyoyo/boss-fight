using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 瞬身背斬（Dec 25，第二階段）：原地留下殘影、消失（無敵、關碰撞、鈴鐺一響）→ 在玩家的另一側現身，刀平拉在右後
    /// → 蓄力（現身時再閃一次白光與叮聲，地上的扇形這時才畫）→ 從右往左橫掃，結束架式左上。
    /// </summary>
    public class BerserkerCatBlinkSlashMove : BerserkerCatSwordMove
    {
        [Header("瞬身（視覺）")]
        [Tooltip("消失時留在原地的殘影")]
        [SerializeField] BerserkerCatAfterimage afterimage;

        BerserkerCatBlinkSlashData Blink => Data as BerserkerCatBlinkSlashData;
        float VanishTime => Windup(Blink.vanishTime);
        float AimTime => Windup(Data.telegraphTime) + TelegraphBonus;
        public override float TelegraphTime => VanishTime + AimTime;
        protected override float FillTime => AimTime;

        bool vanished, appeared;
        float vanishTimer;

        /// <summary>現在是消失的狀態（無敵）。</summary>
        public bool Vanished => vanished;

        public override void BeginTelegraph()
        {
            appeared = false;
            vanishTimer = 0f;
            if (afterimage != null) afterimage.Capture();
            if (Bell != null) Bell.Ring(Boss.transform.position + Vector3.up * 1.5f);
            Impact(BossImpactKind.BerserkerVanish, Boss.transform.position + Vector3.up * 1.5f);
            SetVanished(true);
        }

        public override void TickTelegraph(float dt)
        {
            if (appeared)
            {
                base.TickTelegraph(dt);
                return;
            }
            vanishTimer += dt;
            if (vanishTimer >= VanishTime) Appear();
        }

        public override void BeginActive()
        {
            if (!appeared) Appear();
            base.BeginActive();
        }

        void Appear()
        {
            appeared = true;
            Place();
            SetVanished(false);
            base.BeginTelegraph(); // 擺姿勢、畫地上的扇形
            Telegraph(Data.canBlock, AimTime);
            DustAt(Boss.transform.position);
        }

        // 玩家的另一側：從消失的位置越過玩家；出了場地就繞著玩家往兩邊找
        void Place()
        {
            var target = Boss.Target;
            if (target == null) return;
            Vector3 center = OnGround(target.position);
            Vector3 across = Flat(center - Boss.transform.position);
            across = across.sqrMagnitude > 1e-4f ? across.normalized : Flat(Boss.transform.forward).normalized;
            float distance = Boss.BodyRadius + Boss.TargetBodyRadius + Blink.appearGap;
            float first = Random.Range(-Blink.appearSpread, Blink.appearSpread);
            Vector3 best = Boss.transform.position;
            float bestError = float.PositiveInfinity;
            for (int i = 0; i < 9; i++)
            {
                float angle = first + (i % 2 == 0 ? 1f : -1f) * 22.5f * ((i + 1) / 2);
                Vector3 want = center + Quaternion.Euler(0f, angle, 0f) * across * distance;
                Vector3 at = Boss.ClampToArena(want);
                float error = Flat(at - want).magnitude;
                if (error >= bestError - 0.01f) continue;
                bestError = error;
                best = at;
                if (error < 0.01f) break;
            }
            best = OnGround(best);
            Vector3 face = Flat(center - best);
            Boss.transform.SetPositionAndRotation(best, face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face) : Boss.transform.rotation);
        }

        protected override void OnTelegraphStart() => Poser.SetMovePoseImmediate(BerserkerCatMovePose.BlinkWindup);

        protected override void StartSwing() =>
            Poser.Swing(BerserkerCatMovePose.BlinkFollow, SwingDuration, BerserkerCatMovePose.BlinkThrough, 0.45f, BerserkerCatMovePose.BlinkSettle);

        void SetVanished(bool on)
        {
            if (vanished == on) return;
            vanished = on;
            Poser.SetHidden(on);
            SetInvulnerable(on);
            Boss.SetBodyCollision(!on);
        }

        public override void End()
        {
            SetVanished(false);
            appeared = false;
            base.End();
        }
    }
}
