using System.Collections.Generic;
using System.Linq;
using BossFight.Battle;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓場景的「熔岩山頂」（使用者決定：黑紅色山頂、熔岩裂痕、四周是懸崖沒有空氣牆、雷雨、遠處天空不時閃電、掉進虛空扣 25% 血量）：
    /// Tools > Berserker Cat > Build Scenery（Build Arena 最後也會跑）。照 `ScriptableObjects/Boss/BerserkerCat/Scenery.asset`（LavaSummitData）原地重建：
    /// 1. 拿掉序章的佈景（`Level`：地面、森林、草叢、遠山、隱形牆）與序章的 `AfternoonVolume`。
    /// 2. `Level`：y = 0 的山頂平地（Ground，MeshCollider 就是這張網格；邊緣不規則、南側伸出一塊岩台）、往下內縮的懸崖（沒有碰撞）、
    ///    熔岩裂痕與懸崖面的熔岩紋（Unlit HDR 顏色，GlowPulse 慢慢脈動，沒有傷害）、火星、懸崖邊的玄武岩柱、遠山（幾座山頂發紅光）、山腳下的雲海。
    ///    網格在 `Models/BerserkerCatArena/Meshes`（每次覆寫內容），材質在 `Models/BerserkerCatArena/Materials`（只在不存在時建立）。
    /// 3. 天色：主光（原地更新，墜月的 BerserkerCatFinisherStage 引用它）、漸層天空、Trilight 環境光、指數平方霧、`StormVolume`（優先度 1：Bloom 讓熔岩發光）。
    /// 4. `Weather`：跟著主鏡頭的雨（FollowPosition）、雨聲（AudioManager 的 ambientSources，吃音效音量）、遠處閃電 StormLightning（閃光燈、三條閃電柱、雷聲，數值在 `Weather.asset`）。
    /// 5. `VoidFall`：掉進虛空（VoidFallHandler，數值在 `VoidFall.asset`）。
    /// 6. WireScene：接墜月的轉暗（閃電變暗）、掉落的鏡頭與黑幕、雨跟著主鏡頭，最後重跑 PlayerSpawnerBuilder.Wire（VoidFallHandler 是 IPlayerBinding）。
    /// 佈景沒有碰撞（地面除外）；玩法尺寸照舊讀 ArenaData（半徑 16.2 m，Boss 中心最多到 14.45 m）。
    /// </summary>
    public static class BerserkerCatSceneryBuilder
    {
        const string AssetDir = "Assets/ScriptableObjects/Boss/BerserkerCat";
        public const string DataPath = AssetDir + "/Scenery.asset";
        public const string WeatherPath = AssetDir + "/Weather.asset";
        public const string VoidFallPath = AssetDir + "/VoidFall.asset";
        const string ModelDir = "Assets/Models/BerserkerCatArena";
        const string MeshDir = ModelDir + "/Meshes";
        const string MatDir = ModelDir + "/Materials";
        const string SkyMaterialPath = MatDir + "/Sky_BerserkerStorm.mat";
        const string StormProfilePath = ModelDir + "/StormVolume.asset";
        const string SkyShader = "BossFight/Sky Gradient";
        const int LavaGroups = 4;

        const string LevelName = "Level";
        const string BossLightsName = "BossLights";
        const string WeatherName = "Weather";
        const string VoidFallName = "VoidFall";
        const string RainSourceName = "Ambient_Rain";
        const string FlashName = "LightningFlash";

        [MenuItem("Tools/Berserker Cat/Build Scenery")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != BerserkerCatArenaBuilder.ScenePath)
            {
                Debug.LogError("[BerserkerCat] 請先開啟 BerserkerCatArena 場景。");
                return;
            }
            Build();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[BerserkerCat] 熔岩山頂的佈景、天色、雷雨與掉落已重建。");
        }

        /// <summary>在目前開著的狂戰貓場景原地重建佈景、天色、天氣與掉落（不存場景）。</summary>
        public static void Build()
        {
            var data = GetOrCreate<LavaSummitData>(DataPath);
            var weather = GetOrCreate<StormWeatherData>(WeatherPath);
            var thunder = BerserkerCatAudioBuilder.BuildThunder(); // 雷聲登記在音效對照表（只補沒有的）
            if (weather.thunderSound.IsEmpty)
            {
                weather.thunderSound = thunder;
                EditorUtility.SetDirty(weather);
            }
            SoundTableEditor.Save();
            var voidFall = GetOrCreate<VoidFallData>(VoidFallPath);

            foreach (var name in new[] { LevelName, "AfternoonVolume", WeatherName, VoidFallName })
            {
                foreach (var go in Roots().Where(g => g.name == name).ToArray()) Object.DestroyImmediate(go);
            }

            var level = new GameObject(LevelName).transform;
            var mats = GetMaterials(data);
            var edge = EdgeRadii(data);
            BuildGround(data, edge, level, mats);
            var cliff = BuildCliff(data, edge, level, mats);
            BuildLava(data, edge, cliff, level, mats);
            BuildRocks(data, edge, level, mats);
            BuildBossLights(data, level);
            BuildPeaks(data, level, mats);
            BuildCloudSea(data, level, mats);
            foreach (var t in level.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = t.GetComponent<ParticleSystem>() == null;

            ApplyAtmosphere(data);
            BuildWeather(data, weather, level, mats);
            var fall = new GameObject(VoidFallName).AddComponent<VoidFallHandler>();
            DaoDunDogBuilder.SetReference(fall, "data", voidFall);
            WireScene();
        }

        /// <summary>
        /// 接線（BerserkerCatBuilder.BuildInScene 結尾也會跑，重建墜月的轉暗、ESC 選單之後才接得回來）：
        /// 墜月的轉暗 → 閃電與熔岩發光（大招時熄掉）；掉落 → 場地中心、鏡頭、黑幕、暫停；雨 → 主鏡頭；雨聲 → AudioManager；最後 PlayerSpawnerBuilder.Wire。
        /// 場景裡沒有熔岩山頂（還沒跑過 Build Scenery）時什麼都不做。
        /// </summary>
        public static void WireScene()
        {
            var level = Roots().FirstOrDefault(g => g.name == LevelName);
            var weather = Roots().FirstOrDefault(g => g.name == WeatherName);
            var fall = Object.FindAnyObjectByType<VoidFallHandler>(FindObjectsInactive.Include);
            if (level == null || weather == null || fall == null) return;

            var lightning = weather.GetComponentInChildren<StormLightning>(true);
            var stage = Object.FindAnyObjectByType<BerserkerCatFinisherStage>(FindObjectsInactive.Include);
            if (stage != null)
            {
                DaoDunDogBuilder.SetReference(stage, "lightning", lightning);
                // 大招時熔岩跟著熄掉
                var glows = level.GetComponentsInChildren<GlowPulse>(true);
                var stageSo = new SerializedObject(stage);
                SetArray(stageSo.FindProperty("lava"), glows.Length, (p, i) => p.objectReferenceValue = glows[i]);
                var bossLights = level.transform.Find(BossLightsName)?.GetComponentsInChildren<Light>(true) ?? new Light[0];
                SetArray(stageSo.FindProperty("bossLights"), bossLights.Length, (p, i) => p.objectReferenceValue = bossLights[i]);
                stageSo.ApplyModifiedPropertiesWithoutUndo();
            }
            var audioManager = Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (lightning != null)
            {
                DaoDunDogBuilder.SetReference(lightning, "center", level.transform);
                DaoDunDogBuilder.SetReference(lightning, "audioManager", audioManager);
            }

            DaoDunDogBuilder.SetReference(fall, "center", level.transform);
            DaoDunDogBuilder.SetReference(fall, "cameraController", Object.FindAnyObjectByType<CameraController>(FindObjectsInactive.Include));
            DaoDunDogBuilder.SetReference(fall, "sceneFlow", Object.FindAnyObjectByType<SceneFlow>(FindObjectsInactive.Include));
            DaoDunDogBuilder.SetReference(fall, "pause", Object.FindAnyObjectByType<GamePause>(FindObjectsInactive.Include));
            var fallSo = new SerializedObject(fall);
            fallSo.FindProperty("groundMask").intValue = 1 << 0; // Default：地面
            fallSo.ApplyModifiedPropertiesWithoutUndo();

            var rain = weather.GetComponentInChildren<FollowPosition>(true);
            var mainCamera = Camera.main;
            if (rain != null) DaoDunDogBuilder.SetReference(rain, "target", mainCamera != null ? mainCamera.transform : null);

            if (audioManager != null)
            {
                var rainSource = audioManager.transform.Find(RainSourceName);
                if (rainSource == null) rainSource = new GameObject(RainSourceName, typeof(AudioSource)).transform;
                rainSource.SetParent(audioManager.transform, false);
                var source = rainSource.GetComponent<AudioSource>();
                source.clip = null; // 檔案與音量在音效對照表（amb.lava_summit.rain），SoundLoop 在 Awake 填
                source.loop = true;
                source.playOnAwake = false; // SoundLoop 填好檔案才播
                source.spatialBlend = 0f;
                var loop = rainSource.GetComponent<SoundLoop>();
                if (loop == null) loop = rainSource.gameObject.AddComponent<SoundLoop>();
                SoundTableEditor.SetSound(loop, "sound", BerserkerCatAudioBuilder.BuildRain().Id);
                SoundTableEditor.Save();
                var so = new SerializedObject(audioManager);
                var list = so.FindProperty("ambientSources");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = source;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PlayerSpawnerBuilder.Wire();
        }

        // ---------- 山頂與懸崖 ----------

        static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static Vector3 Dir(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        // 每個邊緣分段的半徑（0 = 北、順時針）：三個頻率的起伏加上南側的岩台
        static float[] EdgeRadii(LavaSummitData data)
        {
            int n = data.edgeSegments;
            var radii = new float[n];
            var rnd = new Random(data.seed);
            float p1 = (float)rnd.NextDouble() * 6.28f, p2 = (float)rnd.NextDouble() * 6.28f, p3 = (float)rnd.NextDouble() * 6.28f;
            for (int j = 0; j < n; j++)
            {
                float deg = 360f * j / n, a = deg * Mathf.Deg2Rad;
                float wobble = 0.55f * Mathf.Sin(3f * a + p1) + 0.3f * Mathf.Sin(7f * a + p2) + 0.15f * Mathf.Sin(13f * a + p3);
                float r = data.edgeRadius + data.edgeNoise * wobble;
                float d = Mathf.Abs(Mathf.DeltaAngle(deg, data.ledgeAngle));
                if (d < data.ledgeHalfAngle)
                {
                    float k = Mathf.Pow(Mathf.Cos(0.5f * Mathf.PI * d / data.ledgeHalfAngle), 0.6f);
                    r = Mathf.Lerp(r, data.ledgeReach, k);
                }
                radii[j] = r;
            }
            return radii;
        }

        static float EdgeAt(float[] edge, float degrees)
        {
            float f = Mathf.Repeat(degrees, 360f) / 360f * edge.Length;
            int j = Mathf.FloorToInt(f) % edge.Length;
            return Mathf.Lerp(edge[j], edge[(j + 1) % edge.Length], f - Mathf.Floor(f));
        }

        // 山頂平地：一圈圈的環，內圈分段少、外圈多；內部的點稍微抖動，三角形各自一格深色（低面數）
        static void BuildGround(LavaSummitData data, float[] edge, Transform level, Mats mats)
        {
            int rings = Mathf.Max(2, Mathf.CeilToInt(data.edgeRadius / data.ringStep));
            var ringPoints = new List<Vector3[]> { new[] { Vector3.zero } };
            for (int i = 1; i <= rings; i++)
            {
                float f = (float)i / rings;
                int count = i == rings ? edge.Length : Mathf.Max(6, Mathf.RoundToInt(edge.Length * f));
                var ring = new Vector3[count];
                for (int j = 0; j < count; j++)
                {
                    float deg = 360f * j / count;
                    float jitterA = i == rings ? 0f : (Hash(data.seed + i, j) - 0.5f) * 360f / count * 0.6f;
                    float jitterR = i == rings ? 0f : (Hash(data.seed - i, j) - 0.5f) * data.ringStep * 0.45f;
                    float a = deg + jitterA;
                    float r = i == rings ? edge[j] : EdgeAt(edge, a) * f + jitterR;
                    ring[j] = Dir(a) * r;
                }
                ringPoints.Add(ring);
            }

            var tris = new List<Vector3>();
            for (int i = 0; i < rings; i++) Stitch(ringPoints[i], ringPoints[i + 1], tris);
            string[] cells = { "dark.m", "dark.d", "dark.m", "stone_dark.d", "dark.l", "mud.d" };
            var mesh = FlatMesh("BerserkerCatArena_Ground", MeshDir + "/Ground.asset", tris, t => cells[Mathf.FloorToInt(Hash(data.seed * 3, t) * cells.Length)], Vector3.up);
            var go = MeshObject("Ground", level, mesh, mats.palette, true);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // 兩圈之間依角度縫三角形（兩圈點數可以不同；內圈只有一個點時是扇形）
        static void Stitch(Vector3[] inner, Vector3[] outer, List<Vector3> tris)
        {
            if (inner.Length == 1)
            {
                for (int j = 0; j < outer.Length; j++) AddTri(tris, inner[0], outer[(j + 1) % outer.Length], outer[j], Vector3.up);
                return;
            }
            int a = 0, b = 0;
            while (a < inner.Length || b < outer.Length)
            {
                float ta = (a + 1f) / inner.Length, tb = (b + 1f) / outer.Length;
                var ia = inner[a % inner.Length];
                var ob = outer[b % outer.Length];
                if (b >= outer.Length || (a < inner.Length && ta < tb))
                {
                    AddTri(tris, ia, inner[(a + 1) % inner.Length], ob, Vector3.up);
                    a++;
                }
                else
                {
                    AddTri(tris, ia, outer[(b + 1) % outer.Length], ob, Vector3.up);
                    b++;
                }
            }
        }

        // 三角形加進清單，頂點順序讓法線朝 facing 那一側
        static void AddTri(List<Vector3> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) < 0f) (b, c) = (c, b);
            tris.Add(a);
            tris.Add(b);
            tris.Add(c);
        }

        // 懸崖：從山頂邊緣往下一圈圈內縮（上寬下窄），最下面收成一點；沒有碰撞。回傳每一圈的點給熔岩紋用。
        static Vector3[][] BuildCliff(LavaSummitData data, float[] edge, Transform level, Mats mats)
        {
            int n = edge.Length, layers = Mathf.Min(data.cliffDepths.Length, data.cliffInsets.Length);
            var rings = new Vector3[layers][];
            for (int k = 0; k < layers; k++)
            {
                rings[k] = new Vector3[n];
                for (int j = 0; j < n; j++)
                {
                    float jitter = k <= 0 ? 0f : (Hash(data.seed + 100 + k, j) - 0.5f) * 2f * data.cliffJitter * Mathf.Min(1f, k * 0.5f);
                    float r = Mathf.Max(1f, edge[j] - data.cliffInsets[k] + jitter);
                    float y = data.cliffDepths[k] + (k <= 0 ? 0f : (Hash(data.seed + 200 + k, j) - 0.5f) * data.cliffJitter);
                    rings[k][j] = Dir(360f * j / n) * r + Vector3.up * y;
                }
            }
            var tris = new List<Vector3>();
            for (int k = 0; k + 1 < layers; k++)
            {
                for (int j = 0; j < n; j++)
                {
                    var a = rings[k][j];
                    var b = rings[k][(j + 1) % n];
                    var c = rings[k + 1][j];
                    var d = rings[k + 1][(j + 1) % n];
                    var outward = Dir(360f * (j + 0.5f) / n);
                    AddTri(tris, a, b, c, outward);
                    AddTri(tris, b, d, c, outward);
                }
            }
            var bottom = Vector3.up * (data.cliffDepths[layers - 1] - 14f);
            for (int j = 0; j < n; j++) AddTri(tris, rings[layers - 1][j], rings[layers - 1][(j + 1) % n], bottom, Vector3.down + Dir(360f * j / n) * 0.2f);
            string[] cells = { "dark.d", "dark.m", "stone_dark.d", "dark.d", "robe_red.d", "dark.d" };
            var mesh = FlatMesh("BerserkerCatArena_Cliff", MeshDir + "/Cliff.asset", tris, t => cells[Mathf.FloorToInt(Hash(data.seed * 5, t) * cells.Length)], Vector3.zero);
            MeshObject("Cliff", level, mesh, mats.palette, false);
            return rings;
        }

        // ---------- 熔岩 ----------

        struct Ribbon
        {
            public List<Vector3> points;
            public List<float> widths;
            public List<Vector3> normals; // 寬度的方向
            public int group;
        }

        static void BuildLava(LavaSummitData data, float[] edge, Vector3[][] cliff, Transform level, Mats mats)
        {
            var rnd = new Random(data.seed + 7);
            float R(double v, Vector2 range) => Mathf.Lerp(range.x, range.y, (float)v);
            var ribbons = new List<Ribbon>();

            // 山頂的裂痕：隨機折線，偶爾分岔；碰到邊緣就停
            var queue = new Queue<(Vector3 start, float heading, int steps, float width, int group)>();
            for (int c = 0; c < data.crackCount; c++)
            {
                float a = (float)rnd.NextDouble() * 360f;
                float r = Mathf.Lerp(data.crackInnerRadius, data.edgeRadius - 1.5f, Mathf.Sqrt((float)rnd.NextDouble()));
                queue.Enqueue((Dir(a) * r, (float)rnd.NextDouble() * 360f,
                    rnd.Next(data.crackSteps.x, data.crackSteps.y + 1), R(rnd.NextDouble(), data.crackWidth), c % LavaGroups));
            }
            int guard = 0;
            while (queue.Count > 0 && guard++ < 400)
            {
                var (start, heading, steps, width, group) = queue.Dequeue();
                var ribbon = new Ribbon { points = new List<Vector3> { start }, widths = new List<float>(), normals = new List<Vector3>(), group = group };
                var p = start;
                for (int s = 0; s < steps; s++)
                {
                    heading += ((float)rnd.NextDouble() - 0.5f) * 70f;
                    var next = p + Dir(heading) * R(rnd.NextDouble(), data.crackStepLength);
                    var flat = new Vector3(next.x, 0f, next.z);
                    float deg = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                    if (flat.magnitude > EdgeAt(edge, deg) - 0.35f) break;
                    ribbon.points.Add(next);
                    p = next;
                    if (rnd.NextDouble() < data.crackBranchChance && steps > 3)
                        queue.Enqueue((p, heading + (rnd.NextDouble() < 0.5 ? -1f : 1f) * (35f + (float)rnd.NextDouble() * 30f), Mathf.Max(2, steps / 2), width * 0.6f, group));
                }
                if (ribbon.points.Count < 2) continue;
                for (int i = 0; i < ribbon.points.Count; i++)
                {
                    float u = (i + 0.5f) / ribbon.points.Count;
                    ribbon.widths.Add(width * Mathf.Max(0.3f, Mathf.Sqrt(Mathf.Sin(u * Mathf.PI))));
                    var along = ribbon.points[Mathf.Min(i + 1, ribbon.points.Count - 1)] - ribbon.points[Mathf.Max(i - 1, 0)];
                    ribbon.normals.Add(Vector3.Cross(Vector3.up, along).normalized);
                }
                ribbons.Add(ribbon);
            }


            var lava = new GameObject("Lava").transform;
            lava.SetParent(level, false);
            var renderers = new List<Renderer>();
            var colors = new List<Color>();
            for (int g = 0; g < LavaGroups; g++)
            {
                var group = ribbons.Where(r => r.group == g).ToList();
                var halo = RibbonMesh($"BerserkerCatArena_LavaHalo{g}", $"{MeshDir}/LavaHalo{g}.asset", group, data.haloWidthScale, 0.05f);
                var core = RibbonMesh($"BerserkerCatArena_LavaCore{g}", $"{MeshDir}/LavaCore{g}.asset", group, 1f, 0.056f);
                renderers.Add(MeshObject($"LavaHalo{g}", lava, halo, mats.lavaHalo, false).GetComponent<Renderer>());
                colors.Add(data.lavaHalo);
                renderers.Add(MeshObject($"LavaCore{g}", lava, core, mats.lavaCore, false).GetComponent<Renderer>());
                colors.Add(data.lavaCore);
            }
            BuildLavaFalls(data, cliff, lava, mats, rnd, renderers, colors);
            foreach (var r in renderers)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            var embers = BuildEmbers(data, lava, mats);
            var pulse = lava.gameObject.AddComponent<GlowPulse>();
            var so = new SerializedObject(pulse);
            SetArray(so.FindProperty("particles"), 1, (p, i) => p.objectReferenceValue = embers);
            SetArray(so.FindProperty("renderers"), renderers.Count, (p, i) => p.objectReferenceValue = renderers[i]);
            SetArray(so.FindProperty("colors"), colors.Count, (p, i) => p.colorValue = colors[i]);
            so.FindProperty("rate").floatValue = data.lavaPulseRate;
            so.FindProperty("amount").floatValue = data.lavaPulseAmount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 熔岩瀑布：從山頂邊緣翻過去、沿著崖壁往下流。直接沿用崖壁自己的三角形往外推一點，跟崖壁平行，不會互相穿插
        static void BuildLavaFalls(LavaSummitData data, Vector3[][] cliff, Transform lava, Mats mats, Random rnd, List<Renderer> renderers, List<Color> colors)
        {
            int n = cliff[0].Length;
            var halo = new List<Vector3>();
            var core = new List<Vector3>();
            void Strip(List<Vector3> tris, int j, int k, float u0, float u1, float lift)
            {
                Vector3 a = cliff[k][j], b = cliff[k][(j + 1) % n], c = cliff[k + 1][j], d = cliff[k + 1][(j + 1) % n];
                var outward = Dir(360f * (j + 0.5f) / n);
                var push = outward * lift;
                Vector3 Top(float u) => Vector3.Lerp(a, b, u) + push;
                Vector3 Low(float u) => Vector3.Lerp(c, d, u) + push;
                Vector3 Mid(float u) => Vector3.Lerp(b, c, 1f - u) + push; // 崖壁的對角線 b–c：分開兩片才會跟著它折
                AddTri(tris, Top(u0), Top(u1), Mid(u0), outward);
                AddTri(tris, Top(u1), Mid(u1), Mid(u0), outward);
                AddTri(tris, Mid(u0), Mid(u1), Low(u0), outward);
                AddTri(tris, Mid(u1), Low(u1), Low(u0), outward);
            }
            // 山頂上的源頭：從邊緣往場內越收越細、左右彎一下，像一條裂縫流出來的
            void Lip(List<Vector3> tris, Vector3 p, Vector3 q, Vector3 outward, float lift, float y, float[] bend, float width)
            {
                float[] reach = { 0f, 0.45f, 1.1f, 1.9f, 2.7f }, keep = { 1f, 0.6f, 0.32f, 0.2f, 0f };
                var side = q - p;
                Vector3 At(int i, float u) => (p + q) * 0.5f - outward * reach[i] + side.normalized * bend[i] + side * ((u - 0.5f) * keep[i] * width) + Vector3.up * y;
                for (int i = 0; i + 1 < reach.Length; i++)
                {
                    AddTri(tris, At(i, 0f), At(i, 1f), At(i + 1, 0f), Vector3.up);
                    if (keep[i + 1] > 0f) AddTri(tris, At(i, 1f), At(i + 1, 1f), At(i + 1, 0f), Vector3.up);
                }
                Vector3 a = At(0, 0f), b = At(0, 1f), low = outward * lift - Vector3.up * y;
                AddTri(tris, a, b, a + low, outward + Vector3.up);
                AddTri(tris, b, b + low, a + low, outward + Vector3.up);
            }
            for (int f = 0; f < data.lavaFalls; f++)
            {
                int j = Mathf.FloorToInt((f + 0.2f + 0.6f * (float)rnd.NextDouble()) / data.lavaFalls * n) % n;
                if (Mathf.Abs(Mathf.DeltaAngle(360f * j / n, data.ledgeAngle)) < data.rockLedgeClearance) continue;
                // 只用一個分段寬：跨兩個分段時兩邊往外推的方向不同，中間會裂開一條縫
                int stop = rnd.Next(3, cliff.Length - 1);
                for (int k = 0; k < stop; k++)
                {
                    Strip(halo, j, k, 0f, 1f, 0.07f);
                    if (k < stop - 1) Strip(core, j, k, 0.3f, 0.7f, 0.13f);
                }
                Vector3 p = cliff[0][j], q = cliff[0][(j + 1) % n];
                var outward = Dir(360f * (j + 0.5f) / n);
                var bend = new float[5];
                for (int i = 1; i < bend.Length; i++) bend[i] = bend[i - 1] + ((float)rnd.NextDouble() - 0.5f) * 0.9f;
                Lip(halo, p, q, outward, 0.07f, 0.05f, bend, 1f);
                Lip(core, p, q, outward, 0.13f, 0.056f, bend, 0.4f);
            }
            var haloMesh = FlatMesh("BerserkerCatArena_FallHalo", MeshDir + "/FallHalo.asset", halo, _ => "dark.d", Vector3.zero);
            var coreMesh = FlatMesh("BerserkerCatArena_FallCore", MeshDir + "/FallCore.asset", core, _ => "dark.d", Vector3.zero);
            renderers.Add(MeshObject("FallHalo", lava, haloMesh, mats.lavaHalo, false).GetComponent<Renderer>());
            colors.Add(data.lavaHalo);
            renderers.Add(MeshObject("FallCore", lava, coreMesh, mats.lavaRock, false).GetComponent<Renderer>());
            colors.Add(data.rockLava); // 比地上的裂痕暗：面積大，太亮會被當成紅色預兆
        }

        static Mesh RibbonMesh(string name, string path, List<Ribbon> ribbons, float widthScale, float lift)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (var r in ribbons)
            {
                for (int i = 0; i + 1 < r.points.Count; i++)
                {
                    var a = r.points[i];
                    var b = r.points[i + 1];
                    var along = (b - a).normalized;
                    float wa = r.widths[i] * widthScale * 0.5f, wb = r.widths[i + 1] * widthScale * 0.5f;
                    a -= along * wa * 0.6f; // 接縫處重疊一點，轉彎不會斷開
                    b += along * wb * 0.6f;
                    var up = Vector3.up;
                    int o = verts.Count;
                    verts.Add(a - r.normals[i] * wa + up * lift);
                    verts.Add(a + r.normals[i] * wa + up * lift);
                    verts.Add(b + r.normals[i + 1] * wb + up * lift);
                    verts.Add(b - r.normals[i + 1] * wb + up * lift);
                    // 雙面：從上面、從懸崖外面都看得到
                    tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3, o, o + 2, o + 1, o, o + 3, o + 2 });
                }
            }
            var mesh = GetMesh(path, name);
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // 從山頂冒出來、慢慢往上飄的火星
        static ParticleSystem BuildEmbers(LavaSummitData data, Transform parent, Mats mats)
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.25f, 0.08f));
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = data.emberRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = data.edgeRadius + 1f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.5f, 1.6f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.6f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.2f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mats.ember;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        // ---------- 岩石、補光、遠山、雲海 ----------

        // 懸崖外的岩石：近處一叢叢的玄武岩柱、外圈彎向場地的大岩刺（SM_LavaRock.py），沒有碰撞、站不上去。
        // 裂縫（_Glow）換成熔岩材質，自己一個 GlowPulse，跟地上的裂痕一樣脈動、墜月時熄掉
        static void BuildRocks(LavaSummitData data, float[] edge, Transform level, Mats mats)
        {
            var rnd = new Random(data.seed + 11);
            float R(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)rnd.NextDouble());
            var rocks = new GameObject("Rocks").transform;
            rocks.SetParent(level, false);
            var glows = new List<Renderer>();

            void Place(string id, int index, int count, Vector2 scale, float y, bool towardCenter, Vector2 offset, bool fromSurface, ShadowCastingMode shadows)
            {
                // 平均分在岩台以外的角度，再隨機錯開，不會擠在同一邊
                float free = 360f - data.rockLedgeClearance * 2f;
                float deg = data.ledgeAngle + data.rockLedgeClearance + free * (index + 0.15f + 0.7f * (float)rnd.NextDouble()) / count;
                if (!fromSurface && Mathf.Abs(Mathf.DeltaAngle(deg, data.ledgeAngle + 180f)) < data.statueClearance) return; // 石像前後留空
                var rock = Spawn(id, rocks);
                rock.transform.localScale *= R(scale);
                rock.transform.rotation = Quaternion.LookRotation(towardCenter ? -Dir(deg) : Dir((float)rnd.NextDouble() * 360f));
                var (radius, top) = Dress(rock, mats.palette, mats, shadows, glows);
                float gap = fromSurface ? data.rockEdgeGap + R(offset) : R(offset);
                if (fromSurface && gap < data.cameraClearance) y = Mathf.Min(y, data.nearRockTop - top);
                rock.transform.position = Dir(deg) * (EdgeAt(edge, deg) + gap + (fromSurface ? radius : 0f)) + Vector3.up * y;
            }

            string[] variants = { "A", "B", "C" };
            for (int i = 0; i < data.basaltCount; i++)
            {
                if (data.ruinEvery > 0 && i % data.ruinEvery == 1)
                    Place("SM_TempleRuin_" + variants[i / data.ruinEvery % 2], i, data.basaltCount, new Vector2(1f, 1.25f), 0f, false, new Vector2(0f, 1f), true, ShadowCastingMode.On);
                else
                    Place("SM_Basalt_" + variants[rnd.Next(variants.Length)], i, data.basaltCount, data.basaltScale, R(data.basaltHeight), false, data.basaltOffset, true, ShadowCastingMode.On);
            }
            // 岩刺很高，影子會橫過場地蓋住地面預兆，所以不投影子
            for (int i = 0; i < data.spireCount; i++)
                Place("SM_LavaSpire_" + variants[i % variants.Length], i, data.spireCount, data.spireScale, 0f, true, data.spireOffset, false, ShadowCastingMode.Off);

            BuildTemple(data, level, mats, glows, R);
            AddPulse(rocks.gameObject, glows, data.rockLava, data);
        }

        // 破碎神殿：場內只有貼地的石板；斷柱與巨貓石像都在墜月鏡頭退得到的範圍外，當月亮後面的背景。都沒有碰撞、不投影子（影子會蓋住地面預兆）
        static void BuildTemple(LavaSummitData data, Transform level, Mats mats, List<Renderer> glows, System.Func<Vector2, float> range)
        {
            var temple = new GameObject("Temple").transform;
            temple.SetParent(level, false);
            var verses = new Dictionary<string, int>();
            GameObject Put(string id, float degrees, float distance, float scale)
            {
                var part = Spawn(id, temple);
                verses.TryGetValue(id, out int verse);
                KeepVerse(part, verse);
                verses[id] = verse + 1;
                part.transform.localScale *= scale;
                part.transform.SetPositionAndRotation(Dir(degrees) * distance, Quaternion.LookRotation(-Dir(degrees)));
                Dress(part, mats.temple, mats, ShadowCastingMode.Off, glows);
                return part;
            }
            // 石板路朝 -Z（180 度），轉到岩台的方向
            var floor = Spawn("SM_TempleFloor", temple);
            floor.transform.rotation = Quaternion.Euler(0f, data.ledgeAngle - 180f, 0f);
            Dress(floor, mats.palette, mats, ShadowCastingMode.Off, glows); // 地板用暗一點的岩石色，預兆才清楚

            float north = data.ledgeAngle + 180f;
            Put("SM_TempleStatue", north, data.statueRadius, data.statueScale);
            string[] left = { "A", "B", "A", "C", "B" }, right = { "A", "A", "B", "B", "C" };
            for (int i = 0; i < data.templeAngles.Length; i++)
            {
                Put("SM_TempleColonnade_" + left[i % left.Length], north - data.templeAngles[i] + range(new Vector2(-2f, 2f)), data.templeRadius + range(new Vector2(0f, 1.5f)), range(new Vector2(1f, 1.12f)));
                Put("SM_TempleColonnade_" + right[i % right.Length], north + data.templeAngles[i] + range(new Vector2(-2f, 2f)), data.templeRadius + range(new Vector2(0f, 1.5f)), range(new Vector2(1f, 1.12f)));
            }
        }

        // 斷柱的碑文（部件 <名稱>_Text<n>、<名稱>_Text<n>_Glow）一組只留一句，同一種斷柱輪流用不同句
        static void KeepVerse(GameObject part, int verse)
        {
            var texts = part.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("_Text")).ToList();
            if (texts.Count == 0) return;
            int Index(MeshFilter f) => int.Parse(f.name.Substring(f.name.IndexOf("_Text") + 5).Split('_')[0]);
            int count = texts.Max(Index) + 1;
            foreach (var f in texts)
                if (Index(f) != verse % count) Object.DestroyImmediate(f.gameObject);
        }

        static GameObject Spawn(string id, Transform parent)
        {
            var model = ArtLibrary.Spawn(id, parent);
            if (model == null) throw new System.InvalidOperationException("找不到模型 " + id + "（先跑 Art/Blender/assets/env 底下的 SM_LavaRock.py、SM_Temple.py、SM_Volcano.py）。");
            return model;
        }

        // 換材質：_Glow 部件用熔岩（登記給 GlowPulse），其他用 rock。回傳山頂附近的水平半徑與頂端高度（物件還在原點、還沒擺位置時）
        static (float radius, float top) Dress(GameObject model, Material rock, Mats mats, ShadowCastingMode shadows, List<Renderer> glows)
        {
            float radius = 0f, top = 0f;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var r = filter.GetComponent<Renderer>();
                bool glow = filter.name.EndsWith("_Glow");
                r.sharedMaterials = Enumerable.Repeat(glow ? mats.lavaRock : rock, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = glow ? ShadowCastingMode.Off : shadows;
                if (glow) { glows.Add(r); continue; }
                radius = Mathf.Max(radius, TopRadius(filter, -10f)); // 岩座往下才變寬，不影響掉落的空隙
                top = Mathf.Max(top, r.bounds.max.y - model.transform.position.y);
            }
            return (radius, top);
        }

        // 模型在 minY（公尺，縮放前）以上的水平半徑；匯入的網格不能讀寫，所以從 MeshData 讀
        static float TopRadius(MeshFilter filter, float minY)
        {
            var toRoot = filter.transform.parent.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            float scale = filter.transform.parent.lossyScale.x, radius = 0f;
            using var array = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var vertices = new Unity.Collections.NativeArray<Vector3>(array[0].vertexCount, Unity.Collections.Allocator.Temp);
            array[0].GetVertices(vertices);
            foreach (var v in vertices)
            {
                var p = toRoot.MultiplyPoint3x4(v);
                if (p.y >= minY) radius = Mathf.Max(radius, new Vector2(p.x, p.z).magnitude);
            }
            return radius * scale;
        }

        // 只照狂戰貓的兩盞方向光（渲染層 ArtTools.BossLightLayer，不投影子）；墜月時由 BerserkerCatFinisherStage 跟著主光一起變暗
        static void BuildBossLights(LavaSummitData data, Transform level)
        {
            var parent = new GameObject(BossLightsName).transform;
            parent.SetParent(level, false);
            void Add(string name, Color color, float intensity, Vector2 angles)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.rotation = Quaternion.Euler(angles.x, angles.y, 0f);
                light.type = LightType.Directional;
                light.color = color;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                light.GetUniversalAdditionalLightData().renderingLayers = 1u << ArtTools.BossLightLayer;
            }
            Add("Key", data.bossKeyColor, data.bossKeyIntensity, data.bossKeyAngles);
            Add("Rim", data.bossRimColor, data.bossRimIntensity, data.bossRimAngles);
        }

        // 遠景火山（SM_Volcano.py），山腳埋在雲海下面；只有幾座還有熔岩，其他是死火山
        static void BuildPeaks(LavaSummitData data, Transform level, Mats mats)
        {
            const float modelRadius = 20f, modelHeight = 24f; // SM_Volcano 的 RADIUS、HEIGHT
            var rnd = new Random(data.seed + 23);
            float R(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)rnd.NextDouble());
            var peaks = new GameObject("Peaks").transform;
            peaks.SetParent(level, false);
            var glows = new List<Renderer>();
            float baseY = data.cloudHeight - 5f;
            for (int p = 0; p < data.peakCount; p++)
            {
                float deg = 360f * (p + (float)rnd.NextDouble() * 0.7f) / data.peakCount;
                int stride = data.glowingPeaks > 0 ? Mathf.Max(1, data.peakCount / data.glowingPeaks) : 0;
                bool glowing = stride > 0 && p % stride == 0 && p / stride < data.glowingPeaks;
                // 有熔岩的放近一點、高一點，霧裡才看得到
                float distance = glowing ? Mathf.Lerp(data.peakDistance.x, data.peakDistance.y, 0.25f * (float)rnd.NextDouble()) : R(data.peakDistance);
                float height = glowing ? data.peakHeight.y : R(data.peakHeight), radius = R(data.peakRadius);
                var peak = Spawn("SM_Volcano_" + (rnd.Next(2) == 0 ? "A" : "B"), peaks);
                peak.transform.localScale = Vector3.Scale(peak.transform.localScale, new Vector3(radius / modelRadius, (height - baseY) / modelHeight, radius / modelRadius));
                peak.transform.SetPositionAndRotation(Dir(deg) * distance + Vector3.up * baseY, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                var own = new List<Renderer>();
                Dress(peak, mats.palette, mats, ShadowCastingMode.Off, own);
                if (glowing) glows.AddRange(own);
                else foreach (var r in own) Object.DestroyImmediate(r.gameObject);
            }
            AddPulse(peaks.gameObject, glows, data.rockLava * 0.35f, data); // 遠處的熔岩暗一點，才不會比近處搶眼
        }

        static void AddPulse(GameObject go, List<Renderer> glows, Color color, LavaSummitData data)
        {
            var so = new SerializedObject(go.AddComponent<GlowPulse>());
            SetArray(so.FindProperty("renderers"), glows.Count, (p, i) => p.objectReferenceValue = glows[i]);
            SetArray(so.FindProperty("colors"), glows.Count, (p, i) => p.colorValue = color);
            so.FindProperty("rate").floatValue = data.lavaPulseRate;
            so.FindProperty("amount").floatValue = data.lavaPulseAmount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildCloudSea(LavaSummitData data, Transform level, Mats mats)
        {
            float[] radii = { 0f, 12f, 24f, 40f, 60f, 85f, 120f, 170f, 240f, 330f, data.cloudRadius };
            const int segments = 48;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i < radii.Length; i++)
            {
                int count = i == 0 ? 1 : segments;
                for (int j = 0; j < count; j++)
                {
                    float a = 360f * (j + (i % 2) * 0.5f) / segments;
                    float wave = i == 0 ? 0f : (Hash(data.seed + 300 + i, j) - 0.5f) * Mathf.Min(4f, radii[i] * 0.06f);
                    var p = Dir(a) * radii[i] + Vector3.up * (data.cloudHeight + wave);
                    verts.Add(p);
                    float glow = Mathf.Exp(-Mathf.Pow(radii[i] / data.cloudGlowRadius, 2f));
                    colors.Add(Color.Lerp(data.cloudColor, data.cloudGlowColor, glow));
                }
            }
            for (int j = 0; j < segments; j++) tris.AddRange(new[] { 0, 1 + (j + 1) % segments, 1 + j });
            for (int i = 1; i + 1 < radii.Length; i++)
            {
                int a0 = 1 + (i - 1) * segments, b0 = a0 + segments;
                for (int j = 0; j < segments; j++)
                {
                    int a = a0 + j, a1 = a0 + (j + 1) % segments, b = b0 + j, b1 = b0 + (j + 1) % segments;
                    tris.AddRange(new[] { a, a1, b, a1, b1, b });
                }
            }
            var mesh = GetMesh(MeshDir + "/CloudSea.asset", "BerserkerCatArena_CloudSea");
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // 法線朝上（上面那一面是看得到的那一面）
            var normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++) if (normals[i].y < 0f) normals[i] = -normals[i];
            mesh.normals = normals;
            if (mesh.triangles.Length > 0 && Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]).y < 0f)
            {
                for (int t = 0; t < tris.Count; t += 3) (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
                mesh.SetTriangles(tris, 0);
            }
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var renderer = MeshObject("CloudSea", level, mesh, mats.cloud, false).GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------- 天色 ----------

        static void ApplyAtmosphere(LavaSummitData data)
        {
            var sun = RenderSettings.sun;
            if (sun == null || sun.name == FlashName)
                sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional && l.name != FlashName);
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadows = LightShadows.Soft;
            sun.color = data.sunColor;
            sun.intensity = data.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(data.sunAngles.x, data.sunAngles.y, 0f);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (sky == null)
            {
                DaoDunDogBuilder.EnsureFolder(MatDir);
                sky = new Material(Shader.Find(SkyShader)) { name = "Sky_BerserkerStorm" };
                AssetDatabase.CreateAsset(sky, SkyMaterialPath);
            }
            sky.SetColor("_TopColor", data.skyTopColor);
            sky.SetColor("_HorizonColor", data.fogColor);
            sky.SetColor("_BottomColor", data.skyBottomColor);
            if (sky.HasProperty("_SunGlowIntensity")) sky.SetFloat("_SunGlowIntensity", 0f);
            EditorUtility.SetDirty(sky);

            RenderSettings.sun = sun;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = data.ambientSky;
            RenderSettings.ambientEquatorColor = data.ambientEquator;
            RenderSettings.ambientGroundColor = data.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = data.fogColor;
            RenderSettings.fogDensity = data.fogDensity;

            var storm = AssetDatabase.LoadAssetAtPath<VolumeProfile>(StormProfilePath);
            if (storm == null)
            {
                DaoDunDogBuilder.EnsureFolder(ModelDir);
                storm = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(storm, StormProfilePath);
                var color = storm.Add<ColorAdjustments>();
                color.saturation.Override(-8f);
                color.contrast.Override(14f);
                var vignette = storm.Add<Vignette>();
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.45f);
                storm.Add<Bloom>();
                foreach (var component in storm.components) AssetDatabase.AddObjectToAsset(component, storm);
            }
            if (storm.TryGet<ColorAdjustments>(out var adjust))
            {
                adjust.postExposure.Override(data.postExposure);
                EditorUtility.SetDirty(adjust);
            }
            if (storm.TryGet<Bloom>(out var bloom))
            {
                bloom.intensity.Override(data.bloomIntensity);
                bloom.threshold.Override(data.bloomThreshold);
                EditorUtility.SetDirty(bloom);
            }
            EditorUtility.SetDirty(storm);
            EnsureVolume("BaseVolume", 0f, ArtTools.EnsureBaseVolumeProfile());
            EnsureVolume("StormVolume", 1f, storm);
            DynamicGI.UpdateEnvironment();
        }

        static void EnsureVolume(string name, float priority, VolumeProfile profile)
        {
            var volume = Roots().Where(go => go.name == name).Select(go => go.GetComponent<Volume>()).FirstOrDefault(v => v != null);
            if (volume == null) volume = new GameObject(name).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.sharedProfile = profile;
        }

        // ---------- 雷雨 ----------

        static void BuildWeather(LavaSummitData data, StormWeatherData weather, Transform level, Mats mats)
        {
            var root = new GameObject(WeatherName).transform;

            // 雨：雨區跟著主鏡頭（世界空間的粒子，鏡頭移動時雨絲不會被拖著走）
            var rain = new GameObject("Rain");
            rain.transform.SetParent(root, false);
            var follow = rain.AddComponent<FollowPosition>();
            var followSo = new SerializedObject(follow);
            followSo.FindProperty("offset").vector3Value = Vector3.up * 9f;
            followSo.ApplyModifiedPropertiesWithoutUndo();
            var ps = rain.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startLifetime = 22f / data.rainSpeed;
            main.startSpeed = 0f;
            main.startSize = 0.03f;
            main.startColor = data.rainColor;
            main.maxParticles = Mathf.CeilToInt(data.rainRate * 22f / data.rainSpeed * 1.2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = data.rainRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(data.rainArea, 0.5f, data.rainArea);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(data.rainWind);
            velocity.y = new ParticleSystem.MinMaxCurve(-data.rainSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = data.rainLength / data.rainSpeed;
            renderer.sharedMaterial = mats.rain;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // 遠處的閃電：閃光燈（不投影子）＋ 三條閃電柱（主幹與分岔）
            var lightningGo = new GameObject("Lightning");
            lightningGo.transform.SetParent(root, false);
            var lightning = lightningGo.AddComponent<StormLightning>();
            var flash = new GameObject(FlashName).AddComponent<Light>();
            flash.transform.SetParent(lightningGo.transform, false);
            flash.type = LightType.Directional;
            flash.shadows = LightShadows.None;
            flash.intensity = 0f;
            flash.color = weather.flashColor;
            var bolts = new LineRenderer[3];
            for (int i = 0; i < bolts.Length; i++)
            {
                var line = new GameObject($"Bolt{i}").AddComponent<LineRenderer>();
                line.transform.SetParent(lightningGo.transform, false);
                line.useWorldSpace = true;
                line.positionCount = 0;
                line.sharedMaterial = mats.bolt;
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
                line.numCapVertices = 0;
                line.numCornerVertices = 0;
                line.alignment = LineAlignment.View;
                line.textureMode = LineTextureMode.Stretch;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.enabled = false;
                bolts[i] = line;
            }
            var so = new SerializedObject(lightning);
            so.FindProperty("data").objectReferenceValue = weather;
            so.FindProperty("flashLight").objectReferenceValue = flash;
            SetArray(so.FindProperty("bolts"), bolts.Length, (p, i) => p.objectReferenceValue = bolts[i]);
            so.FindProperty("center").objectReferenceValue = level;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- 共用 ----------

        struct Mats
        {
            public Material palette, lavaCore, lavaHalo, lavaRock, temple, ember, cloud, rain, bolt;
        }

        static Mats GetMaterials(LavaSummitData data)
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            var mats = new Mats
            {
                palette = GetRock("Rock_Basalt", data.rockTint),
                temple = GetRock("Rock_Temple", data.templeTint),
                lavaCore = GetUnlit("Lava_Core", data.lavaCore),
                lavaHalo = GetUnlit("Lava_Halo", data.lavaHalo),
                lavaRock = GetUnlit("Lava_Rock", data.rockLava),
                ember = GetParticle("Ember", new Color(3f, 1.2f, 0.35f), 2f, false),
                cloud = GetParticle("CloudSea", Color.white, 0f, true),
                rain = GetParticle("Rain", Color.white, 0f, false),
                bolt = GetParticle("Bolt", Color.white, 2f, false),
            };
            if (mats.ember.GetTexture("_BaseMap") == null)
            {
                mats.ember.SetTexture("_BaseMap", GetSoftDot()); // 圓形柔邊，火星不是方塊
                EditorUtility.SetDirty(mats.ember);
            }
            return mats;
        }

        // 64×64 的圓形柔邊白點（火星的粒子貼圖），只在不存在時產生
        static Texture2D GetSoftDot()
        {
            string path = $"{MatDir}/Fx_SoftDot.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null) return texture;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            }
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

        // 岩石：M_Palette 的複本再乘上 rockTint（顏色以 LavaSummitData 為準，每次寫回）
        static Material GetRock(string name, Color tint)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(ArtTools.PaletteMaterial)) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Unlit 的 HDR 顏色（熔岩；顏色以 LavaSummitData 為準，每次寫回，執行期由 GlowPulse 脈動）
        static Material GetUnlit(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Particles/Unlit：blend 0 = 半透明、2 = 加算；opaque = 不透明（雲海，吃頂點色）。只在不存在時建立
        static Material GetParticle(string name, Color color, float blend, bool opaque)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
            mat.SetColor("_BaseColor", color);
            if (opaque)
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
                mat.SetFloat("_ZWrite", 1f);
            }
            else
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", blend);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", blend >= 2f ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.SetFloat("_Cull", (float)CullMode.Off);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // 每個三角形各自的頂點（flat shading），UV 是色票的一格
        static Mesh FlatMesh(string name, string path, List<Vector3> tris, System.Func<int, string> cell, Vector3 forcedNormal)
        {
            var verts = new List<Vector3>(tris);
            var uvs = new List<Vector2>(tris.Count);
            var normals = new List<Vector3>(tris.Count);
            var cache = new Dictionary<string, Vector2>();
            for (int t = 0; t < tris.Count / 3; t++)
            {
                string c = cell(t);
                if (!cache.TryGetValue(c, out var uv)) cache[c] = uv = ArtTools.PaletteUV(c);
                var normal = forcedNormal != Vector3.zero ? forcedNormal : Vector3.Cross(tris[t * 3 + 1] - tris[t * 3], tris[t * 3 + 2] - tris[t * 3]).normalized;
                for (int k = 0; k < 3; k++)
                {
                    uvs.Add(uv);
                    normals.Add(normal);
                }
            }
            var indices = new int[tris.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = GetMesh(path, name);
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // 已存在就 Clear() 重填（不用 CopySerialized，見 CLAUDE.md）
        static Mesh GetMesh(string path, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
            {
                mesh.Clear();
                return mesh;
            }
            DaoDunDogBuilder.EnsureFolder(MeshDir);
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material, bool receiveShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.receiveShadows = receiveShadows || material != null && material.shader.name.EndsWith("/Lit");
            return go;
        }

        static void SetArray(SerializedProperty array, int count, System.Action<SerializedProperty, int> set)
        {
            array.arraySize = count;
            for (int i = 0; i < count; i++) set(array.GetArrayElementAtIndex(i), i);
        }

        static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            DaoDunDogBuilder.EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static IEnumerable<GameObject> Roots() => EditorSceneManager.GetActiveScene().GetRootGameObjects();
    }
}
