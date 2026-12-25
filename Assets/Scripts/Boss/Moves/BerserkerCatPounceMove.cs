using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 飛撲壓制（T41）：丟出啟動的空手動作，不可格擋（紅）。數值讀 BerserkerCatPounceData。
    /// 預兆：前 wiggleTime 秒伏低搖臀（SetHipWiggle），方向跟著玩家；停頓開始時鎖定方向，飛機耳、紅眼閃、哈氣聲（BerserkerHiss）。
    /// 紅光預兆與預兆音效由 BossController 照 canBlock 在預兆開始時送；地上紅色的撲擊路線（寬 pathWidth、到玩家的位置，最遠 pounceDistance）整段預兆從 Boss 往外填滿。
    /// 出招：留下殘影、沿路線極快低撲 leapTime 秒，判定是 Boss 前緣這一幀掃過的方塊（反應壓制）；空中與壓制中關掉本體碰撞。
    /// 撲中（玩家被壓住）：Boss 停在玩家後方 pinStandOff，每 rakeInterval 秒連抓一下（壓制），最後踢開（大）；玩家中途沒被壓住了就收手。後搖 pinnedRecovery。
    /// 撲空：落地往前滑 whiffSlideDistance，後搖 recoveryTime（懲罰窗口）。
    /// 連抓與踢開也是同一個 Hitbox 重新 Activate 在玩家的位置（照樣走 Hitbox → Hurtbox）。End／Interrupt 一定放開玩家（IPinnable.ReleasePin）、打開碰撞。
    /// 這裡的數字（爪痕、煙塵的大小與顏色）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatPounceMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("飛撲、連抓、踢開的判定（獨立的子物件：每幀擺到 Boss 前緣或玩家的位置），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("殘影與特效（視覺）")]
        [Tooltip("起撲時留在原地的殘影")]
        [SerializeField] BerserkerCatAfterimage afterimage;
        [Tooltip("連抓的爪痕")]
        [SerializeField] TimedFx clawPrefab;
        [SerializeField] [ColorUsage(true, true)] Color clawColor = new Color(3f, 3f, 3f, 1f);
        [Min(0f)] [SerializeField] float clawSize = 1.2f;
        [Tooltip("撲空滑行、踢開的煙塵")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.3f, 0.26f, 0.28f, 0.7f);
        [Min(0f)] [SerializeField] float dustSize = 1.4f;

        public enum Stage
        {
            /// <summary>伏低搖臀（方向跟著玩家）或停頓（鎖定）。</summary>
            Windup,
            /// <summary>飛撲中。</summary>
            Leap,
            /// <summary>飛撲到底，等最後一幀的判定結算。</summary>
            Landed,
            /// <summary>壓在玩家身上連抓、踢開。</summary>
            Pin,
            /// <summary>撲空，落地滑行。</summary>
            Whiff,
            /// <summary>收手（踢開了，或玩家已經沒被壓住）。</summary>
            Done,
        }

        BerserkerCatPounceData Pounce => Data as BerserkerCatPounceData;
        // 判定方塊每幀至少掃過的深度 (m)，不會在幀與幀之間漏掉
        const float MinSweep = 0.6f;
        // 踢腿姿勢擺過去的時間（視覺）
        const float KickSwingTime = 0.09f;
        // 踢出去停多久才踩下去（秒，視覺）
        const float KickHold = 0.12f;

        GroundTelegraph area;
        Stage stage;
        float timer;
        bool locked, hitOpen, pinPending, kicked, collisionOff;
        bool chambered; // 踢之前已經收腿
        float settleTimer;
        Vector3 start, dir;
        float distance, travelled, slideTravelled, slideTime;
        IPinnable pinned;
        int rakes;

        public Stage CurrentStage => stage;
        /// <summary>方向已經鎖定（停頓開始之後）。</summary>
        public bool Locked => locked;
        public Vector3 Direction => dir;
        /// <summary>撲的距離（中心走多遠）。</summary>
        public float Distance => distance;
        /// <summary>這次撲中了（之後是壓制）。</summary>
        public bool PinnedThisTime { get; private set; }
        /// <summary>已經連抓幾下。</summary>
        public int Rakes => rakes;

        public override float RecoveryTime => PinnedThisTime ? Chained(Recovery(Pounce.pinnedRecovery)) : base.RecoveryTime;
        public override float TelegraphTime => SplitTelegraph(Pounce.wiggleTime);
        // 懲罰窗口只有撲空的滑行（踢開後的後搖不算，T42）
        protected override bool RecoveryIsPunishWindow => !PinnedThisTime && base.RecoveryIsPunishWindow;

        void Awake()
        {
            if (Pounce == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatPounceData。", this);
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
            }
        }

        void OnDestroy()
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

        // ---------- 預兆 ----------

        public override void BeginTelegraph()
        {
            stage = Stage.Windup;
            timer = 0f;
            locked = hitOpen = pinPending = kicked = chambered = false;
            settleTimer = 0f;
            PinnedThisTime = false;
            pinned = null;
            rakes = 0;
            Poser.SetMovePose(BerserkerCatMovePose.PounceCrouch, 0.25f);
            Poser.SetHipWiggle(true);
            Aim();
            if (area != null)
            {
                area.ShowRect(OnGround(Boss.transform.position), dir, PathLength, Pounce.pathWidth, Data.canBlock);
                area.SetFill(0f);
            }
            if (Windup(Pounce.wiggleTime) <= 0f) Lock();
        }

        public override void TickTelegraph(float dt)
        {
            timer += dt;
            if (!locked)
            {
                Boss.FaceTarget(dt);
                Aim();
                if (timer >= Windup(Pounce.wiggleTime)) Lock();
            }
            if (area != null)
            {
                area.MoveRect(OnGround(Boss.transform.position), dir, PathLength, Pounce.pathWidth);
                area.SetFill(TelegraphTime > 0f ? timer / TelegraphTime : 1f);
            }
        }

        // 停頓開始：鎖定方向，飛機耳、紅眼閃、哈氣聲
        void Lock()
        {
            Aim();
            locked = true;
            Boss.transform.rotation = Quaternion.LookRotation(dir);
            Poser.SetHipWiggle(false);
            Poser.SetMovePose(BerserkerCatMovePose.PounceGather, 0.12f, 0f); // 整個身體往後縮、壓在後腿上
            Poser.SetEarsFlat(true);
            Poser.FlashEyes();
            Impact(BossImpactKind.BerserkerHiss, Boss.transform.position + Vector3.up * 1.5f);
        }

        // 撲向玩家目前的位置，最遠 pounceDistance、不出場地
        void Aim()
        {
            Vector3 from = OnGround(Boss.transform.position);
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - from) : Vector3.zero;
            dir = to.sqrMagnitude > 1e-4f ? to.normalized : Flat(Boss.transform.forward).normalized;
            float want = Mathf.Min(to.magnitude, Pounce.pounceDistance);
            distance = Flat(RayToArenaEdge(from, dir, want, Boss.WallMargin) - from).magnitude;
        }

        // 地上的路線含 Boss 的前緣（撲到底時身體前面也打得到）
        float PathLength => distance + Boss.BodyRadius;

        // ---------- 出招 ----------

        public override void BeginActive()
        {
            if (!locked) Lock();
            stage = Stage.Leap;
            timer = 0f;
            travelled = 0f;
            start = OnGround(Boss.transform.position);
            if (afterimage != null) afterimage.Capture();
            SetCollisionOff(true);
            Poser.Swing(BerserkerCatMovePose.PounceLeap, Pounce.leapTime * 0.4f);
            if (area != null)
            {
                area.SetFill(1f);
                area.Strike();
            }
            if (hitbox != null)
            {
                PlaceSweep(0f, Boss.BodyRadius);
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: HitReaction.Pin));
                hitOpen = true;
            }
            Impact(BossImpactKind.BerserkerPounce, start + Vector3.up * 1f);
        }

        public override bool TickActive(float dt)
        {
            if (pinPending && (stage == Stage.Leap || stage == Stage.Landed)) BeginPin();
            switch (stage)
            {
                case Stage.Leap: TickLeap(dt); return false;
                case Stage.Landed:
                    // 最後一幀的判定已經結算過，還沒撲中就是撲空
                    BeginWhiff();
                    return true;
                case Stage.Pin: return TickPin(dt);
                default: return true;
            }
        }

        void TickLeap(float dt)
        {
            var p = Pounce;
            timer += dt;
            float u = Mathf.Clamp01(timer / p.leapTime);
            float previous = travelled;
            travelled = distance * u;
            Boss.transform.position = start + dir * travelled + Vector3.up * (4f * p.leapArcHeight * u * (1f - u));
            // 判定：Boss 前緣這一幀掃過的一段
            if (hitbox != null)
            {
                float front = travelled + Boss.BodyRadius;
                float from = Mathf.Max(0f, Mathf.Min(previous + Boss.BodyRadius, front - MinSweep));
                PlaceSweep(from, front);
            }
            if (u >= 1f) stage = Stage.Landed;
        }

        void PlaceSweep(float from, float to)
        {
            var p = Pounce;
            float length = Mathf.Max(0.01f, to - from);
            hitbox.transform.SetPositionAndRotation(start + dir * (from + length * 0.5f), Quaternion.LookRotation(dir));
            hitbox.SetBox(new Vector3(0f, p.hitHeight * 0.5f, 0f), new Vector3(p.pathWidth, p.hitHeight, length));
        }

        // ---------- 壓制 ----------

        void HandleHit(HitReport report)
        {
            ReportHit(report);
            if (stage != Stage.Leap && stage != Stage.Landed) return;
            if (report.result != DamageResult.Hit && report.result != DamageResult.GuardBroken) return;
            var pinnable = report.hurtbox != null ? report.hurtbox.Pinnable : null;
            if (pinnable == null || !pinnable.IsPinned) return;
            pinned = pinnable;
            pinPending = true;
        }

        void BeginPin()
        {
            pinPending = false;
            PinnedThisTime = true;
            stage = Stage.Pin;
            timer = 0f;
            CloseHit();
            if (area != null) area.Hide();
            // 壓在玩家身上：Boss 中心在玩家後方 pinStandOff（沿撲的方向）
            Vector3 targetPos = Boss.Target != null ? OnGround(Boss.Target.position) : OnGround(Boss.transform.position) + dir * Pounce.pinStandOff;
            Boss.transform.SetPositionAndRotation(OnGround(Boss.ClampToArena(targetPos - dir * Pounce.pinStandOff)), Quaternion.LookRotation(dir));
            Poser.SetMovePose(BerserkerCatMovePose.PinRakeRight, 0.12f, 0f);
        }

        bool TickPin(float dt)
        {
            var p = Pounce;
            if (kicked) return true; // 踢開那一下已經在上一幀結算
            timer += dt;
            if (pinned == null || !pinned.IsPinned) return true;
            if (rakes < p.rakeCount)
            {
                if (timer < (rakes + 1) * p.rakeInterval) return false;
                rakes++;
                Strike(p.rakeMultiplier, HitReaction.Pin);
                Poser.Swing(rakes % 2 == 1 ? BerserkerCatMovePose.PinRakeLeft : BerserkerCatMovePose.PinRakeRight, p.rakeInterval * 0.4f);
                SpawnClaw();
                Impact(BossImpactKind.BerserkerClaw, PinnedPosition + Vector3.up * 0.4f);
                return false;
            }
            float kickAt = p.rakeCount * p.rakeInterval + p.kickDelay;
            if (!chambered && timer >= kickAt - 0.17f)
            {
                chambered = true;
                Poser.SetMovePose(BerserkerCatMovePose.KickChamber, 0.13f, 0f); // 收腿
            }
            if (timer < kickAt) return false;
            Strike(p.kickMultiplier, p.kickReaction);
            kicked = true;
            Poser.Swing(BerserkerCatMovePose.PinKick, KickSwingTime);
            TimedFx.Spawn(dustPrefab, PinnedPosition + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
            Impact(BossImpactKind.BerserkerKick, PinnedPosition + Vector3.up * 0.5f);
            return false;
        }

        Vector3 PinnedPosition => Boss.Target != null ? OnGround(Boss.Target.position) : OnGround(Boss.transform.position) + dir * Pounce.pinStandOff;

        // 連抓、踢開：在玩家的位置重新開一次判定（壓制的攻擊不吃受擊後無敵）
        void Strike(float multiplier, HitReaction reaction)
        {
            if (hitbox == null) return;
            CloseHit();
            var p = Pounce;
            float damage = BaseDamage * multiplier;
            hitbox.transform.SetPositionAndRotation(PinnedPosition, Quaternion.LookRotation(dir));
            hitbox.SetCylinder(new Vector3(0f, p.hitHeight * 0.5f, 0f), p.pathWidth * 0.5f, p.hitHeight);
            hitbox.Activate(new DamageInfo(damage, false, false, 0f, reaction: reaction));
            hitOpen = true;
        }

        void SpawnClaw()
        {
            if (clawPrefab == null) return;
            var rot = Quaternion.LookRotation(Vector3.down, dir) * Quaternion.Euler(0f, 0f, rakes % 2 == 1 ? 0f : 90f);
            TimedFx.Spawn(clawPrefab, PinnedPosition + Vector3.up * 0.35f, rot, clawColor, clawSize);
        }

        // ---------- 撲空、收尾 ----------

        void BeginWhiff()
        {
            stage = Stage.Whiff;
            CloseHit();
            if (area != null) area.Hide();
            Boss.transform.position = OnGround(Boss.transform.position);
            slideTravelled = slideTime = 0f;
            Poser.SetMovePose(BerserkerCatMovePose.PounceSlide, 0.12f, 0.4f);
            TimedFx.Spawn(dustPrefab, Boss.transform.position + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
            Impact(BossImpactKind.BerserkerPounceSlide, Boss.transform.position + Vector3.up * 0.5f);
        }

        public override void BeginRecovery()
        {
            CloseHit();
            if (stage != Stage.Pin) return;
            stage = Stage.Done;
            settleTimer = KickHold;
        }

        // 撲空：在後搖裡先快後慢往前滑，不出場地
        public override void TickRecovery(float dt)
        {
            if (settleTimer > 0f)
            {
                settleTimer -= dt;
                if (settleTimer <= 0f && kicked) Poser.SetMovePose(BerserkerCatMovePose.KickSettle, 0.18f, 0f); // 踢完踩下去
            }
            if (stage != Stage.Whiff) return;
            slideTime += dt;
            float t = Mathf.Clamp01(slideTime / Mathf.Max(0.01f, RecoveryTime));
            float slid = Pounce.whiffSlideDistance * (1f - (1f - t) * (1f - t));
            float step = slid - slideTravelled;
            slideTravelled = slid;
            if (step > 0f) Boss.transform.position = OnGround(Boss.ClampToArena(Boss.transform.position + dir * step));
        }

        public override void End()
        {
            CloseHit();
            if (pinned != null && pinned.IsPinned) pinned.ReleasePin();
            pinned = null;
            pinPending = false;
            SetCollisionOff(false);
            Boss.transform.position = OnGround(Boss.transform.position);
            if (area != null) area.HideImmediate();
            stage = Stage.Done;
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            hitOpen = false;
        }

        void SetCollisionOff(bool off)
        {
            if (collisionOff == off) return;
            collisionOff = off;
            Boss.SetBodyCollision(!off);
        }
    }
}
