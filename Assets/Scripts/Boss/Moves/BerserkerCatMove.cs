using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂戰貓招式的基底（T37）：接好同一隻貓的 BerserkerCatPoser（姿勢、肢體提示）、BerserkerCatMoveSelector（架式、刀插點）
    /// 與 BerserkerCatData（T39：基準傷害），資料是 BerserkerCatMoveData（啟動與結束架式、傷害倍率、失衡值、派生）。
    /// 招式正常結束後由選擇器把架式換成 endStance；招式自己在出手的那一刻換姿勢（Poser.SetStance、SetMovePose、Swing）。
    /// T37 的假招式與 T39 起的真招式都繼承這個類別。
    /// </summary>
    public abstract class BerserkerCatMove : BossMove
    {
        [Tooltip("狂戰貓的程序化姿勢")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("架式選招（目前架式、刀插點）")]
        [SerializeField] BerserkerCatMoveSelector selector;
        [Tooltip("狂戰貓的整體數值（基準傷害）")]
        [SerializeField] BerserkerCatData catData;
        [Tooltip("刀柄的鈴鐺（T40：擲刃後仰急響、瞬刃劍氣消失時一響）")]
        [SerializeField] BerserkerCatBell bell;
        [Tooltip("擲刃丟到場上的刀（T40：擲刃、取刀技）")]
        [SerializeField] BerserkerCatFieldSword fieldSword;

        protected BerserkerCatPoser Poser => poser;
        protected BerserkerCatMoveSelector Selector => selector;
        protected BerserkerCatBell Bell => bell;
        protected BerserkerCatFieldSword FieldSword => fieldSword;
        protected BerserkerCatMoveData CatData => Data as BerserkerCatMoveData;
        /// <summary>這招一下的傷害：基準傷害 × 傷害倍率。</summary>
        protected float Damage => BaseDamage * (CatData != null ? CatData.damageMultiplier : 0f);
        /// <summary>基準傷害（斜砍 1.0 倍）；一招裡各下倍率不同時（飛撲壓制的連抓、踢開）自己乘。</summary>
        protected float BaseDamage => catData != null ? catData.baseDamage : 0f;
        /// <summary>
        /// 懲罰窗口（T42）：資料標了 recoveryIsPunishWindow 的招，後搖期間是窗口；只在部分情況算的招（飛撲壓制只算撲空）覆寫 RecoveryIsPunishWindow。
        /// </summary>
        public override bool InPunishWindow => Boss != null && Boss.CurrentMove == this && Boss.State == BossState.Recovery && RecoveryIsPunishWindow;
        /// <summary>這一次的後搖算不算懲罰窗口（預設照資料）。</summary>
        protected virtual bool RecoveryIsPunishWindow => CatData != null && CatData.recoveryIsPunishWindow;

        // ---------- 階段倍率（T43） ----------

        bool PhaseScaled => CatData != null && CatData.phaseScaling && Boss != null && Boss.Phase != null;
        /// <summary>簡單模式的預兆加值（加在階段倍率之後）。</summary>
        protected float TelegraphBonus => Boss != null ? Boss.Difficulty.telegraphBonus : 0f;

        /// <summary>
        /// 一段前搖（秒）套上目前階段的倍率（第二階段 × 0.8，不低於 0.2；資料關掉 phaseScaling 時不套），
        /// 再乘狂戰貓整體的預兆倍率 BerserkerCatData.telegraphScale（試玩回饋 1：1.1，1.1.1 起改回 1.0；墜月流程出的招不乘）。
        /// </summary>
        protected float Windup(float seconds) => (PhaseScaled ? Boss.Phase.ScaleWindup(seconds) : seconds) * TelegraphScale;

        float TelegraphScale => catData != null && Boss != null && Boss.CurrentMoveSource != MoveChoiceSource.Finisher ? catData.telegraphScale : 1f;

        /// <summary>一段後搖或懲罰窗口（秒）套上目前階段的倍率（第二階段 × 0.75，不低於 0.5）。</summary>
        protected float Recovery(float seconds) => PhaseScaled ? Boss.Phase.ScaleRecovery(seconds) : seconds;

        /// <summary>預兆分成兩段（前 first 秒是動作、其餘是停頓）時各自套倍率再加上簡單模式的加值。</summary>
        protected float SplitTelegraph(float first)
        {
            float total = Data.telegraphTime;
            first = Mathf.Clamp(first, 0f, total);
            return Windup(first) + Windup(total - first) + TelegraphBonus;
        }

        public override float TelegraphTime => Windup(Data.telegraphTime) + TelegraphBonus;
        public override float RecoveryTime => Chained(Recovery(Data.recoveryTime));

        /// <summary>後搖留給接招（Dec 25）：不是懲罰窗口的後搖縮到 chainRecovery，省下來的交給選擇器（不派生時補回去）。</summary>
        protected float Chained(float recovery) =>
            selector != null && !RecoveryIsPunishWindow && Boss != null && Boss.CurrentMoveSource != MoveChoiceSource.Finisher ? selector.TrimRecovery(recovery) : recovery;

        /// <summary>目前的架式（沒有選擇器時當成無）。</summary>
        protected BerserkerCatStance CurrentStance => selector != null ? selector.Stance : BerserkerCatStance.None;

        /// <summary>玩家離狂戰貓身體表面的距離分級（沒有選擇器時算近）。</summary>
        protected BerserkerCatRange TargetRange()
        {
            if (selector == null || selector.Data == null) return BerserkerCatRange.Near;
            float gap = Mathf.Max(0f, Boss.DistanceToTarget - Boss.BodyRadius);
            return selector.Data.RangeOf(gap);
        }

        /// <summary>刀插在哪裡（地面高度）；沒有擲出時（例如 F3 指定取刀技）用 fallback。</summary>
        protected Vector3 SwordPointOr(Vector3 fallback) =>
            OnGround(selector != null && selector.HasSwordPoint ? selector.SwordPoint : fallback);

        /// <summary>要用 pose 的右手握住插在 swordPoint 的刀、面向 facing 時，Boss 該站在哪裡（地面高度、不出場地）。</summary>
        protected Vector3 StandToGrip(Vector3 swordPoint, Vector3 facing, BerserkerCatMovePose pose)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) facing = Boss.transform.forward;
            facing.y = 0f;
            facing.Normalize();
            Vector3 grip = poser != null ? poser.MovePoseGrip(pose) : Vector3.zero;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            return OnGround(Boss.ClampToArena(swordPoint - facing * grip.z - right * grip.x));
        }

        /// <summary>沿 dir 還能走多遠才碰到玩家（Boss 身體半徑 + 玩家身體半徑 + stopGap）；玩家不在前進路線上時不限制（踏步用）。</summary>
        protected float RoomToTarget(Vector3 dir, float stopGap)
        {
            var target = Boss.Target;
            if (target == null) return float.PositiveInfinity;
            Vector3 to = Flat(target.position - Boss.transform.position);
            float along = Vector3.Dot(to, dir);
            if (along <= 0f) return float.PositiveInfinity;
            float r = Boss.BodyRadius + Boss.TargetBodyRadius + stopGap;
            float lateralSqr = Mathf.Max(0f, to.sqrMagnitude - along * along);
            if (lateralSqr >= r * r) return float.PositiveInfinity;
            return Mathf.Max(0f, along - Mathf.Sqrt(r * r - lateralSqr));
        }

        /// <summary>從 origin 往 dir 走 distance，碰到場地邊緣（扣掉 margin）就停在邊緣；回傳地面高度的點。</summary>
        protected Vector3 RayToArenaEdge(Vector3 origin, Vector3 dir, float distance, float margin)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return OnGround(origin);
            dir.Normalize();
            Vector3 end = origin + dir * distance;
            if (Boss.Arena == null) return OnGround(end);
            float limit = Mathf.Max(0f, Boss.Arena.radius - margin);
            Vector3 c = Boss.ArenaCenter;
            Vector3 o = Flat(origin - c);
            if (Flat(end - c).sqrMagnitude <= limit * limit) return OnGround(end);
            // |o + dir t| = limit 的正根
            float b = Vector3.Dot(o, dir);
            float disc = b * b - (o.sqrMagnitude - limit * limit);
            float t = disc >= 0f ? -b + Mathf.Sqrt(disc) : 0f;
            t = Mathf.Clamp(t, 0f, distance);
            return OnGround(origin + dir * t);
        }
    }
}
