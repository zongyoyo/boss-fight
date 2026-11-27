using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 拔刃斬（T40）：丟出啟動的取刀技（玩家在刀插點 2.7 m 內），白光可擋，結束架式上。數值讀 BerserkerCatDrawSlashData。
    /// 預兆 = 四足衝到刀旁（距離 ÷ dashSpeed；已經在刀旁就省略）＋ telegraphTime 的握柄停頓。地上以刀插點為圓心的白圈從一開始就畫、由中心往外填滿。
    /// 衝刺時關掉本體碰撞（穿過玩家）；到了刀旁握柄：場上的刀藏起來、手上的刀出現（BerserkerCatPoser.SetSwordHeld），刀周圍的地面龜裂發光。
    /// 出招（填滿那一刻）：上撩 swingTime 秒，以刀插點為圓心的圓柱判定（反應地面擊飛），白色刀光、土石噴出（BerserkerUpswing）。
    /// 命中擊飛後改理毛或收刀由選擇器照 tauntIfLaunched 處理。沒有擲出的刀時（F3 指定）原地握在面前。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatDrawSlashMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("攻擊判定，attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("特效（視覺）")]
        [Tooltip("握柄時刀周圍的龜裂發光")]
        [SerializeField] TimedFx crackGlowPrefab;
        [SerializeField] [ColorUsage(true, true)] Color crackGlowColor = new Color(3f, 2.6f, 2.2f, 1f);
        [Min(0f)] [SerializeField] float crackGlowSize = 2.25f;
        [Tooltip("上撩的刀光")]
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(3f, 3f, 3f, 1f);
        [Min(0f)] [SerializeField] float slashSize = 3f;
        [Tooltip("土石")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.55f, 0.47f, 0.38f, 0.8f);
        [Min(0f)] [SerializeField] float dustSize = 1.6f;

        BerserkerCatDrawSlashData Draw => Data as BerserkerCatDrawSlashData;

        GroundTelegraph area;
        float timer, dashTime;
        bool started, dashing, gripped, hitOpen;
        Vector3 swordPoint, standPoint, facing;

        /// <summary>這次的衝刺時間（秒）；0 = 已經在刀旁。</summary>
        public float DashTime => dashTime;
        public Vector3 SwordPoint => swordPoint;

        public override float TelegraphTime =>
            (started ? dashTime : PlanDash()) + Data.telegraphTime + (Boss != null ? Boss.Difficulty.telegraphBonus : 0f);

        void Awake()
        {
            if (Draw == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatDrawSlashData。", this);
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

        // 刀插點、站的位置與衝刺時間（BossController 在 BeginTelegraph 之前先讀 TelegraphTime，所以兩邊用同一套算法）
        float PlanDash()
        {
            Vector3 boss = OnGround(Boss.transform.position);
            swordPoint = SwordPointOr(boss + Flat(Boss.transform.forward).normalized * Poser.MovePoseGrip(BerserkerCatMovePose.DrawGrip).z);
            Vector3 to = Flat(swordPoint - boss);
            facing = to.sqrMagnitude > 1e-4f ? to.normalized : Flat(Boss.transform.forward).normalized;
            standPoint = StandToGrip(swordPoint, facing, BerserkerCatMovePose.DrawGrip);
            float distance = Flat(standPoint - boss).magnitude;
            return distance < Draw.dashMinDistance ? 0f : distance / Draw.dashSpeed;
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            gripped = hitOpen = false;
            started = false;
            dashTime = PlanDash();
            started = true;
            dashing = dashTime > 0f;
            if (area != null)
            {
                area.ShowCircle(swordPoint, Draw.areaRadius, Data.canBlock);
                area.SetFill(0f);
            }
            if (dashing)
            {
                Boss.SetBodyCollision(false);
                Poser.SetAction(BerserkerCatAction.Pace);
            }
            else Grip();
        }

        public override void TickTelegraph(float dt)
        {
            timer += dt;
            if (dashing)
            {
                Vector3 pos = OnGround(Boss.transform.position);
                Vector3 to = Flat(standPoint - pos);
                float step = Draw.dashSpeed * dt;
                if (to.magnitude <= step) Grip();
                else
                {
                    Boss.transform.position = pos + to.normalized * step;
                    Boss.transform.rotation = Quaternion.LookRotation(to.normalized);
                }
            }
            if (area != null) area.SetFill(TelegraphTime > 0f ? timer / TelegraphTime : 1f);
        }

        public override void BeginActive()
        {
            if (!gripped) Grip();
            timer = 0f;
            var d = Draw;
            Poser.Swing(BerserkerCatMovePose.UpswingFollow, d.swingTime, BerserkerCatMovePose.UpswingThrough, 0.4f);
            if (hitbox != null)
            {
                Vector3 mid = swordPoint + Vector3.up * (d.hitHeight * 0.5f);
                hitbox.SetCylinder(hitbox.transform.InverseTransformPoint(mid), d.areaRadius, d.hitHeight);
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: d.reaction));
                hitOpen = true;
            }
            if (area != null) area.Strike();
            Impact(BossImpactKind.BerserkerUpswing, swordPoint + Vector3.up);
            var rot = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, 0f, 90f);
            TimedFx.Spawn(slashPrefab, swordPoint + Vector3.up * 1.4f, rot, slashColor, slashSize);
            TimedFx.Spawn(dustPrefab, swordPoint + Vector3.up * 0.3f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            TimedFx.Spawn(dustPrefab, swordPoint + facing * 1.2f + Vector3.up * 0.5f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize * 0.8f);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            if (timer < Draw.swingTime) return false;
            CloseHit();
            return true;
        }

        public override void BeginRecovery() => CloseHit();

        public override void End()
        {
            started = dashing = false;
            CloseHit();
            Boss.SetBodyCollision(true);
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.SetSwordHeld(null);
            Poser.ResetPose();
        }

        // 到了刀旁：握住刀柄，場上的刀換成手上的刀，刀周圍的地面龜裂發光
        void Grip()
        {
            dashing = false;
            gripped = true;
            Boss.transform.SetPositionAndRotation(standPoint, Quaternion.LookRotation(facing));
            Boss.SetBodyCollision(true);
            Poser.SetAction(BerserkerCatAction.None);
            if (FieldSword != null && FieldSword.OnField) FieldSword.Hide();
            Poser.SetSwordHeld(true);
            Poser.SetMovePose(BerserkerCatMovePose.DrawGrip);
            TimedFx.Spawn(crackGlowPrefab, swordPoint + Vector3.up * 0.03f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), crackGlowColor, crackGlowSize);
            Impact(BossImpactKind.BerserkerScrape, swordPoint);
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen && area != null) area.Hide();
            hitOpen = false;
        }
    }
}
