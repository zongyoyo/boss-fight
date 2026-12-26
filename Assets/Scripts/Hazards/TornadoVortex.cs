using BossFight.Core;
using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// OIIA 龍捲風的漩渦：跟著 follow（Boss）在地上移動，地上一個紅圈（GroundTelegraph，不可擋）標出判定範圍。
    /// Form：從地面長出來（預兆，還沒有判定），紅圈在這段時間內填滿；Begin：開始判定，每 tickInterval 秒重新啟動一次 Hitbox
    /// （同一個目標每次只結算一次），也就是每 0.5 秒一跳；Dissipate：收掉判定、散開後刪掉自己。
    /// 打到目標的那一刻重新起算下一跳。目標在無敵中（受擊後的無敵剛好也是 0.5 秒、翻滾）而閃過時，下一幀再試，
    /// 出了無敵還站在漩渦裡就照樣挨這一跳；同一跳只回報一次閃過，不會每幀冒火花。
    /// 外觀是貓身上的條紋甩成的風（CatTornado.shader，一張網格）：灰黑與紅色的風帶往上捲、中間留縫看得到貓，腳邊一圈浪的外緣就是判定範圍，碎石落葉繞著飛。
    /// 預兆：塵土往腳邊吸、風帶從地面一圈圈爬上來；開打：往外一脹；每一跳：一圈紅光鼓著往上跑；追人時頂端落在後面；結束：從下往上解開，碎石掉一地。
    /// 紅色 = 不可格擋，不要改回白色（白色是可格擋的預兆色）。
    /// 數值（半徑、判定高度、間隔）由出招方從 ScriptableObject 傳入，這裡只放純視覺的參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class TornadoVortex : Hazard
    {
        [Tooltip("地上的紅圈（子物件）")]
        [SerializeField] GroundTelegraph circle;
        [Tooltip("整個龍捲風（CatTornado.shader 的網格）")]
        [SerializeField] Renderer wind;
        [Tooltip("飛出去、掉下來的碎石（只負責飛，由這裡一顆一顆放）")]
        [SerializeField] ParticleSystem debris;
        [Tooltip("看得到的高度是判定高度的幾倍")]
        [Min(0.1f)] [SerializeField] float tall = 1.35f;
        [Tooltip("轉速（弧度/秒）：剛開始、轉滿")]
        [SerializeField] Vector2 spin = new Vector2(3f, 10.5f);
        [Tooltip("開打那一下往外脹幾成、幾秒縮回來")]
        [SerializeField] Vector2 burst = new Vector2(0.3f, 0.3f);
        [Tooltip("每一跳的紅光從腳邊跑到頂端的時間（秒）")]
        [Min(0.01f)] [SerializeField] float pulseTime = 0.38f;
        [Tooltip("移動時頂端落後幾秒的路程、跟上的快慢（每秒）")]
        [SerializeField] Vector2 drag = new Vector2(0.32f, 4f);
        [Tooltip("追人時每秒甩出幾顆碎石；散開時掉幾顆")]
        [SerializeField] Vector2 debrisCount = new Vector2(16f, 26f);
        [Tooltip("Dissipate 後散開的時間（秒）")]
        [Min(0.01f)] [SerializeField] float fadeTime = 0.55f;
        [SerializeField] Color darkColor = new Color(0.075f, 0.065f, 0.095f);
        [SerializeField] Color lightColor = new Color(0.42f, 0.38f, 0.47f);
        [SerializeField] [ColorUsage(false, true)] Color redColor = new Color(1.5f, 0.09f, 0.07f);
        [SerializeField] [ColorUsage(false, true)] Color hotColor = new Color(2.6f, 0.5f, 0.38f);

        static readonly int SizeId = Shader.PropertyToID("_Size"), FormId = Shader.PropertyToID("_Form"), MotionId = Shader.PropertyToID("_Motion"),
            DarkId = Shader.PropertyToID("_Dark"), LightId = Shader.PropertyToID("_Light"), RedId = Shader.PropertyToID("_Red"), HotId = Shader.PropertyToID("_Hot");

        MaterialPropertyBlock block;
        Transform follow;
        DamageInfo damage;
        float radius, height, interval, formTime;
        float timer, tickTimer, angle, clock, pulse, shed;
        Vector3 lean, lastPosition;
        bool forming, running, fading, retry, evadedReported;

        void Awake()
        {
            block = new MaterialPropertyBlock();
        }

        /// <summary>預兆：跟著 target 從地面長出來，duration 秒後長滿；判定半徑 hitRadius、高 hitHeight 用來決定大小。</summary>
        public void Form(Transform target, float hitRadius, float hitHeight, float duration)
        {
            follow = target;
            radius = hitRadius;
            height = hitHeight;
            formTime = duration;
            timer = 0f;
            forming = true;
            running = fading = false;
            circle.ShowCircle(GroundPosition(), radius, false);
            circle.SetFill(0f);
            pulse = angle = clock = 0f;
            lean = Vector3.zero;
            lastPosition = GroundPosition();
            Draw(0f, 0f, 0f, 0f, 0f);
        }

        /// <summary>開始判定：立刻打一跳，之後每 tickInterval 秒一跳。</summary>
        public void Begin(in DamageInfo info, float tickInterval)
        {
            damage = info;
            interval = Mathf.Max(0.01f, tickInterval);
            forming = false;
            running = true;
            timer = tickTimer = shed = 0f;
            pulse = 1f;
            retry = evadedReported = false;
            hitbox.SetCylinder(new Vector3(0f, height * 0.5f, 0f), radius, height);
            hitbox.Activate(damage);
            circle.SetFill(1f);
            circle.Strike();
        }

        /// <summary>結束：收掉判定，散開後刪掉自己。</summary>
        public void Dissipate()
        {
            if (fading) return;
            forming = running = false;
            fading = true;
            timer = 0f;
            hitbox.Deactivate();
            circle.Hide();
            Shed(Mathf.RoundToInt(debrisCount.y), true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            transform.position = GroundPosition();
            circle.MoveCircle(transform.position, radius);
            Follow(dt);
            clock += dt;
            pulse = Mathf.MoveTowards(pulse, 0f, dt / pulseTime);

            if (forming)
            {
                timer += dt;
                float t = formTime > 0f ? Mathf.Clamp01(timer / formTime) : 1f;
                circle.SetFill(t);
                angle += Mathf.Lerp(spin.x, spin.y, t) * dt;
                Draw(0f, 1.25f * t, -0.14f * t, Mathf.SmoothStep(0f, 1f, t * 1.6f), Mathf.Clamp01(t * 5f) * Mathf.Clamp01((1f - t) * 4f));
            }
            else if (running)
            {
                timer += dt;
                tickTimer += dt;
                if (tickTimer >= interval)
                {
                    tickTimer -= interval;
                    retry = evadedReported = false;
                    pulse = 1f;
                    hitbox.Activate(damage); // 重新啟動 = 已經打過的目標可以再被打一次
                }
                else if (retry)
                {
                    retry = false;
                    hitbox.Activate(damage);
                }
                angle += spin.y * dt;
                float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, burst.y));
                Draw(0f, 1.25f, Mathf.Lerp(-0.14f, 0f, u * 3f) + burst.x * Mathf.Sin(u * Mathf.PI) * (1f - u * 0.4f), 1f, 0f);
                for (shed += debrisCount.x * dt; shed >= 1f; shed -= 1f) Shed(1, false);
            }
            else if (fading)
            {
                timer += dt;
                float t = Mathf.Clamp01(timer / fadeTime);
                angle += Mathf.Lerp(spin.y, spin.x, t) * dt;
                wind.enabled = t < 1f;
                Draw(1.15f * t * t, 1.25f, 0.75f * t, 1f - Mathf.Clamp01(t * 2f), 0f);
                if (t >= 1f && !circle.IsVisible && (debris == null || !debris.IsAlive())) Finish();
            }
        }

        protected override void HandleHit(HitReport report)
        {
            if (report.result == DamageResult.Evaded)
            {
                retry = running;
                if (evadedReported) return;
                evadedReported = true;
            }
            else if (report.result != DamageResult.Ignored)
            {
                tickTimer = 0f; // 從打到的這一刻起算下一跳
            }
            base.HandleHit(report);
        }

        Vector3 GroundPosition()
        {
            if (follow == null) return transform.position;
            Vector3 p = follow.position;
            return new Vector3(p.x, transform.position.y, p.z);
        }

        // 頂端跟不上腳：移動時往後倒
        void Follow(float dt)
        {
            if (dt <= 0f) return;
            Vector3 velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            lean = Vector3.Lerp(lean, Vector3.ClampMagnitude(-velocity * drag.x, 1.6f), 1f - Mathf.Exp(-drag.y * dt));
        }

        // from、to：風帶從哪個高度畫到哪個高度（0..1）；spread：半徑多幾成；skirt：腳邊的浪；suck：往腳邊吸的塵土
        void Draw(float from, float to, float spread, float skirt, float suck)
        {
            wind.GetPropertyBlock(block);
            block.SetVector(SizeId, new Vector4(radius, height * tall, spread, pulse));
            block.SetVector(FormId, new Vector4(from, to, skirt, suck));
            block.SetVector(MotionId, new Vector4(lean.x, angle, lean.z, clock));
            block.SetColor(DarkId, darkColor);
            block.SetColor(LightId, lightColor);
            block.SetColor(RedId, redColor);
            block.SetColor(HotId, hotColor);
            wind.SetPropertyBlock(block);
        }

        // 沿著旋轉的方向甩出去；散開時整個高度都有
        void Shed(int count, bool everywhere)
        {
            if (debris == null) return;
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), y = everywhere ? Random.Range(0.3f, height) : Random.Range(0.1f, 0.6f);
                Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), along = new Vector3(outward.z, 0f, -outward.x);
                debris.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.position + outward * radius * Random.Range(0.8f, 1.1f) + Vector3.up * y,
                    velocity = along * Random.Range(2.5f, 5f) + outward * Random.Range(0.8f, 2.6f) + Vector3.up * Random.Range(1f, 3.6f),
                    rotation3D = Random.insideUnitSphere * 180f,
                }, 1);
            }
        }
    }
}
