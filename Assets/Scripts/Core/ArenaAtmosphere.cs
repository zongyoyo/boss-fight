using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 競技場的天色：主光源、環境光（Trilight）、霧、天空盒與雷雲，依暴風進度在 AtmosphereData 的「平靜」與「暴風雨」之間插值。
    /// 開場第 3 鏡由 Timeline 的 StormTrack 把進度從 0 推到 1；沒有開場時（或開場結束後）維持 1。
    /// 雷雲是子物件，場景裡擺的位置就是聚集後的位置；進度 0 時往外推到 cloudScatter 倍遠、縮小，進度 1 時回到原位。
    /// OIIA 大迴旋時 SetWhirl 把整片天捲成漩渦：雲往中間收、越內圈轉越快、變成血紅，雨被捲著橫飛；SetBlow 是衝擊波把雲往外推開的那一下。
    /// 天空盒與雲用執行期的複本插值，不會改到材質資產。全是視覺效果，沒有判定。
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
        float flash, blow;
        float[] cloudTurn;
        Quaternion[] cloudFacing;
        Material cloudMaterial, cloudAsset;
        bool swirling;

        /// <summary>漩渦的強度 0..1。</summary>
        public float Whirl { get; private set; }

        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int CloudUnderId = Shader.PropertyToID("_UnderColor"), CloudSideId = Shader.PropertyToID("_SideColor");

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
            cloudTurn = new float[n];
            cloudFacing = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                if (clouds[i] == null) continue;
                cloudHome[i] = clouds[i].localPosition;
                cloudScale[i] = clouds[i].localScale;
                cloudFacing[i] = clouds[i].localRotation;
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
            if (cloudMaterial != null) Destroy(cloudMaterial);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < cloudTurn.Length; i++)
            {
                float outer = Mathf.InverseLerp(data.cloudRing.x, data.cloudRing.y, new Vector2(cloudHome[i].x, cloudHome[i].z).magnitude);
                cloudTurn[i] = Mathf.Repeat(cloudTurn[i] + (data.cloudDrift + Mathf.Lerp(data.whirlCloudSpeed.x, data.whirlCloudSpeed.y, outer) * Whirl) * dt, 360f);
            }
            PlaceClouds();
            if (swirling) SwirlRain();
        }

        /// <summary>漩渦的強度 0..1：雲收攏、加速、變紅，雨橫飛，天空與月光變紅。</summary>
        public void SetWhirl(float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (!enabled || Mathf.Approximately(strength, Whirl)) return;
            Whirl = strength;
            swirling = true;
            if (cloudMaterial == null) CopyCloudMaterial();
            if (cloudMaterial != null)
            {
                cloudMaterial.SetColor(CloudUnderId, Color.Lerp(cloudAsset.GetColor(CloudUnderId), data.whirlCloudUnder, strength));
                cloudMaterial.SetColor(CloudSideId, Color.Lerp(cloudAsset.GetColor(CloudSideId), data.whirlCloudSide, strength));
                cloudMaterial.SetColor(TopId, Color.Lerp(cloudAsset.GetColor(TopId), data.whirlCloudTop, strength));
            }
            if (pool != null) pool.color = Color.Lerp(data.poolColor, data.whirlPool, strength);
            ApplySky();
        }

        /// <summary>把雲往外推開多少（0 = 原位，1 = 推到一倍遠）。</summary>
        public void SetBlow(float amount) => blow = Mathf.Max(0f, amount);

        void CopyCloudMaterial()
        {
            foreach (var cloud in clouds)
            {
                if (cloud == null) continue;
                foreach (var r in cloud.GetComponentsInChildren<Renderer>(true))
                {
                    if (cloudMaterial == null)
                    {
                        cloudAsset = r.sharedMaterial;
                        cloudMaterial = new Material(cloudAsset) { name = "StormCloud_Runtime" };
                    }
                    r.sharedMaterial = cloudMaterial;
                }
            }
        }

        // 雨跟著鏡頭走，所以拿雨區中心在場地上的方位當切線方向，整區一起往那邊飛
        void SwirlRain()
        {
            foreach (var ps in rain)
            {
                if (ps == null || !ps.velocityOverLifetime.enabled) continue;
                Vector3 from = ps.transform.position - transform.position;
                from.y = 0f;
                Vector3 along = from.sqrMagnitude > 1f ? Vector3.Cross(Vector3.up, from.normalized) : Vector3.right;
                var velocity = ps.velocityOverLifetime;
                velocity.x = new ParticleSystem.MinMaxCurve(Mathf.Lerp(data.rainWind, along.x * data.whirlRain, Whirl));
                velocity.z = new ParticleSystem.MinMaxCurve(along.z * data.whirlRain * Whirl);
            }
            if (Whirl <= 0f) swirling = false;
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
            if (Whirl > 0f)
            {
                sky.SetColor(TopId, Color.Lerp(sky.GetColor(TopId), data.whirlSkyTop, Whirl));
                sky.SetColor(HorizonId, Color.Lerp(sky.GetColor(HorizonId), data.whirlSkyHorizon, Whirl));
            }
            if (flash > 0f)
            {
                sky.SetColor(TopId, sky.GetColor(TopId) + data.flashSky * (flash * 0.6f));
                sky.SetColor(HorizonId, sky.GetColor(HorizonId) + data.flashSky * flash);
            }
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(a.fogColor, b.fogColor, Storm), data.whirlFog, Whirl) + data.flashFog * flash;
        }

        void PlaceClouds()
        {
            float near = (1f - data.whirlPull * Whirl) * (1f + blow);
            for (int i = 0; i < cloudHome.Length; i++)
            {
                var cloud = clouds[i];
                if (cloud == null) continue;
                var turn = Quaternion.Euler(0f, cloudTurn[i], 0f);
                Vector3 home = turn * new Vector3(cloudHome[i].x * near, cloudHome[i].y, cloudHome[i].z * near);
                cloud.localRotation = turn * cloudFacing[i];
                Vector3 far = new Vector3(home.x * data.cloudScatter, home.y, home.z * data.cloudScatter);
                cloud.localPosition = Vector3.Lerp(far, home, Storm);
                cloud.localScale = cloudScale[i] * (Mathf.Lerp(data.cloudStartScale, 1f, Storm) * Mathf.Max(0.001f, 1f - data.whirlShrink * Whirl));
            }
        }
    }
}
