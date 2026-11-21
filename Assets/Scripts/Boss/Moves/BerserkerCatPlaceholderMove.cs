using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// T37 的假招式：證明架式選招的轉換表用，不放判定、不造成傷害（T39 起換成真招式）。
    /// 預兆：轉向玩家，不可格擋的招壓飛機耳、閃紅眼（預兆閃光照 canBlock 由 BossTelegraphFlash 閃白或紅），重招豎尾巴、飛撲壓制搖臀；
    /// 取刀技在預兆時回到刀插點（衝過去或瞬移）。出招：姿勢換成結束架式，持續 activeTime 秒；擲刃在這時記下刀插點。
    /// </summary>
    public class BerserkerCatPlaceholderMove : BerserkerCatMove
    {
        BerserkerCatPlaceholderData Placeholder => Data as BerserkerCatPlaceholderData;

        float timer, activeDuration;
        Vector3 travelFrom, travelTo;
        bool traveling;

        public override void BeginTelegraph()
        {
            timer = 0f;
            traveling = false;
            var p = Placeholder;
            if (Poser != null && p != null)
            {
                if (!p.canBlock)
                {
                    Poser.SetEarsFlat(true);
                    Poser.FlashEyes();
                }
                if (p.bristleTail) Poser.SetTail(BerserkerCatTail.Bristle);
                if (p.hipWiggle) Poser.SetHipWiggle(true);
            }
            if (p != null && p.travel != BerserkerCatPlaceholderTravel.None && Selector != null && Selector.HasSwordPoint)
            {
                travelFrom = Boss.transform.position;
                travelTo = Boss.ClampToArena(Selector.SwordPoint);
                travelTo.y = travelFrom.y;
                if (p.travel == BerserkerCatPlaceholderTravel.BlinkToSword) Boss.transform.position = travelTo;
                else traveling = true;
            }
        }

        public override void TickTelegraph(float dt)
        {
            timer += dt;
            if (traveling)
            {
                float duration = Mathf.Max(0.01f, TelegraphTime * Placeholder.travelShare);
                float t = Mathf.Clamp01(timer / duration);
                Boss.transform.position = Vector3.Lerp(travelFrom, travelTo, t);
                if (t >= 1f) traveling = false;
            }
            base.TickTelegraph(dt);
        }

        public override void BeginActive()
        {
            timer = 0f;
            var p = Placeholder;
            activeDuration = p != null ? p.RandomActiveTime() : 0f;
            if (Poser != null)
            {
                if (p != null) Poser.SetStance(p.endStance);
                Poser.SetHipWiggle(false);
            }
            if (p != null && p.swordUse == BerserkerCatSwordUse.Throw && Selector != null) Selector.SetSwordPoint(ThrowPoint(p));
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            return timer >= activeDuration;
        }

        public override void End()
        {
            traveling = false;
            if (Poser != null) Poser.ResetPose();
        }

        // 刀往玩家的方向飛，玩家比 throwRange 近就插在玩家腳下
        Vector3 ThrowPoint(BerserkerCatPlaceholderData p)
        {
            Vector3 from = Boss.transform.position;
            Vector3 to = Boss.Target != null ? Flat(Boss.Target.position - from) : Flat(Boss.transform.forward) * p.throwRange;
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : Flat(Boss.transform.forward).normalized;
            Vector3 point = from + dir * Mathf.Min(to.magnitude, p.throwRange);
            return Boss.ClampToArena(point);
        }
    }
}
