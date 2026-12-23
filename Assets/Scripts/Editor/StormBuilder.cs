using BossFight.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 暴風雨場景共用的零件（熔岩山頂 BerserkerCatSceneryBuilder、OIIA 貓競技場 ArenaWeatherBuilder）：
    /// 跟著主鏡頭的雨與雨聲、遠處的閃電、只照 Boss 的補光、後處理 Volume、粒子材質與柔邊圓點貼圖。數值由各場景的資料給。
    /// </summary>
    internal static class StormBuilder
    {
        public const string BossLightsName = "BossLights";
        public const string FlashName = "LightningFlash";
        const string RainSourceName = "Ambient_Rain";
        const float RainFall = 22f; // 一條雨絲落下多遠才消失 (m)

        public struct RainSpec
        {
            public float rate, speed, area, wind, length;
            public Color color;
            public Material material;
        }

        /// <summary>雨：雨區跟著主鏡頭（世界空間的粒子，鏡頭移動時雨絲不會被拖著走）。</summary>
        public static ParticleSystem BuildRain(Transform parent, RainSpec spec)
        {
            var rain = new GameObject("Rain");
            rain.transform.SetParent(parent, false);
            var follow = rain.AddComponent<FollowPosition>();
            var so = new SerializedObject(follow);
            so.FindProperty("offset").vector3Value = Vector3.up * 9f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var ps = rain.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startLifetime = RainFall / spec.speed;
            main.startSpeed = 0f;
            main.startSize = 0.03f;
            main.startColor = spec.color;
            main.maxParticles = Mathf.CeilToInt(spec.rate * RainFall / spec.speed * 1.2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = spec.rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spec.area, 0.5f, spec.area);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(spec.wind);
            velocity.y = new ParticleSystem.MinMaxCurve(-spec.speed);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = spec.length / spec.speed;
            renderer.sharedMaterial = spec.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>雨區跟著目前場景的主鏡頭。</summary>
        public static void WireRainCamera(Transform weather)
        {
            var rain = weather != null ? weather.GetComponentInChildren<FollowPosition>(true) : null;
            if (rain != null) DaoDunDogBuilder.SetReference(rain, "target", Camera.main != null ? Camera.main.transform : null);
        }

        /// <summary>雨聲：AudioManager 底下的循環環境音，登記在 ambientSources（吃音效音量）；檔案與音量在音效對照表。</summary>
        public static void WireRainSound(AudioManager audioManager, SoundId sound)
        {
            if (audioManager == null) return;
            var rainSource = audioManager.transform.Find(RainSourceName);
            if (rainSource == null) rainSource = new GameObject(RainSourceName, typeof(AudioSource)).transform;
            rainSource.SetParent(audioManager.transform, false);
            var source = rainSource.GetComponent<AudioSource>();
            source.clip = null; // SoundLoop 在 Awake 填
            source.loop = true;
            source.playOnAwake = false; // SoundLoop 填好檔案才播
            source.spatialBlend = 0f;
            var loop = rainSource.GetComponent<SoundLoop>();
            if (loop == null) loop = rainSource.gameObject.AddComponent<SoundLoop>();
            SoundTableEditor.SetSound(loop, "sound", sound.Id);
            SoundTableEditor.Save();
            var so = new SerializedObject(audioManager);
            var list = so.FindProperty("ambientSources");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = source;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>遠處的閃電：閃光燈（不投影子）＋ 三條閃電柱（主幹與分岔）。</summary>
        public static StormLightning BuildLightning(Transform parent, StormWeatherData weather, Material boltMaterial, Transform center)
        {
            var go = new GameObject("Lightning");
            go.transform.SetParent(parent, false);
            var lightning = go.AddComponent<StormLightning>();
            var flash = new GameObject(FlashName).AddComponent<Light>();
            flash.transform.SetParent(go.transform, false);
            flash.type = LightType.Directional;
            flash.shadows = LightShadows.None;
            flash.intensity = 0f;
            flash.color = weather.flashColor;
            var so = new SerializedObject(lightning);
            var bolts = so.FindProperty("bolts");
            bolts.arraySize = 3;
            for (int i = 0; i < bolts.arraySize; i++)
            {
                var line = new GameObject($"Bolt{i}").AddComponent<LineRenderer>();
                line.transform.SetParent(go.transform, false);
                line.useWorldSpace = true;
                line.positionCount = 0;
                line.sharedMaterial = boltMaterial;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
                line.numCapVertices = 0;
                line.numCornerVertices = 0;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                bolts.GetArrayElementAtIndex(i).objectReferenceValue = line;
            }
            so.FindProperty("data").objectReferenceValue = weather;
            so.FindProperty("flashLight").objectReferenceValue = flash;
            so.FindProperty("center").objectReferenceValue = center;
            so.ApplyModifiedPropertiesWithoutUndo();
            return lightning;
        }

        /// <summary>只照 Boss 的兩盞方向光（渲染層 ArtTools.BossLightLayer，不投影子）：不照地面與玩家，預兆的亮度不受影響。</summary>
        public static void BuildBossLights(Transform parent, Color keyColor, float keyIntensity, Vector2 keyAngles,
                                           Color rimColor, float rimIntensity, Vector2 rimAngles)
        {
            var root = new GameObject(BossLightsName).transform;
            root.SetParent(parent, false);
            void Add(string name, Color color, float intensity, Vector2 angles)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.rotation = Quaternion.Euler(angles.x, angles.y, 0f);
                light.type = LightType.Directional;
                light.color = color;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                light.GetUniversalAdditionalLightData().renderingLayers = 1u << ArtTools.BossLightLayer;
            }
            Add("Key", keyColor, keyIntensity, keyAngles);
            Add("Rim", rimColor, rimIntensity, rimAngles);
        }

        /// <summary>場景裡同名的全域 Volume，沒有就建一個。</summary>
        public static void EnsureVolume(string name, float priority, VolumeProfile profile)
        {
            Volume volume = null;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.name == name && v.transform.parent == null) volume = v;
            if (volume == null) volume = new GameObject(name).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.sharedProfile = profile;
        }

        /// <summary>灰階貼圖（白色，alpha 由 shape 給；座標 -1..1），只在不存在時產生。</summary>
        public static Texture2D GetTexture(string path, int size, System.Func<float, float, float> shape)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null) return texture;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)(Mathf.Clamp01(shape((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f)) * 255f));
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>圓形柔邊白點的形狀。</summary>
        public static float SoftDot(float x, float y)
        {
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            return a * a;
        }
    }
}
