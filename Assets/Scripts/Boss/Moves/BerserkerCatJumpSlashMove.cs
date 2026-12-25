using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 跳斬（T40）：上架式啟動，不可格擋（紅）。數值讀 BerserkerCatJumpSlashData。
    /// 預兆：飛機耳、紅眼閃、哈氣聲（BerserkerHiss；BossController 照 canBlock 另外送紅光預兆與預兆音效），雙手把刀舉到頭後方起跳到 jumpHeight，
    /// 地上紅色的落點圈前 trackTime 秒跟著玩家、之後鎖住，整段由圈心往外填滿；Boss 沿弧線追到落點（落在圈心前 landOffset，刀砍在圈心），最後 chopTime 秒劈下來。
    /// 簡單模式多的預兆時間加在鎖定那一段（跟著的時間不變）。空中關掉本體碰撞。
    /// 出招（填滿那一刻）：落地、開圓柱判定 hitTime 秒（反應大），強烈震動（BerserkerJumpLand）、地上裂痕與煙塵。結束架式落地。
    /// 這裡的數字（特效大小、顏色）是純視覺參數；玩法數值都在資料。
    /// T44 墜月的三裂沿用這一招：LandingFilter 改落點（內圈、岩板彼此的距離），落地時送 OnLanded（圈心）給 BerserkerCatFinisher 掀起岩板。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatJumpSlashMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("攻擊判定，attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("落地特效（視覺）")]
        [Tooltip("地上的裂痕（約 5 秒）")]
        [SerializeField] TimedFx crackPrefab;
        [SerializeField] [ColorUsage(true, true)] Color crackColor = new Color(0.08f, 0.06f, 0.05f, 0.9f);
        [Min(0f)] [SerializeField] float crackSize = 2.6f;
        [Tooltip("煙塵（約 1.5 秒）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.3f, 0.26f, 0.28f, 0.75f);
        [Min(0f)] [SerializeField] float dustSize = 2.4f;
        [Tooltip("衝擊環")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(2.5f, 1.2f, 0.9f, 1f);
        [Min(0f)] [SerializeField] float ringSize = 2.25f;

        BerserkerCatJumpSlashData Jump => Data as BerserkerCatJumpSlashData;
        // 空中轉向跳的方向的平滑速度（視覺）
        const float TurnRate = 12f;

        GroundTelegraph area;
        float timer;
        bool hitOpen, chopping, airborne;
        Vector3 start, center, landSpot, jumpDir;

        /// <summary>改落點（T44 墜月的三裂）：輸入玩家的位置（地面高度），回傳要落的圈心；null = 照玩家的位置。</summary>
        public System.Func<Vector3, Vector3> LandingFilter { get; set; }
        /// <summary>落地、刀砍在圈心（參數是圈心，地面高度）。</summary>
        public event System.Action<Vector3> OnLanded;

        /// <summary>落點圈中心（地面高度）。</summary>
        public Vector3 Center => center;
        /// <summary>落點已經鎖定。</summary>
        public bool Locked => timer >= TrackTime;
        /// <summary>連續跳斬的第二次（T43）：從落地啟動（落地只有跳斬會進入，所以就是剛跳完再跳）。</summary>
        public bool Chained => CurrentStance == BerserkerCatStance.Landed;
        /// <summary>落點圈跟著玩家的時間：連續跳斬的第二次用 chainTrackTime，鎖定時間不變。</summary>
        public float TrackTime => Chained ? Mathf.Min(Jump.trackTime, Jump.chainTrackTime) : Jump.trackTime;
        public override float TelegraphTime => Windup(Mathf.Max(0.01f, Data.telegraphTime - (Jump.trackTime - TrackTime))) + TelegraphBonus;

        void Awake()
        {
            if (Jump == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatJumpSlashData。", this);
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
            if (hitbox != null) hitbox.OnHit += ReportHit;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= ReportHit;
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            chopping = false;
            hitOpen = false;
            start = OnGround(Boss.transform.position);
            center = TrackPoint();
            UpdateLandSpot();

            Poser.SetEarsFlat(true);
            Poser.FlashEyes();
            Poser.Swing(BerserkerCatMovePose.JumpAir, Jump.riseTime, BerserkerCatMovePose.JumpRise, 0.45f);
            Impact(BossImpactKind.BerserkerHiss, Boss.transform.position + Vector3.up * 2.5f);
            Boss.SetBodyCollision(false);
            airborne = true;
            if (area != null)
            {
                area.ShowCircle(center, Jump.areaRadius, Data.canBlock);
                area.SetFill(0f);
            }
        }

        // 不呼叫 base（FaceTarget）：朝向跟著跳的方向
        public override void TickTelegraph(float dt)
        {
            var j = Jump;
            timer += dt;
            float total = Mathf.Max(0.01f, TelegraphTime);
            if (timer < TrackTime) center = TrackPoint();
            UpdateLandSpot();

            // 水平：從起跳點沿弧線追到落點；高度：起跳 → 停在最高點 → 劈下來
            float s = Mathf.Clamp01(timer / total);
            s = s * s * (3f - 2f * s);
            Vector3 flat = Vector3.Lerp(start, landSpot, s);
            float chopStart = Mathf.Max(0f, total - j.chopTime);
            float height;
            if (timer < j.riseTime)
            {
                float u = timer / j.riseTime;
                height = j.jumpHeight * (1f - (1f - u) * (1f - u));
            }
            else if (timer < chopStart) height = j.jumpHeight;
            else
            {
                float v = Mathf.Clamp01((timer - chopStart) / Mathf.Max(0.01f, total - chopStart));
                height = j.jumpHeight * (1f - v * v);
                if (!chopping)
                {
                    chopping = true;
                    Poser.Swing(BerserkerCatMovePose.JumpChop, total - chopStart, BerserkerCatMovePose.ChopThrough, 0.45f);
                }
            }
            Boss.transform.position = flat + Vector3.up * height;
            if (jumpDir.sqrMagnitude > 1e-6f)
                Boss.transform.rotation = Quaternion.Slerp(Boss.transform.rotation, Quaternion.LookRotation(jumpDir), 1f - Mathf.Exp(-TurnRate * dt));

            if (area != null)
            {
                area.MoveCircle(center, j.areaRadius);
                area.SetFill(timer / total);
            }
        }

        public override void BeginActive()
        {
            timer = 0f;
            Land();
            var j = Jump;
            if (hitbox != null)
            {
                Vector3 mid = center + Vector3.up * (j.hitHeight * 0.5f);
                hitbox.SetCylinder(hitbox.transform.InverseTransformPoint(mid), j.areaRadius, j.hitHeight);
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: j.reaction));
                hitOpen = true;
            }
            if (area != null) area.Strike();
            Impact(BossImpactKind.BerserkerJumpLand, center);
            OnLanded?.Invoke(center);
            TimedFx.Spawn(crackPrefab, center + Vector3.up * 0.03f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), crackColor, crackSize);
            TimedFx.Spawn(dustPrefab, center + Vector3.up * 0.3f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            TimedFx.Spawn(ringPrefab, center + Vector3.up * 0.1f, Quaternion.identity, ringColor, ringSize);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            if (timer < Jump.hitTime) return false;
            CloseHit();
            return true;
        }

        public override void BeginRecovery() => CloseHit();

        public override void End()
        {
            CloseHit();
            if (airborne) Land();
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        void Land()
        {
            airborne = false;
            Boss.transform.position = landSpot;
            Boss.SetBodyCollision(true);
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen && area != null) area.Hide();
            hitOpen = false;
        }

        // 玩家的位置（地面高度、不出場地）；沒有目標時落在前方
        Vector3 TrackPoint()
        {
            var target = Boss.Target;
            Vector3 p = target != null ? target.position : Boss.transform.position + Boss.transform.forward * Jump.landOffset;
            p = OnGround(Boss.ClampToArena(p, 0f));
            return LandingFilter != null ? OnGround(LandingFilter(p)) : p;
        }

        // Boss 落在圈心前方 landOffset（沿起跳點 → 圈心的方向），刀砍在圈心
        void UpdateLandSpot()
        {
            Vector3 to = Flat(center - start);
            jumpDir = to.sqrMagnitude > 1e-4f ? to.normalized : Flat(Boss.transform.forward).normalized;
            landSpot = OnGround(Boss.ClampToArena(center - jumpDir * Jump.landOffset));
        }
    }
}
