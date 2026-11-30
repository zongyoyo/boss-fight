using System;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 擲刃丟到場上的重刃刀（T40，`docs/boss-berserker-cat.md`「7. 擲刃」）：Boss prefab 的子物件，Awake 時脫離 Boss（留在場上，不跟著 Boss 走）。
    /// 狀態：收著（藏起來）→ 飛行（Throw：直線、邊轉邊飛、白色圓盤殘影、判定沿路線掃過、每隔 bellFlightInterval 在刀的位置響鈴）
    /// → 被格擋時彈開（Deflect：短弧線飛到新的插點，不再有判定）→ 插在地上（OnStuck）→ 取刀技握柄時 Hide。
    /// 暈眩、轉階段時由 BerserkerCatMoveSelector 呼叫 Recall（刀回到手上，佔位）。
    /// 判定用同物件的 Hitbox（attacker = Boss 根物件：格擋方向與擊退都以 Boss 為來源，跟其他 Hazard 一樣），結果用 OnHit 交給擲刃招式回報。
    /// 回旋擲刃（T43，Boomerang）：去程沿弧線穿過玩家的位置飛到折返點，回程飛回 Boss 手上（每幀追著手），去程與回程各開一次判定；
    /// 這時判定的攻擊方換成刀自己（格擋方向與擊退以刀的位置為來源：從背後飛回來要轉身才擋得到），並排除 Boss 自己的受擊範圍。被格擋照樣飛完。
    /// 回旋中不算「刀不在手上」（AwayFromHand 是 false：不進入丟出、失衡不乘 1.2）。
    /// 這裡的數字（轉速、插地的高度與傾角、彈開的弧高）是純視覺參數；飛行速度、判定大小、傷害由擲刃招式交過來。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatFieldSword : MonoBehaviour
    {
        public enum State { Hidden, Flying, Deflected, Stuck, Boomerang, Reflected }

        [Tooltip("刀的外觀的轉軸（飛行時旋轉、插地時決定刀身方向）")]
        [SerializeField] Transform model;
        [Tooltip("重刃刀模型的複本（model 的子物件；握點在原點，+Y 是刀尖）")]
        [SerializeField] Transform blade;
        [Tooltip("飛行時的白色圓盤殘影（可留空）")]
        [SerializeField] Renderer disc;
        [Tooltip("柄尾的鈴鐺（飛行時在這裡響）")]
        [SerializeField] Transform bell;
        [Tooltip("飛行的判定")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("鈴鐺（飛行時標示刀的位置）")]
        [SerializeField] BerserkerCatBell bellSound;
        [Tooltip("狂戰貓的整體數值（飛行鈴響的間隔）")]
        [SerializeField] BerserkerCatData data;

        [Header("外觀（視覺）")]
        [Tooltip("飛行時繞刀身的哪裡轉（從握點沿刀身的距離，m）")]
        [SerializeField] float spinCenter = 1.1f;
        [Tooltip("飛行時每秒轉幾度（繞世界上方）")]
        [SerializeField] float spinSpeed = 1080f;
        [Tooltip("插在地上時握點離地的高度 (m)；跟 BerserkerCatPoser 的握柄姿勢一樣高")]
        [SerializeField] float stuckHeight = 1.2f;
        [Tooltip("插在地上時刀身往飛行方向傾斜（度）")]
        [SerializeField] float stuckTilt = 12f;
        [Tooltip("被彈開時的弧高 (m)")]
        [SerializeField] float deflectArc = 1.5f;
        [Tooltip("被彈開飛多久（秒）")]
        [SerializeField] float deflectTime = 0.35f;
        [SerializeField] [ColorUsage(true, true)] Color discColor = new Color(2.2f, 2.2f, 2.4f, 0.6f);
        [Tooltip("回旋擲刃（T43）的圓盤殘影顏色（帶紅色火星的白）")]
        [SerializeField] [ColorUsage(true, true)] Color boomerangDiscColor = new Color(2.6f, 1.6f, 1.4f, 0.65f);

        /// <summary>刀打到東西並結算完（擲刃招式轉成 ReportHit）。</summary>
        public event Action<HitReport> OnHit;
        /// <summary>刀插進地面（或牆邊）：插點（地面高度）。</summary>
        public event Action<Vector3> OnStuck;
        /// <summary>回旋擲刃到折返點、回程的判定重新打開（T43）。</summary>
        public event Action OnTurn;
        /// <summary>回旋擲刃飛回手上（T43）。</summary>
        public event Action OnCaught;
        /// <summary>被盾反飛回的刀打中 Boss（試玩回饋 1）；之後刀回到手上。</summary>
        public event Action<HitReport> OnReflectHit;

        public State Current { get; private set; } = State.Hidden;
        /// <summary>刀插在哪裡（地面高度）；Current 是 Stuck 時才有意義。</summary>
        public Vector3 StuckPoint { get; private set; }
        public bool OnField => Current != State.Hidden;
        /// <summary>刀離開手上、Boss 空手（擲刃飛出到取刀前）；回旋擲刃不算（T43）。</summary>
        public bool AwayFromHand => Current == State.Flying || Current == State.Deflected || Current == State.Stuck;
        /// <summary>被盾反、正飛回 Boss 身上（試玩回饋 1）。</summary>
        public bool Reflecting => Current == State.Reflected;
        /// <summary>回旋擲刃已經在回程（T43）。</summary>
        public bool Returning => Current == State.Boomerang && returning;
        /// <summary>回旋擲刃還要飛多久才到折返點（秒，T43）；已經在回程是 0。</summary>
        public float TimeToTurn => Current == State.Boomerang && !returning ? Mathf.Max(0f, boomOut - boomTimer) : 0f;

        Vector3 from, to, dir, lastPos;
        float speed, travel, distance, groundY, hitRadius, hitHeight, deflectTimer, ringTimer, spin;
        Vector3 deflectFrom;
        // 回旋擲刃（T43）：起點、控制點、折返點、回程往哪邊彎、去程與回程的時間、手的位置、這一下的攻擊
        Vector3 boomStart, boomControl, boomApex, boomSide;
        float boomOut, boomBack, boomTimer, boomHeight, boomReturnCurve;
        bool returning;
        Func<Vector3> boomHand;
        DamageInfo boomDamage;
        // 被盾反飛回（試玩回饋 1）：起點、飛回的目標（每幀讀 Boss 胸口）、時間、弧高
        Vector3 reflectFrom;
        Func<Vector3> reflectTarget;
        float reflectTime, reflectTimer, reflectArc;
        bool reflectHit;
        Transform owner;
        Renderer[] cracks = new Renderer[0];
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            owner = transform.parent; // Boss 根物件（回旋擲刃排除自己的受擊範圍用）
            transform.SetParent(null, true); // 留在場上，不跟著 Boss 走
            block = new MaterialPropertyBlock();
            if (blade != null)
            {
                // 刀身裂紋（T43）：手上的刀的複本裡名字以 Crack 開頭的部件，第二階段由 BerserkerCatPhaseVisual 打開
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in blade.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("Crack")) list.Add(r);
                }
                cracks = list.ToArray();
            }
            if (hitbox != null) hitbox.OnHit += HandleHit;
            SetVisible(false);
        }

        void OnDestroy()
        {
            if (hitbox != null) hitbox.OnHit -= HandleHit;
        }

        /// <summary>
        /// 擲出：從 start（手上，世界座標）直線飛到 end（地面高度的插點），每秒 flySpeed m；判定是寬 2 × radius、高 height 的方塊沿路線掃過。
        /// </summary>
        public void Throw(Vector3 start, Vector3 end, float flySpeed, in DamageInfo damage, float radius, float height)
        {
            from = start;
            to = end;
            groundY = end.y;
            Vector3 flat = new Vector3(end.x - start.x, 0f, end.z - start.z);
            dir = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            distance = flat.magnitude;
            speed = Mathf.Max(0.1f, flySpeed);
            travel = 0f;
            hitRadius = radius;
            hitHeight = height;
            ringTimer = 0f;
            spin = 0f;
            lastPos = start;
            transform.position = start;
            UseOwnerAsAttacker(false);
            Current = State.Flying;
            SetVisible(true);
            if (disc != null) disc.enabled = true;
            if (hitbox != null) hitbox.Activate(damage);
            PoseFlying();
        }

        /// <summary>
        /// 回旋擲刃（T43）：從 start（手上）沿二次曲線在一半時穿過 through（玩家的位置，flightHeight 高）飛到 apex（折返點），花 outTime 秒；
        /// 回程從 apex 飛回 hand()（每幀讀 Boss 手上的位置），花 backTime 秒，路線往 −side 方向彎（控制點偏 returnCurve m），所以會從玩家的背後或側面飛回來。
        /// 去程、回程各 Activate 一次判定（同一個目標各打一次）；判定是寬 2 × radius、高 height 的方塊沿路線掃過，攻擊方是刀自己。
        /// </summary>
        public void Boomerang(Vector3 start, Vector3 through, Vector3 apex, Vector3 side, float returnCurve, Func<Vector3> hand,
                              float outTime, float backTime, float flightHeight, in DamageInfo damage, float radius, float height)
        {
            groundY = through.y;
            boomHeight = flightHeight;
            boomStart = start;
            boomApex = new Vector3(apex.x, groundY + flightHeight, apex.z);
            Vector3 mid = new Vector3(through.x, groundY + flightHeight, through.z);
            boomControl = 2f * mid - 0.5f * (boomStart + boomApex); // 二次曲線在 t = 0.5 穿過 through
            boomSide = new Vector3(side.x, 0f, side.z).normalized;
            boomReturnCurve = returnCurve;
            boomHand = hand;
            boomOut = Mathf.Max(0.05f, outTime);
            boomBack = Mathf.Max(0.05f, backTime);
            boomTimer = 0f;
            returning = false;
            boomDamage = damage;
            hitRadius = radius;
            hitHeight = height;
            ringTimer = 0f;
            spin = 0f;
            lastPos = start;
            dir = Vector3.forward;
            transform.position = start;
            Current = State.Boomerang;
            SetVisible(true);
            if (disc != null) disc.enabled = true;
            UseOwnerAsAttacker(true);
            if (hitbox != null) hitbox.Activate(damage);
            PoseFlying();
        }

        /// <summary>被格擋：判定關掉，從目前的位置用短弧線飛到 newPoint（地面高度）插下去。回旋擲刃被普通格擋時也用（試玩回饋 1：刀落地）。</summary>
        public void Deflect(Vector3 newPoint)
        {
            if (Current != State.Flying && Current != State.Boomerang) return;
            if (hitbox != null) hitbox.Deactivate();
            UseOwnerAsAttacker(false);
            returning = false;
            deflectFrom = transform.position;
            to = newPoint;
            Vector3 flat = new Vector3(newPoint.x - deflectFrom.x, 0f, newPoint.z - deflectFrom.z);
            if (flat.sqrMagnitude > 1e-6f) dir = flat.normalized;
            deflectTimer = 0f;
            Current = State.Deflected;
        }

        /// <summary>
        /// 回旋擲刃被盾反（試玩回饋 1）：刀改成直立旋轉（轉軸平行地面），從目前的位置沿小拋物線花 time 秒飛到 target()（每幀讀，Boss 胸口），
        /// 判定只打 Boss 自己（攻擊方是刀）；打中或飛到時刀回到手上並送 OnReflectHit。
        /// </summary>
        public void Reflect(Func<Vector3> target, float time, float arcHeight, in DamageInfo damage, float radius, float height)
        {
            if (Current != State.Boomerang) return;
            reflectFrom = transform.position;
            reflectTarget = target;
            reflectTime = Mathf.Max(0.05f, time);
            reflectArc = arcHeight;
            reflectTimer = 0f;
            reflectHit = false;
            returning = false;
            hitRadius = radius;
            hitHeight = height;
            lastPos = reflectFrom;
            groundY = 0f;
            Current = State.Reflected;
            if (disc != null) disc.enabled = false;
            if (hitbox != null)
            {
                hitbox.SetAttacker(transform);
                hitbox.Filter = col => owner != null && col.transform.IsChildOf(owner);
                hitbox.Activate(damage);
            }
        }

        /// <summary>取刀技握柄：刀從場上消失（Boss 手上的刀出現）。</summary>
        public void Hide()
        {
            if (hitbox != null) hitbox.Deactivate();
            Current = State.Hidden;
            returning = false;
            SetVisible(false);
            UseOwnerAsAttacker(false);
        }

        /// <summary>刀身裂紋透出暗紅光（T43：第二階段）；color 是裂紋的 Emission。</summary>
        public void SetCracks(bool on, Color color)
        {
            foreach (var r in cracks)
            {
                if (r == null) continue;
                r.gameObject.SetActive(on);
                if (!on) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, color);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>暈眩、轉階段：刀回到 Boss 手上（佔位：場上的刀直接消失，在原地響一聲）。</summary>
        public void Recall()
        {
            if (!OnField) return;
            if (bellSound != null) bellSound.Ring(BellPosition);
            Hide();
        }

        Vector3 BellPosition => bell != null ? bell.position : transform.position;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            switch (Current)
            {
                case State.Flying:
                    TickFlying(dt);
                    break;
                case State.Deflected:
                    deflectTimer += dt;
                    float u = Mathf.Clamp01(deflectTimer / Mathf.Max(0.01f, deflectTime));
                    Vector3 p = Vector3.Lerp(deflectFrom, to + Vector3.up * stuckHeight, u);
                    p.y += Mathf.Sin(u * Mathf.PI) * deflectArc;
                    transform.position = p;
                    spin += spinSpeed * 0.6f * dt;
                    PoseFlying();
                    RingWhileFlying(dt);
                    if (u >= 1f) Stick(to);
                    break;
                case State.Boomerang:
                    TickBoomerang(dt);
                    break;
                case State.Reflected:
                    TickReflected(dt);
                    break;
            }
        }

        // 被盾反飛回 Boss（試玩回饋 1）：直立旋轉、拋物線
        void TickReflected(float dt)
        {
            reflectTimer += dt;
            float u = Mathf.Clamp01(reflectTimer / reflectTime);
            Vector3 target = reflectTarget != null ? reflectTarget() : reflectFrom;
            Vector3 p = Vector3.Lerp(reflectFrom, target, u);
            p.y += Mathf.Sin(u * Mathf.PI) * reflectArc;
            Vector3 flat = new Vector3(p.x - lastPos.x, 0f, p.z - lastPos.z);
            if (flat.sqrMagnitude > 1e-8f) dir = flat.normalized;
            spin += spinSpeed * dt;
            transform.position = p;
            PoseWheel();
            // 判定：這一幀掃過的方塊（底部在刀的高度往下半個判定高）
            if (hitbox != null)
            {
                Vector3 mid = (lastPos + p) * 0.5f;
                float step = (p - lastPos).magnitude;
                hitbox.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(dir, Vector3.up));
                hitbox.SetBox(Vector3.zero, new Vector3(hitRadius * 2f, hitHeight, hitRadius * 2f + step));
            }
            lastPos = p;
            RingWhileFlying(dt);
            if (u >= 1f && !reflectHit) FinishReflect(default, false); // 保險：沒掃到也算打中（Boss 被別的東西擋住、或剛好移開）
        }

        void FinishReflect(in HitReport report, bool hit)
        {
            reflectHit = true;
            Hide();
            OnReflectHit?.Invoke(report);
        }

        // 被盾反飛回：刀直立（+Y 是刀尖）、繞「飛行方向的右邊」轉，像輪子一樣往前滾
        void PoseWheel()
        {
            if (model != null)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
                model.rotation = Quaternion.AngleAxis(spin, right.normalized) * Quaternion.LookRotation(dir, Vector3.up);
            }
            if (blade != null) blade.localPosition = new Vector3(0f, -spinCenter, 0f); // 繞刀身中段轉
        }

        // 回旋擲刃（T43）：去程穿過玩家的位置到折返點，回程追著 Boss 的手
        void TickBoomerang(float dt)
        {
            boomTimer += dt;
            Vector3 p;
            if (!returning)
            {
                float u = Mathf.Clamp01(boomTimer / boomOut);
                p = Bezier(boomStart, boomControl, boomApex, u);
                if (u >= 1f)
                {
                    returning = true;
                    boomTimer = 0f;
                    if (hitbox != null) hitbox.Activate(boomDamage); // 回程是另一次判定，要再擋一次
                    OnTurn?.Invoke();
                }
            }
            else
            {
                float u = Mathf.Clamp01(boomTimer / boomBack);
                Vector3 hand = boomHand != null ? boomHand() : boomStart;
                Vector3 control = (boomApex + hand) * 0.5f - boomSide * boomReturnCurve;
                control.y = groundY + boomHeight;
                p = Bezier(boomApex, control, hand, u);
                if (u >= 1f)
                {
                    transform.position = hand;
                    Hide();
                    OnCaught?.Invoke();
                    return;
                }
            }
            Vector3 flat = new Vector3(p.x - lastPos.x, 0f, p.z - lastPos.z);
            if (flat.sqrMagnitude > 1e-8f) dir = flat.normalized;
            spin += spinSpeed * dt;
            transform.position = p;
            PoseFlying();
            SweepHitbox(lastPos, p);
            lastPos = p;
            RingWhileFlying(dt);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float s = 1f - t;
            return s * s * a + 2f * s * t * b + t * t * c;
        }

        // 回旋擲刃時判定的攻擊方是刀自己（格擋方向、擊退以刀為來源），並排除 Boss 自己；平常是 Boss 根物件
        void UseOwnerAsAttacker(bool boomerang)
        {
            if (hitbox == null) return;
            if (boomerang)
            {
                hitbox.SetAttacker(transform);
                hitbox.Filter = col => owner == null || !col.transform.IsChildOf(owner);
            }
            else
            {
                if (owner != null) hitbox.SetAttacker(owner);
                hitbox.Filter = null;
            }
        }

        void TickFlying(float dt)
        {
            travel = Mathf.Min(distance, travel + speed * dt);
            float u = distance > 1e-4f ? travel / distance : 1f;
            Vector3 p = Vector3.Lerp(from, to + Vector3.up * stuckHeight, u);
            spin += spinSpeed * dt;
            transform.position = p;
            PoseFlying();
            SweepHitbox(lastPos, p);
            lastPos = p;
            RingWhileFlying(dt);
            if (u >= 1f) Stick(to);
        }

        // 判定：從上一幀到這一幀的位置之間（含刀的半徑）的方塊，底部貼地
        void SweepHitbox(Vector3 a, Vector3 b)
        {
            if (hitbox == null) return;
            Vector3 flatA = new Vector3(a.x, groundY, a.z), flatB = new Vector3(b.x, groundY, b.z);
            float step = (flatB - flatA).magnitude;
            hitbox.transform.SetPositionAndRotation((flatA + flatB) * 0.5f, Quaternion.LookRotation(dir, Vector3.up));
            hitbox.SetBox(new Vector3(0f, hitHeight * 0.5f, 0f), new Vector3(hitRadius * 2f, hitHeight, hitRadius * 2f + step));
        }

        void RingWhileFlying(float dt)
        {
            ringTimer -= dt;
            if (ringTimer > 0f || bellSound == null) return;
            ringTimer = data != null ? data.bellFlightInterval : 0.12f;
            bellSound.Ring(BellPosition);
        }

        void Stick(Vector3 point)
        {
            if (hitbox != null) hitbox.Deactivate();
            Current = State.Stuck;
            StuckPoint = point;
            transform.position = point + Vector3.up * stuckHeight;
            // 刀尖朝下、往飛行方向斜插，刃口朝飛行方向
            Vector3 bladeDir = Quaternion.AngleAxis(stuckTilt, Vector3.Cross(Vector3.up, dir)) * Vector3.down;
            if (model != null) model.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, bladeDir).normalized, bladeDir);
            if (this.blade != null) this.blade.localPosition = Vector3.zero; // 握點在插點正上方
            if (disc != null) disc.enabled = false;
            OnStuck?.Invoke(point);
        }

        // 飛行：刀身平躺、繞世界上方旋轉（圓盤）
        void PoseFlying()
        {
            if (model != null) model.rotation = Quaternion.Euler(0f, spin, 0f) * Quaternion.Euler(90f, 0f, 0f);
            if (blade != null) blade.localPosition = new Vector3(0f, -spinCenter, 0f); // 繞刀身中段轉
            if (disc != null)
            {
                disc.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Current == State.Boomerang ? boomerangDiscColor : discColor);
                disc.SetPropertyBlock(block);
            }
        }

        void SetVisible(bool on)
        {
            if (model != null) model.gameObject.SetActive(on);
            if (disc != null) disc.enabled = on && Current != State.Stuck;
        }

        void HandleHit(HitReport report)
        {
            if (Current == State.Reflected)
            {
                if (!reflectHit) FinishReflect(report, true);
                return;
            }
            OnHit?.Invoke(report);
        }
    }
}
