using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.Cutscene
{
    /// <summary>
    /// OIIA 大迴旋的舞台（場景物件，Editor/GrandSpinStageBuilder 建）：只訂閱 GrandSpinMove.OnCue 與 Boss 的階段、倒下，不影響判定。
    /// 停住：四周暗下來、一盞聚光燈打在貓身上，鏡頭靠近一點、環境音壓低。升空：雲捲成漩渦、雨橫飛、落葉與旋風捲起來，鏡頭拉遠抬高看向場地中央（貓、大字和地上的圈都在畫面裡）。
    /// 每一拍：大字 O、I、I 拼起來，天空跟著滴答一圈一圈亮。安靜：全部定住、聲音全停。落地：A 出現就跟著整排炸飛，雲被衝開。
    /// 狂暴開始後天上留下變淡的紅色漩渦、法陣慢慢轉，Boss 倒下時散掉。中途被打斷（Aborted）時全部收回。這裡的數字全是視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class GrandSpinStage : MonoBehaviour
    {
        [Header("訂閱")]
        [SerializeField] BossController boss;
        [SerializeField] GrandSpinMove move;

        [Header("場景物件")]
        [SerializeField] ArenaAtmosphere atmosphere;
        [SerializeField] MagicCircle magicCircle;
        [SerializeField] CameraController cameraController;
        [SerializeField] AudioManager audioManager;
        [Tooltip("主鏡頭：雲渦的風眼一直在場地中央的後面")]
        [SerializeField] Transform viewCamera;

        [Header("這個物件底下的（Builder 接）")]
        [SerializeField] SpinLetters letters;
        [Tooltip("天空的雲渦（材質 BossFight/Moon Sky Vortex）")]
        [SerializeField] Renderer vortex;
        [Tooltip("繞著貓轉的旋風帶，一條一個物件")]
        [SerializeField] Renderer[] gusts = new Renderer[0];
        [Tooltip("被捲起來的落葉")]
        [SerializeField] ParticleSystem leaves;
        [Tooltip("貓身上的紅光")]
        [SerializeField] Light glow;
        [Tooltip("停住看人時，從正上方打在貓身上的聚光燈")]
        [SerializeField] Light spot;
        [Min(0f)] [SerializeField] float spotIntensity = 240f;

        [Header("雲渦")]
        [Tooltip("風眼：從鏡頭看過去在場地中央後面多遠、多高、多大 (m)")]
        [SerializeField] Vector3 eye = new Vector3(26f, 27f, 5f);
        [Tooltip("留下來的漩渦：風眼多遠、多高、多大 (m)；低一點，平常的鏡頭才看得到")]
        [SerializeField] Vector3 lingerEye = new Vector3(40f, 21f, 6f);
        [SerializeField] Color cloudDeep = new Color(0.03f, 0.012f, 0.02f);
        [SerializeField] Color cloudMid = new Color(0.12f, 0.018f, 0.03f);
        [SerializeField, ColorUsage(false, true)] Color cloudRed = new Color(0.4f, 0.03f, 0.035f);
        [SerializeField, ColorUsage(false, true)] Color cloudRim = new Color(1.3f, 0.09f, 0.07f);
        [SerializeField, ColorUsage(false, true)] Color cloudHot = new Color(4f, 1f, 0.6f);
        [Tooltip("雲沿著雲臂往風眼流的速度、整體轉速（度/秒）：每一拍（升空、O、I、I）")]
        [SerializeField] float[] flowSpeed = { 0.16f, 0.24f, 0.36f, 0.55f };
        [SerializeField] float[] turnSpeed = { 14f, 24f, 40f, 66f };
        [Tooltip("落地後大字撐多久才被炸飛（秒）：看得到完整的 O I I A")]
        [Min(0f)] [SerializeField] float shatterDelay = 0.2f;
        [Tooltip("衝擊波把天空吹開的時間、停多久才慢慢合起來（秒）")]
        [SerializeField] Vector2 openTime = new Vector2(0.55f, 1.1f);
        [Tooltip("合起來的時間（秒）")]
        [Min(0.1f)] [SerializeField] float healTime = 2.6f;

        [Header("留下來的漩渦（狂暴）")]
        [Tooltip("雲渦的不透明度、場地天色變紅的程度")]
        [SerializeField] Vector2 linger = new Vector2(0.8f, 0.4f);
        [Tooltip("法陣留著慢慢轉（度/秒）")]
        [SerializeField] float lingerSpin = 5f;
        [Tooltip("Boss 倒下時散掉的時間（秒）")]
        [Min(0.1f)] [SerializeField] float dissolveTime = 2.5f;

        [Header("旋風帶、落葉")]
        [Tooltip("旋風帶轉的速度（度/秒）：每一拍")]
        [SerializeField] float[] gustSpeed = { 160f, 260f, 380f, 560f };
        [SerializeField, ColorUsage(true, true)] Color gustColor = new Color(1.5f, 0.35f, 0.3f, 0.5f);
        [Tooltip("落葉每秒幾片：每一拍")]
        [SerializeField] float[] leafRate = { 26f, 40f, 60f, 85f };

        [Header("鏡頭")]
        [Tooltip("停住：從玩家頭上看過去，靠近貓的臉")]
        [SerializeField] CameraFraming stareFraming = new CameraFraming(-1f, 6f, 0.2f, 1f, -9f);
        [Tooltip("升空到落地：拉遠抬高；後面沒有空間時（場地邊緣）照比例變少，不會退進樹林裡")]
        [SerializeField] CameraFraming spinFraming = new CameraFraming(5f, 17f, 2.2f, 0.8f, 13f);
        [Tooltip("鎖定時看的高度 (m)：鎖定鏡頭會跟著貓往上抬，這裡扣回來，腳邊的圈才看得到")]
        [SerializeField] float lockedLook = 2.6f;
        [Tooltip("後面沒有空間時：視野再加多少（度）、自由視角看的點剩多高 (m)")]
        [SerializeField] Vector2 tight = new Vector2(13f, 0.65f);
        [Tooltip("鏡頭最多退到離場地中央多遠 (m)、原本離玩家多遠 (m)")]
        [SerializeField] Vector2 cameraRoom = new Vector2(11.6f, 6f);
        [Tooltip("安靜的那一瞬間往裡推")]
        [SerializeField] CameraFraming silenceFraming = new CameraFraming(-1.6f, 0f, 0f, 0f, -8f);
        [Tooltip("落地那一下往外彈")]
        [SerializeField] CameraFraming slamFraming = new CameraFraming(1.2f, 0f, 0f, 0f, 8f);
        [Tooltip("看向場地中央的平滑時間、玩家放開視角多久後接著轉（秒）、離中央多近時不轉 (m)")]
        [SerializeField] Vector3 focus = new Vector3(0.35f, 1.2f, 2.5f);

        [Header("明暗（全域 Volume）")]
        [SerializeField] float volumePriority = 45f;
        [Tooltip("停住看人時：暗角、曝光")]
        [SerializeField] Vector2 stareLook = new Vector2(0.42f, -0.55f);
        [Tooltip("旋轉時：暗角、曝光")]
        [SerializeField] Vector2 spinLook = new Vector2(0.3f, 0.1f);
        [Tooltip("安靜時：暗角、曝光")]
        [SerializeField] Vector2 silenceLook = new Vector2(0.5f, -0.7f);
        [Tooltip("落地那一格的曝光與收掉的時間（秒）")]
        [SerializeField] Vector2 flash = new Vector2(1.5f, 0.32f);
        [Tooltip("紅光的亮度：平常、每一拍亮的那一下")]
        [SerializeField] Vector2 glowIntensity = new Vector2(26f, 90f);

        const string StareKey = "oiia.spinStare", SpinKey = "oiia.spin", SilenceKey = "oiia.spinSilence", SlamKey = "oiia.spinSlam";
        static readonly string[] AllKeys = { StareKey, SpinKey, SilenceKey, SlamKey };
        const float Closed = -9f, OpenFrom = -2.6f, OpenTo = 0.8f, RingEnd = 0.6f; // 雲渦吹開的範圍、漣漪走到哪裡（MoonSkyVortex.shader 的 q）

        static readonly int MoonId = Shader.PropertyToID("_Moon"), FlowId = Shader.PropertyToID("_Flow"), RangeId = Shader.PropertyToID("_Range"), WavePId = Shader.PropertyToID("_WaveP"), WaveAId = Shader.PropertyToID("_WaveA"), FadeId = Shader.PropertyToID("_Fade");
        static readonly int DeepId = Shader.PropertyToID("_Deep"), MidId = Shader.PropertyToID("_Mid"), RedId = Shader.PropertyToID("_Red"), RimId = Shader.PropertyToID("_Rim"), HotId = Shader.PropertyToID("_Hot"), BaseColorId = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock block;
        Volume volume;
        VolumeProfile profile;
        ColorAdjustments colors;
        Vignette vignette;
        float whirl, whirlTarget, whirlRate = 1f;      // 場地天色與旋風
        float cover, coverTarget, coverRate = 1f;      // 雲渦的不透明度
        float gust, gustTarget;                        // 旋風帶與落葉
        float flow, turn, grown, open = -1f, healing, pulse, ripple = -1f, hush, hushTarget, white, slamTimer = -1f;
        float stare, stareTarget, low;                 // low：風眼從大招的位置移到留下來的位置
        float roomDistance, roomShare, roomDistanceVelocity, roomShareVelocity;
        float[] gustAngle;
        int beat;
        bool still, lingering, pulledBack, berserk; // berserk：已經進入狂暴，漩渦要留著

        /// <summary>漩渦現在多濃 0..1（驗收讀）。</summary>
        public float Cover => cover;
        public bool Lingering => lingering;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            gustAngle = new float[gusts.Length];
            for (int i = 0; i < gusts.Length; i++) gustAngle[i] = i * 137.5f;
            volume = gameObject.AddComponent<Volume>();
            volume.hideFlags = HideFlags.DontSave;
            volume.isGlobal = true;
            volume.priority = volumePriority;
            volume.weight = 0f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            colors = profile.Add<ColorAdjustments>();
            vignette = profile.Add<Vignette>();
            volume.sharedProfile = profile;
            Draw();
        }

        void OnDestroy()
        {
            if (profile == null) return;
            foreach (var c in profile.components) if (c != null) Destroy(c);
            Destroy(profile);
        }

        void OnEnable()
        {
            if (move != null) move.OnCue += HandleCue;
            if (boss == null) return;
            boss.OnPhaseChanged += HandlePhaseChanged;
            boss.OnStateChanged += HandleStateChanged;
        }

        void OnDisable()
        {
            if (move != null) move.OnCue -= HandleCue;
            if (boss == null) return;
            boss.OnPhaseChanged -= HandlePhaseChanged;
            boss.OnStateChanged -= HandleStateChanged;
        }

        // ---------- 時機 ----------

        void HandleCue(GrandSpinCue cue, int index, float seconds)
        {
            switch (cue)
            {
                case GrandSpinCue.Stare:
                    Frame(StareKey, stareFraming, 0.35f);
                    Hush(0.12f, 0.1f);
                    stareTarget = 1f;
                    break;
                case GrandSpinCue.Rise:
                    stareTarget = 0f;
                    Clear(StareKey, 0.3f);
                    pulledBack = true;
                    FitCamera(0f);
                    Frame(SpinKey, Fitted(), seconds * 0.55f);
                    if (cameraController != null) cameraController.SetFocus(transform.position, focus.x, focus.y, focus.z);
                    Hush(1f, 0.5f);
                    beat = 0;
                    still = lingering = false;
                    open = -1f;
                    grown = low = 0f;
                    Whirl(1f, seconds);
                    Cover01(1f, seconds * 0.6f);
                    gustTarget = 1f;
                    break;
                case GrandSpinCue.Beat:
                    beat = index + 1;
                    if (letters != null) letters.Show(index);
                    ripple = 0f;
                    pulse = 1f;
                    break;
                case GrandSpinCue.Tick:
                    pulse = Mathf.Max(pulse, 0.5f);
                    if (index > 0 && letters != null) letters.Pulse(0.55f);
                    break;
                case GrandSpinCue.BeatEnd:
                    pulse = 1f;
                    if (letters != null) letters.Pulse(1f);
                    break;
                case GrandSpinCue.Silence:
                    still = true;
                    hushTarget = 1f;
                    Hush(0f, 0.04f);
                    Frame(SilenceKey, silenceFraming, seconds);
                    break;
                case GrandSpinCue.Fall:
                    if (letters != null) letters.Show(3);
                    break;
                case GrandSpinCue.Slam:
                    still = false;
                    hush = hushTarget = 0f;
                    white = 1f;
                    open = healing = 0f;
                    slamTimer = 0f;
                    gustTarget = 0f;
                    Hush(1f, 0.3f);
                    Clear(SilenceKey, 0.08f);
                    Frame(SlamKey, slamFraming, 0.06f);
                    Whirl(linger.y, 1.2f);
                    if (letters != null) letters.Pulse(1f);
                    break;
                case GrandSpinCue.Topple:
                    pulledBack = false;
                    Clear(SlamKey, 0.5f);
                    Clear(SpinKey, 0.9f);
                    if (cameraController != null) cameraController.ClearFocus();
                    if (berserk) Linger(); // 已經狂暴又出一次（F3）
                    else Whirl(0f, 2f);    // 狂暴開始時 HandlePhaseChanged 再叫回來；狂暴前單獨出（F3）就散掉
                    break;
                case GrandSpinCue.Aborted:
                    Dissolve(1f);
                    break;
            }
        }

        // 進入「有進場招式」的階段 = 大迴旋剛結束的狂暴：漩渦留著
        void HandlePhaseChanged(BossPhaseData phase)
        {
            if (phase.entryMove == null || move == null || phase.entryMove != move.Data) return;
            berserk = true;
            Linger();
        }

        void Linger()
        {
            lingering = true;
            Whirl(linger.y, 1.5f);
            Cover01(linger.x, healTime);
            if (magicCircle != null) magicCircle.SetIdleSpin(lingerSpin);
        }

        void HandleStateChanged(BossState state)
        {
            if (state == BossState.Defeated) Dissolve(dissolveTime);
        }

        void Dissolve(float seconds)
        {
            lingering = still = berserk = false;
            hushTarget = gustTarget = stareTarget = 0f;
            slamTimer = -1f;
            pulledBack = false;
            Whirl(0f, seconds);
            Cover01(0f, seconds);
            Hush(1f, 0.5f);
            foreach (var key in AllKeys) Clear(key, 0.6f);
            if (cameraController != null) cameraController.ClearFocus();
            if (letters != null) letters.Hide();
            if (magicCircle != null) magicCircle.SetIdleSpin(0f);
        }

        void Whirl(float target, float seconds)
        {
            whirlTarget = target;
            whirlRate = 1f / Mathf.Max(0.01f, seconds);
        }

        void Cover01(float target, float seconds)
        {
            coverTarget = target;
            coverRate = 1f / Mathf.Max(0.01f, seconds);
        }

        void Hush(float level, float seconds)
        {
            if (audioManager != null) audioManager.SetAmbientLevel(level, seconds);
        }

        void Frame(string key, CameraFraming framing, float seconds)
        {
            if (cameraController != null) cameraController.SetFraming(key, framing, seconds);
        }

        // 玩家背後（鏡頭那一側）還有多少空間：鏡頭留在場地上空，不然整個畫面會被樹冠擋住
        void FitCamera(float dt)
        {
            if (viewCamera == null || boss == null || boss.Target == null) return;
            Vector3 p = boss.Target.position - transform.position, back = -viewCamera.forward;
            p.y = back.y = 0f;
            back.Normalize();
            float along = Vector3.Dot(p, back), room = Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, along * along - p.sqrMagnitude + cameraRoom.x * cameraRoom.x)) - along);
            float share = Mathf.Clamp01(room / (cameraRoom.x * 0.6f)), pitch = (12f + spinFraming.pitch * share) * Mathf.Deg2Rad;
            float distance = Mathf.Clamp(room / Mathf.Cos(pitch) - cameraRoom.y, -1.5f, spinFraming.distance);
            if (dt <= 0f)
            {
                roomShare = share;
                roomDistance = distance;
                roomShareVelocity = roomDistanceVelocity = 0f;
                return;
            }
            roomShare = Mathf.SmoothDamp(roomShare, share, ref roomShareVelocity, 0.3f, float.PositiveInfinity, dt);
            roomDistance = Mathf.SmoothDamp(roomDistance, distance, ref roomDistanceVelocity, 0.3f, float.PositiveInfinity, dt);
        }

        CameraFraming Fitted()
        {
            // 鎖定鏡頭看的是玩家與貓的中間：貓升高、砸下來時補回去，大字和地面一直在畫面裡
            bool locked = cameraController != null && cameraController.CurrentTarget != null;
            float look = locked ? lockedLook - 0.5f * (boss.transform.position.y - transform.position.y) : Mathf.Lerp(tight.y, spinFraming.lookHeight, roomShare);
            return new CameraFraming(roomDistance, spinFraming.pitch * roomShare, look, spinFraming.riseHeight, spinFraming.fov + tight.x * (1f - roomShare));
        }

        void Clear(string key, float seconds)
        {
            if (cameraController != null) cameraController.ClearFraming(key, seconds);
        }

        // ---------- 每幀 ----------

        static float At(float[] values, int index) => values.Length > 0 ? values[Mathf.Clamp(index, 0, values.Length - 1)] : 0f;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            whirl = Mathf.MoveTowards(whirl, whirlTarget, whirlRate * dt);
            cover = Mathf.MoveTowards(cover, coverTarget, coverRate * dt);
            gust = Mathf.MoveTowards(gust, gustTarget, dt / 0.6f);
            hush = Mathf.MoveTowards(hush, hushTarget, dt / 0.08f);
            stare = Mathf.MoveTowards(stare, stareTarget, dt / 0.12f);
            white = Mathf.MoveTowards(white, 0f, dt / Mathf.Max(0.01f, flash.y));
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 2.6f);
            if (ripple >= 0f) ripple = ripple + dt / 1.2f > 1f ? -1f : ripple + dt / 1.2f;
            if (slamTimer >= 0f)
            {
                slamTimer += dt;
                if (slamTimer > 0.14f) Clear(SlamKey, 0.5f);
                if (slamTimer >= shatterDelay)
                {
                    if (letters != null) letters.Shatter(transform.position);
                    slamTimer = -1f;
                }
            }
            if (pulledBack)
            {
                FitCamera(dt);
                if (cameraController != null) cameraController.UpdateFraming(SpinKey, Fitted());
            }
            low = Mathf.MoveTowards(low, lingering ? 1f : 0f, dt);
            if (open >= 0f) TickOpen(dt);
            grown = Mathf.MoveTowards(grown, 1f, dt / 1.3f);
            if (!still)
            {
                float quick = lingering ? 0.35f : 1f;
                flow += At(flowSpeed, beat) * quick * dt;
                turn -= At(turnSpeed, beat) * quick * Mathf.Deg2Rad * dt;
                for (int i = 0; i < gustAngle.Length; i++) gustAngle[i] = Mathf.Repeat(gustAngle[i] + At(gustSpeed, beat) * (1f - 0.09f * (i % 4)) * dt, 360f);
            }
            Draw();
        }

        // 衝擊波把雲吹開，停一下再慢慢合起來（留下來的漩渦）；沒有要留就一路散掉
        void TickOpen(float dt)
        {
            if (open < 1f) open = Mathf.Min(1f, open + dt / openTime.x);
            else
            {
                healing += dt;
                if (healing > openTime.y + healTime) open = -1f;
                else if (healing > openTime.y && coverTarget > 0.99f) Cover01(linger.x, 0.5f);
            }
            float back = Mathf.Clamp01((healing - openTime.y) / healTime);
            if (atmosphere != null) atmosphere.SetBlow(0.55f * Mathf.Sin(open * Mathf.PI * 0.5f) * (1f - back * back * (3f - 2f * back)));
            if (open < 0f && atmosphere != null) atmosphere.SetBlow(0f);
            if (back >= 1f && !lingering) Cover01(0f, 0.5f);
        }

        void Draw()
        {
            if (atmosphere != null) atmosphere.SetWhirl(whirl);
            DrawVortex();
            for (int i = 0; i < gusts.Length; i++)
            {
                if (gusts[i] == null) continue;
                bool on = gust > 0.01f;
                if (gusts[i].enabled != on) gusts[i].enabled = on;
                if (!on) continue;
                gusts[i].transform.localRotation = Quaternion.Euler(0f, gustAngle[i], 0f);
                Color c = gustColor * (gust * (still ? 0.35f : 0.75f + 0.5f * pulse));
                block.Clear();
                block.SetColor(BaseColorId, c);
                gusts[i].SetPropertyBlock(block);
            }
            if (leaves != null)
            {
                var emission = leaves.emission;
                emission.rateOverTime = still ? 0f : At(leafRate, beat) * gust;
                var main = leaves.main;
                main.simulationSpeed = still ? 0.05f : 1f;
            }
            if (glow != null)
            {
                float level = gust * Mathf.Lerp(glowIntensity.x, glowIntensity.y, pulse) * (1f - 0.7f * hush) + white * glowIntensity.y * 2f;
                glow.enabled = level > 0.01f;
                glow.intensity = level;
                if (boss != null) glow.transform.position = boss.transform.position + Vector3.up * 1.6f;
            }
            if (spot != null)
            {
                spot.enabled = stare > 0.01f;
                spot.intensity = spotIntensity * stare;
                if (boss != null) // 從前上方照下來，臉才看得到
                {
                    Vector3 chest = boss.transform.position + Vector3.up * 1.4f;
                    spot.transform.position = chest + boss.transform.forward * 4.2f + Vector3.up * 5.4f;
                    spot.transform.LookAt(chest);
                }
            }
            Vector2 look = Vector2.Lerp(Vector2.Lerp(spinLook, stareLook, stare), silenceLook, hush);
            volume.weight = Mathf.Max(gust, hush, stare, white);
            vignette.intensity.Override(look.x * (1f - white));
            colors.postExposure.Override(Mathf.Lerp(look.y, flash.x, white * white));
        }

        void DrawVortex()
        {
            if (vortex == null) return;
            bool on = cover > 0.005f;
            if (vortex.enabled != on) vortex.enabled = on;
            if (!on) return;
            Vector3 range = BerserkerCatMoonSky.VortexRange; // 網格共用（MoonSky_Vortex）
            float back = open < 0f ? 1f : Mathf.Clamp01((healing - openTime.y) / healTime), hole = open < 0f ? Closed : Mathf.Lerp(Mathf.Lerp(OpenFrom, OpenTo, open), OpenFrom - 1.5f, back * back * (3f - 2f * back));
            float strength = lingering ? 0.25f : Mathf.Clamp01(0.35f + 0.22f * beat);
            block.Clear();
            Vector3 away = viewCamera != null ? transform.position - viewCamera.position : Vector3.forward;
            away.y = 0f;
            Vector3 at = Vector3.Lerp(eye, lingerEye, low);
            Vector4 centre = transform.position + away / Mathf.Max(away.magnitude, 6f) * at.x + Vector3.up * at.y; // 鏡頭走過場地中央時不會跳
            centre.w = at.z;
            block.SetVector(MoonId, centre);
            block.SetVector(FlowId, new Vector4(flow, turn, range.z, strength));
            block.SetVector(RangeId, new Vector4(range.x, range.y, Mathf.Lerp(range.x, range.y + 1.4f, 1f - (1f - grown) * (1f - grown)), hole));
            float u = Mathf.Max(0f, ripple);
            block.SetVector(WavePId, new Vector4(1f - Mathf.Pow(1f - u, 1.8f), 0f, 0f, 0f));
            block.SetVector(WaveAId, new Vector4(ripple < 0f ? 0f : 0.9f * Mathf.Pow(1f - u, 1.3f), 0f, 0f, pulse * 0.35f * (lingering ? 0f : 1f)));
            block.SetVector(FadeId, new Vector4(cover, open < 0f ? 0f : 0.22f * open * (1f - back), 0f, RingEnd));
            block.SetColor(DeepId, cloudDeep);
            block.SetColor(MidId, cloudMid);
            block.SetVector(RedId, cloudRed);
            block.SetVector(RimId, cloudRim);
            block.SetVector(HotId, cloudHot);
            vortex.SetPropertyBlock(block);
        }
    }
}
