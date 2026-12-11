using System.IO;
using BossFight.Hub;
using BossFight.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossFight.EditorTools
{
    /// <summary>
    /// Tools > Hub > Build Guide：休息區的功能引導（Dec 11）。
    /// 資產 ScriptableObjects/Hub/HubGuide.asset（沒有才建：觸發任務 SpinTheCat、節點 throwable、裝備 CapturedOiia）；
    /// 光點的柔邊圓點圖 Models/Hub/Textures/GuideDot.png 與加算材質 Models/Hub/Materials/Fx_GuideDot.mat（都只在不存在時建立）；
    /// 場景裡的 `Guide` 物件（每次重建：HubGuide，底下 `Trail` 是 ParticleSystem＋GuideTrail），接上 HubManager、VillageChief、Campfire、Blacksmith。
    /// Build Hub 在建介面之前會跑（介面要接 HubGuide）；從選單跑時接著重建休息區介面（黃色「!」）、重接 PlayerSpawner 並存檔。
    /// </summary>
    public static class HubGuideBuilder
    {
        public const string DataPath = HubBuilder.DataDir + "/HubGuide.asset";
        const string QuestPath = "Assets/ScriptableObjects/Progression/Quests/SpinTheCat.asset";
        const string EquipmentPath = "Assets/ScriptableObjects/Progression/Equipment/CapturedOiia.asset";
        const string TextureDir = "Assets/Models/Hub/Textures";
        const string DotTexturePath = TextureDir + "/GuideDot.png";
        const string MaterialPath = "Assets/Models/Hub/Materials/Fx_GuideDot.mat";
        const string ObjectName = "Guide";

        [MenuItem("Tools/Hub/Build Guide")]
        public static void BuildFromMenu()
        {
            var guide = Build();
            if (guide == null) return;
            var hub = Object.FindAnyObjectByType<HubManager>();
            var scanner = Object.FindAnyObjectByType<InteractionScanner>();
            if (hub != null && scanner != null) HubUIBuilder.Build(hub, scanner);
            PlayerSpawnerBuilder.Wire();
            EditorSceneManager.SaveScene(guide.gameObject.scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = guide.gameObject;
        }

        public static HubGuide Build()
        {
            var hub = Object.FindAnyObjectByType<HubManager>();
            var chief = Object.FindAnyObjectByType<VillageChief>();
            var campfire = Object.FindAnyObjectByType<Campfire>();
            var blacksmith = Object.FindAnyObjectByType<Blacksmith>();
            if (hub == null || chief == null || campfire == null || blacksmith == null)
            {
                Debug.LogError("[HubGuide] 需要場景裡的 HubManager、VillageChief、Campfire 與 Blacksmith（Tools > Hub > Build Hub）。");
                return null;
            }
            var data = EnsureData();
            var material = EnsureMaterial();

            foreach (var old in Object.FindObjectsByType<HubGuide>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ObjectName);
            if (hub.transform.parent != null) root.transform.SetParent(hub.transform.parent, false);
            var guide = root.AddComponent<HubGuide>();
            var so = new SerializedObject(guide);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("chief").objectReferenceValue = chief;
            so.FindProperty("campfire").objectReferenceValue = campfire;
            so.FindProperty("blacksmith").objectReferenceValue = blacksmith;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 光點路徑：不發射的 ParticleSystem，GuideTrail 每幀 SetParticles；平躺在地上
            var trailGo = new GameObject("Trail");
            trailGo.transform.SetParent(root.transform, false);
            var ps = trailGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.CeilToInt(data.maxLength / data.dotSpacing) + 2;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = trailGo.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = -10f; // 畫在其他半透明特效前面一點
            var trail = trailGo.AddComponent<GuideTrail>();
            var trailSo = new SerializedObject(trail);
            trailSo.FindProperty("data").objectReferenceValue = data;
            trailSo.FindProperty("guide").objectReferenceValue = guide;
            trailSo.FindProperty("hub").objectReferenceValue = hub;
            trailSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[HubGuide] 功能引導已建立：{DataPath}");
            return guide;
        }

        static HubGuideData EnsureData()
        {
            var data = AssetDatabase.LoadAssetAtPath<HubGuideData>(DataPath);
            if (data != null) return data;
            DaoDunDogBuilder.EnsureFolder(HubBuilder.DataDir);
            data = ScriptableObject.CreateInstance<HubGuideData>();
            data.triggerQuest = AssetDatabase.LoadAssetAtPath<QuestData>(QuestPath);
            data.equipment = AssetDatabase.LoadAssetAtPath<EquipmentData>(EquipmentPath);
            if (data.triggerQuest == null) Debug.LogWarning($"[HubGuide] 找不到觸發任務 {QuestPath}，在 HubGuide.asset 手動指定。");
            if (data.equipment == null) Debug.LogWarning($"[HubGuide] 找不到裝備 {EquipmentPath}（Tools > Progression > Build Throwables），在 HubGuide.asset 手動指定。");
            AssetDatabase.CreateAsset(data, DataPath);
            return data;
        }

        // 加算、雙面的 Particles/Unlit，貼柔邊圓點圖（顏色由粒子的頂點色給，底色是 HDR 的亮度）；只在不存在時建立
        static Material EnsureMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            var texture = EnsureDotTexture();
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Fx_GuideDot" };
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", new Color(2.5f, 2.5f, 2.5f, 1f)); // HDR：加算後夠亮、吃 Bloom
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetFloat("_Cull", (float)CullMode.Off);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }

        // 64×64 的柔邊圓點：中心實心、外圈漸淡
        static Texture2D EnsureDotTexture()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DotTexturePath);
            if (texture != null) return texture;
            DaoDunDogBuilder.EnsureFolder(TextureDir);
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.35f, 1f, r));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            File.WriteAllBytes(DotTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(DotTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(DotTexturePath);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(DotTexturePath);
        }
    }
}
