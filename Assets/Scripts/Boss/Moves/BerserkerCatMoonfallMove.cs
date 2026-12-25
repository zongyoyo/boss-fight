using System;
using System.Collections.Generic;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 墜月的後半（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」；Dec 4 使用者改了演出）：升月 → 膨脹 → 躍起砍下 → 墜落爆炸 → 落回中央。數值讀 BerserkerCatMoonfallData。
    /// 由 BerserkerCatFinisher 在三裂之後用 StartScriptedMove 出（MoveChoiceSource.Finisher）；岩板由 Finisher 交給 SetSlabs。
    /// 預兆（升月，telegraphTime 秒）：後仰擲刀，手上的刀換成刀月（BerserkerCatMoon），垂直飛到場地中央上空 moonHeight、長成月（月光固定在更高的 lightHeight）；
    /// 送 MoonRise（場地轉暗、音樂淡出）。結束時 Boss 隱入黑暗：模型藏起來，只剩兩點金色貓眼（eyes），關掉本體碰撞與鎖定。不送開頭的預兆閃光（SendsTelegraph）。
    /// 出招：
    /// 1. 膨脹（Patrol 提示）：月亮停在中央上空越長越大（直徑到場地直徑 × growDiameterRatio）、從淡色轉成血紅，紅白黑三色的風往球心吹。
    ///    膨脹的長度先取樣整個場地：從最遠的點跑到最近的影子要幾秒（跑速 = BossController.TargetRunSpeed），+ reactionTime 超過 growTime 就拉長（最多 maxGrowTime），
    ///    簡單模式再加 moonfallCountdownBonus。鈴在 1/3、2/3 各響一聲（3D 鈴鐺在月亮的位置），每聲月光亮一級。
    ///    期間 Boss 在黑暗中繞著玩家潛伏（lurkRadius）；玩家不在影子裡連續 exposureTime 秒：Boss 現身、伏低搖臀（紅光、紅色撲擊路線、方向跟著玩家）
    ///    → 停頓（鎖定、飛機耳、紅眼閃、哈氣聲）→ 飛撲（基準傷害 × damageMultiplier、反應 pounceReaction、不壓制、不可格擋）。路線上有岩板就撞上去「哚」、愣住 bonkDazeTime 秒。撲完回到黑暗。
    /// 2. 躍起（Leap 提示，第三聲鈴）：Boss 現身，leapTime 秒跳到月亮頂上，握住刀（手上的刀出現），slashDelay 秒後往下砍。
    /// 3. 墜落：dropTime 秒內月亮落到場地中央 blastHeight（約玩家跳起的高度），直徑縮到 dropDiameter、轉白、特別亮；月光（影子）留在原地不動。
    /// 4. 亮點（Judged 提示，BattleManager 放慢動作）：collapseTime 秒縮成一個亮點，停 pointHoldTime 秒。
    /// 5. 爆炸（Strike 提示）：判定一次（爆炸點到玩家胸口被任一塊岩板擋住 = 安全），白色的圓環衝擊波從中央擴散，ringTime 秒到場地邊緣。
    ///    衝擊波碰到的岩板炸碎；碰到玩家時：安全的被推到離場地邊緣 survivorEdgeMargin 的地方（不扣血、反應 survivorReaction 倒地），
    ///    不安全的受 lethalDamage（無視格擋與無敵，翻滾也閃不過）、灰飛煙滅（DamageInfo.disintegrate）。即死的判定開著時是 LethalWindow（BattleManager 用它認出「月落」）。
    /// 6. 衝擊波跑完再等 blastHoldTime 秒，Boss 從空中落回中央 fallTime 秒（強烈震動、塵土），招式結束；力竭的暈眩由 Finisher 接手。
    /// 影子的畫面與判定一致：月光是月亮中心的即時陰影聚光燈，只投岩板的影子網格（見 BerserkerCatSlab；高度換算 ShadowMapping 讓地上的影子剛好是「爆炸點 → 胸口被擋住」的範圍），
    /// 岩板邊緣再畫冷藍描邊（胸口的安全範圍）。爆炸點比胸口高一點、岩板比爆炸點高，影子一路拉到場地邊緣。
    /// 這裡的數字（特效大小、顏色、貓眼位置）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoonfallMove : BerserkerCatMove
    {
        [Header("刀月與判定")]
        [Tooltip("刀月（Awake 時脫離 Boss）")]
        [SerializeField] BerserkerCatMoon moon;
        [Tooltip("潛伏撲擊的判定（獨立的子物件：每幀擺到 Boss 前緣），attacker 指向 Boss 根物件")]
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
        [Tooltip("升月結束時月亮的直徑 (m)，之後膨脹")]
        [Min(0f)] [SerializeField] float riseDiameter = 3.2f;
        [Tooltip("縮成亮點時的直徑 (m)")]
        [Min(0.01f)] [SerializeField] float pointDiameter = 0.2f;
        [Tooltip("大爆炸（加算的球往外脹，帶點光源）")]
        [SerializeField] TimedFx blastPrefab;
        [SerializeField] [ColorUsage(true, true)] Color blastColor = new Color(4.5f, 4.2f, 4f, 1f);
        [Min(0f)] [SerializeField] float blastSize = 3.5f;
        [Tooltip("白色的圓環衝擊波（立起來的圓環，半徑 1、高 1；生成一份，招式自己縮放）")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(6f, 6f, 6.5f, 1f);
        [Tooltip("衝擊波的高度 (m)")]
        [Min(0f)] [SerializeField] float ringHeight = 2.2f;
        [Tooltip("落地、撲空的塵土")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.5f, 0.43f, 0.36f, 0.8f);
        [Min(0f)] [SerializeField] float dustSize = 2.4f;
        [Tooltip("描邊離地的高度 (m)")]
        [Min(0f)] [SerializeField] float outlineLift = 0.06f;
        [Tooltip("擲刀的後仰佔升月的比例（之後刀離手）")]
        [Range(0f, 1f)] [SerializeField] float throwShare = 0.2f;
        [Tooltip("影子網格最高到刀月高度的幾倍（比燈低一點，高過它的部分壓平；影子已經遠超出場地）")]
        [Range(0.5f, 0.99f)] [SerializeField] float shadowTopRatio = 0.92f;

        public enum Stage { Idle, Rise, Grow, Leap, Drop, Point, Blast, Fall }
        public enum PounceStage { Lurk, Wiggle, Pause, Leap, Daze, Recover }

        /// <summary>演出提示點（BerserkerCatFinisher 轉送）。</summary>
        public event Action<BerserkerCatFinisherCue, float> OnCue;

        public Stage CurrentStage { get; private set; }
        public PounceStage CurrentPounce { get; private set; }
        /// <summary>這一段已經過了幾秒。</summary>
        public float StageTime => timer;
        /// <summary>玩家連續被月光照到的秒數（膨脹中）。</summary>
        public float Exposure { get; private set; }
        /// <summary>現在玩家的胸口有沒有被岩板擋住（膨脹到爆炸）。</summary>
        public bool TargetShadowed { get; private set; }
        /// <summary>這次的膨脹時間（秒，就是躲進影子的倒數）。</summary>
        public float GrowDuration { get; private set; }
        /// <summary>這次取樣的最遠跑到影子的時間（秒）；沒有影子時是無限大。</summary>
        public float WorstRunTime { get; private set; }
        public int Bells { get; private set; }
        /// <summary>爆炸時的判定：true = 在影子裡；還沒判定是 null。</summary>
        public bool? JudgedSafe { get; private set; }
        /// <summary>即死的判定開著（BattleManager 用它認出「月落」）。</summary>
        public bool LethalWindow { get; private set; }
        /// <summary>衝擊波目前的半徑 (m)。</summary>
        public float RingRadius { get; private set; }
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
        // 衝擊波碰到玩家時，判定開著幾秒
        const float StrikeHitTime = 0.1f;
        // 衝擊波跑到場地邊緣外多遠才停 (m)
        const float RingOvershoot = 2f;
        // 躍起後在空中慢慢往下飄的速度 (m/s，視覺)
        const float HoverSink = 1.2f;

        readonly List<BerserkerCatSlab> slabs = new List<BerserkerCatSlab>();
        readonly List<bool> slabHit = new List<bool>();
        readonly List<Vector3> hullInput = new List<Vector3>();
        Vector3[] hull = new Vector3[16], hullWork = new Vector3[32];
        readonly List<Vector3> safeCells = new List<Vector3>();
        readonly List<Vector3> openCells = new List<Vector3>();
        GroundTelegraph area;
        Transform ring;
        Renderer ringRenderer;
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        float timer, pounceTimer, heartbeatTimer, lurkAngle, cooldown, strikeTimer;
        bool thrown, hidden, slashed, strikeOpen, targetHit, bonk, pounceHitOpen;
        Vector3 moonFrom, leapFrom, leapTo, fallFrom, fallTo, pounceStart, pounceDir;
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
            if (ringPrefab != null)
            {
                // 圓環的 prefab 是一次性特效：拿掉自己計時的部分，由招式控制大小與顏色
                var timed = Instantiate(ringPrefab);
                timed.name = $"{name}_Shockwave";
                timed.enabled = false;
                ring = timed.transform;
                ringRenderer = timed.GetComponentInChildren<Renderer>(true);
                Destroy(timed);
                ring.gameObject.SetActive(false);
            }
            SetEyes(false);
        }

        void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
            if (ring != null) Destroy(ring.gameObject);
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

        float FieldRadius => Boss.Arena != null ? Boss.Arena.radius : Moonfall.lurkRadius * 2f;
        Vector3 Center => OnGround(Boss.ArenaCenter);
        Vector3 MoonTop => Center + Vector3.up * Moonfall.moonHeight;
        Vector3 LightTop => Center + Vector3.up * Moonfall.lightHeight;
        /// <summary>爆炸點：場地中央、blastHeight 高。</summary>
        public Vector3 BlastPoint => Center + Vector3.up * Moonfall.blastHeight;
        float MaxDiameter => FieldRadius * 2f * Moonfall.growDiameterRatio;

        /// <summary>
        /// 岩板的影子網格的高度換算：月光從場地中央上空（高 L = lightHeight，跟月亮的位置分開）往下照，要讓地上的影子剛好是「爆炸點（高 Hb）→ 胸口（高 c）被擋住」的範圍，
        /// 每一點的高度 y 換成 L(y − c)/(Hb − c) = scale × y + offset，最高壓到 maxHeight（比燈低一點；壓平的部分投出的影子已經遠超出場地）。
        /// </summary>
        public void ShadowMapping(out float scale, out float offset, out float maxHeight)
        {
            float l = Moonfall.lightHeight, hb = Moonfall.blastHeight, c = Moonfall.chestHeight;
            maxHeight = l * shadowTopRatio;
            if (hb <= c + 0.01f)
            {
                scale = 1f;
                offset = 0f;
                return;
            }
            scale = l / (hb - c);
            offset = -l * c / (hb - c);
        }

        Vector3 Chest(Vector3 feet) => OnGround(feet) + Vector3.up * Moonfall.chestHeight;

        /// <summary>from（爆炸點）到 point 的線段被任一塊岩板擋住。</summary>
        public bool Shadowed(Vector3 from, Vector3 point)
        {
            foreach (var s in slabs)
            {
                if (s.Blocks(from, point)) return true;
            }
            return false;
        }

        /// <summary>腳底在 feet 的人在不在影子裡（爆炸點到胸口被擋住）。</summary>
        public bool ShadowedAt(Vector3 feet) => Shadowed(BlastPoint, Chest(feet));

        bool TargetInShadow()
        {
            var target = Boss.Target;
            return target != null && ShadowedAt(target.position);
        }

        // ---------- 預兆：升月 ----------

        public override void BeginTelegraph()
        {
            timer = 0f;
            thrown = slashed = strikeOpen = targetHit = hidden = false;
            LethalWindow = false;
            JudgedSafe = null;
            Exposure = 0f;
            RingRadius = 0f;
            Bells = Pounces = Bonks = 0;
            GrowDuration = Moonfall.growTime;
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
            moon.Place(Vector3.Lerp(moonFrom, MoonTop, ease), Center, FieldRadius);
            float grow = Mathf.Clamp01((u - 0.5f) * 2f);
            moon.SetDiameter(riseDiameter * grow);
            moon.SetTint(0f, 0f);
            moon.SetBrightness(grow);
        }

        void Throw()
        {
            thrown = true;
            Poser.Swing(BerserkerCatMovePose.MoonThrow, 0.16f, BerserkerCatMovePose.ThrowThrough, 0.35f);
            moonFrom = Poser.GripPosition;
            Poser.SetSwordHeld(false);
            if (moon != null)
            {
                moon.Show(moonFrom);
                moon.PinLight(true, LightTop);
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
            var m = Moonfall;
            if (moon != null)
            {
                moon.Place(MoonTop, Center, FieldRadius);
                moon.SetDiameter(riseDiameter);
                moon.SetBrightness(1f);
            }
            Hide(true);
            var target = Boss.Target;
            Vector3 fromTarget = target != null ? Flat(Boss.transform.position - target.position) : Vector3.forward;
            lurkAngle = fromTarget.sqrMagnitude > 1e-4f ? Mathf.Atan2(fromTarget.x, fromTarget.z) : 0f;
            cooldown = 0f;
            heartbeatTimer = 0f;
            Bells = 0;
            WorstRunTime = MeasureWorstRunTime();
            float speed = Boss.TargetRunSpeed;
            float needed = speed > 0f ? WorstRunTime + m.reactionTime : 0f;
            float longest = Mathf.Max(m.growTime, m.maxGrowTime);
            GrowDuration = Mathf.Clamp(Mathf.Max(m.growTime, needed), m.growTime, longest)
                           + Boss.Difficulty.moonfallCountdownBonus; // 簡單模式（T46）加在拉長之後
            if (float.IsInfinity(WorstRunTime)) Debug.LogWarning("[狂戰貓] 墜月：場地上沒有任何影子（岩板沒升起來？），膨脹用最長的時間。", this);
            SetStage(Stage.Grow);
            OnCue?.Invoke(BerserkerCatFinisherCue.Patrol, GrowDuration);
            OnCue?.Invoke(BerserkerCatFinisherCue.Countdown, GrowDuration);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            UpdateEyes();
            bool done = false;
            switch (CurrentStage)
            {
                case Stage.Grow: TickGrow(dt); break;
                case Stage.Leap: TickMoonLeap(); break;
                case Stage.Drop: TickDrop(dt); break;
                case Stage.Point: TickPoint(dt); break;
                case Stage.Blast: TickBlast(); break;
                case Stage.Fall: done = TickFall(); break;
            }
            if (CurrentStage >= Stage.Grow && CurrentStage <= Stage.Point) UpdateOutlines();
            return done;
        }

        void SetStage(Stage next)
        {
            CurrentStage = next;
            timer = 0f;
        }

        // ---------- 膨脹 ----------

        void TickGrow(float dt)
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, GrowDuration));
            if (moon != null)
            {
                moon.Place(MoonTop, Center, FieldRadius);
                moon.SetDiameter(Mathf.Lerp(riseDiameter, MaxDiameter, u));
                moon.SetTint(u, 0f);
                moon.SetWind(Mathf.Lerp(0.35f, 1f, u));
            }

            int due = Mathf.Min(2, Mathf.FloorToInt(u * 3f + 1e-4f));
            while (Bells < due) RingBell();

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
                bool timeLeft = timer + m.pounceWiggleTime + m.pouncePauseTime + m.pounceLeapTime < GrowDuration;
                if (Exposure >= m.exposureTime + Boss.Difficulty.moonlightExposureBonus && cooldown <= 0f && timeLeft && Boss.Target != null) BeginPounce();
            }
            else TickPounce(dt);

            if (timer >= GrowDuration && CurrentPounce == PounceStage.Lurk) BeginLeapToMoon();
        }

        void RingBell()
        {
            Bells++;
            if (moon != null) moon.SetBrightness(1f + Bells);
            if (Bell != null && moon != null) Bell.Ring(moon.Position);
            if (Bells < 3) OnCue?.Invoke(BerserkerCatFinisherCue.Bell, Bells);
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
            Poser.SetMovePose(BerserkerCatMovePose.PounceCrouch, 0.25f);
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
                    Poser.SetMovePose(BerserkerCatMovePose.PounceGather, 0.12f, 0f);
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
                Poser.SetMovePose(BerserkerCatMovePose.PounceSlide, 0.12f, 0.4f);
                Impact(BossImpactKind.BerserkerSlabBonk, Boss.transform.position + pounceDir * Boss.BodyRadius + Vector3.up * BonkRayHeight);
            }
            else
            {
                CurrentPounce = PounceStage.Recover;
                Poser.SetMovePose(BerserkerCatMovePose.PounceSlide, 0.12f, 0.4f);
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

        // ---------- 躍起、砍下 ----------

        // 第三聲鈴：Boss 現身，跳到月亮頂上
        void BeginLeapToMoon()
        {
            var m = Moonfall;
            RingBell();
            SetStage(Stage.Leap);
            slashed = false;
            Hide(false);
            Boss.SetBodyCollision(false);
            Boss.SetLockable(false);
            leapFrom = Boss.transform.position;
            leapTo = MoonTop + Vector3.up * (MaxDiameter * 0.5f + m.leapClearance);
            var target = Boss.Target;
            Vector3 face = target != null ? Flat(target.position - Center) : Flat(Boss.transform.forward);
            if (face.sqrMagnitude > 1e-4f) Boss.transform.rotation = Quaternion.LookRotation(face);
            Poser.Swing(BerserkerCatMovePose.JumpAir, m.leapTime * 0.7f, BerserkerCatMovePose.JumpRise, 0.4f);
            if (afterimage != null) afterimage.Capture();
            Impact(BossImpactKind.BerserkerPounce, leapFrom + Vector3.up);
            if (dustPrefab != null) TimedFx.Spawn(dustPrefab, OnGround(leapFrom) + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
            OnCue?.Invoke(BerserkerCatFinisherCue.Leap, m.leapTime + m.slashDelay + m.dropTime);
        }

        void TickMoonLeap()
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, m.leapTime));
            float side = u * u * (3f - 2f * u);
            float up = 1f - (1f - u) * (1f - u);
            Vector3 flat = Vector3.Lerp(Flat(leapFrom), Flat(leapTo), side);
            Boss.transform.position = new Vector3(flat.x, Mathf.Lerp(leapFrom.y, leapTo.y, up), flat.z);
            if (moon != null) moon.SetWind(1f);
            if (u >= 1f && !slashed)
            {
                // 握住刀月裡的刀
                slashed = true;
                if (moon != null) moon.SetSwordVisible(false);
                Poser.SetSwordHeld(null);
            }
            if (timer >= m.leapTime + m.slashDelay) Slash();
        }

        // 往下砍：月亮開始墜落，月光本來就固定在 LightTop（地上的影子不變）
        void Slash()
        {
            Poser.Swing(BerserkerCatMovePose.JumpChop, Mathf.Min(0.2f, Moonfall.dropTime), BerserkerCatMovePose.ChopThrough, 0.45f);
            Impact(BossImpactKind.BerserkerSlash, MoonTop + Vector3.up * (MaxDiameter * 0.5f));
            if (moon != null)
            {
                moonFrom = moon.Position;
                moon.SetWind(0f);
            }
            SetStage(Stage.Drop);
        }

        // ---------- 墜落、亮點 ----------

        void TickDrop(float dt)
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, m.dropTime));
            float fall = u * u; // 越落越快
            if (moon != null)
            {
                moon.Place(Vector3.Lerp(moonFrom, BlastPoint, fall), Center, FieldRadius);
                moon.SetDiameter(Mathf.Lerp(MaxDiameter, m.dropDiameter, 1f - (1f - u) * (1f - u)));
                moon.SetTint(1f, u);
            }
            Boss.transform.position += Vector3.down * (HoverSink * dt);
            TargetShadowed = TargetInShadow();
            if (u < 1f) return;
            SetStage(Stage.Point);
            OnCue?.Invoke(BerserkerCatFinisherCue.Judged, m.collapseTime + m.pointHoldTime);
        }

        void TickPoint(float dt)
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, m.collapseTime));
            if (moon != null)
            {
                moon.Place(BlastPoint, Center, FieldRadius);
                moon.SetDiameter(Mathf.Lerp(m.dropDiameter, pointDiameter, u * u));
                moon.SetTint(1f, 1f);
                moon.SetBrightness(4f + u * 2f);
            }
            Boss.transform.position += Vector3.down * (HoverSink * dt);
            TargetShadowed = TargetInShadow();
            if (timer >= m.collapseTime + m.pointHoldTime) Blast();
        }

        // ---------- 爆炸、衝擊波 ----------

        void Blast()
        {
            var m = Moonfall;
            JudgedSafe = TargetInShadow();
            SetStage(Stage.Blast);
            RingRadius = 0f;
            targetHit = false;
            slabHit.Clear();
            foreach (var s in slabs) slabHit.Add(false);
            foreach (var s in slabs) s.HideOutline();
            if (moon != null)
            {
                moon.Flash();
                moon.SetOrbVisible(false);
            }
            if (blastPrefab != null) TimedFx.Spawn(blastPrefab, BlastPoint, Quaternion.identity, blastColor, blastSize);
            if (ring != null)
            {
                ring.gameObject.SetActive(true);
                ring.SetPositionAndRotation(Center, Quaternion.identity);
                ApplyRing(0f);
            }
            Impact(BossImpactKind.BerserkerMoonfall, BlastPoint);
            OnCue?.Invoke(BerserkerCatFinisherCue.Strike, m.ringTime);
        }

        void TickBlast()
        {
            var m = Moonfall;
            float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, m.ringTime));
            RingRadius = (FieldRadius + RingOvershoot) * u;
            ApplyRing(u);

            // 衝擊波碰到的岩板炸碎（碰到靠中央的那一面）
            for (int i = 0; i < slabs.Count; i++)
            {
                var s = slabs[i];
                if (slabHit[i] || !s.InUse) continue;
                float reach = Flat(s.Center - Center).magnitude - s.Thickness * 0.5f;
                if (RingRadius < reach) continue;
                slabHit[i] = true;
                s.Explode();
                Impact(BossImpactKind.BerserkerSlabBreak, s.Center + Vector3.up);
            }

            // 碰到玩家：照爆炸那一刻的判定，安全的推到場地邊緣、不安全的灰飛煙滅
            var target = Boss.Target;
            if (!targetHit && target != null)
            {
                float r = Flat(target.position - Center).magnitude;
                if (RingRadius >= r - Boss.TargetBodyRadius) StrikeTarget(r);
            }
            if (!targetHit && u >= 1f) targetHit = true; // 玩家不在場上（例如掉進虛空）：不打

            if (strikeOpen)
            {
                strikeTimer += Time.deltaTime;
                if (strikeTimer >= StrikeHitTime) CloseStrike();
            }
            if (u >= 1f && ring != null) ring.gameObject.SetActive(false);
            if (u >= 1f && !strikeOpen && timer >= m.ringTime + m.blastHoldTime) BeginFall();
        }

        void ApplyRing(float u)
        {
            if (ring == null) return;
            float r = Mathf.Max(0.05f, RingRadius);
            ring.localScale = new Vector3(r, ringHeight * Mathf.Lerp(1f, 0.35f, u), r);
            if (ringRenderer == null) return;
            float k = u < 0.7f ? 1f : Mathf.Clamp01((1f - u) / 0.3f);
            Color c = ringColor * k;
            c.a = k;
            ringRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            ringRenderer.SetPropertyBlock(block);
        }

        void StrikeTarget(float radius)
        {
            var m = Moonfall;
            targetHit = true;
            var hitbox = moon != null ? moon.StrikeHitbox : null;
            if (hitbox == null) return;
            bool safe = JudgedSafe == true;
            var targetCollider = Boss.TargetHurtbox;
            hitbox.Filter = c => !c.transform.IsChildOf(Boss.transform) && (targetCollider == null || c == targetCollider);
            hitbox.transform.position = Center;
            hitbox.SetCylinder(new Vector3(0f, m.lightHeight * 0.5f, 0f), FieldRadius + RingOvershoot + 2f, m.lightHeight);
            DamageInfo info;
            if (safe)
            {
                // 躲在岩板後面：被衝擊波推到場地邊緣（不扣血、倒地）
                float edge = FieldRadius - Boss.TargetBodyRadius - m.survivorEdgeMargin;
                float push = Mathf.Max(0.3f, edge - radius);
                info = new DamageInfo(0f, false, false, 0f, BlastPoint, Boss.gameObject,
                                      ignoreInvulnerability: true, ignoreDefense: true,
                                      pushDistance: push, pushDuration: m.survivorPushTime, reaction: m.survivorReaction);
            }
            else
            {
                info = new DamageInfo(m.lethalDamage, false, false, 0f, BlastPoint, Boss.gameObject,
                                      ignoreInvulnerability: true, ignoreDefense: true).WithDisintegrate(true);
                LethalWindow = true;
            }
            hitbox.Activate(info);
            strikeOpen = true;
            strikeTimer = 0f;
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
            Boss.SetLockable(true);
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
            if (ring != null) ring.gameObject.SetActive(false);
            if (moon != null) moon.Hide();
            foreach (var s in slabs) s.HideOutline();
            Hide(false);
            if (CurrentStage != Stage.Fall || Boss.transform.position.y > GroundY + 0.01f)
                Boss.transform.position = OnGround(Boss.ClampToArena(Boss.transform.position));
            Boss.SetBodyCollision(true);
            Boss.SetLockable(true);
            Poser.SetSwordHeld(null);
            Poser.SetHipWiggle(false);
            Poser.SetEarsFlat(false);
            Poser.ClearMovePose();
            Poser.ResetPose();
            CurrentStage = Stage.Idle;
            CurrentPounce = PounceStage.Lurk;
        }

        // 取樣整個場地：從每個月光照到的點跑到最近的影子要幾秒，取最大值（玩家站不進去的岩板腳底不算）
        float MeasureWorstRunTime()
        {
            var m = Moonfall;
            safeCells.Clear();
            openCells.Clear();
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
                    if (ShadowedAt(p)) safeCells.Add(p);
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

        // 每塊岩板的胸口安全範圍（岩石胸口以上的部分從爆炸點投到胸口平面的凸包，超出場地的壓回場地邊緣）畫成冷藍描邊
        void UpdateOutlines()
        {
            var m = Moonfall;
            Vector3 mp = BlastPoint;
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
