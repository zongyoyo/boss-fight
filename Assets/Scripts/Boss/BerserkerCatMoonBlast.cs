using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月的斬擊、吸入、爆炸、衝擊波與餘燼（Dec 25）：只有外觀，由墜月招式呼叫，衝擊波的半徑就是判定的半徑（SetRing）。
    /// 每一種效果是一個預先建好的網格，這裡只推進時間、把時間與半徑交給 shader；時間都用 Time.deltaTime，跟著慢動作。
    /// 位置在 shader 裡用世界座標算，所以掛在會移動的刀月底下也不會被帶走。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoonBlast : MonoBehaviour
    {
        [Header("物件（Builder 接）")]
        [Tooltip("刀痕")] [SerializeField] Renderer cut;
        [Tooltip("刀痕噴出的火花")] [SerializeField] Renderer cutSparks;
        [Tooltip("刀尖的星芒")] [SerializeField] Renderer cutGlint;
        [Tooltip("被吸進來的光絲與碎石")] [SerializeField] Renderer implodeBits;
        [Tooltip("收縮的黑環")] [SerializeField] Renderer lens;
        [Tooltip("吸到最後的星")] [SerializeField] Renderer implodeStar;
        [Tooltip("地上的裂紋")] [SerializeField] Renderer cracks;
        [Tooltip("中央的彎月焦痕")] [SerializeField] Renderer scorch;
        [Tooltip("爆炸頭兩格的稜刺閃光")] [SerializeField] Renderer flash;
        [Tooltip("光罩碎片、火塊、火星")] [SerializeField] Renderer burst;
        [Tooltip("往天上推開的氣浪（薄環）")] [SerializeField] Renderer halo;
        [Tooltip("光刃")] [SerializeField] Renderer blades;
        [Tooltip("衝擊波掀起的碎石與塵")] [SerializeField] Renderer wave;
        [Tooltip("衝擊波的浪頭")] [SerializeField] Renderer crest;
        [Tooltip("飄落的灰與火星")] [SerializeField] Renderer ash;
        [Tooltip("爆炸照亮場地的光（不投影子）")] [SerializeField] Light blastLight;

        [Header("斬月")]
        [Tooltip("刀痕的傾斜（度，從觀看的人看過去逆時針）")] [SerializeField] float cutAngle = -24f;
        [Tooltip("刀痕半長是月半徑的幾倍")] [Min(1f)] [SerializeField] float cutReach = 1.5f;
        [Tooltip("刀痕中心往下移月半徑的幾成（玩家只看得到月亮的下半）")] [SerializeField] float cutDrop = 0.3f;
        [Tooltip("從一端劃到另一端的秒數")] [Min(0.01f)] [SerializeField] float cutSweep = 0.06f;
        [Tooltip("刀痕半寬：剛劃過、裂開後 (m)")] [SerializeField] Vector2 cutWidth = new Vector2(0.4f, 1.15f);

        [Header("吸入")]
        [Tooltip("黑環一開始的半徑 (m)")] [Min(0f)] [SerializeField] float lensRadius = 8f;
        [Tooltip("最後的星有多大 (m)")] [Min(0f)] [SerializeField] float starSize = 9f;

        [Header("爆炸")]
        [Tooltip("稜刺閃光的大小：第一格、消失前 (m)")] [SerializeField] Vector2 flashSize = new Vector2(12f, 23f);
        [Tooltip("稜刺閃光的秒數")] [Min(0.01f)] [SerializeField] float flashTime = 0.085f;
        [Tooltip("氣浪的半徑 (m) 與秒數")] [SerializeField] float haloRadius = 34f;
        [Min(0.01f)] [SerializeField] float haloTime = 0.26f;
        [Tooltip("碎塊與光刃最多算幾秒")] [Min(0.1f)] [SerializeField] float burstTime = 1.5f;
        [Tooltip("浪頭高度：中央、場邊 (m)")] [SerializeField] Vector2 crestHeight = new Vector2(3.8f, 3f);
        [Tooltip("裂紋發光的拖尾長度 (m)")] [Min(0.1f)] [SerializeField] float crackTrail = 6f;
        [Tooltip("爆炸的光：最亮、之後的餘光")] [SerializeField] Vector2 lightPower = new Vector2(2600f, 420f);
        [SerializeField] Color lightWhite = new Color(1f, 0.86f, 0.8f), lightRed = new Color(1f, 0.14f, 0.09f);

        [Header("餘燼")]
        [Tooltip("灰飄幾秒")] [Min(0.5f)] [SerializeField] float ashTime = 4.6f;
        [Tooltip("焦痕冷卻的秒數")] [Min(0.1f)] [SerializeField] float scorchCool = 3.8f;
        [Tooltip("焦痕與裂紋的黑留多久、再用幾秒淡掉")] [SerializeField] Vector2 scorchHold = new Vector2(5f, 2f);

        static readonly int OriginId = Shader.PropertyToID("_Origin"), TimeId = Shader.PropertyToID("_T"), DurationId = Shader.PropertyToID("_Duration"),
            FrontId = Shader.PropertyToID("_Front"), SpeedId = Shader.PropertyToID("_Speed"), HeightId = Shader.PropertyToID("_Height"), GlowId = Shader.PropertyToID("_Glow"),
            FadeId = Shader.PropertyToID("_Fade"), LengthId = Shader.PropertyToID("_Length"), WidthId = Shader.PropertyToID("_Width"), HeadId = Shader.PropertyToID("_Head"),
            TrailId = Shader.PropertyToID("_Trail"), DrainId = Shader.PropertyToID("_Drain"), HeatId = Shader.PropertyToID("_Heat"), DarkId = Shader.PropertyToID("_Dark");

        const float Off = -1f;
        MaterialPropertyBlock block;
        Transform moon;
        Vector3 viewer, implodePoint, blastPoint, ground;
        float cutTime, cutDuration, implodeTime, implodeDuration, blastTime, ashAge, scorchAge;
        float moonRadius, front, waveSpeed, field;
        bool ringing;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            StopAll();
        }

        /// <summary>斬月：從 viewer 看過去橫過月面的一道白熱刀痕，跟著 moon，time 秒內淡掉。</summary>
        public void Cut(Transform moon, float moonRadius, Vector3 viewer, float time)
        {
            this.moon = moon;
            this.moonRadius = moonRadius;
            this.viewer = viewer;
            cutDuration = Mathf.Max(cutSweep * 1.5f, time);
            cutTime = 0f;
            DrawCut();
        }

        /// <summary>刀痕還在時每幀可以給月亮現在的半徑（月亮墜落變小，刀痕跟著縮）；不給就用一開始的。</summary>
        public void SetCutRadius(float radius) => moonRadius = Mathf.Max(0.1f, radius);

        /// <summary>吸入：四周的光、塵、碎石被吸進 point（慢動作中，seconds 是遊戲時間）。</summary>
        public void Implode(Vector3 point, float seconds)
        {
            implodePoint = point;
            implodeDuration = Mathf.Max(0.02f, seconds);
            implodeTime = 0f;
            DrawImplode();
        }

        /// <summary>爆炸：閃光、光柱、火球；衝擊波的半徑由 SetRing 每幀給。</summary>
        public void Blast(Vector3 point, Vector3 ground, float fieldRadius, float ringTime)
        {
            EndImplode();
            blastPoint = point;
            this.ground = ground;
            field = Mathf.Max(1f, fieldRadius);
            waveSpeed = field / Mathf.Max(0.05f, ringTime);
            front = blastTime = 0f;
            scorchAge = 0f;
            ringing = true;
            DrawBlast();
            DrawWave();
        }

        /// <summary>每幀：衝擊波現在的半徑 (m，就是判定的半徑) 與進度 0..1。</summary>
        public void SetRing(float radius, float progress)
        {
            if (blastTime < 0f) return;
            front = Mathf.Max(front, radius);
            ringing = progress < 1f;
            DrawWave();
        }

        /// <summary>餘燼：月亮的灰與火星慢慢飄落、中央的焦痕冷卻。</summary>
        public void Aftermath(Vector3 ground, float fieldRadius)
        {
            this.ground = ground;
            if (scorchAge < 0f) scorchAge = 0f;
            ashAge = 0f;
            DrawAsh();
        }

        /// <summary>立刻全部收掉（中止、離場）。</summary>
        public void StopAll()
        {
            cutTime = implodeTime = blastTime = ashAge = scorchAge = Off;
            ringing = false;
            moon = null;
            foreach (var r in new[] { cut, cutSparks, cutGlint, implodeBits, lens, implodeStar, cracks, scorch, flash, burst, halo, blades, wave, crest, ash }) Show(r, false);
            if (blastLight != null) blastLight.enabled = false;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (cutTime >= 0f) { cutTime += dt; DrawCut(); }
            if (implodeTime >= 0f) { implodeTime += dt; DrawImplode(); }
            if (blastTime >= 0f)
            {
                blastTime += dt;
                if (!ringing) front += waveSpeed * dt; // 這一格招式沒給半徑（跑完了或中途停了）：照原本的速度自己收尾
                ringing = false;
                DrawBlast();
                DrawWave();
            }
            if (scorchAge >= 0f) { scorchAge += dt; DrawGround(); }
            if (ashAge >= 0f) { ashAge += dt; DrawAsh(); }
        }

        // ---------- 各段 ----------

        void DrawCut()
        {
            float u = cutTime / cutDuration;
            bool on = u < 1f && moon != null;
            Show(cut, on); Show(cutSparks, on); Show(cutGlint, on && cutTime < cutSweep * 1.6f);
            if (!on) { cutTime = Off; return; }
            float radius = moonRadius;
            Vector3 to = (viewer - moon.position).normalized;
            Quaternion face = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0f, 0f, cutAngle);
            Vector3 at = moon.position + to * (radius * 1.04f) + Vector3.down * (radius * cutDrop);
            float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cutSweep, cutDuration * 0.55f, cutTime)), shut = Mathf.InverseLerp(1f, 0.5f, u);
            Pose(cut, at, face, radius * cutReach);
            Begin(at);
            block.SetFloat(HeadId, Mathf.Clamp01(cutTime / cutSweep + 0.45f));
            block.SetFloat(WidthId, Mathf.Lerp(cutWidth.x, cutWidth.y, open) * shut / (radius * cutReach));
            block.SetFloat(FadeId, 1f); // 不變淡，直接收成一條線
            cut.SetPropertyBlock(block);
            Pose(cutSparks, at, face, radius * cutReach);
            Begin(at);
            block.SetFloat(TimeId, cutTime);
            block.SetFloat(GlowId, 0.5f);
            cutSparks.SetPropertyBlock(block);
            float head = Mathf.Clamp01(cutTime / cutSweep + 0.45f) * 2f - 1f;
            Begin(at + face * new Vector3(head * radius * cutReach * 0.96f, 0f, 0.2f));
            block.SetFloat(LengthId, 4.5f);
            block.SetFloat(FadeId, 1f);
            cutGlint.SetPropertyBlock(block);
        }

        void DrawImplode()
        {
            float u = implodeTime / implodeDuration;
            bool on = u < 1.25f; // 招式晚一格才爆炸時星還在
            Show(implodeBits, on); Show(lens, on && u < 0.96f); Show(implodeStar, on && u > 0.6f);
            if (!on) { EndImplode(); return; }
            Begin(implodePoint);
            block.SetFloat(TimeId, implodeTime);
            block.SetFloat(DurationId, implodeDuration);
            block.SetFloat(GlowId, 1f + 2f * u);
            implodeBits.SetPropertyBlock(block);
            Begin(implodePoint);
            block.SetFloat(LengthId, lensRadius * Mathf.Pow(Mathf.Clamp01(1f - u), 1.6f) + 0.05f);
            block.SetFloat(FadeId, Mathf.Clamp01(u * 6f));
            lens.SetPropertyBlock(block);
            Begin(implodePoint);
            float grow = Mathf.InverseLerp(0.6f, 1f, u);
            block.SetFloat(LengthId, starSize * grow * grow);
            block.SetFloat(FadeId, 1f);
            implodeStar.SetPropertyBlock(block);
            if (blastTime < 0f && scorchAge < 0f)
            {
                Show(cracks, true); // 光順著地上的裂紋被抽走
                Begin(new Vector3(implodePoint.x, 0.07f, implodePoint.z));
                block.SetFloat(FrontId, 0f);
                block.SetFloat(TrailId, 1f);
                block.SetFloat(DrainId, Mathf.Lerp(13f, 0.6f, u));
                cracks.SetPropertyBlock(block);
            }
        }

        void EndImplode()
        {
            implodeTime = Off;
            Show(implodeBits, false); Show(lens, false); Show(implodeStar, false);
            if (blastTime < 0f && scorchAge < 0f) Show(cracks, false);
        }

        void DrawBlast()
        {
            float t = blastTime;
            bool on = t < burstTime;
            Show(flash, t < flashTime); Show(burst, on); Show(blades, t < 0.36f); Show(halo, t < haloTime);
            if (blastLight != null) blastLight.enabled = on;
            if (!on) { blastTime = Off; Show(wave, false); Show(crest, false); return; }
            float f = Mathf.Clamp01(t / flashTime);
            Pose(flash, blastPoint, Quaternion.Euler(0f, 37f * f, 0f), Mathf.Lerp(flashSize.x, flashSize.y, f));
            Begin(blastPoint);
            block.SetFloat(FadeId, 1f - f * f);
            flash.SetPropertyBlock(block);
            Pose(burst, blastPoint, Quaternion.identity, 1f);
            Begin(ground + Vector3.up * 0.4f);
            block.SetFloat(TimeId, t);
            block.SetFloat(GlowId, Glow(t));
            burst.SetPropertyBlock(block);
            Begin(blastPoint);
            block.SetFloat(TimeId, t);
            block.SetFloat(LengthId, 1f);
            block.SetFloat(WidthId, 1f);
            block.SetFloat(FadeId, 1f);
            blades.SetPropertyBlock(block);
            Begin(blastPoint);
            float push = Mathf.Clamp01(t / haloTime);
            block.SetFloat(LengthId, haloRadius * (0.12f + 0.88f * Mathf.Sqrt(push)));
            block.SetFloat(FadeId, 1f - push);
            halo.SetPropertyBlock(block);
            if (blastLight == null) return;
            blastLight.transform.position = ground + Vector3.up * 4f;
            float fade = Mathf.Clamp01(1f - t / burstTime);
            blastLight.intensity = Mathf.Lerp(lightPower.y * fade * fade, lightPower.x, Mathf.Exp(-t * 14f));
            blastLight.color = Color.Lerp(lightRed, lightWhite, Mathf.Exp(-t * 9f));
        }

        void DrawWave()
        {
            if (blastTime < 0f) return;
            float over = Mathf.Max(0f, front - field) / 2.5f; // 跑出場地後浪頭落下去
            bool rolling = over < 1f && front > 0.4f;
            Show(wave, true); Show(crest, rolling);
            Begin(ground);
            block.SetFloat(FrontId, front);
            block.SetFloat(SpeedId, waveSpeed);
            block.SetFloat(GlowId, Glow(blastTime));
            wave.SetPropertyBlock(block);
            if (!rolling) return;
            Begin(ground);
            block.SetFloat(FrontId, front);
            block.SetFloat(TimeId, blastTime);
            block.SetFloat(HeightId, Mathf.Lerp(crestHeight.x, crestHeight.y, front / field) * Mathf.Clamp01(0.35f + front / 3f) * (1f - over));
            block.SetFloat(GlowId, Glow(blastTime));
            crest.SetPropertyBlock(block);
        }

        void DrawGround()
        {
            float t = scorchAge, dark = 1f - Mathf.InverseLerp(scorchHold.x, scorchHold.x + scorchHold.y, t);
            bool on = dark > 0f;
            Show(scorch, on); Show(cracks, on);
            if (!on) { scorchAge = Off; return; }
            Begin(ground + Vector3.up * 0.075f);
            block.SetFloat(HeatId, 1.35f * Mathf.Pow(1f - Mathf.Clamp01(t / scorchCool), 1.3f));
            block.SetFloat(DarkId, dark);
            scorch.SetPropertyBlock(block);
            Begin(ground + Vector3.up * 0.07f);
            block.SetFloat(FrontId, blastTime >= 0f ? front : field * 3f);
            block.SetFloat(TrailId, crackTrail);
            block.SetFloat(DrainId, 0f);
            block.SetFloat(DarkId, dark * (1f - Mathf.InverseLerp(1f, 3f, t))); // 裂紋先淡掉，只留中央的彎月
            cracks.SetPropertyBlock(block);
        }

        void DrawAsh()
        {
            bool on = ashAge < ashTime;
            Show(ash, on);
            if (!on) { ashAge = Off; return; }
            Begin(ground);
            block.SetFloat(TimeId, ashAge);
            block.SetFloat(GlowId, 0.6f * Mathf.Clamp01(1f - ashAge / 2f));
            ash.SetPropertyBlock(block);
        }

        // ---------- 共用 ----------

        static float Glow(float t) => 1.2f + 7f * Mathf.Exp(-t * 6f);

        void Begin(Vector3 origin)
        {
            block.Clear();
            block.SetVector(OriginId, origin);
        }

        static void Pose(Renderer r, Vector3 position, Quaternion rotation, float scale)
        {
            r.transform.SetPositionAndRotation(position, rotation);
            r.transform.localScale = Vector3.one * scale;
        }

        static void Show(Renderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }
    }
}
