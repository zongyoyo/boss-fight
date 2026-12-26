using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// OIIA 大迴旋的一個安全圈：地上的藍色圓圈（GroundTelegraph）標出範圍，圈邊一圈往上淡掉的光牆、正中央一面發光盾牌與一道光柱（遠遠就看得到要往哪跑），跟著 GrandSpinField 繞場地轉。
    /// 被選中的那一圈只有盾牌抖兩下（Tremble），接著盾牌碎成一地、光熄掉、圈縮掉（Shatter）；留下來的圈同時亮起來（Call）。藍色只有一個意思：這裡安全。
    /// 最後剩下的圈在貓砸下來之前撐起一個護罩（Guard），衝擊波掃過時朝中央的那一面亮起來（Brace），掃完淡掉（Strike）。
    /// Contains 判斷一個點在不在圈內（只看水平距離）。大小與位置由 GrandSpinField 傳入；這裡只放純視覺的參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class SafeZone : MonoBehaviour
    {
        [Tooltip("地上的圓圈（子物件）")]
        [SerializeField] GroundTelegraph circle;
        [Tooltip("圓圈顏色（HDR，A 是整體不透明度）")]
        [SerializeField] [ColorUsage(true, true)] Color color = new Color(0.1f, 0.72f, 1.35f, 0.62f);
        [Tooltip("碎掉後圓圈縮掉的時間（秒）")]
        [Min(0.01f)] [SerializeField] float collapseTime = 0.4f;
        [Tooltip("圓圈每一下滴答亮多少、多快暗下來（每秒）")]
        [SerializeField] Vector2 tickPulse = new Vector2(0.45f, 5f);

        [Header("指路的光")]
        [Tooltip("圈邊的光牆：半徑 1、高 1、往上淡掉的圓柱（加算）")]
        [SerializeField] Renderer curtain;
        [Tooltip("中央的光柱：同一個圓柱")]
        [SerializeField] Renderer beam;
        [Tooltip("光牆、光柱的高度 (m)")]
        [SerializeField] Vector2 beaconHeight = new Vector2(1.5f, 7f);
        [Tooltip("光柱的半徑 (m)")]
        [Min(0.01f)] [SerializeField] float beamRadius = 0.16f;
        [Tooltip("玩家離圈邊多遠 (m) 內光柱開始淡掉，踏進圈裡就全收掉：不要擋住貓和大字")]
        [Min(0.1f)] [SerializeField] float beamClear = 3f;
        [SerializeField] [ColorUsage(true, true)] Color curtainColor = new Color(0.12f, 0.75f, 1.4f, 0.55f);
        [SerializeField] [ColorUsage(true, true)] Color beamColor = new Color(0.3f, 1.3f, 2.2f, 0.7f);
        [Tooltip("別的圈碎掉時：亮多少倍、多久暗回來（秒）")]
        [SerializeField] Vector2 call = new Vector2(1.6f, 1.1f);

        [Header("漂浮盾牌")]
        [Tooltip("盾牌（子物件）；留空時沒有")]
        [SerializeField] Transform shield;
        [Tooltip("離地高度 (m)")]
        [Min(0f)] [SerializeField] float shieldHeight = 1.6f;
        [Tooltip("上下浮動的幅度 (m)")]
        [Min(0f)] [SerializeField] float shieldBob = 0.12f;
        [Tooltip("上下浮動每秒幾下")]
        [Min(0f)] [SerializeField] float shieldBobRate = 0.8f;
        [Tooltip("自轉速度（度/秒）")]
        [SerializeField] float shieldSpin = 60f;
        [Tooltip("出現、消失的時間（秒）")]
        [Min(0.01f)] [SerializeField] float shieldPopTime = 0.3f;
        [Tooltip("盾牌的碎片（只負責飛，由 Shatter 一片一片放）、幾片")]
        [SerializeField] ParticleSystem shards;
        [Min(0)] [SerializeField] int shardCount = 18;

        [Header("護罩")]
        [Tooltip("半徑 1 的低面數半球（材質 BossFight/Shield Dome）；留空時沒有")]
        [SerializeField] Renderer dome;
        [Tooltip("撐起來、淡掉的時間（秒）")]
        [SerializeField] Vector2 domeTime = new Vector2(0.16f, 0.5f);
        [Tooltip("護罩高度是半徑的幾倍")]
        [Min(0.1f)] [SerializeField] float domeHeight = 1.25f;
        [Tooltip("衝擊波打在護罩上亮多久（秒）")]
        [Min(0.01f)] [SerializeField] float domeHitTime = 0.7f;

        static readonly int LevelId = Shader.PropertyToID("_Level"), FromId = Shader.PropertyToID("_From"), BaseColorId = Shader.PropertyToID("_BaseColor");

        enum State { Safe, Trembling, Broken, Gone }

        MaterialPropertyBlock block;
        Transform runner;
        Vector3 shieldScale = Vector3.one, from;
        State state;
        float shieldTimer, shieldSize, tremble, trembleTime, collapse, calling, beacon, pulse, domeWeight, domeTarget, domeHit;

        public float Radius { get; private set; }
        public Vector3 Center => transform.position;
        public bool IsVisible => circle.IsVisible || domeWeight > 0f || shield != null && shield.gameObject.activeSelf || shards != null && shards.IsAlive();

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (dome != null) dome.enabled = false;
            if (curtain != null) curtain.enabled = false;
            if (beam != null) beam.enabled = false;
            if (shield == null) return;
            shieldScale = shield.localScale;
            shield.gameObject.SetActive(false);
        }

        /// <summary>在 groundCenter 顯示半徑 radius 的安全圈；player 靠近時光柱淡掉（可以是 null）。</summary>
        public void Show(Vector3 groundCenter, float radius, Transform player)
        {
            runner = player;
            transform.position = groundCenter;
            Radius = radius;
            state = State.Safe;
            circle.ShowCircle(groundCenter, radius, color);
            circle.SetFill(1f);
            shieldTimer = shieldSize = beacon = 0f;
            calling = 1f;
            if (shield != null) shield.gameObject.SetActive(true);
            PlaceShield(0f);
        }

        /// <summary>移到 groundCenter（跟著法陣轉）。</summary>
        public void Move(Vector3 groundCenter)
        {
            transform.position = groundCenter;
            circle.MoveCircle(groundCenter, Radius);
        }

        /// <summary>這一圈 seconds 秒後要碎掉：盾牌越抖越兇，圈的顏色不變。</summary>
        public void Tremble(float seconds)
        {
            state = State.Trembling;
            trembleTime = Mathf.Max(0.01f, seconds);
            tremble = 0f;
        }

        /// <summary>跟著滴答亮一下。</summary>
        public void Tick() => pulse = 1f;

        /// <summary>碎掉：盾牌碎成一地、光熄掉、圈往中間縮沒。</summary>
        public void Shatter()
        {
            state = State.Broken;
            collapse = 0f;
            if (shield == null) return;
            shield.gameObject.SetActive(false);
            if (shards == null) return;
            for (int i = 0; i < shardCount; i++)
            {
                Vector3 around = Random.insideUnitSphere;
                shards.Emit(new ParticleSystem.EmitParams
                {
                    position = shield.position + around * 0.4f,
                    velocity = new Vector3(around.x * 4.5f, Random.Range(0.8f, 4.2f), around.z * 4.5f),
                    rotation3D = Random.insideUnitSphere * 180f,
                }, 1);
            }
        }

        /// <summary>別的圈碎了：光牆與光柱亮起來，叫玩家過來。</summary>
        public void Call() => calling = 1f;

        /// <summary>撐起護罩。</summary>
        public void Guard() => domeTarget = 1f;

        /// <summary>衝擊波從 source 掃過來：朝著它的那一面亮起來。</summary>
        public void Brace(Vector3 source)
        {
            domeTarget = domeHit = 1f;
            from = source - transform.position;
            from.y = 0f;
            from = from.sqrMagnitude > 1e-4f ? from.normalized : Vector3.forward;
        }

        /// <summary>判定結束：圈與護罩淡掉。</summary>
        public void Strike()
        {
            state = State.Gone;
            circle.Strike();
            circle.Hide();
            domeTarget = 0f;
        }

        /// <summary>point 在圈內（水平距離 ≤ 半徑）。</summary>
        public bool Contains(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= Radius * Radius;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            pulse = Mathf.MoveTowards(pulse, 0f, tickPulse.y * dt);
            calling = Mathf.MoveTowards(calling, 0f, dt / Mathf.Max(0.01f, call.y));
            if (state == State.Trembling) tremble += dt;
            if (state == State.Broken) Collapse(dt);
            else if (state != State.Gone) circle.SetTint(color * (1f + tickPulse.x * pulse + 0.4f * calling));
            PlaceBeacon(dt);
            PlaceShield(dt);
            PlaceDome(dt);
        }

        // 顏色只會變暗，不會變成別的顏色
        void Collapse(float dt)
        {
            collapse = Mathf.MoveTowards(collapse, 1f, dt / collapseTime);
            float left = 1f - collapse * collapse;
            circle.MoveCircle(transform.position, Mathf.Max(0.05f, Radius * left));
            circle.SetTint(color * left);
            if (collapse < 1f) return;
            state = State.Gone;
            circle.HideImmediate();
        }

        void PlaceBeacon(float dt)
        {
            // 護罩撐起來時收掉，砸下來的畫面不要被光柱擋住
            bool lit = (state == State.Safe || state == State.Trembling) && domeTarget <= 0f;
            beacon = Mathf.MoveTowards(beacon, lit ? 1f : 0f, dt / (lit ? 0.35f : 0.18f));
            float bright = beacon * (1f + call.x * calling * calling + 0.35f * pulse), tall = beacon * (1f + 0.35f * calling);
            Column(curtain, Radius, beaconHeight.x * tall, curtainColor, bright);
            Column(beam, beamRadius, beaconHeight.y * beacon, beamColor, bright * Away());
        }

        float Away()
        {
            if (runner == null) return 1f;
            Vector3 d = runner.position - transform.position;
            d.y = 0f;
            return Mathf.SmoothStep(0f, 1f, (d.magnitude - Radius) / beamClear);
        }

        void Column(Renderer column, float radius, float height, Color tint, float level)
        {
            if (column == null) return;
            bool on = level > 0.01f;
            if (column.enabled != on) column.enabled = on;
            if (!on) return;
            column.transform.localScale = new Vector3(radius, Mathf.Max(0.01f, height), radius);
            block.Clear();
            block.SetColor(BaseColorId, tint * level);
            column.SetPropertyBlock(block);
        }

        void PlaceShield(float dt)
        {
            if (shield == null || !shield.gameObject.activeSelf) return;
            shieldTimer += dt;
            shieldSize = Mathf.MoveTowards(shieldSize, state == State.Gone ? 0f : 1f, dt / shieldPopTime);
            if (state == State.Gone && shieldSize <= 0f)
            {
                shield.gameObject.SetActive(false);
                return;
            }
            float fear = state == State.Trembling ? Mathf.Clamp01(tremble / trembleTime) : 0f, bobbing = Mathf.Sin(shieldTimer * shieldBobRate * Mathf.PI * 2f) * shieldBob;
            shield.localPosition = Vector3.up * (shieldHeight + bobbing);
            shield.localRotation = Quaternion.Euler(Mathf.Sin(shieldTimer * 61f) * 16f * fear, shieldTimer * shieldSpin, Mathf.Sin(shieldTimer * 73f) * 16f * fear);
            shield.localScale = shieldScale * (Mathf.SmoothStep(0f, 1f, shieldSize) * (1f + 0.12f * pulse));
        }

        void PlaceDome(float dt)
        {
            if (dome == null) return;
            domeWeight = Mathf.MoveTowards(domeWeight, domeTarget, dt / (domeTarget > 0f ? domeTime.x : domeTime.y));
            domeHit = Mathf.MoveTowards(domeHit, 0f, dt / domeHitTime);
            bool on = domeWeight > 0f;
            if (dome.enabled != on) dome.enabled = on;
            if (!on) return;
            // 撐起來時衝過頭一點再收回來
            float w = domeWeight, pop = domeTarget > 0f ? 1f + 0.18f * Mathf.Sin(w * Mathf.PI) : 1f + 0.12f * (1f - w);
            dome.transform.localScale = new Vector3(Radius * pop, Radius * domeHeight * (domeTarget > 0f ? w : 1f) * pop, Radius * pop);
            block.Clear();
            block.SetVector(LevelId, new Vector4(w, domeHit, 0f, 0f));
            block.SetVector(FromId, from);
            dome.SetPropertyBlock(block);
        }
    }
}
