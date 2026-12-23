using System.Collections.Generic;
using System.Linq;
using BossFight.Core;
using BossFight.Hub;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 休息區的佈景（docs/Art/ART_STYLE.md「休息區（Phase 6）」）：照 HubLayoutData 的「佈景」與固定種子，在 Level 底下建 Scenery。
    /// HubBuilder.Build 最後會呼叫 Build；只改佈景時跑 Tools > Hub > Build Scenery（在開著的 Hub 場景原地重建 Level/Scenery 並存檔，不動其他物件）。
    /// 玩法不動，只換外觀：HubBuilder 的佔位物件（地面方塊、小路、樹、小屋、鐵匠鋪、營火、傳送門的柱子與門楣）留著碰撞、只關掉 Renderer；
    /// 村長（角色建模擱置）與傳送門中間的旋轉光面照舊。
    /// 碰撞：玩家走得到的佈景補上簡單的方塊或膠囊（Default 層）——第一排樹的樹幹（貼合模型、不比 trunkRadius 細）、村子小道具、
    /// 鐵匠鋪的背牆、水槽、風箱與鐵砧、營火對面與側邊的座椅圓木；刀盾狗坐的那根圓木、地基、平台、鋪石這類低矮的走得上去；牆外的佈景沒有碰撞。
    /// - 地面：Builder 產生的低面數網格（M_Palette 色格），可走範圍與牆外 GroundFlatMargin 以內是 y = 0 的平地，之後起伏、往外升高；
    ///   中心空地、連到各站位點的小路與站點前的空地直接畫成泥土色格（邊緣用雜訊打散），取代原本的色條。碰撞仍是 HubBuilder 的地面方塊。
    /// - 樹：佔位樹的位置與樹幹碰撞照舊、換成正式模型（離牆內緣 EdgeTreeBand 以內只用樹冠高的闊葉樹與枯樹，鏡頭才不會被針葉樹低枝片包住），
    ///   往外再種 outerTreeRows 排沒有碰撞的裝飾樹。
    /// - 站點：小屋、鐵匠鋪＋鐵砧、營火（火焰片掛 FlameFlicker、另加火星粒子）、座椅圓木（放在佔位圓木的位置與方向）、傳送門。
    /// - 小道具（告示板、木桶、木箱、柴堆、柵欄）照 HubLayoutData.props 擺；牆外的灌木、石頭、枯枝、樹樁、倒木隨機散佈。
    /// - 草叢用 Core/InstancedScatter（GPU Instancing，一區一個元件）：可走範圍是稀疏的矮草，避開小路、空地、站點、出生點；牆外林帶較密。
    /// 缺正式模型時不建佈景、佔位外觀維持顯示。
    /// </summary>
    public static class HubSceneryBuilder
    {
        const string SceneryName = "Scenery";
        const string DamageNumberPath = "Assets/Prefabs/Hazards/Fx_DamageNumber.prefab"; // 靶場的傷害數字
        const int HurtboxLayer = 9;
        const string GroundMeshPath = "Assets/Models/Hub/Meshes/Hub_Ground.asset"; // 每次重建覆寫（保留 GUID）
        public const string SkyMaterialPath = "Assets/Art/Materials/Sky_HubDusk.mat";
        const string SkyShader = "BossFight/Sky Gradient";
        const string FireMaterialPath = HubBuilder.MatDir + "/Hub_Fire.mat";
        // 以下是純編輯器的散佈參數（視覺）
        const float ChunkSize = 12f;
        const float GroundWarp = 8f;        // 平地以外格距放大的快慢（m）
        const float GroundFlatMargin = 2f;  // 隱形牆外多少 m 以內仍然平坦
        const float ReliefScale = 0.07f;    // 地面起伏的雜訊頻率（1/m）
        const float ColorScale = 0.15f;     // 地面色塊的雜訊頻率（1/m）
        const float TrunkClearance = 0.5f;  // 草離樹幹至少這麼遠（m）
        const float EdgeTreeBand = 3f;      // 離牆內緣這麼遠以內的樹只用樹冠高的種類（m）
        const float YardRadius = 1.6f;      // 站位點周圍的泥土空地半徑（m）
        const float DirtRim = 0.22f;        // 泥土邊緣的暗邊寬（m）
        const float DirtBlend = 1.4f;       // 小路與廣場交會處磨圓的範圍（m）
        const float DirtToneScale = 0.35f;  // 泥土深淺的雜訊頻率（1/m）
        const float MeadowScale = 0.11f;    // 草地深淺的雜訊頻率（1/m）
        const float ForestEdge = 1.4f;      // 離邊界多近開始是林緣的暗地（m）
        const float CoverScale = 0.24f;     // 草疏密的雜訊頻率（1/m）
        const float CampfireDirt = 2.5f;    // 營火周圍的泥土半徑（m）
        static readonly Vector2 TrunkSample = new Vector2(0.4f, 1.2f); // 量樹幹粗細的高度範圍（m，模型空間）
        const float TrunkSearch = 0.6f;     // 量樹幹時只看離中心軸這麼近的頂點（m，排除針葉樹的低枝片）
        // 站點模型裡碰得到、但 HubBuilder 沒有碰撞的部分（站點本地座標，跟著 Art/Blender/assets/hub 的模型尺寸；改模型時一起改）
        static readonly (string station, Vector3 center, Vector3 size)[] StationBlockers =
        {
            ("Blacksmith", new Vector3(0f, 1.42f, -3.68f), new Vector3(4.9f, 2.85f, 0.2f)),   // 背牆
            ("Blacksmith", new Vector3(1.3f, 0.25f, -2.8f), new Vector3(1.1f, 0.5f, 0.6f)),   // 水槽
            ("Blacksmith", new Vector3(-0.3f, 0.5f, -2.45f), new Vector3(0.55f, 1f, 0.9f)),   // 風箱
        };
        // 模型外框比擋路的部分寬很多的小道具（屋頂、牌子、燈臂）：用這個半徑的膠囊當碰撞（m）
        static readonly Dictionary<string, float> SlimProps = new Dictionary<string, float>
        {
            { "SM_Well", 1f }, { "SM_Signpost", 0.2f }, { "SM_LightPost", 0.22f }, { "SM_Lantern", 0.2f },
            { "SM_AppleTree_A", 0.22f }, { "SM_AppleTree_B", 0.22f },
        };
        const float PostRadius = 0.3f;      // 比這細的柱子只擋人、不擋鏡頭：掃過鏡頭時會把鏡頭拉近約 0.35 秒
        const int CameraIgnoredLayer = 2;   // Ignore Raycast：鏡頭的 Deoccluder 只看 Default 與 ArenaWall，角色照樣撞得到
        const string RopeMeshPath = "Assets/Models/Hub/Meshes/Hub_PlazaRopes.asset"; // 每次重建覆寫（保留 GUID）
        const int RopeSegments = 12;
        const float RopeRadius = 0.022f;
        static readonly Vector3 VortexCenter = new Vector3(0f, 2.2f, 0f); // 門洞的中心（站點本地）
        const float VortexStretch = 1.2f;   // 漩渦是圓的、門洞是直的：沿高度拉長
        const float AnvilRadius = 0.33f;    // 鐵砧樹墩底座的半徑（m）
        const float AnvilHeight = 0.9f;
        const string FrontSeat = "SeatLog_Front"; // HubBuilder 營火玩家那一邊的圓木（站位點正下方）

        static readonly string[] RequiredModels = { "SM_Hut", "SM_Blacksmith", "SM_Anvil", "SM_Campfire", "SM_SeatLog", "SM_Portal", "SM_PortalVortex",
                                                   "SM_PlazaPaving", "SM_LightPost", "SM_PaperLantern_A", "SM_PaperLantern_B", "SM_Tree_Pine_A" };

        static readonly (string id, float weight)[] RowTreeKinds =
        {
            ("SM_Tree_Pine_A", 0.28f), ("SM_Tree_Pine_B", 0.24f), ("SM_Tree_Pine_C", 0.2f), ("SM_Tree_Pine_D", 0.08f),
            ("SM_Tree_Broad_A", 0.08f), ("SM_Tree_Broad_C", 0.08f), ("SM_Tree_Dead_B", 0.04f),
        };
        // 隱形牆把鏡頭擋在牆內緣，針葉樹的低枝片會把鏡頭包住，所以靠近可走範圍的只用樹冠高的闊葉樹與枯樹（同序章）
        static readonly (string id, float weight)[] EdgeTreeKinds =
            { ("SM_Tree_Broad_A", 0.4f), ("SM_Tree_Broad_C", 0.42f), ("SM_Tree_Broad_B", 0.1f), ("SM_Tree_Dead_A", 0.08f) };
        static readonly (string id, float weight)[] OuterTreeKinds =
        {
            ("SM_Tree_Pine_A", 0.3f), ("SM_Tree_Pine_B", 0.25f), ("SM_Tree_Pine_C", 0.22f), ("SM_Tree_Pine_D", 0.1f),
            ("SM_Tree_Broad_B", 0.08f), ("SM_Tree_Dead_A", 0.05f),
        };
        // 村莊裡（到隱形牆為止）只放矮的深綠色草、三葉草、蕨類與花：高草會讓村子看起來沒人打理（使用者決定），只長在牆外的森林
        static readonly (string id, float weight)[] MeadowGrass =
            { ("SM_HubGrass_A", 0.42f), ("SM_HubClover", 0.26f), ("SM_HubFlower_A", 0.18f), ("SM_HubFlower_B", 0.14f) };
        static readonly (string id, float weight)[] EdgeGrass = // 林緣與樹腳：蕨類為主，樹幹不會像一根根插在平地上的柱子
            { ("SM_HubFern", 0.42f), ("SM_HubGrass_A", 0.25f), ("SM_HubClover", 0.1f), ("SM_HubFlower_A", 0.13f), ("SM_HubFlower_B", 0.1f) };
        static readonly (string id, float weight)[] ForestGrass =
            { ("SM_HubFern", 0.5f), ("SM_HubGrass_C", 0.12f), ("SM_HubGrass_B", 0.28f), ("SM_Grass_Clump_C", 0.1f) };

        struct PropKind
        {
            public string[] ids;
            public float density;     // 個 / m²（乘上 propDensity）
            public Vector2 scale;
            public float sink;        // 往地裡埋的比例
            public float clearance;   // 離樹幹與其他道具至少多遠（m）
        }

        static readonly PropKind[] ForestProps =
        {
            new PropKind { ids = new[] { "SM_Log_A", "SM_Log_B" }, density = 0.003f, scale = new Vector2(0.9f, 1.2f), clearance = 1.4f },
            new PropKind { ids = new[] { "SM_Rock_E", "SM_Rock_F" }, density = 0.002f, scale = new Vector2(0.8f, 1.2f), sink = 0.12f, clearance = 1.6f },
            new PropKind { ids = new[] { "SM_Stump_A", "SM_Stump_B" }, density = 0.004f, scale = new Vector2(0.8f, 1.2f), clearance = 1f },
            new PropKind { ids = new[] { "SM_Bush_A", "SM_Bush_B", "SM_Bush_C" }, density = 0.03f, scale = new Vector2(0.8f, 1.3f), clearance = 0.6f },
            new PropKind { ids = new[] { "SM_Rock_A", "SM_Rock_B" }, density = 0.008f, scale = new Vector2(0.7f, 1.3f), sink = 0.12f, clearance = 0.8f },
            new PropKind { ids = new[] { "SM_Rock_C", "SM_Rock_D" }, density = 0.012f, scale = new Vector2(0.8f, 1.5f), sink = 0.1f, clearance = 0.3f },
            new PropKind { ids = new[] { "SM_Twig_A", "SM_Twig_B", "SM_Twig_C" }, density = 0.01f, scale = new Vector2(0.8f, 1.3f), clearance = 0.3f },
        };

        static readonly PropKind EdgeBushes = new PropKind { ids = new[] { "SM_Bush_A", "SM_Bush_B", "SM_Bush_C" }, density = 0.16f, scale = new Vector2(0.8f, 1.35f), clearance = 0.75f };

        // 站點（HubBuilder 的物件名稱）→ 放在站點原點的模型
        static readonly (string station, string[] models)[] StationModels =
        {
            ("Hut", new[] { "SM_Hut" }),
            ("Blacksmith", new[] { "SM_Blacksmith", "SM_Anvil" }),
            ("Campfire", new[] { "SM_Campfire" }),
            ("Portal", new[] { "SM_Portal" }),
        };

        [MenuItem("Tools/Hub/Build Scenery")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HubBuilder.ScenePath)
            {
                Debug.LogWarning("[Hub] 請先開啟 Hub 場景。");
                return;
            }
            // HubBuilder 建在根層，場景裡可能另外被收進分組物件（例如 HubContent），所以整個場景找
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var level = all.FirstOrDefault(t => t.name == "Level" && t.Find("Trees") != null);
            // 佈景底下也有一個放站點模型的 Stations（裡面也有 Hut），要排除，不然會拿到等一下就被刪掉的那個
            var stations = all.FirstOrDefault(t => t.name == "Stations" && t.Find("Hut") != null && !UnderScenery(t));
            if (level == null || stations == null)
            {
                Debug.LogWarning("[Hub] 找不到 Level 或 Stations，先跑 Tools > Hub > Build Hub。");
                return;
            }
            var layout = AssetDatabase.LoadAssetAtPath<HubLayoutData>(HubBuilder.LayoutPath);
            var atmosphere = AssetDatabase.LoadAssetAtPath<HubAtmosphereData>(HubBuilder.AtmospherePath);
            Debug.Log(Build(level, stations, layout, atmosphere));
            ApplyAtmosphere(atmosphere);
            PlayerSpawnerBuilder.Wire(); // 雞要知道玩家在哪（IPlayerBinding）
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            TitleBuilder.RebuildIfExists(); // 標題畫面的背景是這份佈景的複本（T32）
        }

        static bool UnderScenery(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
            {
                if (p.name == SceneryName) return true;
            }
            return false;
        }

        [MenuItem("Tools/Hub/Apply Atmosphere")]
        public static void ApplyAtmosphereFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HubBuilder.ScenePath)
            {
                Debug.LogWarning("[Hub] 請先開啟 Hub 場景。");
                return;
            }
            ApplyAtmosphere(AssetDatabase.LoadAssetAtPath<HubAtmosphereData>(HubBuilder.AtmospherePath));
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hub] 已套用天色（漸層天空、主光、環境光、霧、基礎後處理）。");
        }

        /// <summary>
        /// 黃昏天色（ART_STYLE「光照與後處理」）：三色漸層天空 Sky_HubDusk（地平線色 = 霧色，顏色以 HubAtmosphereData 為準、每次寫回材質）
        /// 接到 HubAtmosphereData.skybox，加上三個場景共用的基礎後處理 BaseVolume（VP_LowPolyBase），再用 HubAtmosphere 套用主光、環境光與霧。
        /// </summary>
        public static void ApplyAtmosphere(HubAtmosphereData data)
        {
            if (data == null) return;
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find(SkyShader)) { name = "Sky_HubDusk" };
                AssetDatabase.CreateAsset(sky, SkyMaterialPath);
            }
            sky.SetColor("_TopColor", data.skyTopColor);
            sky.SetColor("_HorizonColor", data.fogColor);
            sky.SetColor("_BottomColor", data.skyBottomColor);
            sky.SetColor("_SunGlowColor", data.sunColor);
            EditorUtility.SetDirty(sky);
            if (data.skybox != sky)
            {
                data.skybox = sky;
                EditorUtility.SetDirty(data);
            }
            var volume = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<Volume>(true)).FirstOrDefault(v => v.name == "BaseVolume");
            if (volume == null) volume = new GameObject("BaseVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = ArtTools.EnsureBaseVolumeProfile();
            var atmosphere = Object.FindAnyObjectByType<HubAtmosphere>();
            if (atmosphere != null) atmosphere.Apply();
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        /// <summary>在 level 底下重建 Scenery（舊的先刪掉），關掉佔位外觀；回傳摘要。</summary>
        public static string Build(Transform level, Transform stations, HubLayoutData layout, HubAtmosphereData atmosphere)
        {
            var old = level.Find(SceneryName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var library = ArtLibrary.Load();
            trunkRadii.Clear(); // 模型可能重新匯入過
            var missing = RequiredModels.Where(id => library == null || library.Get(id) == null).ToArray();
            if (missing.Length > 0)
            {
                SetLegacyVisible(level, stations, true);
                return $"[Hub] 缺正式模型（{string.Join("、", missing)}），佈景不建，維持佔位外觀。";
            }

            var root = new GameObject(SceneryName).transform;
            root.SetParent(level, false);
            var terrain = new Terrain(layout);
            var random = new System.Random(layout.visualSeed);
            var paths = PathSegments(layout);

            BuildGround(root, layout, terrain, paths);
            var trunks = new List<Vector3>();
            int trees = BuildForest(root, level, layout, terrain, library, random, trunks);
            BuildStations(root, stations, atmosphere);
            var keepOut = KeepOut(layout, library);
            BuildPlaza(root, layout);
            int village = BuildVillageProps(root, layout, terrain, library, keepOut);
            BuildChickens(root, layout, atmosphere);
            int range = BuildRange(root, layout, terrain, library);
            int clumps = BuildGrass(root, layout, terrain, library, random, trunks, keepOut, paths);
            int props = BuildForestProps(root, layout, terrain, library, random, trunks);
            SetLegacyVisible(level, stations, false);
            AssetDatabase.SaveAssets();
            return $"[Hub] 佈景：{trees} 棵樹、{village} 個村子小道具、{range} 個靶、{clumps} 叢草、{props} 個林地道具。";
        }

        // ---------------------------------------------------------------- 佔位外觀

        /// <summary>HubBuilder 的佔位外觀（地面方塊、小路、樹、小屋、鐵匠鋪、營火、傳送門）：只開關 Renderer，碰撞不動。</summary>
        static void SetLegacyVisible(Transform level, Transform stations, bool visible)
        {
            foreach (var name in new[] { "Ground", "Paths", "Trees" })
                SetRenderers(level.Find(name), visible);
            foreach (var name in new[] { "Hut", "Blacksmith", "Campfire", "Portal" })
                SetRenderers(stations.Find(name), visible);
        }

        static void SetRenderers(Transform root, bool visible)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        }

        // ---------------------------------------------------------------- 地形

        /// <summary>
        /// 地面的高度：可走範圍與隱形牆外 GroundFlatMargin 以內是 0，之後起伏、往外升高。
        /// Outside 是離邊界折線的距離（外側為正、裡面為負）。
        /// </summary>
        class Terrain
        {
            readonly Vector2[] boundary;
            readonly float flat, relief, rise, riseSpan;
            readonly Vector2 offset;

            public Terrain(HubLayoutData layout)
            {
                boundary = layout.boundary;
                flat = layout.wallOffset + layout.wallThickness + GroundFlatMargin;
                relief = layout.groundRelief;
                rise = layout.groundRise;
                Center = boundary.Aggregate(Vector2.zero, (a, b) => a + b) / boundary.Length;
                FlatRadius = boundary.Max(p => (p - Center).magnitude) + flat + 1f;
                riseSpan = Mathf.Max(layout.groundRadius - FlatRadius - 10f, 1f);
                var r = new System.Random(layout.visualSeed + 1);
                offset = new Vector2((float)r.NextDouble() * 100f, (float)r.NextDouble() * 100f);
            }

            public Vector2 Center { get; }
            /// <summary>以 Center 為圓心、涵蓋所有平地的半徑（地面網格在這個半徑以內格距固定）。</summary>
            public float FlatRadius { get; }
            public float FlatBand => flat;

            public float Outside(Vector2 p)
            {
                float d = float.MaxValue;
                for (int i = 0; i < boundary.Length; i++)
                    d = Mathf.Min(d, SegmentDistance(p, boundary[i], boundary[(i + 1) % boundary.Length]));
                return HubBuilder.Inside(boundary, p) ? -d : d;
            }

            public float Height(Vector2 p)
            {
                float s = Outside(p);
                if (s <= flat) return 0f;
                float bumps = Mathf.SmoothStep(0f, 1f, (s - flat) / 6f) *
                              (Mathf.PerlinNoise(p.x * ReliefScale + offset.x, p.y * ReliefScale + offset.y) - 0.35f) * relief;
                float t = Mathf.Clamp01((s - flat - 10f) / riseSpan);
                return Mathf.Max(bumps, -0.2f) + rise * t * t;
            }

            public Vector3 At(Vector2 p) => new Vector3(p.x, Height(p), p.y);

            public float Noise(Vector2 p, float scale, float seed) =>
                Mathf.PerlinNoise(p.x * scale + offset.x + seed, p.y * scale + offset.y + seed);
        }

        internal static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - p).magnitude;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>小路：中心空地連到各站位點（跟 HubBuilder 的色條一樣）。</summary>
        static List<(Vector2 a, Vector2 b)> PathSegments(HubLayoutData layout) =>
            layout.stations.Where(s => s != null)
                .Select(s => (layout.plazaCenter, Flat(HubBuilder.StandPosition(s))))
                .Where(seg => (seg.Item2 - seg.Item1).sqrMagnitude > 0.01f).ToList();

        static void BuildGround(Transform root, HubLayoutData layout, Terrain terrain, List<(Vector2 a, Vector2 b)> paths)
        {
            // 三角格子（列與列錯開半格），平地以內格距固定，之外依 GroundWarp 往外拉大：f(d) = r0 + (d - r0)(1 + (d - r0) / L)
            float s = layout.groundCellSize, r0 = terrain.FlatRadius, L = GroundWarp;
            float outer = Mathf.Max(layout.groundRadius, r0 + s);
            float maxD = r0 + (-1f + Mathf.Sqrt(1f + 4f * (outer - r0) / L)) * L * 0.5f;
            float rowH = s * Mathf.Sqrt(3f) * 0.5f;
            int nx = Mathf.CeilToInt(maxD / s) + 1, nz = Mathf.CeilToInt(maxD / rowH) + 1;
            var random = new System.Random(layout.visualSeed + 2);
            var points = new Dictionary<(int, int), Vector3>();
            for (int j = -nz; j <= nz; j++)
            for (int i = -nx; i <= nx; i++)
            {
                var p = new Vector2((i + ((j & 1) != 0 ? 0.5f : 0f)) * s, j * rowH);
                p += new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * s * 0.4f;
                float d = p.magnitude;
                if (d > maxD) continue;
                if (d > r0) p *= (r0 + (d - r0) * (1f + (d - r0) / L)) / d;
                points[(i, j)] = terrain.At(p + terrain.Center);
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, string cell)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                if (n.y < 0f) { (b, c) = (c, b); n = -n; }
                n.Normalize();
                var uv = ArtTools.PaletteUV(cell);
                foreach (var v in new[] { a, b, c })
                {
                    triangles.Add(vertices.Count);
                    vertices.Add(v);
                    normals.Add(n);
                    uvs.Add(uv);
                }
            }
            void Triangle((int, int) a, (int, int) b, (int, int) c)
            {
                if (!points.TryGetValue(a, out var pa) || !points.TryGetValue(b, out var pb) || !points.TryGetValue(c, out var pc)) return;
                if (terrain.Outside(Flat(pa)) > terrain.FlatBand || terrain.Outside(Flat(pb)) > terrain.FlatBand || terrain.Outside(Flat(pc)) > terrain.FlatBand)
                {
                    var center = Flat((pa + pb + pc) / 3f);
                    float n = terrain.Noise(center, ColorScale, 0f);
                    bool steep = Mathf.Abs(Vector3.Cross(pb - pa, pc - pa).normalized.y) < 0.92f;
                    Face(pa, pb, pc, steep ? "grass.d" : n < 0.35f ? "moss.d" : n < 0.65f ? "grass.d" : "moss.m");
                    return;
                }
                Meadow(pa, pb, pc);
            }
            // 平地的色塊：每條界線都把三角形切開，所以小路、草地深淺、林緣的邊是順的折線，不是一格一格的三角形
            void Meadow(Vector3 a, Vector3 b, Vector3 c)
            {
                Cut(a, b, c, p => DirtDistance(layout, terrain, paths, p),
                    (d, e, f) => Cut(d, e, f, p => DirtDistance(layout, terrain, paths, p) + DirtRim,
                        (g, h, i) => Cut(g, h, i, p => terrain.Noise(p, DirtToneScale, 7f) - 0.52f, (u, v, w) => Face(u, v, w, "earth.l"), (u, v, w) => Face(u, v, w, "sand.d")),
                        (g, h, i) => Face(g, h, i, "earth.m")),
                    (d, e, f) => Cut(d, e, f, p => terrain.Outside(p) + ForestEdge + (terrain.Noise(p, 0.3f, 23f) - 0.5f) * 2.4f,
                        (g, h, i) => Cut(g, h, i, p => terrain.Noise(p, MeadowScale, 0f) - 0.36f, (u, v, w) => Face(u, v, w, "moss.m"),
                            (u, v, w) => Cut(u, v, w, p => terrain.Noise(p, MeadowScale, 0f) - 0.62f, (x, y, q) => Face(x, y, q, "grass.m"), (x, y, q) => Face(x, y, q, "leaf.l"))),
                        (g, h, i) => Cut(g, h, i, p => terrain.Noise(p, ColorScale, 0f) - 0.5f, (u, v, w) => Face(u, v, w, "moss.d"), (u, v, w) => Face(u, v, w, "grass.d"))));
            }
            // 切開的邊在相鄰三角形上不一定對得上，底下墊一塊草地，縫裡不會透出天空
            var (low, high) = Bounds(layout, terrain.FlatBand);
            Vector3 under = Vector3.down * 0.03f, corner = new Vector3(low.x, 0f, high.y), far = new Vector3(high.x, 0f, low.y);
            Face(HubLayoutData.Ground(low) + under, corner + under, HubLayoutData.Ground(high) + under, "grass.d");
            Face(HubLayoutData.Ground(low) + under, HubLayoutData.Ground(high) + under, far + under, "grass.d");
            for (int j = -nz; j < nz; j++)
            for (int i = -nx; i < nx; i++)
            {
                if ((j & 1) == 0)
                {
                    Triangle((i, j), (i + 1, j), (i, j + 1));
                    Triangle((i + 1, j), (i + 1, j + 1), (i, j + 1));
                }
                else
                {
                    Triangle((i, j), (i + 1, j), (i + 1, j + 1));
                    Triangle((i, j), (i + 1, j + 1), (i, j + 1));
                }
            }

            var mesh = new Mesh { indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            DaoDunDogBuilder.EnsureFolder(GroundMeshPath.Substring(0, GroundMeshPath.LastIndexOf('/')));
            mesh = PrologueSceneryBuilder.SaveMesh(mesh, GroundMeshPath);

            var ground = new GameObject("Ground", typeof(MeshFilter), typeof(MeshRenderer));
            ground.transform.SetParent(root, false);
            ground.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ground.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtTools.PaletteMaterial);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ground.isStatic = true;
        }

        /// <summary>
        /// 離泥土範圍邊緣的距離（裡面為負）：廣場、小路、站位點前與營火周圍的聯集，交會處磨圓，邊緣用雜訊彎一點。
        /// 地面的色塊與草的分布都用它，所以草剛好長到路邊。
        /// </summary>
        static float DirtDistance(HubLayoutData layout, Terrain terrain, List<(Vector2 a, Vector2 b)> paths, Vector2 p)
        {
            float d = Vector2.Distance(p, layout.plazaCenter) - layout.plazaRadius;
            foreach (var (a, b) in paths) d = SmoothMin(d, SegmentDistance(p, a, b) - layout.pathWidth * 0.5f);
            foreach (var st in layout.stations)
            {
                if (st == null) continue;
                if (st.kind == HubStationKind.Campfire) d = SmoothMin(d, Vector2.Distance(p, st.position) - CampfireDirt);
                d = SmoothMin(d, Vector2.Distance(p, Flat(HubBuilder.StandPosition(st))) - YardRadius);
            }
            return d + (terrain.Noise(p, 0.45f, 41f) - 0.5f) * 0.9f;
        }

        internal static float SmoothMin(float a, float b)
        {
            float h = Mathf.Max(DirtBlend - Mathf.Abs(a - b), 0f) / DirtBlend;
            return Mathf.Min(a, b) - h * h * DirtBlend * 0.25f;
        }

        // 三角形沿 distance = 0 切開，負的那邊交給 inside、正的交給 outside
        internal static void Cut(Vector3 a, Vector3 b, Vector3 c, System.Func<Vector2, float> distance,
                        System.Action<Vector3, Vector3, Vector3> inside, System.Action<Vector3, Vector3, Vector3> outside)
        {
            float da = distance(Flat(a)), db = distance(Flat(b)), dc = distance(Flat(c));
            bool ia = da < 0f, ib = db < 0f, ic = dc < 0f;
            if (ia == ib && ib == ic)
            {
                (ia ? inside : outside)(a, b, c);
                return;
            }
            // 轉成 a 自己在一邊
            if (ia == ic) (a, b, c, da, db, dc, ia) = (b, c, a, db, dc, da, ib);
            else if (ia == ib) (a, b, c, da, db, dc, ia) = (c, a, b, dc, da, db, ic);
            var p = Vector3.Lerp(a, b, da / (da - db));
            var q = Vector3.Lerp(a, c, da / (da - dc));
            (ia ? inside : outside)(a, p, q);
            (ia ? outside : inside)(p, b, c);
            (ia ? outside : inside)(p, c, q);
        }

        // ---------------------------------------------------------------- 樹

        static int BuildForest(Transform root, Transform level, HubLayoutData layout, Terrain terrain, ArtLibrary library,
                               System.Random random, List<Vector3> trunks)
        {
            var forest = new GameObject("Forest").transform;
            forest.SetParent(root, false);
            int count = 0;
            // 佔位樹（有樹幹碰撞）的位置照舊，換外觀
            var legacy = level.Find("Trees");
            if (legacy != null)
            {
                foreach (Transform tree in legacy)
                {
                    var p = Flat(tree.position);
                    var kinds = terrain.Outside(p) < layout.wallOffset + EdgeTreeBand ? EdgeTreeKinds : RowTreeKinds;
                    if (Tree(forest, $"Tree_{count:000}", terrain.At(p), kinds, layout, library, random, true)) count++;
                    trunks.Add(terrain.At(p));
                }
            }
            // 裝飾樹：沿邊界往外推的折線；凹角往外推會打結，所以只收真的離邊界約那麼遠的點
            var placed = trunks.Select(Flat).ToList();
            for (int row = 0; row < layout.outerTreeRows; row++)
            {
                float distance = layout.outerRowStart + row * layout.outerRowSpacing;
                var ring = HubBuilder.Offset(layout.boundary, distance);
                float t = (float)random.NextDouble() * layout.outerTreeSpacing;
                for (int i = 0; i < ring.Length; i++)
                {
                    Vector2 a = ring[i], b = ring[(i + 1) % ring.Length];
                    float length = Vector2.Distance(a, b);
                    var dir = (b - a) / Mathf.Max(length, 1e-4f);
                    var normal = new Vector2(dir.y, -dir.x);
                    for (; t < length; t += layout.outerTreeSpacing)
                    {
                        var p = a + dir * (t + PrologueSceneryBuilder.Jitter(random) * 0.8f) + normal * PrologueSceneryBuilder.Jitter(random) * 0.9f;
                        if (Mathf.Abs(terrain.Outside(p) - distance) > 1.5f) continue;
                        if (placed.Any(q => (q - p).sqrMagnitude < layout.outerTreeSpacing * layout.outerTreeSpacing * 0.36f)) continue;
                        if (Tree(forest, $"Outer_{row}_{count:000}", terrain.At(p), OuterTreeKinds, layout, library, random, false)) count++;
                        placed.Add(p);
                        trunks.Add(terrain.At(p));
                    }
                    t -= length;
                }
            }
            return count;
        }

        /// <summary>collide：佔位樹的位置（玩家碰得到），樹幹加貼合模型的膠囊碰撞（比佔位的 trunkRadius 細就用 trunkRadius）。</summary>
        static bool Tree(Transform root, string name, Vector3 position, (string id, float weight)[] kinds, HubLayoutData layout,
                         ArtLibrary library, System.Random random, bool collide)
        {
            string id = PrologueSceneryBuilder.Pick(kinds, random);
            float scale = Mathf.Lerp(layout.treeScale.x, layout.treeScale.y, (float)random.NextDouble());
            float yaw = (float)random.NextDouble() * 360f;
            var model = library.Get(id);
            if (model == null) return false;
            var holder = PrologueSceneryBuilder.Holder(root, name, position, yaw, scale);
            ArtLibrary.Spawn(id, holder);
            if (collide)
            {
                var capsule = holder.gameObject.AddComponent<CapsuleCollider>();
                capsule.radius = Mathf.Max(layout.trunkRadius / scale, TrunkRadius(model));
                capsule.height = layout.wallHeight / scale;
                capsule.center = Vector3.up * capsule.height * 0.5f;
            }
            PrologueSceneryBuilder.MarkStatic(holder);
            return true;
        }

        static readonly Dictionary<GameObject, float> trunkRadii = new Dictionary<GameObject, float>();

        /// <summary>模型樹幹在離地 TrunkSample 高度的半徑（只看離中心軸 TrunkSearch 以內的頂點，排除低枝片）；量不到時 0。</summary>
        static float TrunkRadius(GameObject model)
        {
            if (trunkRadii.TryGetValue(model, out var cached)) return cached;
            float r = 0f;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                foreach (var v in filter.sharedMesh.vertices)
                {
                    if (v.y < TrunkSample.x || v.y > TrunkSample.y) continue;
                    float d = new Vector2(v.x, v.z).magnitude;
                    if (d < TrunkSearch) r = Mathf.Max(r, d);
                }
            }
            return trunkRadii[model] = r;
        }

        // ---------------------------------------------------------------- 站點

        static void BuildStations(Transform root, Transform stations, HubAtmosphereData atmosphere)
        {
            var group = new GameObject("Stations").transform;
            group.SetParent(root, false);
            foreach (var (station, models) in StationModels)
            {
                var source = stations.Find(station);
                if (source == null) continue;
                var holder = new GameObject(station).transform;
                holder.SetParent(group, false);
                holder.SetPositionAndRotation(source.position, source.rotation);
                foreach (var id in models) ArtLibrary.Spawn(id, holder);
                foreach (var (name, center, size) in StationBlockers.Where(b => b.station == station))
                {
                    var box = holder.gameObject.AddComponent<BoxCollider>();
                    box.center = center;
                    box.size = size;
                }
                if (station == "Blacksmith")
                {
                    // 佔位的鐵砧碰撞只有 0.45 × 0.35 m，比模型的樹墩細
                    var anvil = holder.gameObject.AddComponent<CapsuleCollider>();
                    anvil.radius = AnvilRadius;
                    anvil.height = AnvilHeight;
                    anvil.center = Vector3.up * AnvilHeight * 0.5f;
                }
                PrologueSceneryBuilder.MarkStatic(holder);
                if (station == "Campfire") DressCampfire(holder, source, atmosphere);
                if (station == "Portal") DressPortal(holder, atmosphere);
            }
        }

        /// <summary>營火：火焰片掛 FlameFlicker（不能是 Static，否則縮放不會動）、加火星粒子、座椅圓木放在佔位圓木的位置與方向。</summary>
        static void DressCampfire(Transform holder, Transform source, HubAtmosphereData atmosphere)
        {
            var flames = holder.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Flame_")).OrderBy(t => t.name).ToArray();
            foreach (var f in flames) f.gameObject.isStatic = false;
            if (flames.Length > 0)
            {
                var flicker = flames[0].parent.gameObject.AddComponent<FlameFlicker>();
                var so = new SerializedObject(flicker);
                so.FindProperty("data").objectReferenceValue = atmosphere;
                IntroCutsceneBuilder.SetArray(so.FindProperty("flames"), flames.ToList());
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            BuildSparks(holder);
            foreach (Transform child in source)
            {
                if (!child.name.StartsWith("SeatLog")) continue;
                // 佔位圓木是轉倒的圓柱：本地 Y 是圓木的軸；SM_SeatLog 沿模型 X 長
                var axis = child.up;
                float yaw = Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg;
                var seat = PrologueSceneryBuilder.Holder(holder, child.name, new Vector3(child.position.x, 0f, child.position.z), yaw, 1f);
                ArtLibrary.Spawn("SM_SeatLog", seat);
                // 刀盾狗坐的那根（站位點就在正上方）照 T21 走得上去，其他兩根擋路
                if (child.name != FrontSeat)
                {
                    var bounds = MeshBounds(seat.gameObject);
                    var capsule = seat.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 0; // 沿圓木（模型 X）
                    capsule.radius = bounds.extents.y;
                    capsule.height = bounds.size.x;
                    capsule.center = bounds.center;
                }
                PrologueSceneryBuilder.MarkStatic(seat);
            }
        }

        // 火星：從火焰往上飄的小亮點（原本的火焰粒子跟佔位外觀一起關掉）
        static void BuildSparks(Transform holder)
        {
            var ps = Sparkles(holder, "Sparks", Vector3.up * 0.5f, Quaternion.Euler(-90f, 0f, 0f), 12f,
                              new Color(1f, 0.6f, 0.2f), new Color(1f, 0.85f, 0.45f), new Color(1f, 0.35f, 0.08f));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.2f;
        }

        /// <summary>
        /// 傳送門：門洞裡的漩渦（各層用 Spin 轉不同的速度，不能是 Static）、一盞紫色點光源、從門框往中心吸進去的光點。
        /// </summary>
        static void DressPortal(Transform holder, HubAtmosphereData atmosphere)
        {
            var pivot = new GameObject("Vortex").transform;
            pivot.SetParent(holder, false);
            pivot.localPosition = VortexCenter;
            pivot.localScale = new Vector3(1f, VortexStretch, 1f);
            var model = ArtLibrary.Spawn("SM_PortalVortex", pivot);
            var spin = atmosphere.portalSpin;
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                // 其他層是底盤的子物件，跟著底盤轉，所以轉速扣掉底盤的
                float speed = part.name.EndsWith("_Arms") ? spin.y - spin.x : part.name.EndsWith("_Wisps") ? spin.z - spin.x
                    : part.name.EndsWith("_Core") ? spin.w - spin.x : spin.x;
                var axis = part.transform.InverseTransformDirection(holder.forward).normalized;
                var so = new SerializedObject(part.gameObject.AddComponent<Spin>());
                so.FindProperty("degreesPerSecond").vector3Value = axis * speed;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var light = PointLight(holder, "PortalLight", VortexCenter + Vector3.forward * 1.2f, atmosphere.portalLightColor, atmosphere.portalLightIntensity);
            light.range = atmosphere.portalLightRange;

            var ps = Sparkles(holder, "Motes", VortexCenter + Vector3.forward * 0.25f, Quaternion.identity, 14f,
                              new Color(0.72f, 0.45f, 1f), new Color(1f, 0.75f, 1f), new Color(0.85f, 0.7f, 1f));
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(-1f, -0.6f); // 圓周往內
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.9f;
            shape.radiusThickness = 0f;
        }

        // 發光的小點（營火的火星、傳送門的光點）：顏色從 a～b 淡到 end 再消失；形狀、速度由呼叫的一方設定
        static ParticleSystem Sparkles(Transform holder, string name, Vector3 position, Quaternion rotation, float rate, Color a, Color b, Color end)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.8f;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(b, 0f), new GradientColorKey(end, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        // 不投影子的點光源（點光源陰影會擠爆陰影圖集）
        static Light PointLight(Transform holder, string name, Vector3 position, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        // ---------------------------------------------------------------- 廣場

        /// <summary>
        /// 中央廣場（Dec 23）：貼地的鋪石（沒有碰撞，直接走過）、plazaPosts 的燈柱、柱與柱之間垂下的繩子（程序網格）與燈籠，每條繩子中間一盞燈。
        /// 井、指路牌、長椅是 HubLayoutData.props。
        /// </summary>
        static void BuildPlaza(Transform root, HubLayoutData layout)
        {
            var group = new GameObject("Plaza").transform;
            group.SetParent(root, false);
            ArtLibrary.Spawn("SM_PlazaPaving", PrologueSceneryBuilder.Holder(group, "Paving", HubLayoutData.Ground(layout.plazaCenter), 0f, 1f));
            var posts = layout.plazaPosts ?? new Vector2[0];
            for (int i = 0; i < posts.Length; i++)
            {
                var post = PrologueSceneryBuilder.Holder(group, $"LightPost_{i}", HubLayoutData.Ground(posts[i]), i * 47f, 1f);
                ArtLibrary.Spawn("SM_LightPost", post);
                AddPropCollider(post.gameObject, "SM_LightPost");
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var uv = ArtTools.PaletteUV("rope.m");
            int ropes = posts.Length > 2 ? posts.Length : posts.Length - 1;
            for (int i = 0; i < ropes; i++)
            {
                var a = HubLayoutData.Ground(posts[i]) + Vector3.up * layout.plazaRopeHeight;
                var b = HubLayoutData.Ground(posts[(i + 1) % posts.Length]) + Vector3.up * layout.plazaRopeHeight;
                Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (layout.plazaRopeSag * 4f * t * (1f - t));
                for (int k = 0; k < RopeSegments; k++) Rope(At(k / (float)RopeSegments), At((k + 1f) / RopeSegments));
                float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                for (int k = 0; k < layout.plazaLanterns; k++)
                {
                    var lantern = PrologueSceneryBuilder.Holder(group, $"Lantern_{i}_{k}", At((k + 1f) / (layout.plazaLanterns + 1f)), yaw, 1f);
                    ArtLibrary.Spawn((i + k) % 2 == 0 ? "SM_PaperLantern_A" : "SM_PaperLantern_B", lantern);
                }
                PointLight(group, $"RopeLight_{i}", At(0.5f) + Vector3.down * 0.5f, layout.lanternLightColor, layout.plazaLightIntensity).range = layout.plazaLightRange;
            }
            if (vertices.Count > 0)
            {
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(Enumerable.Range(0, vertices.Count).ToList(), 0);
                mesh.RecalculateBounds();
                var go = new GameObject("Ropes", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(group, false);
                go.GetComponent<MeshFilter>().sharedMesh = PrologueSceneryBuilder.SaveMesh(mesh, RopeMeshPath);
                go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtTools.PaletteMaterial);
            }
            PrologueSceneryBuilder.MarkStatic(group);

            // 一段三角柱（平面著色，每個面自己的頂點）
            void Rope(Vector3 from, Vector3 to)
            {
                var side = Vector3.Cross((to - from).normalized, Vector3.up).normalized;
                var up = Vector3.Cross(side, (to - from).normalized);
                var ring = Enumerable.Range(0, 3).Select(k => (side * Mathf.Cos(k * Mathf.PI * 2f / 3f) + up * Mathf.Sin(k * Mathf.PI * 2f / 3f)) * RopeRadius).ToArray();
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = ring[k], q = ring[(k + 1) % 3];
                    var n = (p + q).normalized;
                    var quad = new[] { from + p, from + q, to + q, to + p };
                    bool flip = Vector3.Dot(Vector3.Cross(quad[1] - quad[0], quad[2] - quad[0]), n) < 0f;
                    foreach (int v in flip ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 })
                    {
                        vertices.Add(quad[v]);
                        normals.Add(n);
                        uvs.Add(uv);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- 小道具與草

        /// <summary>不放草的圓：站點本體、站位點、出生點、擺好的小道具。</summary>
        static List<(Vector2 center, float radius)> KeepOut(HubLayoutData layout, ArtLibrary library)
        {
            var list = new List<(Vector2, float)> { (layout.hutPosition, 4.3f) };
            foreach (var s in layout.stations)
            {
                if (s == null) continue;
                list.Add((Flat(HubBuilder.StandPosition(s)), layout.sceneryClearance));
                switch (s.kind)
                {
                    case HubStationKind.Blacksmith: // 棚子往站點背後延伸
                        list.Add((s.position - (Vector2)Flat(HubLayoutData.Direction(s.facing)) * 1.3f, 3.4f));
                        break;
                    case HubStationKind.Campfire:
                        list.Add((s.position, 2.8f));
                        break;
                    case HubStationKind.Portal:
                        list.Add((s.position, 3.2f));
                        break;
                    default:
                        list.Add((s.position, 1.2f));
                        break;
                }
            }
            list.Add((layout.startSpawn, layout.sceneryClearance));
            list.Add((layout.wakeSpawn, layout.sceneryClearance));
            var portal = layout.Get(HubStationKind.Portal);
            if (portal != null)
                list.Add((portal.position + (Vector2)Flat(HubLayoutData.Direction(portal.facing)) * layout.portalSpawnDistance, layout.sceneryClearance));
            foreach (var group in new[] { layout.props, layout.rangeProps, layout.rangeTargets })
            {
                if (group != null) list.AddRange(group.Select(p => (p.position, PropRadius(library, p.id) * Mathf.Max(p.scale, 0.1f))));
            }
            return list;
        }

        // 小道具周圍不放草的半徑：模型水平方向最長的一半，最少 0.9 m
        static float PropRadius(ArtLibrary library, string id)
        {
            var model = string.IsNullOrEmpty(id) ? null : library.Get(id);
            var filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null) return 0.9f;
            var size = filter.sharedMesh.bounds.size;
            return Mathf.Max(0.9f, Mathf.Max(size.x, size.z) * 0.5f);
        }

        static bool Blocked(Vector2 p, List<(Vector2 center, float radius)> keepOut) =>
            keepOut.Any(k => (p - k.center).sqrMagnitude < k.radius * k.radius);

        static int BuildVillageProps(Transform root, HubLayoutData layout, Terrain terrain, ArtLibrary library, List<(Vector2, float)> keepOut)
        {
            var group = new GameObject("Village").transform;
            group.SetParent(root, false);
            int count = 0;
            var all = (layout.props ?? new HubLayoutData.PropPlacement[0]).Concat(layout.rangeProps ?? new HubLayoutData.PropPlacement[0]);
            foreach (var prop in all)
            {
                if (string.IsNullOrEmpty(prop.id) || library.Get(prop.id) == null) continue;
                var holder = PrologueSceneryBuilder.Holder(group, $"{prop.id}_{count:00}", terrain.At(prop.position), prop.yaw, Mathf.Max(prop.scale, 0.1f));
                ArtLibrary.Spawn(prop.id, holder);
                AddPropCollider(holder.gameObject, prop.id);
                if (prop.id == "SM_Lantern") AddLanternLight(holder, layout);
                PrologueSceneryBuilder.MarkStatic(holder);
                count++;
            }
            return count;
        }

        /// <summary>小屋後面的雞：一圈散開，會走動、啄地、躲玩家（ChickenFlock），所以不標 Static。</summary>
        static void BuildChickens(Transform root, HubLayoutData layout, HubAtmosphereData atmosphere)
        {
            var home = PrologueSceneryBuilder.Holder(root, "Chickens", HubLayoutData.Ground(layout.chickenHome), 0f, 1f);
            var chickens = new List<Transform>();
            var heads = new List<Transform>();
            for (int i = 0; i < layout.chickenCount; i++)
            {
                string id = i % 3 == 2 ? "SM_Chicken_B" : "SM_Chicken_A";
                float angle = i * 137.5f, distance = layout.chickenRoam * Mathf.Sqrt((i + 0.5f) / layout.chickenCount);
                var bird = PrologueSceneryBuilder.Holder(home, $"Chicken_{i}", home.position + HubLayoutData.Direction(angle) * distance, angle * 2f, 1f);
                var model = ArtLibrary.Spawn(id, bird);
                chickens.Add(bird);
                heads.Add(model.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("_Head")));
            }
            var so = new SerializedObject(home.gameObject.AddComponent<ChickenFlock>());
            so.FindProperty("data").objectReferenceValue = atmosphere;
            so.FindProperty("roamRadius").floatValue = layout.chickenRoam;
            IntroCutsceneBuilder.SetArray(so.FindProperty("chickens"), chickens);
            IntroCutsceneBuilder.SetArray(so.FindProperty("heads"), heads);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 燈籠柱的燈（靶場，Dec 4）：燈籠中心一盞點光源
        static void AddLanternLight(Transform holder, HubLayoutData layout)
        {
            PointLight(holder, "LanternLight", layout.lanternCenter, layout.lanternLightColor, layout.lanternLightIntensity).range = layout.lanternLightRange;
        }

        /// <summary>
        /// 靶場的稻草人與箭靶（Dec 4）：模型 + 包住模型的實心碰撞（同村子小道具）+ 子物件 Hurtbox（Hurtbox 層的觸發膠囊）+ RangeTarget（晃動、傷害數字）。
        /// 會晃，所以不標 Static。
        /// </summary>
        static int BuildRange(Transform root, HubLayoutData layout, Terrain terrain, ArtLibrary library)
        {
            var group = new GameObject("Range").transform;
            group.SetParent(root, false);
            if (layout.rangeTargets == null) return 0;
            var numberPrefab = AssetDatabase.LoadAssetAtPath<BossFight.Hazards.DamageNumber>(DamageNumberPath);
            var view = Camera.main != null ? Camera.main.transform : null;
            int count = 0;
            foreach (var prop in layout.rangeTargets)
            {
                if (string.IsNullOrEmpty(prop.id) || library.Get(prop.id) == null) continue;
                var holder = PrologueSceneryBuilder.Holder(group, $"{prop.id}_{count:00}", terrain.At(prop.position), prop.yaw, Mathf.Max(prop.scale, 0.1f));
                var model = ArtLibrary.Spawn(prop.id, holder);
                AddPropCollider(holder.gameObject, prop.id);
                var bounds = MeshBounds(holder.gameObject);

                var hurt = new GameObject("Hurtbox");
                hurt.layer = HurtboxLayer;
                hurt.transform.SetParent(holder, false);
                var capsule = hurt.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.center = bounds.center;
                capsule.radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
                capsule.height = Mathf.Max(bounds.size.y, capsule.radius * 2f);

                var target = holder.gameObject.AddComponent<RangeTarget>();
                var so = new SerializedObject(target);
                so.FindProperty("wobbleRoot").objectReferenceValue = model != null ? model.transform : null;
                so.FindProperty("damageNumberPrefab").objectReferenceValue = numberPrefab;
                so.FindProperty("view").objectReferenceValue = view;
                so.FindProperty("numberHeight").floatValue = bounds.max.y + 0.3f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var hurtbox = hurt.AddComponent<Hurtbox>();
                var hso = new SerializedObject(hurtbox);
                hso.FindProperty("owner").objectReferenceValue = target;
                hso.ApplyModifiedPropertiesWithoutUndo();

                // 可以被鎖定（Dec 4）：鏡頭看的點與標記在模型中心，掛在模型底下跟著晃；PlayerSpawnerBuilder.Wire 收進鎖定清單
                var aim = new GameObject("LockAim").transform;
                aim.SetParent(model != null ? model.transform : holder, false);
                aim.position = holder.TransformPoint(bounds.center);
                var lockOn = holder.gameObject.AddComponent<LockOnTarget>();
                var lso = new SerializedObject(lockOn);
                lso.FindProperty("aimPoint").objectReferenceValue = aim;
                lso.FindProperty("framingRadius").floatValue = layout.rangeLockFramingRadius;
                lso.FindProperty("lockOnPitch").floatValue = layout.rangeLockPitch;
                lso.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }
            return count;
        }

        /// <summary>
        /// 村子小道具的碰撞（可走範圍裡，玩家碰得到）：圓的（木桶）用直立膠囊，其他用包住整個模型的方塊
        /// （告示板兩根柱子中間也擋，不從板子底下鑽過去）。都在 Default 層，鏡頭也會被擋（同樹幹）。
        /// </summary>
        static void AddPropCollider(GameObject holder, string id)
        {
            var bounds = MeshBounds(holder);
            bool slim = SlimProps.TryGetValue(id, out float radius);
            if (slim || id == "SM_Barrel")
            {
                var capsule = holder.AddComponent<CapsuleCollider>();
                capsule.radius = slim ? radius : Mathf.Max(bounds.extents.x, bounds.extents.z);
                capsule.height = bounds.size.y;
                capsule.center = slim ? Vector3.up * bounds.center.y : bounds.center;
                if (slim && radius < PostRadius) holder.layer = CameraIgnoredLayer;
                return;
            }
            var box = holder.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        /// <summary>holder 底下所有網格在 holder 本地座標的包圍盒（模型生在 holder 原點、不旋轉）。</summary>
        static Bounds MeshBounds(GameObject holder)
        {
            var bounds = new Bounds();
            bool first = true;
            var toLocal = holder.transform.worldToLocalMatrix;
            foreach (var filter in holder.GetComponentsInChildren<MeshFilter>())
            {
                var b = filter.sharedMesh.bounds;
                var m = toLocal * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) bounds = new Bounds(corner, Vector3.zero);
                    else bounds.Encapsulate(corner);
                    first = false;
                }
            }
            return bounds;
        }

        static float OuterEdge(HubLayoutData layout) =>
            layout.outerRowStart + Mathf.Max(layout.outerTreeRows - 1, 0) * layout.outerRowSpacing + 2f;

        static (Vector2 min, Vector2 max) Bounds(HubLayoutData layout, float margin)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var p in layout.boundary)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return (min - Vector2.one * margin, max + Vector2.one * margin);
        }

        static Vector2 RandomIn((Vector2 min, Vector2 max) box, System.Random random) =>
            new Vector2(Mathf.Lerp(box.min.x, box.max.x, (float)random.NextDouble()), Mathf.Lerp(box.min.y, box.max.y, (float)random.NextDouble()));

        static int BuildGrass(Transform root, HubLayoutData layout, Terrain terrain, ArtLibrary library, System.Random random,
                              List<Vector3> trunks, List<(Vector2, float)> keepOut, List<(Vector2 a, Vector2 b)> paths)
        {
            var meshes = new Dictionary<string, Mesh>();
            foreach (var (id, _) in MeadowGrass.Concat(EdgeGrass).Concat(ForestGrass))
            {
                var model = library.Get(id);
                var filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
                if (filter != null) meshes[id] = filter.sharedMesh;
            }
            if (meshes.Count == 0) return 0;

            var chunks = new Dictionary<Vector2Int, Dictionary<string, List<InstancedScatter.Instance>>>();
            float outer = OuterEdge(layout);
            var box = Bounds(layout, outer);
            float boxArea = (box.max.x - box.min.x) * (box.max.y - box.min.y);
            float wallOuter = layout.wallOffset + layout.wallThickness;
            int placed = 0;
            // 可走範圍（到隱形牆內緣）：一塊一塊的草地，靠近邊界改成高草與蕨類
            Scatter(-1000f, layout.wallOffset, layout.grassDensity, (p, s) =>
            {
                if (DirtDistance(layout, terrain, paths, p) < 0.1f) return null;
                if (s > -ForestEdge - 0.8f) return EdgeGrass;
                float cover = Mathf.SmoothStep(0f, 1f, (terrain.Noise(p, CoverScale, 63f) - 0.25f) / 0.45f);
                return random.NextDouble() < cover ? MeadowGrass : null;
            }, 0.9f, 1.3f);
            Scatter(wallOuter, outer, layout.forestGrassDensity, (p, s) => ForestGrass, 0.9f, 1.4f);
            // 看得到的那幾排樹的樹腳
            foreach (var trunk in trunks.Where(t => terrain.Outside(Flat(t)) < wallOuter + 1f))
            {
                for (int k = 0; k < 4; k++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f, distance = Mathf.Lerp(0.6f, 1.15f, (float)random.NextDouble());
                    var p = Flat(trunk) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                    if (!Blocked(p, keepOut) && DirtDistance(layout, terrain, paths, p) > 0.1f) Plant(p, EdgeGrass, 0.8f, 1.3f);
                }
            }

            void Scatter(float inner, float outerDistance, float density, System.Func<Vector2, float, (string id, float weight)[]> kindsAt, float small, float large)
            {
                int attempts = Mathf.RoundToInt(boxArea * density);
                for (int k = 0; k < attempts; k++)
                {
                    var p = RandomIn(box, random);
                    float s = terrain.Outside(p);
                    if (s < inner || s > outerDistance) continue;
                    if (Blocked(p, keepOut) || PrologueSceneryBuilder.NearTrunk(p, trunks, TrunkClearance)) continue;
                    var kinds = kindsAt(p, s);
                    if (kinds != null) Plant(p, kinds, small, large);
                }
            }

            void Plant(Vector2 p, (string id, float weight)[] kinds, float small, float large)
            {
                string id = PrologueSceneryBuilder.Pick(kinds, random);
                if (!meshes.ContainsKey(id)) return;
                var instance = new InstancedScatter.Instance
                {
                    position = terrain.At(p),
                    yaw = (float)random.NextDouble() * 360f,
                    scale = Mathf.Lerp(small, large, (float)random.NextDouble()),
                };
                var key = new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.y / ChunkSize));
                if (!chunks.TryGetValue(key, out var byKind)) chunks[key] = byKind = new Dictionary<string, List<InstancedScatter.Instance>>();
                if (!byKind.TryGetValue(id, out var list)) byKind[id] = list = new List<InstancedScatter.Instance>();
                list.Add(instance);
                placed++;
            }

            var grass = new GameObject("Grass").transform;
            grass.SetParent(root, false);
            var material = AssetDatabase.LoadAssetAtPath<Material>(ArtTools.FoliageMaterial);
            foreach (var pair in chunks.OrderBy(c => c.Key.x).ThenBy(c => c.Key.y))
            {
                var go = new GameObject($"Grass_{pair.Key.x}_{pair.Key.y}");
                go.transform.SetParent(grass, false);
                go.AddComponent<InstancedScatter>().SetData(material, pair.Value.OrderBy(k => k.Key)
                    .Select(k => new InstancedScatter.Kind { mesh = meshes[k.Key], instances = k.Value.ToArray() }).ToArray());
            }
            return placed;
        }

        static int BuildForestProps(Transform root, HubLayoutData layout, Terrain terrain, ArtLibrary library, System.Random random, List<Vector3> trunks)
        {
            var group = new GameObject("Props").transform;
            group.SetParent(root, false);
            float inner = layout.wallOffset + layout.wallThickness + 0.5f;
            float outer = OuterEdge(layout);
            var box = Bounds(layout, outer);
            float boxArea = (box.max.x - box.min.x) * (box.max.y - box.min.y);
            var taken = new List<Vector3>(trunks);
            int placed = 0;
            foreach (var kind in ForestProps.Append(EdgeBushes))
            {
                // 樹與樹之間的灌木：緊貼隱形牆內緣，擋住第一排樹幹之間的空洞
                bool edge = kind.ids == EdgeBushes.ids;
                float from = edge ? layout.wallOffset + 0.4f : inner, to = edge ? from + 1.8f : outer;
                int attempts = Mathf.RoundToInt(boxArea * kind.density * layout.propDensity);
                for (int k = 0; k < attempts; k++)
                {
                    var p = RandomIn(box, random);
                    float s = terrain.Outside(p);
                    if (s < from || s > to || PrologueSceneryBuilder.NearTrunk(p, taken, kind.clearance)) continue;
                    string id = kind.ids[random.Next(kind.ids.Length)];
                    var model = library.Get(id);
                    if (model == null) continue;
                    float scale = Mathf.Lerp(kind.scale.x, kind.scale.y, (float)random.NextDouble());
                    var position = terrain.At(p);
                    position.y -= model.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.y * scale * kind.sink;
                    var holder = PrologueSceneryBuilder.Holder(group, $"{id}_{placed:000}", position, (float)random.NextDouble() * 360f, scale);
                    ArtLibrary.Spawn(id, holder);
                    PrologueSceneryBuilder.MarkStatic(holder);
                    taken.Add(position);
                    placed++;
                }
            }
            return placed;
        }
    }
}
