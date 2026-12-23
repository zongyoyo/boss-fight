using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 競技場的天色：主光源、環境光（Trilight）、霧、天空盒與雷雲，依暴風進度在 AtmosphereData 的「平靜」與「暴風雨」之間插值。
    /// 開場第 3 鏡由 Timeline 的 StormTrack 把進度從 0 推到 1；沒有開場時（或開場結束後）維持 1。
    /// 雷雲是子物件，場景裡擺的位置就是聚集後的位置；進度 0 時往外推到 cloudScatter 倍遠、縮小，進度 1 時回到原位。
    /// 天空盒用執行期的複本插值，不會改到材質資產。全是視覺效果，沒有判定。
    /// </summary>
    [DisallowMultipleComponent]
    public class ArenaAtmosphere : MonoBehaviour
    {
        [SerializeField] AtmosphereData data;
        [Tooltip("主光源（Directional Light）")]
        [SerializeField] Light sun;
        [Tooltip("雷雲；場景裡的位置是聚集後的位置（以這個物件為場地中心）")]
        [SerializeField] Transform[] clouds;
        [Tooltip("雨量跟著暴風進度的粒子：雨絲、地上的水環")]
        [SerializeField] ParticleSystem[] rain = new ParticleSystem[0];
        [Tooltip("打在空地上的月光")]
        [SerializeField] Light pool;
        [Tooltip("遠處的閃電：暴風雨全開才開始打，閃的時候天空與霧跟著亮")]
        [SerializeField] StormLightning lightning;

        /// <summary>目前的暴風進度：0 = 平靜，1 = 暴風雨。</summary>
        public float Storm { get; private set; } = -1f;

        Material sky;
        Vector3[] cloudHome;
        Vector3[] cloudScale;
        float[] rainRates;
        float flash, drift;

        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");

        void Awake()
        {
            if (data == null || data.calm.skybox == null || data.storm.skybox == null)
            {
                Debug.LogError("[Atmosphere] AtmosphereData 或兩組天空盒沒有設定。", this);
                enabled = false;
                return;
            }
            sky = new Material(data.storm.skybox) { name = "Sky_Runtime" };
            RenderSettings.skybox = sky;

            int n = clouds != null ? clouds.Length : 0;
            cloudHome = new Vector3[n];
            cloudScale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                if (clouds[i] == null) continue;
                cloudHome[i] = clouds[i].localPosition;
                cloudScale[i] = clouds[i].localScale;
            }
            rainRates = new float[rain.Length];
            for (int i = 0; i < rain.Length; i++) if (rain[i] != null) rainRates[i] = rain[i].emission.rateOverTime.constant;
            SetStorm(1f);
        }

        void OnEnable()
        {
            if (lightning != null) lightning.OnFlash += HandleFlash;
        }

        void OnDisable()
        {
            if (lightning != null) lightning.OnFlash -= HandleFlash;
        }

        void OnDestroy()
        {
            if (sky != null) Destroy(sky);
        }

        void Update()
        {
            drift += data.cloudDrift * Time.deltaTime;
            PlaceClouds();
        }

        void HandleFlash(float level)
        {
            flash = level;
            ApplySky();
        }

        /// <summary>暴風進度 0..1。</summary>
        public void SetStorm(float t)
        {
            if (!enabled) return;
            t = Mathf.Clamp01(t);
            if (Mathf.Approximately(t, Storm)) return;
            Storm = t;

            var a = data.calm;
            var b = data.storm;
            if (sun != null)
            {
                sun.color = Color.Lerp(a.sunColor, b.sunColor, t);
                sun.intensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambientSky, b.ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambientGround, b.ambientGround, t);
            float fog = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            RenderSettings.fog = fog > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fog;
            if (pool != null) pool.intensity = data.poolIntensity * Mathf.Lerp(a.pool, b.pool, t);
            for (int i = 0; i < rain.Length; i++)
            {
                if (rain[i] == null) continue;
                var emission = rain[i].emission;
                emission.rateOverTime = rainRates[i] * Mathf.Lerp(a.rain, b.rain, t);
            }
            if (lightning != null) lightning.SetHeld(this, t < 1f);
            ApplySky();
            PlaceClouds();
        }

        // 天空與霧：兩組外觀的漸變，再加上遠雷的閃光
        void ApplySky()
        {
            var a = data.calm;
            var b = data.storm;
            sky.Lerp(a.skybox, b.skybox, Storm);
            if (flash > 0f)
            {
                sky.SetColor(TopId, sky.GetColor(TopId) + data.flashSky * (flash * 0.6f));
                sky.SetColor(HorizonId, sky.GetColor(HorizonId) + data.flashSky * flash);
            }
            RenderSettings.fogColor = Color.Lerp(a.fogColor, b.fogColor, Storm) + data.flashFog * flash;
        }

        void PlaceClouds()
        {
            var turn = Quaternion.Euler(0f, drift, 0f);
            for (int i = 0; i < cloudHome.Length; i++)
            {
                var cloud = clouds[i];
                if (cloud == null) continue;
                Vector3 home = turn * cloudHome[i];
                Vector3 far = new Vector3(home.x * data.cloudScatter, home.y, home.z * data.cloudScatter);
                cloud.localPosition = Vector3.Lerp(far, home, Storm);
                cloud.localScale = cloudScale[i] * Mathf.Lerp(data.cloudStartScale, 1f, Storm);
            }
        }
    }
}
