using System.Collections.Generic;
using System.Linq;
using BossFight.Boss;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Hazards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.EditorTools
{
    /// <summary>
    /// OIIA 貓競技場的天氣（ART_STYLE「天氣與光照」），全部照 AtmosphereData 與 ArenaWeather.asset 建在 Atmosphere 物件底下，原地重建：
    /// 1. `StormClouds`：低面數雷雲（SM_StormCloud）；暴風進度 0 時在遠處、縮小，由 ArenaAtmosphere 聚集過來並慢慢飄。
    /// 2. `Weather`：雨、地上的水環、落葉、場地邊緣的地面霧、遠雷（出落雷招式時不打，ArenaStormCues）。
    /// 3. `Lights`：空地正上方的月光（場地中央全場最亮）、只照 Boss 的補光。
    /// 4. 場景的 BaseVolume 與 StormVolume。
    /// Build Intro 會跑；只改天氣時跑 Tools > Arena > Build Weather（存檔）。
    /// </summary>
    public static class ArenaWeatherBuilder
    {
        const string AtmospherePath = "Assets/ScriptableObjects/Arena/Atmosphere.asset";
        const string WeatherPath = "Assets/ScriptableObjects/Arena/ArenaWeather.asset";
        const string MatDir = "Assets/Models/Arena/Materials";
        const string StormProfilePath = "Assets/Models/Arena/StormVolume.asset";
        const string SkyDir = "Assets/Art/Materials";
        const string CloudsName = "StormClouds", WeatherName = "Weather", LightsName = "Lights";
        const string RainSound = "amb.oiia_arena.rain";
        static readonly string[] CloudModels = { "SM_StormCloud_A", "SM_StormCloud_B", "SM_StormCloud_C" };
        static readonly string[] QuietMoves = { "Phase1/ThunderCircle", "Phase2/TrackingThunder", "Phase2/GrandSpin" };

        [MenuItem("Tools/Arena/Build Weather")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var atmosphere = Object.FindAnyObjectByType<ArenaAtmosphere>();
            if (atmosphere == null)
            {
                Debug.LogWarning("[Arena] 找不到 ArenaAtmosphere，先開 BossArena 場景（沒有的話跑 Tools > Cutscene > Build Intro）。");
                return;
            }
            Build(atmosphere);
            WireScene();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(atmosphere.gameObject.scene);
            EditorSceneManager.SaveScene(atmosphere.gameObject.scene);
        }

        /// <summary>在 ArenaAtmosphere 底下重建雲、天氣與燈光（舊的先刪掉）。</summary>
        public static void Build(ArenaAtmosphere atmosphere)
        {
            var root = atmosphere.transform;
            var so = new SerializedObject(atmosphere);
            var data = (AtmosphereData)so.FindProperty("data").objectReferenceValue;
            foreach (var name in new[] { CloudsName, WeatherName, LightsName })
            {
                var old = root.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var arena = Object.FindAnyObjectByType<ArenaGenerator>();
            float radius = arena != null && arena.data != null ? arena.data.radius : 12f;

            var clouds = BuildClouds(root, data);
            var weather = new GameObject(WeatherName).transform;
            weather.SetParent(root, false);
            var rain = StormBuilder.BuildRain(weather, new StormBuilder.RainSpec
            {
                rate = data.rainRate, speed = data.rainSpeed, area = data.rainArea, wind = data.rainWind, length = data.rainLength,
                color = data.rainColor, material = Particle("Fx_Rain", null, true),
            });
            var splashes = BuildSplashes(weather, data, radius);
            BuildLeaves(weather, data, radius);
            BuildMist(weather, data);
            var lightning = StormBuilder.BuildLightning(weather, GetWeather(), GetBolt(), root);
            var pool = BuildLights(root, data);
            BuildVolumes(data);

            SetArray(so.FindProperty("clouds"), clouds);
            SetArray(so.FindProperty("rain"), new Object[] { rain, splashes });
            so.FindProperty("pool").objectReferenceValue = pool;
            so.FindProperty("lightning").objectReferenceValue = lightning;
            so.ApplyModifiedPropertiesWithoutUndo();
            RenderSettings.skybox = data.storm.skybox;
        }

        /// <summary>接上別的 Builder 會重建的物件（主鏡頭、AudioManager、Boss、魔法陣）；不是競技場場景時什麼都不做。</summary>
        public static void WireScene()
        {
            var atmosphere = Object.FindAnyObjectByType<ArenaAtmosphere>();
            var weather = atmosphere != null ? atmosphere.transform.Find(WeatherName) : null;
            if (weather == null) return;
            var audio = Object.FindAnyObjectByType<AudioManager>();
            var lightning = weather.GetComponentInChildren<StormLightning>(true);
            StormBuilder.WireRainCamera(weather);
            StormBuilder.WireRainSound(audio, GetRainSound());
            DaoDunDogBuilder.SetReference(lightning, "audioManager", audio);

            var cues = weather.GetComponent<ArenaStormCues>();
            if (cues == null) cues = weather.gameObject.AddComponent<ArenaStormCues>();
            var so = new SerializedObject(cues);
            so.FindProperty("boss").objectReferenceValue = Object.FindAnyObjectByType<BossController>();
            so.FindProperty("lightning").objectReferenceValue = lightning;
            SetArray(so.FindProperty("quietMoves"), QuietMoves
                .Select(m => AssetDatabase.LoadAssetAtPath<BossMoveData>($"Assets/ScriptableObjects/Boss/Moves/{m}.asset")).ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            var stones = Object.FindAnyObjectByType<RitualStones>();
            if (stones != null) DaoDunDogBuilder.SetReference(stones, "circle", Object.FindAnyObjectByType<MagicCircle>());
        }

        // ---------- 雲 ----------

        static Transform[] BuildClouds(Transform root, AtmosphereData data)
        {
            var parent = new GameObject(CloudsName).transform;
            parent.SetParent(root, false);
            var material = Get("StormCloud", "BossFight/Storm Cloud");
            material.SetColor("_UnderColor", data.cloudUnder);
            material.SetColor("_SideColor", data.cloudSide);
            material.SetColor("_TopColor", data.cloudTop);
            material.SetColor("_FlashColor", data.cloudFlash);
            EditorUtility.SetDirty(material);

            var random = new System.Random(5);
            float R() => (float)random.NextDouble();
            var clouds = new Transform[data.cloudCount];
            for (int i = 0; i < clouds.Length; i++)
            {
                // 黃金角散開：每一圈都均勻，不會擠在同一邊
                float t = (i + 0.5f) / clouds.Length;
                float angle = i * 137.5f + R() * 20f;
                float r = Mathf.Lerp(data.cloudRing.x, data.cloudRing.y, Mathf.Sqrt(t));
                float h = Mathf.Lerp(data.cloudHeight.x, data.cloudHeight.y, t) + (R() - 0.5f) * 5f;
                var cloud = new GameObject($"Cloud{i}").transform;
                cloud.SetParent(parent, false);
                cloud.localPosition = ArenaData.Dir(angle) * r + Vector3.up * h;
                cloud.localRotation = Quaternion.Euler(0f, angle + 90f + (R() - 0.5f) * 50f, 0f); // 長邊沿著圓周
                cloud.localScale = Vector3.one * Mathf.Lerp(data.cloudScale.x, data.cloudScale.y, R());
                ArtLibrary.Spawn(CloudModels[i % CloudModels.Length], cloud);
                foreach (var renderer in cloud.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                clouds[i] = cloud;
            }
            return clouds;
        }

        // ---------- 粒子 ----------

        internal static ParticleSystem NewParticles(Transform parent, string name, Material material, float rate, Vector2 lifetime, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * lifetime.y * 1.3f) + 4;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        internal static void Fade(ParticleSystem ps, params (float alpha, float time)[] keys)
        {
            var life = ps.colorOverLifetime;
            life.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             keys.Select(k => new GradientAlphaKey(k.alpha, k.time)).ToArray());
            life.color = gradient;
        }

        // 雨滴打在場地上的小水環：平躺、很淡，不會跟地面預兆搞混
        static ParticleSystem BuildSplashes(Transform parent, AtmosphereData data, float radius)
        {
            var texture = StormBuilder.GetTexture($"{MatDir}/Fx_RainRing.png", 64, (x, y) =>
            {
                float d = Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.78f) / 0.16f;
                return 1f - d * d;
            });
            var ps = NewParticles(parent, "Splashes", Particle("Fx_RainRing", texture, false), data.splashRate,
                                  new Vector2(0.3f, 0.45f), new Vector2(0.14f, 0.34f), data.splashColor);
            ps.transform.localPosition = Vector3.up * 0.05f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.radiusThickness = 1f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(1f, 1f)));
            Fade(ps, (1f, 0f), (0f, 1f));
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            return ps;
        }

        // 被風吹過場地的落葉：從上風處飄進來，翻滾著落地前就消失
        static void BuildLeaves(Transform parent, AtmosphereData data, float radius)
        {
            float wind = data.rainWind;
            BuildLeaves(parent, new Vector3(-Mathf.Sign(wind) * radius * 0.6f, 4.5f, 0f), new Vector3(radius * 1.2f, 4f, radius * 2f),
                        data.leafRate, data.leafColor, wind);
        }

        /// <summary>在一個方塊範圍裡往下飄的葉子；wind 是往 +X 吹的風速 (m/s)。</summary>
        internal static ParticleSystem BuildLeaves(Transform parent, Vector3 center, Vector3 area, float rate, Color color, float wind)
        {
            var texture = StormBuilder.GetTexture($"{MatDir}/Fx_Leaf.png", 32, (x, y) => Mathf.Abs(y) < 0.42f * (1f - x * x) ? 1f : 0f);
            var ps = NewParticles(parent, "Leaves", Particle("Fx_Leaf", texture, false), rate,
                                  new Vector2(3.5f, 5.5f), new Vector2(0.12f, 0.24f), color);
            ps.transform.localPosition = center;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
            var main = ps.main;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(wind * 0.8f, wind * 1.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.3f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.9f;
            noise.frequency = 0.5f;
            Fade(ps, (0f, 0f), (1f, 0.12f), (1f, 0.8f), (0f, 1f));
            ps.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
            return ps;
        }

        // 貼地的霧：繞著撞牆圈慢慢轉，遮住圍圈的底部；靠近鏡頭時淡掉
        static void BuildMist(Transform parent, AtmosphereData data)
        {
            var texture = StormBuilder.GetTexture($"{MatDir}/Fx_Mist.png", 64, StormBuilder.SoftDot);
            var lifetime = new Vector2(9f, 14f);
            var material = Particle("Fx_Mist", texture, true);
            var ps = NewParticles(parent, "Mist", material, data.mistCount / ((lifetime.x + lifetime.y) * 0.5f), lifetime, data.mistSize, data.mistColor);
            ps.transform.localPosition = Vector3.up * 0.9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = data.mistRing.y;
            shape.radiusThickness = 1f - data.mistRing.x / Mathf.Max(0.1f, data.mistRing.y);
            shape.rotation = new Vector3(90f, 0f, 0f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            velocity.orbitalX = velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f); // 三軸的模式要一樣，不然 Unity 會報錯
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Fade(ps, (0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f));
        }

        // ---------- 燈與後處理 ----------

        static Light BuildLights(Transform root, AtmosphereData data)
        {
            var parent = new GameObject(LightsName).transform;
            parent.SetParent(root, false);
            var pool = new GameObject("MoonPool").AddComponent<Light>();
            pool.transform.SetParent(parent, false);
            pool.transform.localPosition = Vector3.up * data.poolHeight;
            pool.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            pool.type = LightType.Spot;
            pool.color = data.poolColor;
            pool.intensity = data.poolIntensity;
            pool.range = data.poolHeight * 2.2f;
            pool.spotAngle = data.poolAngle;
            pool.innerSpotAngle = data.poolAngle * 0.35f;
            pool.shadows = LightShadows.None;
            StormBuilder.BuildBossLights(parent, data.bossKeyColor, data.bossKeyIntensity, data.bossKeyAngles,
                                         data.bossRimColor, data.bossRimIntensity, data.bossRimAngles);
            return pool;
        }

        static void BuildVolumes(AtmosphereData data)
        {
            var storm = AssetDatabase.LoadAssetAtPath<VolumeProfile>(StormProfilePath);
            if (storm == null)
            {
                storm = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(storm, StormProfilePath);
                storm.Add<ColorAdjustments>();
                storm.Add<Vignette>();
                storm.Add<Bloom>();
                foreach (var component in storm.components) AssetDatabase.AddObjectToAsset(component, storm);
            }
            if (storm.TryGet<ColorAdjustments>(out var color))
            {
                color.postExposure.Override(data.postExposure);
                color.contrast.Override(data.contrast);
                color.saturation.Override(data.saturation);
            }
            if (storm.TryGet<Vignette>(out var vignette))
            {
                vignette.intensity.Override(data.vignette);
                vignette.smoothness.Override(0.45f);
            }
            if (storm.TryGet<Bloom>(out var bloom))
            {
                bloom.intensity.Override(data.bloomIntensity);
                bloom.threshold.Override(data.bloomThreshold);
            }
            foreach (var component in storm.components) EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(storm);
            StormBuilder.EnsureVolume("BaseVolume", 0f, ArtTools.EnsureBaseVolumeProfile());
            StormBuilder.EnsureVolume("StormVolume", 1f, storm);
        }

        // ---------- 資產 ----------

        /// <summary>兩組天色；不存在時建立（之後在資產調）。</summary>
        public static AtmosphereData GetAtmosphere()
        {
            var data = AssetDatabase.LoadAssetAtPath<AtmosphereData>(AtmospherePath);
            if (data != null) return data;
            data = ScriptableObject.CreateInstance<AtmosphereData>();
            SetDefaultLooks(data);
            DaoDunDogBuilder.EnsureFolder(AtmospherePath.Substring(0, AtmospherePath.LastIndexOf('/')));
            AssetDatabase.CreateAsset(data, AtmospherePath);
            return data;
        }

        internal static void SetDefaultLooks(AtmosphereData data)
        {
            // 暴風雨前：陰沉的傍晚，細雨
            var calmFog = new Color(0.4f, 0.38f, 0.38f);
            data.calm = new AtmosphereData.Look
            {
                skybox = GetSky("Sky_ArenaCalm", new Color(0.25f, 0.28f, 0.36f), calmFog, new Color(0.26f, 0.25f, 0.25f), new Color(1f, 0.82f, 0.6f), 0.3f),
                sunColor = new Color(1f, 0.86f, 0.68f),
                sunIntensity = 1.05f,
                ambientSky = new Color(0.5f, 0.48f, 0.48f),
                ambientEquator = new Color(0.36f, 0.34f, 0.33f),
                ambientGround = new Color(0.18f, 0.17f, 0.16f),
                fogColor = calmFog,
                fogDensity = 0.016f,
                rain = 0.2f,
            };
            // 暴風雨：冷藍月光、濃霧（近林看得清、30 m 外的遠林只剩剪影）
            var stormFog = new Color(0.13f, 0.17f, 0.24f);
            data.storm = new AtmosphereData.Look
            {
                skybox = GetSky("Sky_ArenaStorm", new Color(0.025f, 0.04f, 0.08f), stormFog, new Color(0.06f, 0.08f, 0.12f), new Color(0.6f, 0.75f, 1f), 0.45f),
                sunColor = new Color(0.66f, 0.77f, 1f),
                sunIntensity = 0.75f,
                ambientSky = new Color(0.3f, 0.36f, 0.5f),
                ambientEquator = new Color(0.19f, 0.22f, 0.31f),
                ambientGround = new Color(0.09f, 0.1f, 0.13f),
                fogColor = stormFog,
                fogDensity = 0.04f,
                rain = 1f,
                pool = 1f,
            };
        }

        static Material GetSky(string name, Color top, Color horizon, Color bottom, Color glow, float glowIntensity)
        {
            string path = $"{SkyDir}/{name}.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky != null) return sky;
            sky = new Material(Shader.Find("BossFight/Sky Gradient")) { name = name };
            sky.SetColor("_TopColor", top);
            sky.SetColor("_HorizonColor", horizon);
            sky.SetColor("_BottomColor", bottom);
            sky.SetColor("_SunGlowColor", glow);
            sky.SetFloat("_SunGlowIntensity", glowIntensity);
            sky.SetFloat("_SunGlowPower", 18f);
            AssetDatabase.CreateAsset(sky, path);
            return sky;
        }

        static StormWeatherData GetWeather()
        {
            var weather = AssetDatabase.LoadAssetAtPath<StormWeatherData>(WeatherPath);
            if (weather != null) return weather;
            weather = ScriptableObject.CreateInstance<StormWeatherData>();
            // 樹林比熔岩山頂的懸崖近，閃電柱落在遠林後面，從樹冠上方劈下來
            weather.distanceMin = 62f;
            weather.distanceMax = 85f;
            weather.boltTop = 58f;
            weather.boltBottom = 2f;
            weather.boltWidth = 1.2f;
            weather.flashIntensity = 1.3f;
            AssetDatabase.CreateAsset(weather, WeatherPath);
            return weather;
        }

        // 雨聲跟熔岩山頂共用檔案，各自一個 ID、各自的音量
        static SoundId GetRainSound()
        {
            var entry = SoundTable.Load().Find(BerserkerCatAudioBuilder.BuildRain());
            return SoundTableEditor.Ensure(RainSound, entry != null ? entry.clips : null, 0.38f);
        }

        internal static Material Get(string name, string shader, string dir = MatDir)
        {
            string path = $"{dir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader)) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static Material GetBolt() => Get("Fx_SkyBolt", "BossFight/Sky Bolt");

        // 半透明粒子材質，只在不存在時建立；cameraFade：靠近鏡頭 2–7 m 內淡掉
        internal static Material Particle(string name, Texture2D texture, bool cameraFade, string dir = MatDir)
        {
            string path = $"{dir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = Get(name, "Universal Render Pipeline/Particles/Unlit", dir);
            material.SetColor("_BaseColor", Color.white);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (cameraFade)
            {
                const float near = 2f, far = 7f;
                material.SetFloat("_CameraFadingEnabled", 1f);
                material.SetFloat("_CameraNearFadeDistance", near);
                material.SetFloat("_CameraFarFadeDistance", far);
                material.SetVector("_CameraFadeParams", new Vector4(near, 1f / (far - near), 0f, 0f));
                material.EnableKeyword("_FADING_ON");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetArray(SerializedProperty array, IReadOnlyList<Object> values)
        {
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
