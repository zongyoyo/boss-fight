using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂戰貓的一刀（T39）：反手斬直接用這個類別，斜砍、上斬、水平斬是子類別。數值讀 BerserkerCatSwordData。
    /// 預兆：擺出蓄力姿勢（Poser.SetMovePose）並轉向玩家，地上以 Boss 為圓心的扇形（整圈時是圓）從中心往外填滿；
    /// 預兆閃光與預兆音效由 BossController 依 canBlock 送（白光可擋）。預兆結束時鎖定方向。
    /// 出招：Poser.Swing 揮刀、開判定 swingTime 秒（扇形柱，判定窗＝填滿那一刻起），同時往前踏（踏到玩家身前就停、不出場地；地上的範圍在預兆時就畫在預計的落點），
    /// 放刀光（TimedFx）並送 Impact（打擊回饋的音效與震動）。傷害 = 基準傷害 × 倍率，受擊反應等級照資料。
    /// 後搖：判定關掉、範圍淡出，踏步走完剩下的部分。End／Interrupt 收掉判定、範圍與招式姿勢。
    /// 這裡的數字（刀光大小、火花顏色）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatSwordMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("攻擊判定，attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("姿勢")]
        [Tooltip("預兆的蓄力姿勢")]
        [SerializeField] protected BerserkerCatMovePose windupPose = BerserkerCatMovePose.BackhandWindup;
        [Tooltip("揮完的姿勢")]
        [SerializeField] protected BerserkerCatMovePose followPose = BerserkerCatMovePose.BackhandFollow;

        [Header("刀光（視覺）")]
        [SerializeField] protected TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] protected Color slashColor = new Color(3f, 3f, 3f, 1f);
        [Tooltip("刀光中心離地高度 (m)")]
        [SerializeField] protected float slashHeight = 1.6f;
        [Tooltip("刀光大小（倍率，乘在 prefab 上）")]
        [Min(0f)] [SerializeField] protected float slashSize = 3f;
        [Tooltip("刀光沿前方的傾斜（度，繞前方軸）：正 = 從左上往右下")]
        [SerializeField] protected float slashTilt = -35f;

        [Header("火花與塵土（視覺）")]
        [SerializeField] protected TimedFx sparkPrefab;
        [SerializeField] [ColorUsage(true, true)] protected Color sparkColor = new Color(3.2f, 1.15f, 0.25f, 1f);
        [Min(0f)] [SerializeField] protected float sparkSize = 1f;
        [SerializeField] protected TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] protected Color dustColor = new Color(0.3f, 0.26f, 0.28f, 1f);
        [Min(0f)] [SerializeField] protected float dustSize = 1.6f;

        /// <summary>預兆的這個比例時蓄力姿勢擺好，剩下的時間慢慢再繃緊。</summary>
        const float WindupShare = 0.6f;

        protected BerserkerCatSwordData Sword => Data as BerserkerCatSwordData;
        protected GroundTelegraph Area => area;
        protected float Timer => timer;
        /// <summary>揮刀的攻擊方向（預兆結束時鎖定）。</summary>
        protected Vector3 StrikeDirection => lungeDir;

        GroundTelegraph area;
        float timer;
        bool hitOpen, areaShown;
        // 這一刀的踏步：方向、總距離（0 = 沒在踏）、時間、經過時間、已走距離；預兆時算好的預計距離（地上的範圍畫在那裡）
        Vector3 lungeDir;
        float lungeTotal, lungeDuration, lungeTime, lungeTravelled, plannedLunge;

        protected virtual void Awake()
        {
            if (Sword == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatSwordData。", this);
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
            }
        }

        protected virtual void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.OnHit += HandleHit;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= HandleHit;
        }

        // ---------- 可以覆寫的部分 ----------

        /// <summary>這一刀往前踏多遠 (m)（斜砍的突進版改這裡）。</summary>
        protected virtual float LungeDistance => Sword.lungeDistance;
        protected virtual float LungeTime => Sword.lungeDuration;
        /// <summary>預兆的這一刻還會轉向玩家（拖刀衝斬煞住之後鎖住方向）。</summary>
        protected virtual bool TracksTarget => true;
        /// <summary>地上的範圍從 BeginTelegraph 起幾秒填滿（瞬身背斬現身之後才開始畫）。</summary>
        protected virtual float FillTime => TelegraphTime;
        /// <summary>判定持續的時間（秒）；水平斬轉 2 圈時加長（T43）。</summary>
        protected virtual float SwingDuration => Sword.swingTime;
        /// <summary>揮刀那一刻送的衝擊。</summary>
        protected virtual BossImpactKind SwingImpact => BossImpactKind.BerserkerSlash;

        /// <summary>預兆開始：擺蓄力姿勢、豎尾巴。子類別加自己的提示（反光、刮地）。</summary>
        protected virtual void OnTelegraphStart()
        {
            Poser.SetMovePose(windupPose, TelegraphTime * WindupShare);
            if (Sword.bristleTail) Poser.SetTail(BerserkerCatTail.Bristle);
        }

        /// <summary>預兆中每幀（轉向之後）。</summary>
        protected virtual void OnTelegraphTick(float dt) { }

        /// <summary>揮刀的姿勢（這個類別直接用的是反手斬）。</summary>
        protected virtual void StartSwing() => Poser.Swing(followPose, SwingDuration, BerserkerCatMovePose.BackhandThrough, 0.45f);

        /// <summary>出招中每幀（判定與踏步之外）。</summary>
        protected virtual void OnActiveTick(float dt) { }

        /// <summary>這一刀的判定結束、進入後搖（刀砍進地面的裂痕）。</summary>
        protected virtual void OnSwingEnd() { }

        /// <summary>這一刀送出的攻擊。</summary>
        protected virtual DamageInfo BuildDamage() =>
            new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: Sword.reaction, blockPushDistance: Sword.blockPushDistance);

        /// <summary>刀光。</summary>
        protected virtual void SpawnSlashFx(Vector3 origin, Vector3 forward)
        {
            if (slashPrefab == null) return;
            var rot = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, slashTilt);
            TimedFx.Spawn(Poser.BladeFx(slashPrefab), origin + forward * (Sword.reach * 0.35f) + Vector3.up * slashHeight, rot, slashColor, slashSize);
        }

        /// <summary>打到一個目標並結算完（ReportHit 之後）。</summary>
        protected virtual void OnHitReported(in HitReport report) { }

        /// <summary>地上的範圍：扇形（張角 360 時是圓）。</summary>
        protected virtual void ShowArea(Vector3 groundCenter, Vector3 forward)
        {
            if (area == null) return;
            if (Sword.lineWidth > 0f) area.ShowRect(groundCenter, forward, Sword.reach, Sword.lineWidth, Data.canBlock);
            else if (Sword.arcAngle >= 360f) area.ShowCircle(groundCenter, Sword.reach, Data.canBlock);
            else area.ShowSector(groundCenter, forward, Sword.reach, Sword.arcAngle, area.ColorFor(Data.canBlock));
            areaShown = true;
        }

        protected virtual void MoveArea(Vector3 groundCenter, Vector3 forward)
        {
            if (area == null || !areaShown) return;
            if (Sword.lineWidth > 0f) area.MoveRect(groundCenter, forward, Sword.reach, Sword.lineWidth);
            else if (Sword.arcAngle >= 360f) area.MoveCircle(groundCenter, Sword.reach);
            else area.MoveSector(groundCenter, forward, Sword.reach, Sword.arcAngle);
        }

        // ---------- 流程 ----------

        /// <summary>這一刀把玩家打飛了（直接命中或破防）。</summary>
        protected bool LaunchedTarget { get; private set; }

        // 命中擊飛而且資料接了追擊（上斬 → 跳劈追擊，Dec 11）：不留後搖，立刻交給選擇器出追擊
        public override float RecoveryTime => LaunchedTarget && CatData != null && CatData.followUpIfLaunched != null ? 0f : base.RecoveryTime;

        public override void BeginTelegraph()
        {
            timer = 0f;
            LaunchedTarget = false;
            lungeTotal = 0f;
            hitOpen = false;
            OnTelegraphStart();
            lungeDir = Flat(Boss.transform.forward).normalized;
            plannedLunge = Mathf.Min(LungeDistance, RoomToTarget(lungeDir));
            ShowArea(AreaCenter(plannedLunge), lungeDir);
        }

        public override void TickTelegraph(float dt)
        {
            if (TracksTarget) base.TickTelegraph(dt);
            timer += dt;
            lungeDir = Flat(Boss.transform.forward).normalized;
            plannedLunge = Mathf.Min(LungeDistance, RoomToTarget(lungeDir));
            MoveArea(AreaCenter(plannedLunge), lungeDir);
            if (area != null) area.SetFill(FillTime > 0f ? timer / FillTime : 1f);
            OnTelegraphTick(dt);
        }

        public override void BeginActive()
        {
            timer = 0f;
            lungeDir = Flat(Boss.transform.forward).normalized;
            StartSwing();

            var s = Sword;
            if (hitbox != null)
            {
                if (s.lineWidth > 0f) hitbox.SetBox(new Vector3(0f, s.hitHeight * 0.5f, s.reach * 0.5f), new Vector3(s.lineWidth, s.hitHeight, s.reach));
                else hitbox.SetSector(new Vector3(0f, s.hitHeight * 0.5f, 0f), s.reach, s.hitHeight, s.arcAngle);
                hitbox.Activate(BuildDamage());
                hitOpen = true;
            }
            if (area != null) area.Strike();

            lungeTotal = LungeDistance;
            lungeDuration = LungeTime;
            lungeTime = lungeTravelled = 0f;

            Vector3 origin = OnGround(Boss.transform.position);
            SpawnSlashFx(origin, lungeDir);
            Impact(SwingImpact, origin + lungeDir * (s.reach * 0.5f) + Vector3.up * slashHeight);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            LungeStep(dt);
            OnActiveTick(dt);
            if (timer < SwingDuration) return false;
            CloseHit();
            return true;
        }

        public override void BeginRecovery()
        {
            CloseHit();
            OnSwingEnd();
        }

        public override void TickRecovery(float dt) => LungeStep(dt);

        public override void End()
        {
            lungeTotal = 0f;
            CloseHit();
            if (area != null) area.HideImmediate();
            areaShown = false;
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen && area != null) area.Hide();
            hitOpen = false;
            areaShown = false;
        }

        void HandleHit(HitReport report)
        {
            if (report.result == DamageResult.Hit || report.result == DamageResult.GuardBroken) LaunchedTarget = true;
            ReportHit(report);
            OnHitReported(report);
        }

        Vector3 AreaCenter(float forwardOffset) => OnGround(Boss.transform.position) + lungeDir * forwardOffset;

        // ---------- 踏步 ----------

        // 依踏步曲線往前滑這一幀的量，踏到玩家身前就停；不出場地。地上的範圍跟著 Boss 走
        void LungeStep(float dt)
        {
            if (lungeTotal <= 0f) return;
            lungeTime += dt;
            float t = Mathf.Clamp01(lungeTime / lungeDuration);
            float travelled = lungeTotal * (1f - (1f - t) * (1f - t));
            float step = Mathf.Min(travelled - lungeTravelled, RoomToTarget(lungeDir));
            lungeTravelled = travelled;
            if (t >= 1f) lungeTotal = 0f;
            if (step <= 0f) return;
            Boss.transform.position = Boss.ClampToArena(Boss.transform.position + lungeDir * step); // 地上的範圍留在預兆時算好的落點
        }

        /// <summary>沿 dir 還能走多遠才碰到玩家（Boss 身體半徑 + 玩家身體半徑 + lungeStopGap）；玩家不在前進路線上時不限制。</summary>
        protected float RoomToTarget(Vector3 dir) => RoomToTarget(dir, Sword.lungeStopGap);

        // ---------- 視覺工具 ----------

        /// <summary>在刀尖噴一次火花（刮地）。</summary>
        protected void SparkAtTip()
        {
            if (sparkPrefab == null) return;
            Vector3 tip = Poser.SwordTip;
            tip.y = Mathf.Max(GroundY + 0.05f, tip.y);
            TimedFx.Spawn(sparkPrefab, tip, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), sparkColor, sparkSize);
        }

        /// <summary>在位置揚起一團塵土。</summary>
        protected void DustAt(Vector3 position, float sizeScale = 1f)
        {
            TimedFx.Spawn(dustPrefab, OnGround(position) + Vector3.up * 0.1f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize * sizeScale);
        }
    }
}
