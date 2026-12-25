using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 拖刀衝斬（Dec 25）：白光可擋，結束架式上。數值讀 BerserkerCatDragSlashData。
    /// 預兆：壓低（刀甩到身後）→ 四足衝刺，刀尖一路拖地冒火花 → 煞住、方向鎖定；預兆長度在開始時照距離算好（提早衝到就提早煞）。
    /// 出招：BerserkerCatSwordMove 的一刀，從右下斜撩到左上。
    /// </summary>
    public class BerserkerCatDragSlashMove : BerserkerCatSwordMove
    {
        enum Stage { Gather, Run, Brake }

        BerserkerCatDragSlashData Drag => Data as BerserkerCatDragSlashData;
        float GatherTime => Windup(Data.telegraphTime) + TelegraphBonus;
        float BrakeTime => Windup(Drag.brakeTime);

        Stage stage;
        bool started;
        float runTime, stageTime, sparkTimer;

        // BossController 在 BeginTelegraph 之前先讀 TelegraphTime，所以兩邊用同一套算法
        public override float TelegraphTime => GatherTime + (started ? runTime : PlanRun()) + BrakeTime;
        protected override bool TracksTarget => stage != Stage.Brake;
        protected override BossImpactKind SwingImpact => BossImpactKind.BerserkerUpswing;

        float RunRoom => Mathf.Max(0f, Boss.DistanceToTarget - Boss.BodyRadius - Boss.TargetBodyRadius - Drag.stopGap);
        float PlanRun() => Mathf.Min(Drag.runTimeMax, RunRoom / Drag.runSpeed);
        // 還要往前多遠才到出刀的位置（地上的範圍畫在那裡）
        float Ahead => stage == Stage.Brake
            ? Drag.brakeSlide * (1f - SlideAt(stageTime / Mathf.Max(0.01f, BrakeTime)))
            : Drag.brakeSlide + Mathf.Min(RunRoom, Mathf.Max(0f, runTime - (stage == Stage.Run ? stageTime : 0f)) * Drag.runSpeed);

        static float SlideAt(float t) => 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t)); // 先快後慢

        public override void BeginTelegraph()
        {
            started = false;
            runTime = PlanRun();
            started = true;
            stage = Stage.Gather;
            stageTime = sparkTimer = 0f;
            base.BeginTelegraph();
        }

        protected override void OnTelegraphStart() => Poser.SetMovePose(BerserkerCatMovePose.DragGather, GatherTime * 0.7f);

        protected override void ShowArea(Vector3 groundCenter, Vector3 forward) => base.ShowArea(groundCenter + forward * Ahead, forward);
        protected override void MoveArea(Vector3 groundCenter, Vector3 forward) => base.MoveArea(groundCenter + forward * Ahead, forward);

        protected override void OnTelegraphTick(float dt)
        {
            stageTime += dt;
            switch (stage)
            {
                case Stage.Gather:
                    if (stageTime < GatherTime) return;
                    stage = Stage.Run;
                    stageTime = 0f;
                    if (runTime <= 0f) { Brake(); return; }
                    Poser.ClearMovePose();
                    Poser.SetAction(BerserkerCatAction.Dash);
                    Impact(BossImpactKind.BerserkerDrag, Poser.SwordTip);
                    DustAt(Boss.transform.position);
                    break;
                case Stage.Run:
                    float step = Mathf.Min(Drag.runSpeed * dt, RunRoom);
                    Boss.transform.position = Boss.ClampToArena(Boss.transform.position + Flat(Boss.transform.forward).normalized * step);
                    ScrapeTip(dt, 0.05f);
                    if (stageTime < runTime && RunRoom > 0.01f) return;
                    runTime = stageTime; // 提早衝到就提早煞，煞車的時間不變
                    Brake();
                    break;
                case Stage.Brake:
                    float before = SlideAt((stageTime - dt) / Mathf.Max(0.01f, BrakeTime)), now = SlideAt(stageTime / Mathf.Max(0.01f, BrakeTime));
                    float slide = Mathf.Min((now - before) * Drag.brakeSlide, RoomToTarget(StrikeDirection));
                    if (slide > 0f) Boss.transform.position = Boss.ClampToArena(Boss.transform.position + StrikeDirection * slide);
                    ScrapeTip(dt, 0.04f);
                    break;
            }
        }

        void Brake()
        {
            stage = Stage.Brake;
            stageTime = 0f;
            Poser.SetAction(BerserkerCatAction.None);
            Poser.SetMovePose(BerserkerCatMovePose.DragBrake, BrakeTime * 0.7f);
            DustAt(Boss.transform.position + StrikeDirection * 0.8f, 1.3f);
        }

        void ScrapeTip(float dt, float interval)
        {
            sparkTimer -= dt;
            if (sparkTimer > 0f) return;
            sparkTimer = interval;
            SparkAtTip();
        }

        protected override void StartSwing() =>
            Poser.Swing(BerserkerCatMovePose.DragFollow, SwingDuration, BerserkerCatMovePose.DragThrough, 0.45f, BerserkerCatMovePose.DragSettle);

        public override void End()
        {
            started = false;
            stage = Stage.Gather;
            base.End();
        }
    }
}
