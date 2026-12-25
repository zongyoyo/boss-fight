using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月天空這一半的特效（Dec 25）：擲刀的紅色螺旋、星芒、雲渦與捲進月亮的風、鐘聲的漣漪、墜落的火尾、爆炸時吹開天空。
    /// 形狀都是 BerserkerCatMoonSkyBuilder 建好的網格，動作在 shader（Art/Shaders/MoonSky*）裡算；這裡只推進時間、每幀把參數交給 shader。純視覺。
    /// 月亮的位置與大小由招式每幀 Follow；風眼只會往上、往大，月亮墜落時天空不跟著掉下來。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoonSky : MonoBehaviour
    {
        [Header("物件（Builder 接）")]
        [SerializeField] Renderer vortex;
        [SerializeField] Renderer ring;
        [SerializeField] Renderer wind;
        [SerializeField] Renderer helix;
        [SerializeField] Renderer star;
        [SerializeField] Renderer comet;
        [SerializeField] Renderer floorWave;
        [Tooltip("螺旋與星芒的碎光")]
        [SerializeField] ParticleSystem sparks;
        [Tooltip("火尾剝落的火屑")]
        [SerializeField] ParticleSystem flakes;

        [Header("雲渦")]
        [Tooltip("雲最暗的底色")]
        [SerializeField] Color cloudDeep = new Color(0.055f, 0.012f, 0.022f);
        [Tooltip("雲的中間色")]
        [SerializeField] Color cloudMid = new Color(0.27f, 0.02f, 0.03f);
        [Tooltip("雲被月亮照紅的面")]
        [SerializeField, ColorUsage(false, true)] Color cloudRed = new Color(0.85f, 0.035f, 0.032f);
        [Tooltip("雲邊的亮線")]
        [SerializeField, ColorUsage(false, true)] Color cloudRim = new Color(2.6f, 0.11f, 0.08f);
        [Tooltip("撕開的邊與漣漪最亮的地方")]
        [SerializeField, ColorUsage(false, true)] Color cloudHot = new Color(5f, 1.1f, 0.7f);
        [Tooltip("吹開之後露出來的星星（全場唯一的冷色）")]
        [SerializeField, ColorUsage(false, true)] Color starSky = new Color(2.2f, 3.4f, 5.5f);
        [Tooltip("雲渦從風眼長到整個天空的秒數")]
        [SerializeField, Min(0.05f)] float revealTime = 1f;
        [Tooltip("雲沿著雲臂往月亮流的速度：強度 0 與 1（每秒縮幾個 e 倍）")]
        [SerializeField] Vector2 flowSpeed = new Vector2(0.1f, 0.42f);
        [Tooltip("整體旋轉（度/秒）：強度 0 與 1")]
        [SerializeField] Vector2 spinSpeed = new Vector2(3f, 11f);
        [Tooltip("強度跟上目標的速度（每秒）")]
        [SerializeField, Min(0.1f)] float strengthSpeed = 2.5f;

        [Header("捲進月亮的風")]
        [SerializeField, ColorUsage(false, true)] Color windRed = new Color(2.6f, 0.1f, 0.08f);
        [SerializeField, ColorUsage(false, true)] Color windPale = new Color(1.5f, 1.05f, 1f);
        [SerializeField] Color windBlack = new Color(0.008f, 0.003f, 0.005f);
        [Tooltip("風的快慢：強度 0 與 1（每秒走幾趟）")]
        [SerializeField] Vector2 windSpeed = new Vector2(0.35f, 0.85f);
        [Tooltip("從月亮的幾倍半徑外捲進來")]
        [SerializeField, Min(1f)] float windShell = 2.5f;
        [Tooltip("月亮還小時至少離月面幾公尺")]
        [SerializeField, Min(0f)] float windMinReach = 5f;

        [Header("鐘聲的漣漪")]
        [SerializeField, ColorUsage(false, true)] Color ringColor = new Color(5f, 0.3f, 0.2f);
        [Tooltip("天空的漣漪跑完的秒數")]
        [SerializeField, Min(0.1f)] float ringTime = 1.1f;
        [Tooltip("兩圈回音各慢幾秒")]
        [SerializeField] Vector2 echoDelay = new Vector2(0.14f, 0.32f);
        [Tooltip("星芒與第 1..3 聲鐘的強度")]
        [SerializeField] float[] ringStrength = { 0.45f, 0.65f, 0.95f, 1.4f };
        [SerializeField, ColorUsage(false, true)] Color floorColor = new Color(3f, 0.13f, 0.1f);
        [Tooltip("地上的紅波從中央跑到場邊的秒數")]
        [SerializeField, Min(0.1f)] float floorTime = 0.6f;
        [Tooltip("地上紅波的寬、浪高、離地 (m)")]
        [SerializeField] Vector3 floorSize = new Vector3(0.9f, 0.4f, 0.09f);

        [Header("擲刀的螺旋")]
        [SerializeField, ColorUsage(false, true)] Color helixColor = new Color(3.2f, 0.12f, 0.09f);
        [SerializeField, ColorUsage(false, true)] Color helixHot = new Color(6f, 2.2f, 1.5f);
        [Tooltip("螺旋的半徑 (m)")]
        [SerializeField, Min(0f)] float helixRadius = 1.15f;
        [Tooltip("幾公尺繞一圈")]
        [SerializeField, Min(0.2f)] float helixPitch = 4.5f;
        [Tooltip("螺旋最長幾公尺（尾巴跟著刀往上收）")]
        [SerializeField, Min(1f)] float helixLength = 13f;
        [Tooltip("到最高點後幾秒收完")]
        [SerializeField, Min(0.05f)] float helixFade = 0.3f;
        [Tooltip("每公尺留下幾顆火星")]
        [SerializeField, Min(0f)] float sparksPerMeter = 7f;

        [Header("星芒")]
        [SerializeField, ColorUsage(false, true)] Color starColor = new Color(16f, 14f, 13f);
        [SerializeField, ColorUsage(false, true)] Color starEdge = new Color(5f, 0.28f, 0.2f);
        [Tooltip("星芒的半高 (m)")]
        [SerializeField, Min(0f)] float starSize = 5.5f;
        [Tooltip("亮著的秒數（之後再用一樣久縮掉）")]
        [SerializeField, Min(0.02f)] float starTime = 0.12f;
        [Tooltip("橫光的半長、半寬 (m)")]
        [SerializeField] Vector2 flareSize = new Vector2(15f, 0.16f);
        [SerializeField, Min(0)] int starShards = 26;

        [Header("墜落的火尾")]
        [SerializeField, ColorUsage(false, true)] Color tailOuter = new Color(3f, 0.1f, 0.07f);
        [SerializeField, ColorUsage(false, true)] Color tailMiddle = new Color(6f, 1.1f, 0.5f);
        [SerializeField, ColorUsage(false, true)] Color tailInner = new Color(11f, 9f, 8f);
        [Tooltip("火尾頭的半寬 (m)")]
        [SerializeField, Min(0.1f)] float tailWidth = 2.2f;
        [Tooltip("火尾最長幾公尺")]
        [SerializeField, Min(1f)] float tailLength = 17f;
        [Tooltip("收掉的秒數（尾巴縮進核心）")]
        [SerializeField, Min(0.02f)] float tailFade = 0.12f;
        [Tooltip("每公尺剝落幾片火屑")]
        [SerializeField, Min(0f)] float flakesPerMeter = 7f;

        [Header("爆炸吹開")]
        [Tooltip("雲往外推的 q（1 = 離月亮的角度變成約 2.7 倍）")]
        [SerializeField, Min(0f)] float openPush = 0.25f;
        [Tooltip("吹開後平靜的星空留幾秒")]
        [SerializeField, Min(0f)] float calmTime = 2f;

        const float QMin = -3.9f, QMax = 1.7f, Slope = 1.9f; // 雲渦網格的範圍與螺旋斜率：跟 Builder 一樣（Builder 讀這三個）
        public static Vector3 VortexRange => new Vector3(QMin, QMax, Slope);
        const float RingEnd = 0.6f, OpenFrom = -2.4f, OpenTo = 0.7f; // 漣漪跑到哪裡；吹開從月亮邊緣內側到地平線後面
        const float Closed = -9f;

        MaterialPropertyBlock block;
        Transform blade, tailTarget;
        Vector3 ground, eye, moonNow, tailHead, tailEnd, starAt;
        float field = 16.2f, eyeRadius, moonRadius, target, strength;
        float flow, spin, clock;
        float reveal = Closed, open = -1f, openTime = 1f, calm;
        float ringTimer = -1f, ringAmp, pulse;
        float floorTimer = -1f, floorAmp;
        float helixTop, helixTail, helixAlpha, sparkDebt;
        float starTimer = -1f;
        float tailAlpha, flakeDebt;
        bool sky;

        static readonly int MoonId = Shader.PropertyToID("_Moon"), FlowId = Shader.PropertyToID("_Flow"), RangeId = Shader.PropertyToID("_Range"), WavePId = Shader.PropertyToID("_WaveP"), WaveAId = Shader.PropertyToID("_WaveA"), FadeId = Shader.PropertyToID("_Fade");
        static readonly int DeepId = Shader.PropertyToID("_Deep"), MidId = Shader.PropertyToID("_Mid"), RedId = Shader.PropertyToID("_Red"), RimId = Shader.PropertyToID("_Rim"), HotId = Shader.PropertyToID("_Hot"), StarId = Shader.PropertyToID("_Star");
        static readonly int WindId = Shader.PropertyToID("_Wind"), RedWindId = Shader.PropertyToID("_RedWind"), PaleWindId = Shader.PropertyToID("_PaleWind"), BlackWindId = Shader.PropertyToID("_BlackWind");
        static readonly int ColorId = Shader.PropertyToID("_Color"), EdgeId = Shader.PropertyToID("_Edge"), CentreId = Shader.PropertyToID("_Centre"), PathId = Shader.PropertyToID("_Path"), SizeId = Shader.PropertyToID("_Size"), WaveId = Shader.PropertyToID("_Wave");
        static readonly int HeadId = Shader.PropertyToID("_Head"), TailToId = Shader.PropertyToID("_TailTo"), TailId = Shader.PropertyToID("_Tail"), OuterId = Shader.PropertyToID("_Outer"), MiddleId = Shader.PropertyToID("_Middle"), InnerId = Shader.PropertyToID("_Inner");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            StopAll();
        }

        /// <summary>刀擲出：blade（往上飛的刀）後面拖一條紅色火星螺旋，直到 Apex。</summary>
        public void Begin(Transform blade, Vector3 groundCenter, float fieldRadius)
        {
            StopAll();
            this.blade = blade;
            ground = groundCenter;
            field = fieldRadius;
            if (blade == null) return;
            helixTop = helixTail = blade.position.y;
            helixAlpha = 1f;
        }

        /// <summary>刀到最高點：星芒一閃、一圈漣漪掃過天空，雲渦開始出現。</summary>
        public void Apex(Vector3 position)
        {
            blade = null;
            eye = moonNow = position;
            eyeRadius = moonRadius = 0.5f;
            strength = target = 0f;
            sky = true;
            reveal = 0f;
            open = -1f;
            starAt = position;
            starTimer = 0f;
            for (int i = 0; i < starShards; i++) Shard(sparks, position, Random.onUnitSphere * Random.Range(5f, 15f), Random.Range(0.5f, 1.2f), Random.Range(0.3f, 0.7f));
            Ring(0);
        }

        /// <summary>每幀：月亮現在的位置、半徑，雲渦與風的強度 0..1。</summary>
        public void Follow(Vector3 moon, float moonRadius, float strength)
        {
            moonNow = moon;
            this.moonRadius = moonRadius;
            if (moon.y >= eye.y) eye = moon;
            eyeRadius = Mathf.Max(eyeRadius, moonRadius);
            target = Mathf.Clamp01(strength);
        }

        /// <summary>第 index（1..3）聲鐘：從月亮擴出的漣漪與地上一圈淡淡的紅波，一次比一次強。</summary>
        public void Toll(int index, Vector3 moon, float moonRadius)
        {
            Follow(moon, moonRadius, target);
            Ring(index);
            floorTimer = 0f;
            floorAmp = ringAmp;
        }

        /// <summary>月亮墜落時核心後面白熱的拖尾；target 是 null 時收掉。</summary>
        public void Trail(Transform target)
        {
            if (target != null && tailTarget != target)
            {
                tailHead = tailEnd = target.position;
                tailAlpha = 1f;
                flakeDebt = 0f;
            }
            tailTarget = target;
        }

        /// <summary>爆炸：雲渦從中間被吹開、淡掉。</summary>
        public void BlowOpen(float time)
        {
            tailTarget = null;
            if (!sky) return;
            open = 0f;
            openTime = Mathf.Max(0.05f, time);
            calm = 0f;
            ringTimer = -1f;
        }

        /// <summary>立刻全部收掉（中止、離場）。</summary>
        public void StopAll()
        {
            blade = tailTarget = null;
            sky = false;
            reveal = Closed;
            open = ringTimer = floorTimer = starTimer = -1f;
            helixAlpha = tailAlpha = pulse = strength = target = eyeRadius = sparkDebt = flakeDebt = 0f;
            eye = new Vector3(0f, float.MinValue, 0f);
            Show(vortex, false); Show(ring, false); Show(wind, false); Show(helix, false); Show(star, false); Show(comet, false); Show(floorWave, false);
            if (sparks != null) sparks.Clear(true);
            if (flakes != null) flakes.Clear(true);
        }

        void Ring(int index)
        {
            ringTimer = 0f;
            ringAmp = ringStrength.Length > 0 ? ringStrength[Mathf.Clamp(index, 0, ringStrength.Length - 1)] : 1f;
            pulse = Mathf.Max(pulse, ringAmp);
        }

        // 刀、月亮、核心都在 Update 移動，這裡在它們之後才讀位置
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            clock += dt;
            UpdateHelix(dt);
            UpdateStar(dt);
            UpdateTail(dt);
            UpdateFloor(dt);
            UpdateSky(dt);
        }

        void UpdateSky(float dt)
        {
            if (!sky) return;
            strength = Mathf.MoveTowards(strength, target, strengthSpeed * dt);
            pulse = Mathf.MoveTowards(pulse * Mathf.Exp(-3f * dt), 0f, 0.05f * dt);
            flow += Mathf.Lerp(flowSpeed.x, flowSpeed.y, strength) * (1f + pulse) * dt;
            spin -= Mathf.Lerp(spinSpeed.x, spinSpeed.y, strength) * Mathf.Deg2Rad * dt;
            if (reveal < 1f) reveal = Mathf.Min(1f, reveal + dt / revealTime);

            float alpha = 1f, push = 0f, hole = Closed, stars = 0f;
            if (open >= 0f)
            {
                open = Mathf.Min(1f, open + dt / openTime);
                if (open >= 1f) calm += dt;
                hole = Mathf.Lerp(OpenFrom, OpenTo, open);
                push = openPush * open;
                alpha = 1f - open * open * open;
                stars = open * Mathf.Clamp01((calmTime - calm) / Mathf.Max(0.01f, calmTime * 0.5f));
                if (calm >= calmTime) { sky = false; Show(vortex, false); Show(wind, false); Show(ring, false); return; }
            }

            Vector4 waveP = Vector4.zero, waveA = Vector4.zero;
            if (ringTimer >= 0f)
            {
                ringTimer += dt;
                for (int i = 0; i < 3; i++)
                {
                    float u = Mathf.Clamp01((ringTimer - (i == 0 ? 0f : i == 1 ? echoDelay.x : echoDelay.y)) / ringTime);
                    waveP[i] = 1f - Mathf.Pow(1f - u, 1.8f);
                    waveA[i] = u <= 0f ? 0f : ringAmp * (i == 0 ? 1f : i == 1 ? 0.45f : 0.22f) * Mathf.Pow(1f - u, 1.3f);
                }
                if (ringTimer > ringTime + echoDelay.y) ringTimer = -1f;
            }
            waveA.w = pulse;

            Vector4 moon = eye;
            moon.w = eyeRadius;
            var fade = new Vector4(alpha, push, stars, RingEnd);
            block.Clear();
            block.SetVector(MoonId, moon);
            block.SetVector(FlowId, new Vector4(flow, spin, Slope, strength));
            float grown = 1f - (1f - reveal) * (1f - reveal);
            block.SetVector(RangeId, new Vector4(QMin, QMax, Mathf.Lerp(QMin, QMax + 1.4f, grown), hole));
            block.SetVector(WavePId, waveP);
            block.SetVector(WaveAId, waveA);
            block.SetVector(FadeId, fade);
            block.SetColor(DeepId, cloudDeep);
            block.SetColor(MidId, cloudMid);
            block.SetVector(RedId, cloudRed);
            block.SetVector(RimId, cloudRim);
            block.SetVector(HotId, cloudHot);
            block.SetVector(StarId, starSky);
            Draw(vortex);

            if (ringTimer >= 0f)
            {
                block.Clear();
                block.SetVector(MoonId, moon);
                block.SetVector(WavePId, waveP);
                block.SetVector(WaveAId, waveA);
                block.SetVector(FadeId, fade);
                block.SetVector(ColorId, ringColor);
                Draw(ring);
            }
            else Show(ring, false);

            // 月亮墜落、爆炸後沒有東西可以捲進去
            float blow = open >= 0f || tailTarget != null ? 0f : strength;
            if (blow > 0.01f)
            {
                block.Clear();
                Vector4 now = moonNow;
                now.w = moonRadius;
                windClock += dt * Mathf.Lerp(windSpeed.x, windSpeed.y, strength);
                block.SetVector(MoonId, now);
                block.SetVector(WindId, new Vector4(windClock, blow, windShell, windMinReach));
                block.SetVector(RedWindId, windRed);
                block.SetVector(PaleWindId, windPale);
                block.SetVector(BlackWindId, new Vector4(windBlack.r, windBlack.g, windBlack.b, 0.9f));
                Draw(wind);
            }
            else Show(wind, false);
        }
        float windClock;

        void UpdateHelix(float dt)
        {
            if (helixAlpha <= 0f) return;
            if (blade != null)
            {
                Vector3 p = blade.position;
                float rise = Mathf.Max(0f, p.y - helixTop);
                sparkDebt += rise * sparksPerMeter;
                for (; sparkDebt >= 1f; sparkDebt -= 1f)
                {
                    float y = p.y - rise * Random.value, a = y * Mathf.PI * 2f / helixPitch + (Random.value < 0.5f ? 0f : Mathf.PI);
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Shard(sparks, new Vector3(p.x, y, p.z) + dir * (helixRadius * 0.6f), dir * Random.Range(0.8f, 2.6f) + Vector3.up * Random.Range(-1f, 2.5f), Random.Range(0.3f, 0.6f), Random.Range(0.4f, 0.95f));
                }
                helixTop = Mathf.Max(helixTop, p.y);
                helixTail = Mathf.Max(helixTail, helixTop - helixLength);
                helixAxis = p;
            }
            else
            {
                helixAlpha -= dt / helixFade;
                helixTail = Mathf.MoveTowards(helixTail, helixTop, helixLength / helixFade * dt);
                if (helixAlpha <= 0f) { Show(helix, false); return; }
            }
            if (helixTop - helixTail < 0.05f) return;
            block.Clear();
            block.SetVector(CentreId, new Vector4(helixAxis.x, 0f, helixAxis.z, helixAlpha));
            block.SetVector(PathId, new Vector4(helixTail, helixTop, helixRadius, Mathf.PI * 2f / helixPitch));
            block.SetVector(ColorId, helixColor);
            block.SetVector(HotId, helixHot);
            Draw(helix);
        }
        Vector3 helixAxis;

        void UpdateStar(float dt)
        {
            if (starTimer < 0f) return;
            float u = starTimer / starTime; // 第一格就是最大
            starTimer += dt;
            if (u >= 2f) { starTimer = -1f; Show(star, false); return; }
            float size = u < 1f ? Mathf.Lerp(1f, 0.82f, u) : Mathf.Lerp(0.82f, 0f, (u - 1f) * (u - 1f));
            block.Clear();
            block.SetVector(CentreId, new Vector4(starAt.x, starAt.y, starAt.z, u < 1f ? 1f : 2f - u));
            block.SetVector(SizeId, new Vector4(starSize * size, 0.12f * u, flareSize.x * (0.6f + 0.4f * u), flareSize.y * size));
            block.SetVector(ColorId, starColor);
            block.SetVector(EdgeId, starEdge);
            Draw(star);
        }

        void UpdateTail(float dt)
        {
            if (tailAlpha <= 0f) return;
            if (tailTarget != null)
            {
                Vector3 p = tailTarget.position;
                float moved = Vector3.Distance(p, tailHead);
                flakeDebt += moved * flakesPerMeter;
                for (; flakeDebt >= 1f; flakeDebt -= 1f)
                {
                    Vector3 at = Vector3.Lerp(tailHead, p, Random.value) + Random.insideUnitSphere * tailWidth;
                    Vector3 away = (at - p); away.y = 0f;
                    Shard(flakes, at, away * Random.Range(1f, 3f) + Vector3.up * Random.Range(1f, 6f), Random.Range(0.4f, 1.1f), Random.Range(0.35f, 0.9f));
                }
                tailHead = p;
                Vector3 back = tailEnd - p;
                if (back.magnitude > tailLength) tailEnd = p + back.normalized * tailLength;
            }
            else
            {
                tailAlpha -= dt / tailFade;
                tailEnd = Vector3.MoveTowards(tailEnd, tailHead, tailLength / tailFade * dt);
                if (tailAlpha <= 0f) { Show(comet, false); return; }
            }
            if ((tailEnd - tailHead).sqrMagnitude < 0.01f) return;
            block.Clear();
            block.SetVector(HeadId, new Vector4(tailHead.x, tailHead.y, tailHead.z, tailWidth));
            block.SetVector(TailToId, new Vector4(tailEnd.x, tailEnd.y, tailEnd.z, tailAlpha));
            block.SetVector(TailId, new Vector4(clock % 100f, 0f, 0f, 0f));
            block.SetVector(OuterId, new Vector4(tailOuter.r, tailOuter.g, tailOuter.b, 0.8f));
            block.SetVector(MiddleId, tailMiddle);
            block.SetVector(InnerId, tailInner);
            Draw(comet);
        }

        void UpdateFloor(float dt)
        {
            if (floorTimer < 0f) return;
            floorTimer += dt;
            float u = floorTimer / floorTime;
            if (u >= 1f) { floorTimer = -1f; Show(floorWave, false); return; }
            float front = 1f - (1f - u) * (1f - u) * (0.4f + 0.6f * (1f - u));
            block.Clear();
            block.SetVector(CentreId, new Vector4(ground.x, ground.y, ground.z, floorAmp * Mathf.Clamp01((1f - u) * 2.5f)));
            block.SetVector(WaveId, new Vector4(field * front, floorSize.x, floorSize.y * Mathf.Sqrt(floorAmp), floorSize.z));
            block.SetVector(ColorId, floorColor);
            Draw(floorWave);
        }

        static void Shard(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life)
        {
            if (ps == null) return;
            var e = new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, rotation3D = Random.insideUnitSphere * 180f };
            if (!ps.isPlaying) ps.Play();
            ps.Emit(e, 1);
        }

        void Draw(Renderer r)
        {
            if (r == null) return;
            r.SetPropertyBlock(block);
            Show(r, true);
        }

        static void Show(Renderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }
    }
}
