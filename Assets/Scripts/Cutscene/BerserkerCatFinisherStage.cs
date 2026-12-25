using BossFight.Boss;
using BossFight.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 墜月（T44，Dec 25 改版）的場地光線：只訂閱 BerserkerCatFinisher.OnCue。
    /// 擲刀（Throw）到刀飛到最高點，天色先暗到 gatherDarkness；刀綻開成月亮（MoonRise）那一刻一下子全暗：主光變暗變紅、熔岩發光熄掉（lava）、環境光與霧壓暗、
    /// 漸層天空換成暗紅（執行期的材質複本，不改資產）、一層全域 Volume（濾色、曝光、暗角，權重 = 進度）。
    /// 每響一聲鐘（Bell、Leap）地平線與環境光再紅一級、暗角再緊一點；縮成亮點（Judged）全場的光被吸走；爆炸（Strike）白光一閃就收，不蓋住衝擊波；
    /// 狂戰貓從天上摔下來（Fall）時開始恢復，花 restoreTime 秒；中止（Aborted）也恢復。場景卸載時還原改過的全域設定。
    /// 主光的影子在墜月期間照舊；月光（刀月的聚光燈）由 Boss 那邊的 BerserkerCatMoon 管。這裡的數字都是純視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatFinisherStage : MonoBehaviour
    {
        [SerializeField] BerserkerCatFinisher finisher;
        [Tooltip("場景的主光（太陽）")]
        [SerializeField] Light sun;
        [Tooltip("場景的遠處閃電（熔岩山頂場景）：墜月期間照常打、亮度變低（使用者決定）；留空 = 沒有")]
        [SerializeField] StormLightning lightning;
        [Tooltip("場地的熔岩發光（熔岩山頂場景）：轉暗時跟著熄掉、恢復時亮回來（使用者決定：大招時地面的熔岩痕跡消失）；留空 = 沒有")]
        [SerializeField] GlowPulse[] lava = new GlowPulse[0];
        [Tooltip("只照狂戰貓的補光：轉暗時跟著熄掉")]
        [SerializeField] Light[] bossLights = new Light[0];

        [Header("暗（視覺）")]
        [SerializeField] Color darkSunColor = new Color(0.55f, 0.12f, 0.12f);
        [Min(0f)] [SerializeField] float darkSunIntensity = 0.04f;
        [SerializeField] Color darkAmbient = new Color(0.03f, 0.012f, 0.018f);
        [SerializeField] Color darkFog = new Color(0.05f, 0.012f, 0.018f);
        [SerializeField] Color darkSkyTop = new Color(0.02f, 0.0f, 0.01f);
        [SerializeField] Color darkSkyHorizon = new Color(0.22f, 0.03f, 0.03f);
        [SerializeField] Color darkSkyBottom = new Color(0.05f, 0.01f, 0.01f);
        [SerializeField] Color darkColorFilter = new Color(1f, 0.78f, 0.78f);
        [SerializeField] float darkExposure = -0.45f;
        [Range(0f, 1f)] [SerializeField] float darkVignette = 0.36f;
        [Tooltip("刀飛上去時先暗到幾成")]
        [Range(0f, 1f)] [SerializeField] float gatherDarkness = 0.45f;

        [Header("越來越紅（視覺，每響一聲鐘一級，三級到頂）")]
        [SerializeField] Color hotAmbient = new Color(0.1f, 0.022f, 0.026f);
        [SerializeField] Color hotFog = new Color(0.16f, 0.022f, 0.024f);
        [SerializeField] Color hotSkyHorizon = new Color(0.62f, 0.05f, 0.04f);
        [SerializeField] Color hotSkyTop = new Color(0.1f, 0.004f, 0.012f);
        [Range(0f, 1f)] [SerializeField] float hotVignette = 0.46f;
        [Tooltip("變紅的速度（每秒幾級）")]
        [Min(0.1f)] [SerializeField] float heatSpeed = 3f;

        [Header("縮成亮點：光被吸走（視覺）")]
        [SerializeField] float implodeExposure = -1.6f;
        [Range(0f, 1f)] [SerializeField] float implodeVignette = 0.6f;
        [Tooltip("全域 Volume 的優先度（蓋在場景的後處理上面）")]
        [SerializeField] float volumePriority = 50f;

        [Header("爆炸的白光與恢復（視覺）")]
        [Tooltip("墜月爆炸（Strike）那一刻的濾色（Dec 4 起是刺眼的白光，原本是紅光）")]
        [SerializeField] [ColorUsage(false, true)] Color strikeColorFilter = new Color(1.5f, 1.45f, 1.4f);
        [Tooltip("爆炸那一刻的曝光")]
        [SerializeField] float strikeExposure = 2.2f;
        [Tooltip("白光收掉的時間（秒）：先很快、再慢慢")]
        [Min(0.01f)] [SerializeField] float strikeFlashTime = 0.45f;
        [Tooltip("爆炸之後先恢復到幾成暗（看得到地上的焦痕與碎石），狂戰貓摔下來時再全亮")]
        [Range(0f, 1f)] [SerializeField] float afterDarkness = 0.55f;
        [Min(0.01f)] [SerializeField] float restoreTime = 1.1f;

        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int BottomId = Shader.PropertyToID("_BottomColor");

        float darkness, from, to, fadeTime, fadeTimer, flash, heat, heatTarget, implode, implodeRate;
        bool initialized;
        Color sunColor, ambient, ambientSky, ambientEquator, ambientGround, fogColor, skyTop, skyHorizon, skyBottom;
        float sunIntensity;
        float[] bossIntensities;
        Material originalSky, skyCopy;
        Volume volume;
        VolumeProfile profile;
        ColorAdjustments colors;
        Vignette vignette;

        public float Darkness => darkness;

        void Awake()
        {
            if (sun != null) { sunColor = sun.color; sunIntensity = sun.intensity; }
            bossIntensities = System.Array.ConvertAll(bossLights, l => l != null ? l.intensity : 0f);
            ambient = RenderSettings.ambientLight;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            fogColor = RenderSettings.fogColor;
            originalSky = RenderSettings.skybox;
            if (originalSky != null && originalSky.HasProperty(TopId))
            {
                skyCopy = new Material(originalSky) { hideFlags = HideFlags.DontSave, name = $"{originalSky.name} (墜月)" };
                skyTop = originalSky.GetColor(TopId);
                skyHorizon = originalSky.HasProperty(HorizonId) ? originalSky.GetColor(HorizonId) : skyTop;
                skyBottom = originalSky.HasProperty(BottomId) ? originalSky.GetColor(BottomId) : skyHorizon;
            }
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
            initialized = true;
        }

        void OnEnable()
        {
            if (finisher != null) finisher.OnCue += HandleCue;
        }

        void OnDisable()
        {
            if (finisher != null) finisher.OnCue -= HandleCue;
            heat = implode = 0f;
            if (initialized) Apply(0f, 0f); // 場景卸載、離開 Play：還原全域天色
        }

        void OnDestroy()
        {
            if (skyCopy != null) Destroy(skyCopy);
            if (profile != null)
            {
                foreach (var c in profile.components) if (c != null) Destroy(c);
                Destroy(profile);
            }
        }

        void HandleCue(BerserkerCatFinisherCue cue, float seconds)
        {
            switch (cue)
            {
                case BerserkerCatFinisherCue.Throw:
                    heatTarget = 0f;
                    FadeTo(gatherDarkness, seconds);
                    break;
                case BerserkerCatFinisherCue.MoonRise:
                    FadeTo(1f, seconds);
                    if (lightning != null) lightning.SetDimmed(true);
                    break;
                case BerserkerCatFinisherCue.Bell: heatTarget = seconds; break; // 第幾聲
                case BerserkerCatFinisherCue.Leap: heatTarget = MaxHeat; break;
                case BerserkerCatFinisherCue.Judged: implodeRate = 1f / Mathf.Max(0.01f, seconds); break;
                case BerserkerCatFinisherCue.Strike:
                    flash = 1f;
                    implode = implodeRate = 0f;
                    heatTarget = 1f;
                    FadeTo(afterDarkness, seconds + 0.3f); // seconds = 衝擊波跑到邊緣的時間
                    break;
                case BerserkerCatFinisherCue.Fall:
                case BerserkerCatFinisherCue.Aborted:
                    heatTarget = 0f;
                    implode = implodeRate = 0f;
                    FadeTo(0f, restoreTime);
                    if (lightning != null) lightning.SetDimmed(false);
                    break;
            }
        }

        const float MaxHeat = 3f;

        void FadeTo(float target, float seconds)
        {
            from = darkness;
            to = target;
            fadeTime = Mathf.Max(0.01f, seconds);
            fadeTimer = 0f;
        }

        void Update()
        {
            bool changed = false;
            if (fadeTimer < fadeTime)
            {
                fadeTimer += Time.deltaTime;
                float u = Mathf.Clamp01(fadeTimer / fadeTime);
                darkness = Mathf.Lerp(from, to, u * u * (3f - 2f * u));
                changed = true;
            }
            if (!Mathf.Approximately(heat, heatTarget))
            {
                heat = Mathf.MoveTowards(heat, heatTarget, heatSpeed * Time.deltaTime);
                changed = true;
            }
            if (implodeRate > 0f && implode < 1f)
            {
                implode = Mathf.Min(1f, implode + implodeRate * Time.deltaTime);
                changed = true;
            }
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime / strikeFlashTime);
                changed = true;
            }
            if (changed) Apply(darkness, flash * flash);
        }

        void Apply(float t, float white)
        {
            float hot = heat / MaxHeat;
            Color ambientDark = Color.Lerp(darkAmbient, hotAmbient, hot);
            if (sun != null)
            {
                sun.color = Color.Lerp(sunColor, darkSunColor, t);
                sun.intensity = Mathf.Lerp(sunIntensity, darkSunIntensity, t);
            }
            for (int i = 0; i < bossLights.Length; i++) if (bossLights[i] != null) bossLights[i].intensity = bossIntensities[i] * (1f - t);
            RenderSettings.ambientLight = Color.Lerp(ambient, ambientDark, t);
            RenderSettings.ambientSkyColor = Color.Lerp(ambientSky, ambientDark, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientEquator, ambientDark, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ambientGround, ambientDark, t);
            RenderSettings.fogColor = Color.Lerp(fogColor, Color.Lerp(darkFog, hotFog, hot), t);
            foreach (var g in lava) if (g != null) g.SetFade(t);
            if (skyCopy != null)
            {
                skyCopy.SetColor(TopId, Color.Lerp(skyTop, Color.Lerp(darkSkyTop, hotSkyTop, hot), t));
                if (skyCopy.HasProperty(HorizonId)) skyCopy.SetColor(HorizonId, Color.Lerp(skyHorizon, Color.Lerp(darkSkyHorizon, hotSkyHorizon, hot), t));
                if (skyCopy.HasProperty(BottomId)) skyCopy.SetColor(BottomId, Color.Lerp(skyBottom, darkSkyBottom, t));
                RenderSettings.skybox = t > 0f ? skyCopy : originalSky;
            }
            if (volume != null)
            {
                colors.colorFilter.Override(Color.Lerp(darkColorFilter, strikeColorFilter, white));
                colors.postExposure.Override(Mathf.Lerp(darkExposure + implodeExposure * implode, strikeExposure, white));
                vignette.intensity.Override(Mathf.Lerp(Mathf.Lerp(darkVignette, hotVignette, hot), implodeVignette, implode) * (1f - white));
                volume.weight = Mathf.Max(t, white);
            }
        }
    }
}
