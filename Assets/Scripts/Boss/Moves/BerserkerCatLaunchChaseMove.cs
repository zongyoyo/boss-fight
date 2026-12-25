using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 跳劈追擊（Dec 11）：上斬命中擊飛後由選擇器立刻出。數值讀 BerserkerCatLaunchChaseData。
    /// 預兆 = 起跳：從地上沿弧線追向空中滯空的玩家（每幀追著玩家，到玩家後方 backOffset、比玩家高 heightAbove），雙手把刀舉到頭後方（JumpAir），
    /// 到了在上方停 topPause；不可格擋，所以 BossController 照慣例送紅光與紅色預兆聲。沒有地面範圍（不可避，躲不掉也不用躲）。
    /// 出招：往下俯衝劈下（JumpChop）chopTime 秒、衝到比玩家高 chopEndHeight，chopHitDelay 秒後開判定（套在玩家身上的圓柱，子物件每幀擺到玩家身上，attacker 是 Boss 根物件），反應擊落；
    /// 接著 fallTime 秒落回地面：強烈震動（BerserkerJumpLand）、裂痕、煙塵、衝擊環。空中關掉本體碰撞。結束架式落地（之後照跳斬拔刀 → 右後）。
    /// 這裡的數字（特效大小、顏色）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatLaunchChaseMove : BerserkerCatMove
    {
        [Header("判定")]
        [Tooltip("攻擊判定（放在自己的子物件上，出招時每幀擺到玩家身上），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;

        [Header("特效（視覺）")]
        [Tooltip("劈下的刀光")]
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(2.6f, 0.9f, 0.6f, 1f);
        [Min(0f)] [SerializeField] float slashSize = 3.3f;
        [Tooltip("落地的裂痕")]
        [SerializeField] TimedFx crackPrefab;
        [SerializeField] [ColorUsage(true, true)] Color crackColor = new Color(0.08f, 0.06f, 0.05f, 0.9f);
        [Min(0f)] [SerializeField] float crackSize = 2.4f;
        [Tooltip("落地的煙塵")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.3f, 0.26f, 0.28f, 0.75f);
        [Min(0f)] [SerializeField] float dustSize = 2.2f;
        [Tooltip("落地的衝擊環")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(2.5f, 1.2f, 0.9f, 1f);
        [Min(0f)] [SerializeField] float ringSize = 2f;

        BerserkerCatLaunchChaseData Chase => Data as BerserkerCatLaunchChaseData;
        // 判定圓柱的中心在玩家腳底上方多高 (m)（玩家身高 1.4 的一半）
        const float TargetCenterHeight = 0.7f;
        // 空中轉向的平滑速度（視覺）
        const float TurnRate = 14f;

        float timer;
        bool hitOpen, hitDone, airborne, landed, falling;
        Vector3 start, chaseDir, chopFrom, landSpot;

        /// <summary>落回地面了（背景驗收讀）。</summary>
        public bool Landed => landed;
        /// <summary>判定開著。</summary>
        public bool HitOpen => hitOpen;

        // 「立刻」：起跳與上方停頓不套階段倍率、預兆倍率與簡單模式的加值
        public override float TelegraphTime => Data.telegraphTime + (Chase != null ? Chase.topPause : 0f);
        float LeapTime => Mathf.Max(0.01f, Data.telegraphTime);

        void Awake()
        {
            if (Chase == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatLaunchChaseData。", this);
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
            hitOpen = hitDone = false;
            landed = falling = false;
            start = Boss.transform.position;
            var target = Boss.Target;
            chaseDir = target != null ? Flat(target.position - start) : Vector3.zero;
            chaseDir = chaseDir.sqrMagnitude > 1e-4f ? chaseDir.normalized : Flat(Boss.transform.forward).normalized;
            Boss.SetBodyCollision(false);
            airborne = true;
            Poser.Swing(BerserkerCatMovePose.JumpAir, LeapTime, BerserkerCatMovePose.JumpRise, 0.4f);
        }

        // 不呼叫 base（FaceTarget）：朝向跟著追的方向
        public override void TickTelegraph(float dt)
        {
            timer += dt;
            Vector3 to = ChasePoint(Chase.heightAbove);
            if (timer < LeapTime)
            {
                float s = Mathf.Clamp01(timer / LeapTime);
                float eased = 1f - (1f - s) * (1f - s); // 起跳先快後慢，到了玩家上方剛好放慢
                Boss.transform.position = Vector3.Lerp(start, to, eased) + Vector3.up * (Chase.arcHeight * Mathf.Sin(Mathf.PI * s));
            }
            else Boss.transform.position = to; // 在玩家上方停一下舉刀
            Face(dt);
        }

        public override void BeginActive()
        {
            timer = 0f;
            chopFrom = Boss.transform.position;
            Poser.Swing(BerserkerCatMovePose.JumpChop, Chase.chopTime, BerserkerCatMovePose.ChopThrough, 0.45f);
        }

        public override bool TickActive(float dt)
        {
            var c = Chase;
            timer += dt;
            Face(dt);
            if (timer < c.chopTime)
            {
                // 往下俯衝：從玩家上方衝到 chopEndHeight（先慢後快），刀揮到玩家時開判定
                float u = Mathf.Clamp01(timer / c.chopTime);
                Boss.transform.position = Vector3.Lerp(chopFrom, ChasePoint(c.chopEndHeight), u * u);
                if (!hitDone && timer >= c.chopHitDelay) OpenHit();
                if (hitOpen) PlaceHitbox();
                return false;
            }
            if (!hitDone) OpenHit(); // 很短的俯衝也一定判定一次
            CloseHit();
            if (!falling)
            {
                falling = true;
                timer = c.chopTime;
                chopFrom = Boss.transform.position;
                landSpot = OnGround(Boss.ClampToArena(Boss.transform.position));
            }
            float v = Mathf.Clamp01((timer - c.chopTime) / c.fallTime);
            Boss.transform.position = Vector3.Lerp(chopFrom, landSpot, v * v);
            if (v < 1f) return false;
            Land();
            return true;
        }

        void OpenHit()
        {
            hitDone = true;
            var c = Chase;
            if (hitbox != null)
            {
                PlaceHitbox();
                hitbox.SetCylinder(Vector3.zero, c.hitRadius, c.hitHeight);
                var info = new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: c.reaction)
                    .WithIgnoreHitInvulnerability(c.ignoreHitInvulnerability);
                hitbox.Activate(info);
                hitOpen = true;
            }
            Vector3 hitPoint = TargetCenter();
            if (slashPrefab != null)
                TimedFx.Spawn(Poser.BladeFx(slashPrefab), hitPoint, Quaternion.LookRotation(chaseDir) * Quaternion.Euler(0f, 0f, 90f), slashColor, slashSize);
            Impact(BossImpactKind.BerserkerSlash, hitPoint);
        }

        public override void BeginRecovery() => CloseHit();

        public override void End()
        {
            CloseHit();
            if (airborne)
            {
                Boss.transform.position = OnGround(Boss.ClampToArena(Boss.transform.position));
                airborne = false;
                Boss.SetBodyCollision(true);
            }
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        void Land()
        {
            if (landed) return;
            landed = true;
            airborne = false;
            Boss.transform.position = landSpot;
            Boss.SetBodyCollision(true);
            Impact(BossImpactKind.BerserkerJumpLand, landSpot);
            Vector3 front = landSpot + chaseDir * Chase.backOffset;
            TimedFx.Spawn(crackPrefab, front + Vector3.up * 0.03f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), crackColor, crackSize);
            TimedFx.Spawn(dustPrefab, front + Vector3.up * 0.3f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            TimedFx.Spawn(ringPrefab, front + Vector3.up * 0.1f, Quaternion.identity, ringColor, ringSize);
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            hitOpen = false;
        }

        void PlaceHitbox()
        {
            if (hitbox != null) hitbox.transform.position = TargetCenter();
        }

        Vector3 TargetCenter()
        {
            var target = Boss.Target;
            Vector3 feet = target != null ? target.position : Boss.transform.position + chaseDir * Chase.backOffset;
            return feet + Vector3.up * TargetCenterHeight;
        }

        // 玩家後方（靠 Boss 這一側）backOffset、腳底比玩家高 height；不出場地、不低於地面
        Vector3 ChasePoint(float height)
        {
            var target = Boss.Target;
            Vector3 feet = target != null ? target.position : start + chaseDir * Chase.backOffset;
            Vector3 p = Boss.ClampToArena(feet - chaseDir * Chase.backOffset);
            p.y = Mathf.Max(GroundY, feet.y + height);
            return p;
        }

        void Face(float dt)
        {
            if (chaseDir.sqrMagnitude < 1e-6f) return;
            Boss.transform.rotation = Quaternion.Slerp(Boss.transform.rotation, Quaternion.LookRotation(chaseDir), 1f - Mathf.Exp(-TurnRate * dt));
        }
    }
}
