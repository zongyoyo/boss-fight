using System;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>大迴旋演出的時機（天空、大字、鏡頭、音樂訂閱）。往後加，不要插在中間。</summary>
    public enum GrandSpinCue
    {
        /// <summary>突然停住，看著玩家；秒數 = 看多久。</summary>
        Stare,
        /// <summary>蹲下、彈起來升空，圈出現；秒數 = 升空多久。</summary>
        Rise,
        /// <summary>第 index 拍（0 起算）開始；秒數 = 這一拍多長。</summary>
        Beat,
        /// <summary>拍子裡的一下滴答（越後面的拍子越密）；index = 第幾下，秒數 = 到下一下多久。</summary>
        Tick,
        /// <summary>第 index 拍結束、判定。</summary>
        BeatEnd,
        /// <summary>聲音全停、貓定在空中；秒數 = 停多久。</summary>
        Silence,
        /// <summary>鑽頭往下砸；秒數 = 多久落地。</summary>
        Fall,
        /// <summary>落地，衝擊波往外掃；秒數 = 掃到場邊多久。</summary>
        Slam,
        /// <summary>開始轉暈；秒數 = 頭暈多久。</summary>
        Topple,
        /// <summary>還沒落地就被打斷（Boss 倒下）。</summary>
        Aborted,
    }

    /// <summary>
    /// OIIA 大迴旋（終極技）：狂暴的進場招式（BossPhaseData.entryMove），血量首次 ≤ 400 時由 BossController 直接出，只會出一次。
    /// 規則是搶椅子（數值在 GrandSpinData）：
    /// 1. 停住：突然不動，呆呆看著玩家。沒有預兆閃光。
    /// 2. 升空：蹲下、旋轉著彈到場地中央上空；三個安全圈這時就出現（Hazards/GrandSpinField），紅光也在這時才閃。
    /// 3. O、I、I 三拍：圈跟著魔法陣轉、越轉越快。每拍開始 breakTime 秒後碎掉一個（第一次隨機，最後一次是離玩家最近的，所以至少要換一次圈），拍子結束時判定一次：圈外 beatDamage。
    ///    這一拍的長度照玩家現在的位置算（RunTime：圈碎掉後愣 reactionTime 秒再追過去），站在哪裡都跑得到。
    /// 4. 安靜 → A：定在空中一瞬間，像鑽頭砸到中央，衝擊波掃到場邊：圈外 damage、擊飛（跳不過，翻滾的無敵可以閃）。
    /// 5. 衝擊波掃完後頭暈 landingStunTime 秒（BossController.Stun：受傷 ×1.5、可以處決）；頭暈結束後 BossController 才套用狂暴。
    /// 停住到衝擊波掃完 Boss 無敵、關掉本體碰撞。演出（天空、大字、鏡頭、音樂）只訂閱 OnCue。
    /// </summary>
    [DisallowMultipleComponent]
    public class GrandSpinMove : BossMove
    {
        [SerializeField] OiiaCatPoser poser;
        [SerializeField] GrandSpinField fieldPrefab;
        [Tooltip("跟著圈一起轉、圈裡的符文熄滅的魔法陣（場景物件，可留空）")]
        [SerializeField] MagicCircle magicCircle;

        [Header("視覺")]
        [Tooltip("升空時與每一拍的轉速（度/秒）：越轉越快")]
        [SerializeField] float[] spinSpeeds = { 1500f, 1800f, 2300f, 2900f };
        [Tooltip("砸下來時的轉速（度/秒）")]
        [SerializeField] float drillSpeed = 3200f;
        [Tooltip("升空的前面多少比例是蹲下蓄力")]
        [Range(0f, 0.9f)] [SerializeField] float gatherShare = 0.26f;
        [Tooltip("彈起來衝過頭多高 (m)，再落回浮空高度")]
        [Min(0f)] [SerializeField] float overshoot = 1.1f;
        [Tooltip("安靜的那一瞬間再往上提多高 (m)")]
        [Min(0f)] [SerializeField] float silenceLift = 0.7f;
        [Tooltip("浮空時上下起伏 (m)")]
        [Min(0f)] [SerializeField] float bob = 0.16f;
        [Tooltip("每一拍分成幾下滴答：越後面越密")]
        [SerializeField] int[] ticks = { 4, 6, 8 };

        enum Stage { Stare, Rise, Beat, Silence, Fall, Wave }

        GrandSpinData spin;
        GrandSpinField field;
        Stage stage;
        Vector3 start, center;
        float timer, beatLength;
        int beat, tick;
        bool landed, broken;

        /// <summary>演出時機：(哪一個, 第幾拍或第幾下, 秒數)。</summary>
        public event Action<GrandSpinCue, int, float> OnCue;

        /// <summary>場上的圈與判定（沒在出招時是 null；Debug 與驗收讀）。</summary>
        public GrandSpinField Field => field;
        /// <summary>現在第幾拍（0 起算；−1 = 還沒開始）。</summary>
        public int Beat => stage >= Stage.Beat ? beat : -1;
        /// <summary>這一拍多長（秒）。</summary>
        public float BeatLength => beatLength;

        void Awake()
        {
            spin = Data as GrandSpinData;
            if (spin == null) Debug.LogError($"[Boss] {name} 的資料不是 GrandSpinData。", this);
        }

        public override float TelegraphTime => spin.stareTime + RiseTime;
        public override bool SendsTelegraph => false; // 停住時不閃紅光，升空才閃

        float RiseTime => base.TelegraphTime;
        float FloatY => GroundY + spin.floatHeight;

        void Cue(GrandSpinCue cue, int index, float seconds) => OnCue?.Invoke(cue, index, seconds);

        // ---------- 停住、升空 ----------

        public override void BeginTelegraph()
        {
            stage = Stage.Stare;
            timer = 0f;
            landed = false;
            center = OnGround(Boss.ArenaCenter);
            SetInvulnerable(true);
            Boss.SetBodyCollision(false);
            Boss.transform.position = OnGround(Boss.transform.position); // 飛撲到一半血量到了也先落地
            poser.SetSpinImmediate(0f);
            poser.SetAct(OiiaCatAct.Stare);
            Impact(BossImpactKind.OiiaSpinStare, Boss.transform.position);
            Cue(GrandSpinCue.Stare, 0, spin.stareTime);
        }

        public override void TickTelegraph(float dt)
        {
            timer += dt;
            Boss.FaceTarget(dt);
            if (stage == Stage.Stare)
            {
                if (timer < spin.stareTime) return;
                BeginRise();
            }
            float u = RiseTime > 0f ? Mathf.Clamp01(timer / RiseTime) : 1f;
            if (u < gatherShare) return;
            if (poser.SpinTarget <= 0f)
            {
                poser.SetCrouch(0f);
                poser.SetSpinImmediate(spinSpeeds[0] * 0.5f);
                poser.SetSpin(spinSpeeds[0]);
                poser.SetLookUp(1f);
                Impact(BossImpactKind.OiiaSpinRise, Boss.transform.position);
            }
            // 彈起來：水平慢進慢出，高度先快後慢、衝過頭再落回來
            float s = (u - gatherShare) / (1f - gatherShare), across = s * s * (3f - 2f * s);
            Vector3 p = Vector3.Lerp(start, center, across);
            p.y = Mathf.Lerp(start.y, FloatY, 1f - (1f - s) * (1f - s) * (1f - s)) + Mathf.Sin(s * Mathf.PI) * overshoot;
            Boss.transform.position = p;
        }

        void BeginRise()
        {
            stage = Stage.Rise;
            timer = 0f;
            start = Boss.transform.position;
            poser.SetAct(OiiaCatAct.None);
            poser.SetCrouch(1f);
            float radius = Boss.Arena != null ? Boss.Arena.radius : spin.zoneOrbit + spin.zoneRadius;
            field = SpawnHazard(fieldPrefab, center, Quaternion.identity);
            field.Open(radius, spin.hitHeight, spin.zoneCount, spin.zoneOrbit, spin.zoneRadius, UnityEngine.Random.Range(0f, 360f), magicCircle, Boss.Target);
            field.SetSpeed(AngularSpeed(0));
            Telegraph(false, RiseTime);
            Cue(GrandSpinCue.Rise, 0, RiseTime);
        }

        // 圈心的線速度 → 整個法陣每秒轉幾度
        float AngularSpeed(int index) => spin.zoneOrbit > 0f ? spin.ZoneSpeed(index) / spin.zoneOrbit * Mathf.Rad2Deg : 0f;

        // ---------- 三拍 ----------

        public override void BeginActive()
        {
            Boss.transform.position = new Vector3(center.x, FloatY, center.z);
            BeginBeat(0);
        }

        void BeginBeat(int index)
        {
            stage = Stage.Beat;
            timer = 0f;
            beat = index;
            tick = 0;
            broken = false;
            field.SetSpeed(AngularSpeed(index));
            poser.SetSpin(spinSpeeds[Mathf.Min(index + 1, spinSpeeds.Length - 1)]);
            Vector3 player = Boss.Target != null ? Boss.Target.position : center;
            int dying = field.Alive <= 1 ? -1 : field.Alive == 2 ? field.Nearest(player) : field.RandomAlive();
            float needed = field.RunTime(player, Boss.TargetRunSpeed, dying, BreakTime + spin.reactionTime, spin.reachInset);
            beatLength = Mathf.Clamp(needed, spin.beatTime, Mathf.Max(spin.beatTime, spin.maxBeatTime)) + Boss.Difficulty.telegraphBonus;
            field.BeginBeat(dying, beatLength, BreakTime);
            Impact(index == 0 ? BossImpactKind.OiiaSpinNoteO : index < spin.zoneCount - 1 ? BossImpactKind.OiiaSpinNoteI : BossImpactKind.OiiaSpinNoteLast, Boss.transform.position);
            Cue(GrandSpinCue.Beat, index, beatLength);
        }

        // 圈要等上一拍的判定結束才碎，不然站在圈裡的人會被上一拍打到
        float BreakTime => Mathf.Max(spin.breakTime, spin.hitWindow + 0.05f);

        public override bool TickActive(float dt)
        {
            timer += dt;
            switch (stage)
            {
                case Stage.Beat: TickBeat(); return false;
                case Stage.Silence: TickSilence(); return false;
                case Stage.Fall: TickFall(); return false;
                default: return timer >= spin.waveTime;
            }
        }

        void TickBeat()
        {
            if (!broken && timer >= BreakTime)
            {
                broken = true;
                if (field.Break(out Vector3 at)) Impact(BossImpactKind.OiiaSpinBreak, at);
            }
            float y = FloatY + Mathf.Sin(timer / beatLength * Mathf.PI * 2f) * bob;
            Boss.transform.position = new Vector3(center.x, y, center.z);
            int count = ticks.Length > 0 ? Mathf.Max(1, ticks[Mathf.Min(beat, ticks.Length - 1)]) : 1;
            float step = beatLength / count;
            while (tick < count && timer >= tick * step)
            {
                if (tick > 0) Impact(BossImpactKind.OiiaSpinTick, center);
                field.Tick();
                Cue(GrandSpinCue.Tick, tick, step);
                tick++;
            }
            if (timer < beatLength) return;

            field.EndBeat(new DamageInfo(spin.beatDamage, false, false, 0f).WithReaction(HitReaction.Light), spin.hitWindow);
            Impact(BossImpactKind.OiiaSpinBeat, center);
            Cue(GrandSpinCue.BeatEnd, beat, 0f);
            if (beat + 1 < spin.zoneCount) BeginBeat(beat + 1);
            else BeginSilence();
        }

        // ---------- 安靜、砸下 ----------

        void BeginSilence()
        {
            stage = Stage.Silence;
            timer = 0f;
            field.Freeze();
            poser.Drill(0f);
            Cue(GrandSpinCue.Silence, beat, spin.silenceTime);
        }

        void TickSilence()
        {
            float u = spin.silenceTime > 0f ? Mathf.Clamp01(timer / spin.silenceTime) : 1f;
            Boss.transform.position = new Vector3(center.x, FloatY + silenceLift * (1f - (1f - u) * (1f - u)), center.z);
            if (timer < spin.silenceTime) return;
            stage = Stage.Fall;
            timer = 0f;
            start = Boss.transform.position;
            poser.Drill(drillSpeed);
            Impact(BossImpactKind.OiiaSpinDive, center);
            Cue(GrandSpinCue.Fall, 0, spin.fallTime);
        }

        void TickFall()
        {
            float u = Mathf.Clamp01(timer / spin.fallTime);
            Boss.transform.position = new Vector3(center.x, Mathf.Lerp(start.y, GroundY, u * u), center.z);
            if (u < 1f) return;
            stage = Stage.Wave;
            timer = 0f;
            landed = true;
            Vector3 look = Boss.Target != null ? Boss.Target.position - center : Vector3.zero;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) Boss.transform.rotation = Quaternion.LookRotation(look); // 還在轉，看不出來；坐倒時臉就朝著玩家
            field.Slam(CreateDamage().WithReaction(HitReaction.Launch), spin.waveTime, spin.waveWidth);
            Impact(BossImpactKind.GrandSpinLanding, center);
            Cue(GrandSpinCue.Slam, 0, spin.waveTime);
        }

        // 衝擊波掃完：直接頭暈（BossController 會先 Interrupt 這招，再進入 Stunned），像快停的陀螺晃幾圈坐倒
        public override void BeginRecovery()
        {
            SetInvulnerable(false);
            Boss.SetBodyCollision(true);
            Boss.Stun(spin.landingStunTime);
            poser.Topple();
            Impact(BossImpactKind.OiiaSpinTopple, center);
            Cue(GrandSpinCue.Topple, 0, spin.landingStunTime);
        }

        /// <summary>落地之後被打斷（落地頭暈）時，場上的圈照常淡出、符文恢復；還沒落地就被打斷才一起收掉。</summary>
        public override void Interrupt()
        {
            if (landed) End();
            else base.Interrupt();
        }

        public override void End()
        {
            SetInvulnerable(false);
            Boss.SetBodyCollision(true);
            Boss.transform.position = OnGround(Boss.transform.position);
            poser.ResetPose();
            field = null;
            if (!landed) Cue(GrandSpinCue.Aborted, 0, 0f);
        }
    }
}
