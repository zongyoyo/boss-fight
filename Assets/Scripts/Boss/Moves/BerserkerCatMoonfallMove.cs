using System;
using System.Collections.Generic;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 墜月的後半（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：升月 → 月巡 → 墜月 → 落回中央。數值讀 BerserkerCatMoonfallData。
    /// 由 BerserkerCatFinisher 在三裂之後用 StartScriptedMove 出（MoveChoiceSource.Finisher）；岩板由 Finisher 交給 SetSlabs。
    /// 預兆（升月，telegraphTime 秒）：後仰擲刀，手上的刀換成刀月（BerserkerCatMoon），垂直飛到場地中央上空 moonHeight、在最高點長成血紅的月；
    /// 送 MoonRise（場地轉暗、音樂淡出）。結束時 Boss 隱入黑暗：模型藏起來，只剩兩點金色貓眼（eyes），關掉本體碰撞與鎖定。不送開頭的預兆閃光（SendsTelegraph）。
    /// 出招：
    /// 1. 月巡 patrolTime 秒：刀月從中央上空移到場地邊緣（patrolEnterTime），再沿邊緣上空繞 patrolSweep 度，影子跟著轉；Boss 在黑暗中繞著玩家潛伏（lurkRadius）。
    ///    玩家被月光照到（刀月中心 → 胸口的線段沒被岩板擋住）連續 exposureTime 秒：Boss 現身、伏低搖臀（紅光、紅色撲擊路線、方向跟著玩家）→ 停頓（鎖定、飛機耳、紅眼閃、哈氣聲）
    ///    → 飛撲（基準傷害 × damageMultiplier、反應 pounceReaction、不壓制、不可格擋）。路線上有岩板就撞上去「哚」、愣住 bonkDazeTime 秒。撲完回到黑暗。
    /// 2. 定位 settleTime 秒：刀月移到離玩家最遠的場地邊緣。
    /// 3. 墜月倒數：先取樣整個場地，從最遠的點跑到最近的影子要幾秒（跑速 = BossController.TargetRunSpeed），加上 reactionTime 超過 countdownTime 就拉長（最多 maxCountdownTime）。
    ///    鈴響三聲（倒數的 1/3、2/3、結尾；3D 鈴鐺在刀月的位置），每聲月亮亮一級。第三聲判定一次：刀月中心到胸口被任一塊岩板擋住 = 安全。
    ///    Boss 現身在刀月上握刀（手上的刀出現），strikeDelay 秒後血紅月牙劈下：蓋住全場的判定（BerserkerCatMoon.StrikeHitbox，Filter 只讓判定沒被擋住的目標通過），
    ///    傷害 lethalDamage、無視格擋與無敵（翻滾也閃不過）；岩板崩解。判定開著的這段是 LethalWindow（BattleManager 用它認出「月落」）。
    /// 4. 落回中央 fallTime 秒（強烈震動、塵土），刀月消失，招式結束；力竭的暈眩由 Finisher 接手。
    /// 影子的畫面與判定一致：月光是刀月中心的即時陰影聚光燈，只投岩板的影子方塊（見 BerserkerCatSlab），岩板邊緣再畫冷藍描邊（胸口的安全範圍）。
    /// 這裡的數字（特效大小、顏色、貓眼位置）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoonfallMove : BerserkerCatMove
    {
        [Header("刀月與判定")]
        [Tooltip("刀月（Awake 時脫離 Boss）")]
        [SerializeField] BerserkerCatMoon moon;
        [Tooltip("月巡撲擊的判定（獨立的子物件：每幀擺到 Boss 前緣），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox pounceHitbox;
        [Tooltip("地面範圍提示（撲擊路線，執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;
        [Tooltip("撲出時留在原地的殘影")]
        [SerializeField] BerserkerCatAfterimage afterimage;

        [Header("黑暗中的貓眼（視覺）")]
        [Tooltip("兩點金色貓眼（不在 Model 底下，藏起模型時照樣看得到）")]
        [SerializeField] Transform[] eyes = new Transform[0];
        [Tooltip("貓眼在頭的哪裡（頭的本地座標，x 取左右對稱）")]
        [SerializeField] Vector3 eyeOffset = new Vector3(0.12f, 0.06f, 0.3f);

        [Header("特效（視覺）")]
        [Tooltip("血紅月牙（劍氣的月牙放大染紅）")]
        [SerializeField] Renderer crescentPrefab;
        [SerializeField] [ColorUsage(true, true)] Color crescentColor = new Color(4f, 0.25f, 0.2f, 1f);
        [Min(0f)] [SerializeField] float crescentSize = 14f;
        [Tooltip("落地、撲空的塵土")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.5f, 0.43f, 0.36f, 0.8f);
        [Min(0f)] [SerializeField] float dustSize = 2.4f;
        [Tooltip("描邊離地的高度 (m)")]
        [Min(0f)] [SerializeField] float outlineLift = 0.06f;
        [Tooltip("擲刀的後仰佔升月的比例（之後刀離手）")]
        [Range(0f, 1f)] [SerializeField] float throwShare = 0.2f;

        public enum Stage { Idle, Rise, Patrol, Settle, Countdown, Strike, Fall }
        public enum PounceStage { Lurk, Wiggle, Pause, Leap, Daze, Recover }

        /// <summary>演出提示點（BerserkerCatFinisher 轉送）。</summary>
        public event Action<BerserkerCatFinisherCue, float> OnCue;

        public Stage CurrentStage { get; private set; }
        public PounceStage CurrentPounce { get; private set; }
        /// <summary>這一段已經過了幾秒。</summary>
        public float StageTime => timer;
        /// <summary>玩家連續被月光照到的秒數（月巡中）。</summary>
        public float Exposure { get; private set; }
        /// <summary>現在玩家的胸口有沒有被岩板擋住（月巡到墜月）。</summary>
        public bool TargetShadowed { get; private set; }
        /// <summary>這次的倒數（秒）。</summary>
        public float CountdownTime { get; private set; }
        /// <summary>這次取樣的最遠跑到影子的時間（秒）；沒有影子時是無限大。</summary>
        public float WorstRunTime { get; private set; }
        public int Bells { get; private set; }
        /// <summary>第三聲鈴的判定：true = 在影子裡；還沒判定是 null。</summary>
        public bool? JudgedSafe { get; private set; }
        /// <summary>即死的判定開著（BattleManager 用它認出「月落」）。</summary>
        public bool LethalWindow { get; private set; }
        public int Pounces { get; private set; }
        public int Bonks { get; private set; }

        BerserkerCatMoonfallData Moonfall => Data as BerserkerCatMoonfallData;
        public override bool SendsTelegraph => false;
        public override float TelegraphTime => Data.telegraphTime; // 升月不加簡單模式的預兆（它不是攻擊）
        public override float RecoveryTime => 0f;

        // 判定方塊每幀至少掃過的深度 (m)
        const float MinSweep = 0.6f;
        // 撞岩板的射線高度 (m)
        const float BonkRayHeight = 1f;

        readonly List<BerserkerCatSlab> slabs = new List<BerserkerCatSlab>();
        readonly List<Vector3> hullInput = new List<Vector3>();
        Vector3[] hull = new Vector3[16], hullWork = new Vector3[32];
        readonly List<Vector3> safeCells = new List<Vector3>();
        readonly List<Vector3> openCells = new List<Vector3>();
        GroundTelegraph area;
        Renderer crescent;
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        float timer, pounceTimer, heartbeatTimer, lurkAngle, patrolStart, patrolDir, cooldown;
        bool thrown, hidden, struck, strikeOpen, bonk, pounceHitOpen;
        Vector3 moonFrom, moonTo, fallFrom, fallTo, pounceStart, pounceDir, crescentFrom, crescentTo;
        float pounceLength, pounceTravelled;

        public void SetSlabs(IReadOnlyList<BerserkerCatSlab> value)
        {
            slabs.Clear();
            if (value == null) return;
            foreach (var s in value) if (s != null) slabs.Add(s);
        }

        void Awake()
        {
            if (Moonfall == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatMoonfallData。", this);
            block = new MaterialPropertyBlock();
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
            }
            if (crescentPrefab != null)
            {
                crescent = Instantiate(crescentPrefab);
                crescent.name = $"{name}_Crescent";
                crescent.enabled = false;
            }
            SetEyes(false);
        }

        void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
            if (crescent != null) Destroy(crescent.gameObject);
        }

        void OnEnable()
        {
            if (pounceHitbox != null) pounceHitbox.OnHit += ReportHit;
            if (moon != null && moon.StrikeHitbox != null) moon.StrikeHitbox.OnHit += ReportHit;
        }

        void OnDisable()
        {
            if (pounceHitbox != null) pounceHitbox.OnHit -= ReportHit;
            if (moon != null && moon.StrikeHitbox != null) moon.StrikeHitbox.OnHit -= ReportHit;
        }

        // ---------- 幾何 ----------

        float RimRadius => Moonfall.moonRimRadius > 0f ? Moonfall.moonRimRadius : Boss.Arena != null ? Boss.Arena.radius : Moonfall.lurkRadius;
        float FieldRadius => Boss.Arena != null ? Boss.Arena.radius : RimRadius;
        Vector3 Center => OnGround(Boss.ArenaCenter);
        Vector3 MoonAt(float angleDeg, float radius)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return Center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius + Vector3.up * Moonfall.moonHeight;
        }

        /// <summary>
        /// 岩板的影子網格的高度換算（刀月高 H、胸口高 c）：每一點的高度 y 換成 H(y − c)/(H − c) = scale × y + offset，
        /// 地上的影子才剛好是胸口的安全範圍（不管岩石什麼形狀；舊的方塊就是頂端 H(h − c)/(H − c)）。
        /// </summary>
        public void ShadowMapping(out float scale, out float offset)
        {
            float h = Moonfall.moonHeight, c = Moonfall.chestHeight;
            if (h <= c + 0.01f)
            {
                scale = 1f;
                offset = 0f;
                return;
            }
            scale = h / (h - c);
            offset = -h * c / (h - c);
        }

        Vector3 Chest(Vector3 feet) => OnGround(feet) + Vector3.up * Moonfall.chestHeight;

        /// <summary>刀月中心到 point 的線段被任一塊岩板擋住。</summary>
        public bool Shadowed(Vector3 moonPosition, Vector3 point)
        {
            foreach (var s in slabs)
            {
                if (s.Blocks(moonPosition, point)) return true;
            }
            return false;
        }

        bool TargetInShadow()
        {
            var target = Boss.Target;
            return target != null && moon != null && Shadowed(moon.Position, Chest(target.position));
        }

        // ---------- 預兆：升月 ----------

        public override void BeginTelegraph()
        {
            timer = 0f;
            thrown = struck = strikeOpen = hidden = false;
            LethalWindow = false;
            JudgedSafe = null;
            Exposure = 0f;
            Bells = Pounces = Bonks = 0;
            CountdownTime = Moonfall.countdownTime;
            WorstRunTime = 0f;
            CurrentStage = Stage.Rise;
            CurrentPounce = PounceStage.Lurk;
            Poser.SetMovePose(BerserkerCatMovePose.ThrowWindup);
            Boss.SetBodyCollision(true);
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            timer += dt;
            float total = Mathf.Max(0.01f, TelegraphTime);
            float throwAt = total * throwShare;
            if (!thrown && timer >= throwAt) Throw();
            if (!thrown || moon == null) return;
            // 刀垂直往上飛到中央上空，後半段長成月、月光亮起
            float u = Mathf.Clamp01((timer - throwAt) / Mathf.Max(0.01f, total - throwAt));
            float ease = 1f - (1f - u) * (1f - u);
            Vector3 top = MoonAt(0f, 0f);
            moon.Place(Vector3.Lerp(moonFrom, top, ease), Center, FieldRadius);
            float grow = Mathf.Clamp01((u - 0.5f) * 2f);
            moon.SetSize(grow);
            moon.SetBrightness(grow);
        }

        void Throw()
        {
            thrown = true;
            Poser.SetMovePose(BerserkerCatMovePose.ThrowRelease);
            moonFrom = Poser.GripPosition;
            Poser.SetSwordHeld(false);
            if (moon != null)
            {
                moon.Show(moonFrom);
                moon.SetSwordVisible(true);
            }
            if (Bell != null) Bell.Ring(moonFrom);
            Impact(BossImpactKind.BerserkerMoonRise, moonFrom);
            OnCue?.Invoke(BerserkerCatFinisherCue.MoonRise, Mathf.Max(0f, TelegraphTime - timer));
        }

        // ---------- 出招 ----------

        public override void BeginActive()
        {
            if (!thrown) Throw();
            if (moon != null)
            {
                moon.SetSize(1f);
                moon.SetBrightness(1f);
            }
            Hide(true);
            var target = Boss.Target;
            Vector3 away = target != null ? Flat(Center - target.position) : Flat(Boss.transform.forward);
            patrolStart = away.sqrMagnitude > 1e-4f ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : 0f;
            patrolDir = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector3 fromTarget = target != null ? Flat(Boss.transform.position - target.position) : Vector3.forward;
            lurkAngle = fromTarget.sqrMagnitude > 1e-4f ? Mathf.Atan2(fromTarget.x, fromTarget.z) : 0f;
            cooldown = 0f;
            heartbeatTimer = 0f;
            SetStage(Stage.Patrol);
            OnCue?.Invoke(BerserkerCatFinisherCue.Patrol, Moonfall.patrolTime);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            UpdateEyes();
            bool done = false;
            switch (CurrentStage)
            {
                case Stage.Patrol: TickPatrol(dt); break;
                case Stage.Settle: TickSettle(); break;
                case Stage.Countdown: TickCountdown(); break;
                case Stage.Strike: TickStrike(); break;
                case Stage.Fall: done = TickFall(); break;
            }
            if (CurrentStage == Stage.Patrol || CurrentStage == Stage.Settle || CurrentStage == Stage.Countdown) UpdateOutlines();
            return done;
        }

        void SetStage(Stage next)
        {
            CurrentStage = next;
            timer = 0f;
        }

        // ---------- 月巡 ----------

        void TickPatrol(float dt)
        {
            var m = Moonfall;
            float t = Mathf.Clamp01(timer / m.patrolTime);
            float enter = Mathf.Clamp01(timer / m.patrolEnterTime);
            enter = enter * enter * (3f - 2f * enter);
            if (moon != null) moon.Place(MoonAt(patrolStart + patrolDir * m.patrolSweep * t, RimRadius * enter), Center, FieldRadius);

            heartbeatTimer -= dt;
            if (heartbeatTimer <= 0f)
            {
                heartbeatTimer = m.heartbeatInterval;
                Impact(BossImpactKind.BerserkerHeartbeat, Boss.Target != null ? Boss.Target.position : Center);
            }

            TargetShadowed = TargetInShadow();
            if (CurrentPounce == PounceStage.Lurk)
            {
                Lurk(dt);
                cooldown = Mathf.Max(0f, cooldown - dt);
                Exposure = TargetShadowed ? 0f : Exposure + dt;
                bool timeLeft = timer + m.pounceWiggleTime + m.pouncePauseTime + m.pounceLeapTime < m.patrolTime;
                if (Exposure >= m.exposureTime + Boss.Difficulty.moonlightExposureBonus && cooldown <= 0f && timeLeft && Boss.Target != null) BeginPounce();
            }
            else TickPounce(dt);

            if (timer >= m.patrolTime && CurrentPounce == PounceStage.Lurk) BeginSettle();
        }

        // 在黑暗中繞著玩家：往潛伏距離靠、沿切線繞，不出場地
        void Lurk(float dt)
        {
            var target = Boss.Target;
            if (target == null) return;
            var m = Moonfall;
            Vector3 tp = OnGround(target.position);
            Vector3 rel = Flat(Boss.transform.position - tp);
            float r = rel.magnitude;
            if (r > 1e-3f) lurkAngle = Mathf.Atan2(rel.x, rel.z);
            lurkAngle += (m.lurkRadius > 0.1f ? m.lurkSpeed / m.lurkRadius : 0f) * dt;
            Vector3 want = tp + new Vector3(Mathf.Sin(lurkAngle), 0f, Mathf.Cos(lurkAngle)) * m.lurkRadius;
            Vector3 next = Vector3.MoveTowards(OnGround(Boss.transform.position), want, Mathf.Max(m.lurkSpeed, 0.01f) * dt);
            Boss.transform.position = OnGround(Boss.ClampToArena(next));
            Boss.FaceTarget(dt);
        }

        void BeginPounce()
        {
            var m = Moonfall;
            CurrentPounce = PounceStage.Wiggle;
            pounceTimer = 0f;
            Hide(false);
            Poser.SetMovePose(BerserkerCatMovePose.PounceCrouch);
            Poser.SetHipWiggle(true);
            AimPounce();
            Telegraph(false, m.pounceWiggleTime + m.pouncePauseTime); // 紅光與紅色預兆聲（不可格擋）
            if (area != null)
            {
                area.ShowRect(OnGround(Boss.transform.position), pounceDir, pounceLength + Boss.BodyRadius, m.pouncePathWidth, false);
                area.SetFill(0f);
            }
        }

        void AimPounce()
        {
            var m = Moonfall;
            Vector3 from = OnGround(Boss.transform.position);
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - from) : Flat(Boss.transform.forward);
            pounceDir = to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.forward;
            float want = Mathf.Min(to.magnitude, m.pounceDistance);
            pounceLength = Flat(RayToArenaEdge(from, pounceDir, want, Boss.WallMargin) - from).magnitude;
            // 路線上的岩板：撞上去就停在板前面
            bonk = false;
            Vector3 rayFrom = from + Vector3.up * BonkRayHeight;
            float reach = pounceLength + Boss.BodyRadius;
            foreach (var s in slabs)
            {
                if (!s.Standing) continue;
                var col = s.Body;
                if (col == null || !col.Raycast(new Ray(rayFrom, pounceDir), out var hit, reach)) continue;
                float stop = Mathf.Max(0f, hit.distance - Boss.BodyRadius);
                if (stop < pounceLength)
                {
                    pounceLength = stop;
                    bonk = true;
                }
            }
        }

        void TickPounce(float dt)
        {
            var m = Moonfall;
            pounceTimer += dt;
            switch (CurrentPounce)
            {
                case PounceStage.Wiggle:
                    Boss.FaceTarget(dt);
                    AimPounce();
                    MovePounceArea(pounceTimer / Mathf.Max(0.01f, m.pounceWiggleTime + m.pouncePauseTime));
                    if (pounceTimer < m.pounceWiggleTime) return;
                    // 停頓：鎖定方向、飛機耳、紅眼閃、哈氣聲
                    CurrentPounce = PounceStage.Pause;
                    pounceTimer = 0f;
                    Boss.transform.rotation = Quaternion.LookRotation(pounceDir);
                    Poser.SetHipWiggle(false);
                    Poser.SetEarsFlat(true);
                    Poser.FlashEyes();
                    Impact(BossImpactKind.BerserkerHiss, Boss.transform.position + Vector3.up * 1.5f);
                    return;
                case PounceStage.Pause:
                    MovePounceArea((m.pounceWiggleTime + pounceTimer) / Mathf.Max(0.01f, m.pounceWiggleTime + m.pouncePauseTime));
                    if (pounceTimer < m.pouncePauseTime) return;
                    BeginLeap();
                    return;
                case PounceStage.Leap:
                    TickLeap();
                    return;
                case PounceStage.Daze:
                    if (pounceTimer >= m.bonkDazeTime) EndPounce();
                    return;
                case PounceStage.Recover:
                    if (pounceTimer >= m.pounceRecovery) EndPounce();
                    return;
            }
        }

        void MovePounceArea(float fill)
        {
            if (area == null) return;
            area.MoveRect(OnGround(Boss.transform.position), pounceDir, pounceLength + Boss.BodyRadius, Moonfall.pouncePathWidth);
            area.SetFill(fill);
        }

        void BeginLeap()
        {
            var m = Moonfall;
            CurrentPounce = PounceStage.Leap;
            pounceTimer = 0f;
            pounceTravelled = 0f;
            pounceStart = OnGround(Boss.transform.position);
            Pounces++;
            if (afterimage != null) afterimage.Capture();
            Poser.Swing(BerserkerCatMovePose.PounceLeap, m.pounceLeapTime * 0.5f);
            if (area != null)
            {
                area.SetFill(1f);
                area.Strike();
            }
            if (pounceHitbox != null)
            {
                PlaceSweep(0f, Boss.BodyRadius);
                pounceHitbox.Activate(new DamageInfo(Damage, false, false, 0f, reaction: m.pounceReaction));
                pounceHitOpen = true;
            }
            Impact(BossImpactKind.BerserkerPounce, pounceStart + Vector3.up);
        }

        void TickLeap()
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(pounceTimer / m.pounceLeapTime);
            float previous = pounceTravelled;
            pounceTravelled = pounceLength * u;
            Boss.transform.position = pounceStart + pounceDir * pounceTravelled + Vector3.up * (u * (1f - u) * 2f);
            if (pounceHitbox != null)
            {
                float front = pounceTravelled + Boss.BodyRadius;
                float from = Mathf.Max(0f, Mathf.Min(previous + Boss.BodyRadius, front - MinSweep));
                PlaceSweep(from, front);
            }
            if (u < 1f) return;
            ClosePounceHit();
            if (area != null) area.Hide();
            Boss.transform.position = OnGround(Boss.transform.position);
            pounceTimer = 0f;
            if (dustPrefab != null) TimedFx.Spawn(dustPrefab, Boss.transform.position + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
            if (bonk)
            {
                // 撲上岩板：「哚」一聲愣住
                Bonks++;
                CurrentPounce = PounceStage.Daze;
                Poser.SetMovePose(BerserkerCatMovePose.PounceSlide);
                Impact(BossImpactKind.BerserkerSlabBonk, Boss.transform.position + pounceDir * Boss.BodyRadius + Vector3.up * BonkRayHeight);
            }
            else
            {
                CurrentPounce = PounceStage.Recover;
                Poser.SetMovePose(BerserkerCatMovePose.PounceSlide);
                Impact(BossImpactKind.BerserkerPounceSlide, Boss.transform.position + Vector3.up * 0.5f);
            }
        }

        void PlaceSweep(float from, float to)
        {
            var m = Moonfall;
            float length = Mathf.Max(0.01f, to - from);
            pounceHitbox.transform.SetPositionAndRotation(pounceStart + pounceDir * (from + length * 0.5f), Quaternion.LookRotation(pounceDir));
            pounceHitbox.SetBox(new Vector3(0f, m.pounceHitHeight * 0.5f, 0f), new Vector3(m.pouncePathWidth, m.pounceHitHeight, length));
        }

        // 撲完：回到黑暗、重新計算被照到的時間
        void EndPounce()
        {
            ClosePounceHit();
            if (area != null) area.Hide();
            CurrentPounce = PounceStage.Lurk;
            Exposure = 0f;
            cooldown = Moonfall.pounceCooldown;
            Poser.ClearMovePose();
            Poser.SetHipWiggle(false);
            Poser.SetEarsFlat(false);
            Hide(true);
        }

        void ClosePounceHit()
        {
            if (pounceHitOpen && pounceHitbox != null) pounceHitbox.Deactivate();
            pounceHitOpen = false;
        }

        // ---------- 定位、倒數 ----------

        void BeginSettle()
        {
            SetStage(Stage.Settle);
            moonFrom = moon != null ? moon.Position : MoonAt(patrolStart, RimRadius);
            var target = Boss.Target;
            Vector3 away = target != null ? Flat(Center - target.position) : Vector3.zero;
            float angle = away.sqrMagnitude > 0.25f ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg
                        : Mathf.Atan2(moonFrom.x - Center.x, moonFrom.z - Center.z) * Mathf.Rad2Deg;
            moonTo = MoonAt(angle, RimRadius);
        }

        void TickSettle()
        {
            float u = Mathf.Clamp01(timer / Moonfall.settleTime);
            u = u * u * (3f - 2f * u);
            if (moon != null) moon.Place(Vector3.Lerp(moonFrom, moonTo, u), Center, FieldRadius);
            TargetShadowed = TargetInShadow();
            if (timer >= Moonfall.settleTime) BeginCountdown();
        }

        void BeginCountdown()
        {
            var m = Moonfall;
            SetStage(Stage.Countdown);
            Bells = 0;
            WorstRunTime = MeasureWorstRunTime();
            float speed = Boss.TargetRunSpeed;
            float needed = speed > 0f ? WorstRunTime + m.reactionTime : 0f;
            CountdownTime = Mathf.Clamp(Mathf.Max(m.countdownTime, needed), m.countdownTime, Mathf.Max(m.countdownTime, m.maxCountdownTime))
                            + Boss.Difficulty.moonfallCountdownBonus; // 簡單模式（T46）加在拉長之後
            if (float.IsInfinity(WorstRunTime)) Debug.LogWarning("[狂戰貓] 墜月：場地上沒有任何影子（岩板沒升起來？），倒數用最長的時間。", this);
            OnCue?.Invoke(BerserkerCatFinisherCue.Countdown, CountdownTime);
        }

        // 取樣整個場地：從每個月光照到的點跑到最近的影子要幾秒，取最大值（玩家站不進去的岩板腳底不算）
        float MeasureWorstRunTime()
        {
            var m = Moonfall;
            safeCells.Clear();
            openCells.Clear();
            if (moon == null) return 0f;
            float bodyR = Boss.TargetBodyRadius;
            float walk = Mathf.Max(0f, FieldRadius - bodyR);
            float step = Mathf.Max(0.1f, m.reachGridStep);
            Vector3 c = Center;
            for (float x = -walk; x <= walk; x += step)
            {
                for (float z = -walk; z <= walk; z += step)
                {
                    if (x * x + z * z > walk * walk) continue;
                    Vector3 p = c + new Vector3(x, 0f, z);
                    bool inside = false;
                    foreach (var s in slabs)
                    {
                        if (s.Standing && s.FootprintContains(p, bodyR)) { inside = true; break; }
                    }
                    if (inside) continue;
                    if (Shadowed(moon.Position, Chest(p))) safeCells.Add(p);
                    else openCells.Add(p);
                }
            }
            if (safeCells.Count == 0) return float.PositiveInfinity;
            float worst = 0f;
            foreach (var p in openCells)
            {
                float best = float.PositiveInfinity;
                foreach (var q in safeCells)
                {
                    float dx = p.x - q.x, dz = p.z - q.z;
                    float d = dx * dx + dz * dz;
                    if (d < best) best = d;
                }
                worst = Mathf.Max(worst, best);
            }
            float speed = Boss.TargetRunSpeed;
            return speed > 0f ? Mathf.Sqrt(worst) / speed : 0f;
        }

        void TickCountdown()
        {
            TargetShadowed = TargetInShadow();
            int due = Mathf.Min(3, Mathf.FloorToInt(timer / Mathf.Max(0.01f, CountdownTime / 3f) + 1e-4f));
            while (Bells < due)
            {
                Bells++;
                if (moon != null) moon.SetBrightness(1f + Bells);
                if (Bell != null && moon != null) Bell.Ring(moon.Position);
                if (Bells < 3) OnCue?.Invoke(BerserkerCatFinisherCue.Bell, Bells);
                else Judge();
            }
        }

        // 第三聲鈴：判定一次，Boss 躍上刀月握刀
        void Judge()
        {
            JudgedSafe = TargetInShadow();
            SetStage(Stage.Strike);
            struck = false;
            Hide(false);
            if (moon != null)
            {
                Boss.transform.position = moon.Position + Vector3.down * (Poser.MovePoseGrip(BerserkerCatMovePose.JumpChop).y + 0.5f);
                moon.SetSwordVisible(false);
            }
            Poser.SetSwordHeld(null);
            Poser.SetMovePoseImmediate(BerserkerCatMovePose.JumpAir);
            foreach (var s in slabs) s.HideOutline();
            OnCue?.Invoke(BerserkerCatFinisherCue.Judged, Moonfall.strikeDelay);
        }

        // ---------- 墜月劈下 ----------

        void TickStrike()
        {
            var m = Moonfall;
            if (!struck && timer >= m.strikeDelay) Strike();
            if (strikeOpen && timer >= m.strikeDelay + m.strikeHitTime) CloseStrike();
            if (crescent != null && crescent.enabled)
            {
                float u = Mathf.Clamp01((timer - m.strikeDelay) / Mathf.Max(0.01f, m.strikeSweepTime));
                crescent.transform.position = Vector3.Lerp(crescentFrom, crescentTo, u);
                if (u >= 1f) crescent.enabled = false;
            }
            if (struck && !strikeOpen && timer >= m.strikeDelay + Mathf.Max(m.strikeHitTime, m.strikeSweepTime)) BeginFall();
        }

        void Strike()
        {
            var m = Moonfall;
            struck = true;
            Poser.Swing(BerserkerCatMovePose.JumpChop, m.strikeHitTime);
            if (moon != null)
            {
                moon.Flash();
                var hitbox = moon.StrikeHitbox;
                if (hitbox != null)
                {
                    bool safe = JudgedSafe == true;
                    var targetCollider = Boss.TargetHurtbox;
                    // 判定在第三聲鈴就決定了：只讓「那時沒被擋住」的目標通過；Boss 自己的受擊範圍不算
                    hitbox.Filter = c => !c.transform.IsChildOf(Boss.transform) && (targetCollider == null || c == targetCollider) && !safe;
                    hitbox.transform.position = Center;
                    hitbox.SetCylinder(new Vector3(0f, m.moonHeight * 0.5f, 0f), FieldRadius + 2f, m.moonHeight);
                    hitbox.Activate(new DamageInfo(m.lethalDamage, false, false, 0f, moon.Position, Boss.gameObject,
                                                   ignoreInvulnerability: true, ignoreDefense: true));
                    strikeOpen = true;
                    LethalWindow = true;
                }
            }
            Impact(BossImpactKind.BerserkerMoonfall, moon != null ? moon.Position : Center);
            foreach (var s in slabs) s.Explode(); // Dec 3 使用者決定：劈下時岩板炸碎（原本是沉回地下）
            Impact(BossImpactKind.BerserkerSlabBreak, Center);
            if (crescent != null)
            {
                crescentFrom = moon != null ? moon.Position : Center + Vector3.up * m.moonHeight;
                Vector3 across = Flat(Center - crescentFrom);
                crescentTo = Center + (across.sqrMagnitude > 1e-4f ? across.normalized : Vector3.forward) * FieldRadius + Vector3.up * 0.5f;
                Vector3 dir = crescentTo - crescentFrom;
                crescent.transform.SetPositionAndRotation(crescentFrom, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.down));
                crescent.transform.localScale = Vector3.one * crescentSize;
                crescent.GetPropertyBlock(block);
                block.SetColor(BaseColorId, crescentColor);
                crescent.SetPropertyBlock(block);
                crescent.enabled = true;
            }
            OnCue?.Invoke(BerserkerCatFinisherCue.Strike, m.strikeSweepTime);
        }

        void CloseStrike()
        {
            if (strikeOpen && moon != null && moon.StrikeHitbox != null)
            {
                moon.StrikeHitbox.Deactivate();
                moon.StrikeHitbox.Filter = null;
            }
            strikeOpen = false;
            LethalWindow = false;
        }

        // ---------- 落回中央 ----------

        void BeginFall()
        {
            SetStage(Stage.Fall);
            fallFrom = Boss.transform.position;
            Vector3 land = Center;
            var target = Boss.Target;
            if (target != null)
            {
                // 玩家站在中央時落在旁邊，不壓在玩家身上
                Vector3 off = Flat(land - target.position);
                float clear = Boss.BodyRadius + Boss.TargetBodyRadius + 0.3f;
                if (off.magnitude < clear) land = OnGround(target.position) + (off.sqrMagnitude > 1e-4f ? off.normalized : Vector3.forward) * clear;
            }
            fallTo = OnGround(Boss.ClampToArena(land));
            Poser.SetMovePose(BerserkerCatMovePose.JumpChop);
        }

        bool TickFall()
        {
            float u = Mathf.Clamp01(timer / Moonfall.fallTime);
            Vector3 flat = Vector3.Lerp(Flat(fallFrom), Flat(fallTo), u);
            float y = Mathf.Lerp(fallFrom.y, fallTo.y, u * u);
            Boss.transform.position = new Vector3(flat.x, y, flat.z);
            if (u < 1f) return false;
            Boss.transform.position = fallTo;
            Boss.SetBodyCollision(true);
            if (moon != null) moon.Hide();
            Impact(BossImpactKind.BerserkerJumpLand, fallTo);
            if (dustPrefab != null) TimedFx.Spawn(dustPrefab, fallTo + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize * 1.4f);
            return true;
        }

        // ---------- 收尾 ----------

        public override void End()
        {
            CloseStrike();
            ClosePounceHit();
            if (area != null) area.HideImmediate();
            if (crescent != null) crescent.enabled = false;
            if (moon != null) moon.Hide();
            foreach (var s in slabs) s.HideOutline();
            Hide(false);
            if (CurrentStage != Stage.Fall || Boss.transform.position.y > GroundY + 0.01f)
                Boss.transform.position = OnGround(Boss.ClampToArena(Boss.transform.position));
            Boss.SetBodyCollision(true);
            Poser.SetSwordHeld(null);
            Poser.SetHipWiggle(false);
            Poser.SetEarsFlat(false);
            Poser.ClearMovePose();
            Poser.ResetPose();
            CurrentStage = Stage.Idle;
            CurrentPounce = PounceStage.Lurk;
        }

        // Boss 隱入黑暗（只剩貓眼）／現身；藏起來時不能被鎖定、沒有本體碰撞
        void Hide(bool on)
        {
            hidden = on;
            Poser.SetHidden(on);
            SetEyes(on);
            Boss.SetBodyCollision(!on);
            Boss.SetLockable(!on);
            if (on) UpdateEyes();
        }

        void SetEyes(bool on)
        {
            foreach (var e in eyes) if (e != null) e.gameObject.SetActive(on);
        }

        void UpdateEyes()
        {
            if (!hidden || Poser.head == null) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                var o = eyeOffset;
                o.x *= i % 2 == 0 ? -1f : 1f;
                eyes[i].position = Poser.head.TransformPoint(o);
            }
        }

        // 每塊岩板的胸口安全範圍（岩石胸口以上的部分從刀月投到胸口平面的凸包）畫成冷藍描邊
        void UpdateOutlines()
        {
            if (moon == null) return;
            var m = Moonfall;
            Vector3 mp = moon.Position;
            foreach (var s in slabs)
            {
                hullInput.Clear();
                if (s.Standing) s.CollectChestShadowPoints(mp, m.chestHeight, hullInput);
                if (hullInput.Count < 3)
                {
                    s.HideOutline();
                    continue;
                }
                int n = ConvexHull(hullInput);
                if (n < 3)
                {
                    s.HideOutline();
                    continue;
                }
                float limit = FieldRadius;
                Vector3 center = Center;
                for (int i = 0; i < n; i++)
                {
                    Vector3 off = Flat(hull[i] - center);
                    if (off.magnitude > limit) off = off.normalized * limit;
                    hull[i] = center + off + Vector3.up * outlineLift;
                }
                hull[n] = hull[0];
                s.SetOutline(hull, n + 1);
            }
        }

        static readonly Comparison<Vector3> ByXZ = (a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z);

        // 水平面的凸包（Andrew's monotone chain）寫進 hull，回傳點數（逆時針，不重複第一點；hull[n] 留給封口）
        int ConvexHull(List<Vector3> pts)
        {
            pts.Sort(ByXZ);
            if (hullWork.Length < pts.Count * 2) hullWork = new Vector3[pts.Count * 2];
            var tmp = hullWork;
            int k = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                while (k >= 2 && Cross(tmp[k - 2], tmp[k - 1], pts[i]) <= 0f) k--;
                tmp[k++] = pts[i];
            }
            for (int i = pts.Count - 2, lower = k + 1; i >= 0; i--)
            {
                while (k >= lower && Cross(tmp[k - 2], tmp[k - 1], pts[i]) <= 0f) k--;
                tmp[k++] = pts[i];
            }
            int n = Mathf.Max(0, k - 1);
            if (hull.Length < n + 1) hull = new Vector3[n + 1];
            for (int i = 0; i < n; i++) hull[i] = tmp[i];
            return n;
        }

        static float Cross(Vector3 o, Vector3 a, Vector3 b) => (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x);
    }
}
