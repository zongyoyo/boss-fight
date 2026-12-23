using BossFight.Boss;
using BossFight.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 墜月（T44）的場地光線：只訂閱 BerserkerCatFinisher.OnCue。升月（MoonRise）那段秒數內全場轉為暗紅與黑：主光變暗變紅、熔岩發光熄掉（lava）、環境光與霧壓暗、
    /// 漸層天空換成暗紅（執行期的材質複本，不改資產）、一層全域 Volume（濾色、曝光、暗角，權重 = 進度）；月亮爆炸（Strike）白光閃過全場；
    /// 力竭（Exhausted）或中止（Aborted）時花 restoreTime 秒恢復。場景卸載時還原改過的全域設定。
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
        [SerializeField] Color darkColorFilter = new Color(1f, 0.72f, 0.72f);
        [SerializeField] float darkExposure = -0.9f;
        [Range(0f, 1f)] [SerializeField] float darkVignette = 0.45f;
        [Tooltip("全域 Volume 的優先度（蓋在場景的後處理上面）")]
        [SerializeField] float volumePriority = 50f;

        [Header("爆炸的白光與恢復（視覺）")]
        [Tooltip("墜月爆炸（Strike）那一刻的濾色（Dec 4 起是刺眼的白光，原本是紅光）")]
        [SerializeField] [ColorUsage(false, true)] Color strikeColorFilter = new Color(1.5f, 1.45f, 1.4f);
        [Min(0.01f)] [SerializeField] float strikeFlashTime = 0.6f;
        [Min(0.01f)] [SerializeField] float restoreTime = 1.2f;

        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int BottomId = Shader.PropertyToID("_BottomColor");

        float darkness, from, to, fadeTime, fadeTimer, flash;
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
                case BerserkerCatFinisherCue.MoonRise:
                    FadeTo(1f, seconds);
                    if (lightning != null) lightning.SetDimmed(true);
                    break;
                case BerserkerCatFinisherCue.Strike: flash = 1f; break;
                case BerserkerCatFinisherCue.Exhausted:
                case BerserkerCatFinisherCue.Aborted:
                    FadeTo(0f, restoreTime);
                    if (lightning != null) lightning.SetDimmed(false);
                    break;
            }
        }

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
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime / strikeFlashTime);
                changed = true;
            }
            if (changed) Apply(darkness, flash);
        }

        void Apply(float t, float red)
        {
            if (sun != null)
            {
                sun.color = Color.Lerp(sunColor, darkSunColor, t);
                sun.intensity = Mathf.Lerp(sunIntensity, darkSunIntensity, t);
            }
            for (int i = 0; i < bossLights.Length; i++) if (bossLights[i] != null) bossLights[i].intensity = bossIntensities[i] * (1f - t);
            RenderSettings.ambientLight = Color.Lerp(ambient, darkAmbient, t);
            RenderSettings.ambientSkyColor = Color.Lerp(ambientSky, darkAmbient, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientEquator, darkAmbient, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ambientGround, darkAmbient, t);
            RenderSettings.fogColor = Color.Lerp(fogColor, darkFog, t);
            foreach (var g in lava) if (g != null) g.SetFade(t);
            if (skyCopy != null)
            {
                skyCopy.SetColor(TopId, Color.Lerp(skyTop, darkSkyTop, t));
                if (skyCopy.HasProperty(HorizonId)) skyCopy.SetColor(HorizonId, Color.Lerp(skyHorizon, darkSkyHorizon, t));
                if (skyCopy.HasProperty(BottomId)) skyCopy.SetColor(BottomId, Color.Lerp(skyBottom, darkSkyBottom, t));
                RenderSettings.skybox = t > 0f ? skyCopy : originalSky;
            }
            if (volume != null)
            {
                colors.colorFilter.Override(Color.Lerp(darkColorFilter, strikeColorFilter, red));
                colors.postExposure.Override(darkExposure * t);
                vignette.intensity.Override(darkVignette);
                volume.weight = Mathf.Max(t, red);
            }
        }
    }
}
