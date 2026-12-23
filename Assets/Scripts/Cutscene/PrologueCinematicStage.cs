using BossFight.Core;
using BossFight.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 序章演出（守衛登場、轉階段、擊倒、勝利、休息區醒來）的 Timeline 表現接收者（CinematicValueTrack 綁這裡）：守衛模型的升起與樹冠枯萎、裂縫亮度、
    /// 天色、全螢幕閃光與黑幕、後處理（景深用 Volume 複本；暗紅天色與暗角是執行期建立的兩層 Volume，權重 = 進度，
    /// 從場景的基礎後處理〔VP_LowPolyBase〕漸變到演出值，平常不覆寫基礎值）、低通、粒子、玩家躺姿與推開。只改表現，不參與戰鬥與存檔；數值都在 PrologueCutsceneData。
    /// </summary>
    [DefaultExecutionOrder(950)]
    public class PrologueCinematicStage : MonoBehaviour, IPlayerBinding
    {
        [SerializeField] PrologueCutsceneData data;
        [SerializeField] Transform guardianModel;
        [SerializeField] Transform guardianCrown;
        [SerializeField] Transform guardianOrigin;
        [SerializeField] Renderer[] cracks = new Renderer[0];
        [Tooltip("只照守衛的燈（正面主光、背後輪廓光），跟著天色變暗的進度開；顏色與亮度在 PrologueCutsceneData")]
        [SerializeField] Light guardianKeyLight, guardianRimLight;
        [SerializeField] Light sun;
        [Tooltip("聖地的氣氛（石碑的字、光束、花粉、枯葉），跟著天色變暗")]
        [SerializeField] GroveAmbience ambience;
        [SerializeField] Volume volume;
        [SerializeField] CanvasGroup redFlash, whiteFlash, black, title;
        [SerializeField] Text saveFailure;
        public void ShowSaveFailure(bool visible) { if (saveFailure != null) saveFailure.gameObject.SetActive(visible); }
        [SerializeField] CinemachineBasicMultiChannelPerlin[] noise = new CinemachineBasicMultiChannelPerlin[0];
        [SerializeField] ParticleSystem debris, birds;
        [SerializeField] Transform wave;
        [SerializeField] GameObject groundCracks;
        [Tooltip("守衛腳下一圈輻射狀的地裂；跟著守衛模型出現與消失（沒有守衛時不顯示）")]
        [FormerlySerializedAs("foreshadowCracks"), FormerlySerializedAs("foreshadowRoots")]
        [SerializeField] GameObject baseCracks;
        [SerializeField] AudioLowPassFilter[] filters = new AudioLowPassFilter[0];
        [SerializeField] GamePause pause;
        [SerializeField] HitStop hitStop;
        [Tooltip("每次播放依玩家位置重擺的鏡頭舞台（擊倒／醒來）")]
        [SerializeField] Transform playerStage;
        PlayerRig rig;
        VolumeProfile runtimeProfile;
        DepthOfField dof;
        Volume darkLayer, vignetteLayer;
        ColorAdjustments darkColors;
        Vignette darkVignette;
        MaterialPropertyBlock block;
        Vector3 modelPosition, crownScale;
        Color sunColor, fogColor, ambient;
        float sunIntensity, fogDensity, wither, darkness, rise = 1f, glow = 1f;
        float[] filterCutoffs;
        bool[] filterEnabled;
        bool initialized, ownsScale, debrisOn, birdsOn;
        float previousScale = 1f;
        public void BindPlayer(PlayerRig value) => rig = value;
        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (guardianModel != null) modelPosition = guardianModel.localPosition;
            if (guardianCrown != null) crownScale = guardianCrown.localScale;
            if (sun != null) { sunColor = sun.color; sunIntensity = sun.intensity; }
            fogColor = RenderSettings.fogColor; fogDensity = RenderSettings.fogDensity; ambient = RenderSettings.ambientLight;
            filterCutoffs = new float[filters.Length]; filterEnabled = new bool[filters.Length];
            for (int i = 0; i < filters.Length; i++) if (filters[i] != null) { filterCutoffs[i] = filters[i].cutoffFrequency; filterEnabled[i] = filters[i].enabled; }
            if (volume != null && volume.sharedProfile != null)
            {
                // Volume.profile 的 getter 會逐一 Instantiate 子元件；只 Instantiate(profile) 會共用子資產。
                runtimeProfile = volume.profile; runtimeProfile.hideFlags = HideFlags.DontSave;
                foreach (var component in runtimeProfile.components) component.hideFlags = HideFlags.DontSave;
                runtimeProfile.TryGet(out dof);
                // 暗紅天色與暗角各一層：Volume 權重 w 時結果是 lerp(底下的值, 演出值, w)，進度 0 就完全是基礎後處理
                darkColors = Layer(ref darkLayer).Add<ColorAdjustments>();
                darkVignette = Layer(ref vignetteLayer).Add<Vignette>();
            }
            initialized = true; ResetTransient();
            if (groundCracks != null) groundCracks.SetActive(false);
        }
        /// <summary>擊倒與醒來的相對鏡頭在播放前跟著真正玩家，不能留在 EditorOnly 預覽模型的位置。</summary>
        public void AlignToPlayer()
        {
            if (playerStage != null && rig != null) playerStage.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
        }
        public void Apply(CinematicValue channel, float value)
        {
            if (!initialized) return;
            float t = Mathf.Clamp01(value);
            switch (channel)
            {
                case CinematicValue.Darkness:
                    darkness = t;
                    if (sun != null) { sun.color = Color.Lerp(sunColor, data.darkLightColor, t); sun.intensity = Mathf.Lerp(sunIntensity, data.darkLightIntensity, t); }
                    RenderSettings.fogColor = Color.Lerp(fogColor, data.darkFog, t);
                    RenderSettings.fogDensity = Mathf.Lerp(fogDensity, data.darkFogDensity, t);
                    SetLight(guardianKeyLight, data.guardianKeyColor, data.guardianKeyIntensity * t);
                    SetLight(guardianRimLight, data.guardianRimColor, data.guardianRimIntensity * t);
                    if (darkLayer != null) { darkColors.saturation.Override(data.darkSaturation); darkColors.colorFilter.Override(data.darkColorFilter); darkLayer.weight = t; }
                    if (ambience != null) ambience.SetDarkness(t);
                    break;
                case CinematicValue.Rise:
                    rise = t;
                    if (guardianModel != null) guardianModel.gameObject.SetActive(t > 0f);
                    break;
                case CinematicValue.GroundCrack: if (groundCracks != null) groundCracks.SetActive(t > 0f); break;
                case CinematicValue.Wither: wither = t; break;
                case CinematicValue.Glow: glow = t; break;
                case CinematicValue.RedFlash: Set(redFlash, t); break;
                case CinematicValue.WhiteFlash: Set(whiteFlash, t); break;
                case CinematicValue.Black: Set(black, t); break;
                case CinematicValue.Title: Set(title, t); break;
                case CinematicValue.Blur:
                    if (dof != null) { dof.active = t > 0f; dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focusDistance.Override(Mathf.Lerp(data.blurStartFocus, data.blurFocus, t)); dof.aperture.Override(data.blurAperture); dof.focalLength.Override(data.blurFocalLength); }
                    break;
                case CinematicValue.Vignette: if (vignetteLayer != null) { darkVignette.intensity.Override(data.vignetteIntensity); vignetteLayer.weight = t; } break;
                case CinematicValue.LowPass:
                    for (int i = 0; i < filters.Length; i++) if (filters[i] != null) { filters[i].enabled = t > 0f || filterEnabled[i]; filters[i].cutoffFrequency = Mathf.Lerp(filterCutoffs[i], data.lowPassFrequency, t); }
                    break;
                case CinematicValue.Lying: if (rig != null && rig.Animator != null) rig.Animator.SetCinematicLying(t); break;
                case CinematicValue.Shake: foreach (var n in noise) if (n != null) n.AmplitudeGain = value; break;
                case CinematicValue.Debris: Toggle(debris, t > 0f, ref debrisOn); break;
                case CinematicValue.Birds: Toggle(birds, t > 0f, ref birdsOn); break;
                case CinematicValue.Wave:
                    if (wave != null) { wave.gameObject.SetActive(t > 0f && t < 1f); wave.localScale = new Vector3(t * data.pushRadius * 2f, data.waveHeight, t * data.pushRadius * 2f); }
                    break;
                case CinematicValue.Push:
                    if (rig != null && guardianOrigin != null)
                    {
                        Vector3 to = guardianOrigin.position + Vector3.back * data.pushRadius; to.y = rig.transform.position.y;
                        // 起點由上層已核定的守衛南側站位取得；在第一個有效片段幀記錄。
                        if (!pushing) { pushing = true; pushFrom = rig.transform.position; }
                        rig.Controller.ScriptedMoveTo(Vector3.Lerp(pushFrom, to, t), guardianOrigin.position - to);
                    }
                    break;
                case CinematicValue.Slow:
                    if (t > 0f && !ownsScale) { previousScale = Time.timeScale > 0f ? Time.timeScale : 1f; ownsScale = true; }
                    if (ownsScale && !(pause != null && pause.IsPaused) && !(hitStop != null && hitStop.IsStopped))
                    { if (t > 0f) Time.timeScale = data.slowScale; else ReleaseScale(); }
                    break;
            }
        }
        bool pushing;
        Vector3 pushFrom;
        void LateUpdate()
        {
            if (!initialized) return;
            if (guardianModel != null) guardianModel.localPosition = modelPosition + Vector3.down * (data.buriedDepth * (1f - rise));
            // 地裂跟著守衛模型：模型由 Rise 與 GuardianPhaseController 開關，這裡每幀對齊，誰開關都一樣
            if (baseCracks != null && guardianModel != null && baseCracks.activeSelf != guardianModel.gameObject.activeInHierarchy)
                baseCracks.SetActive(guardianModel.gameObject.activeInHierarchy);
            if (guardianCrown != null && wither > 0f)
            {
                guardianCrown.localScale = Vector3.Scale(crownScale, Vector3.Lerp(Vector3.one, data.witherScale, wither));
                guardianCrown.localRotation = Quaternion.Euler(wither * data.witherTilt, 0f, 0f);
            }
            if (glow < 1f) for (int i = 0; i < cracks.Length; i++)
            {
                var r = cracks[i];
                if (r == null) continue;
                float brightness = Mathf.Clamp01(glow * cracks.Length - i);
                r.GetPropertyBlock(block); block.SetColor("_BaseColor", r.sharedMaterial.GetColor("_BaseColor") * brightness); block.SetColor("_EmissionColor", r.sharedMaterial.GetColor("_EmissionColor") * brightness); r.SetPropertyBlock(block);
            }
        }
        static void SetLight(Light light, Color color, float intensity)
        { if (light == null) return; light.color = color; light.intensity = intensity; }
        static void Set(CanvasGroup g, float t) { if (g != null) { g.alpha = t; g.blocksRaycasts = false; } }
        static void Toggle(ParticleSystem ps, bool on, ref bool was)
        { if (on == was) return; was = on; if (ps == null) return; if (on) ps.Play(); else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        void ReleaseScale()
        {
            if (!ownsScale) return;
            if (Mathf.Approximately(Time.timeScale, data.slowScale)) Time.timeScale = previousScale;
            ownsScale = false;
        }
        public void ResetTransient()
        {
            if (!initialized) return;
            foreach (var v in new[] { CinematicValue.RedFlash, CinematicValue.WhiteFlash, CinematicValue.Black, CinematicValue.Title, CinematicValue.Blur, CinematicValue.Vignette, CinematicValue.LowPass, CinematicValue.Lying, CinematicValue.Shake, CinematicValue.Debris, CinematicValue.Birds, CinematicValue.Wave }) Apply(v, 0f);
            Apply(CinematicValue.Vignette, darkness * data.battleVignette);
            ReleaseScale(); pushing = false;
        }
        void OnDisable()
        {
            if (!initialized) return;
            ResetTransient();
            // 此場景退出時還原自己改過的全域天色；下一場景會再套自己的天色。
            if (sun != null) { sun.color = sunColor; sun.intensity = sunIntensity; }
            RenderSettings.fogColor = fogColor; RenderSettings.fogDensity = fogDensity; RenderSettings.ambientLight = ambient;
        }
        /// <summary>在景深 Volume 的物件上加一層全域 Volume（同優先度、權重 0），回傳它的執行期 profile。</summary>
        VolumeProfile Layer(ref Volume layer)
        {
            layer = volume.gameObject.AddComponent<Volume>();
            layer.hideFlags = HideFlags.DontSave;
            layer.isGlobal = true;
            layer.priority = volume.priority;
            layer.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            layer.sharedProfile = profile;
            return profile;
        }
        static void DestroyProfile(VolumeProfile profile)
        {
            if (profile == null) return;
            foreach (var component in profile.components) if (component != null) Destroy(component);
            Destroy(profile);
        }
        void OnDestroy()
        {
            DestroyProfile(runtimeProfile);
            if (darkLayer != null) DestroyProfile(darkLayer.sharedProfile);
            if (vignetteLayer != null) DestroyProfile(vignetteLayer.sharedProfile);
        }
    }
}
