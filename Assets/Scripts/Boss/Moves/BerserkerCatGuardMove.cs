using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 架刀（T39）：把刀扛到左肩靜止蓄勢，本身沒有傷害，用來騙玩家提早閃避或格擋。數值讀 BerserkerCatGuardData。
    /// 預兆（抬刀，telegraphTime）不送預兆閃光與預兆音效（SendsTelegraph = false）；維持 holdTimeMin–holdTimeMax 秒（隨機），期間刀身微光、轉向玩家，
    /// 玩家不在近距離時緩步逼近（BerserkerCatStanceData.slowApproachSpeed）；放刀前 glintLead 秒刀刃反光一閃（BerserkerGlint）。
    /// 結束架式左上，接著通常是快速斜砍（它有自己的白光預兆）。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatGuardMove : BerserkerCatMove
    {
        BerserkerCatGuardData Guard => Data as BerserkerCatGuardData;

        float timer, holdTime;
        bool glinted;

        /// <summary>這次維持的秒數（Debug 面板）。</summary>
        public float HoldTime => holdTime;

        public override bool SendsTelegraph => false;

        void Awake()
        {
            if (Guard == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatGuardData。", this);
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            glinted = false;
            Poser.SetStance(BerserkerCatStance.LeftShoulder); // 抬刀：刀平滑扛到左肩
        }

        public override void BeginActive()
        {
            timer = 0f;
            holdTime = Guard.RandomHoldTime();
            glinted = false;
            Poser.SetBladeGlow(true);
            Poser.SetAction(BerserkerCatAction.Prowl); // 扛著刀換重心，不定格
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            Boss.FaceTarget(dt);
            if (Guard.approachWhileHolding && TargetRange() != BerserkerCatRange.Near) Advance(dt);
            if (!glinted && timer >= holdTime - Guard.glintLead)
            {
                glinted = true;
                Poser.GlintBlade();
                Impact(BossImpactKind.BerserkerGlint, Poser.SwordTip);
            }
            return timer >= holdTime;
        }

        public override void End()
        {
            Poser.SetBladeGlow(false);
            Poser.SetAction(BerserkerCatAction.None);
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        // 緩步逼近：直線走向玩家，不會走進玩家身體
        void Advance(float dt)
        {
            var target = Boss.Target;
            if (target == null || Selector == null || Selector.Data == null) return;
            Vector3 to = Flat(target.position - Boss.transform.position);
            float room = to.magnitude - Boss.BodyRadius - Boss.TargetBodyRadius;
            if (room <= 0f) return;
            Vector3 next = Boss.transform.position + to.normalized * Mathf.Min(Selector.Data.slowApproachSpeed * dt, room);
            Boss.transform.position = Boss.ClampToArena(next);
        }
    }
}
