using System.Collections.Generic;
using BossFight.Battle;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Hazards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 建 OIIA 大迴旋的舞台 GrandSpinStage（天空的雲渦、旋風帶、落葉、紅光、大字 O I I A），並接好場景引用；Build Boss 與 Build Intro 結束時會跑。
    /// 每次整個重建；場景裡沒有競技場天色或大迴旋時什麼都不做。網格每次覆寫，材質只在不存在時建立。
    /// </summary>
    public static class GrandSpinStageBuilder
    {
        const string ObjectName = "GrandSpinStage", MeshDir = "Assets/Models/Arena/Meshes", MatDir = "Assets/Models/Arena/Materials";
        const string VortexMesh = "Assets/Models/BerserkerCat/Meshes/MoonSky_Vortex.asset"; // 跟墜月共用同一張雲渦網格
        const float LetterHeight = 3.6f, LetterGap = 0.5f, LetterBase = 11.1f, LetterScale = 1.55f; // 字的形狀照 3.6 m 高畫，整排再放大

        [MenuItem("Tools/Boss/Build Grand Spin Stage")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var stage = Build();
            if (stage == null) Debug.LogWarning("[GrandSpin] 這個場景沒有大迴旋（先開 BossArena，跑過 Tools > Boss > Build Boss 與 Tools > Cutscene > Build Intro）。");
            else EditorSceneManager.SaveScene(stage.gameObject.scene);
        }

        public static GrandSpinStage Build()
        {
            var old = Object.FindAnyObjectByType<GrandSpinStage>(FindObjectsInactive.Include);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var move = Object.FindAnyObjectByType<GrandSpinMove>(FindObjectsInactive.Include);
            var atmosphere = Object.FindAnyObjectByType<ArenaAtmosphere>();
            if (move == null || atmosphere == null) return null;

            DaoDunDogBuilder.EnsureFolder(MeshDir);
            var arena = Object.FindAnyObjectByType<ArenaGenerator>();
            var root = new GameObject(ObjectName).transform;
            if (arena != null) root.position = arena.transform.position;
            var camera = Camera.main;

            var stage = root.gameObject.AddComponent<GrandSpinStage>();
            var so = new SerializedObject(stage);
            so.FindProperty("boss").objectReferenceValue = move.GetComponentInParent<Boss.BossController>();
            so.FindProperty("move").objectReferenceValue = move;
            so.FindProperty("atmosphere").objectReferenceValue = atmosphere;
            so.FindProperty("magicCircle").objectReferenceValue = Object.FindAnyObjectByType<MagicCircle>();
            so.FindProperty("cameraController").objectReferenceValue = Object.FindAnyObjectByType<CameraController>();
            so.FindProperty("audioManager").objectReferenceValue = Object.FindAnyObjectByType<AudioManager>();
            so.FindProperty("viewCamera").objectReferenceValue = camera != null ? camera.transform : null;
            so.FindProperty("letters").objectReferenceValue = BuildLetters(root, camera);
            so.FindProperty("vortex").objectReferenceValue = Draw(root, "Vortex", AssetDatabase.LoadAssetAtPath<Mesh>(VortexMesh), Material("SpinVortex", "BossFight/Moon Sky Vortex"));
            var gusts = so.FindProperty("gusts");
            gusts.arraySize = 7;
            for (int i = 0; i < gusts.arraySize; i++)
                gusts.GetArrayElementAtIndex(i).objectReferenceValue = Draw(root, $"Gust{i}", GustMesh(i), HazardBuilder.GetFxMaterial());
            so.FindProperty("leaves").objectReferenceValue = BuildLeaves(root, arena != null && arena.data != null ? arena.data.radius : 12f);
            so.FindProperty("glow").objectReferenceValue = BuildGlow(root);
            so.FindProperty("spot").objectReferenceValue = BuildSpot(root);
            so.ApplyModifiedPropertiesWithoutUndo();

            var battle = Object.FindAnyObjectByType<BattleManager>();
            if (battle != null) DaoDunDogBuilder.SetReference(battle, "grandSpin", move);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return stage;
        }

        // ---------- 物件 ----------

        static Renderer Draw(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        static Material Material(string name, string shader)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Light BuildGlow(Transform root)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.2f, 0.12f);
            light.range = 16f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        static Light BuildSpot(Transform root)
        {
            var go = new GameObject("Spot");
            go.transform.SetParent(root, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.95f, 0.84f);
            light.range = 12f;
            light.renderMode = LightRenderMode.ForcePixel; // 場上的光多，這一盞不能被擠掉
            light.spotAngle = 34f;
            light.innerSpotAngle = 29f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        // 落葉繞著場地中央轉、往上捲
        static ParticleSystem BuildLeaves(Transform root, float radius)
        {
            var leaf = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MatDir}/Fx_Leaf.png");
            var ps = ArenaWeatherBuilder.NewParticles(root, "Leaves", ArenaWeatherBuilder.Particle("Fx_Leaf", leaf, false), 85f, new Vector2(1.8f, 3f), new Vector2(0.16f, 0.34f), new Color(0.28f, 0.14f, 0.1f));
            ps.transform.localPosition = Vector3.up * 0.2f;
            var main = ps.main;
            main.prewarm = false;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.radius = radius * 0.95f;
            shape.radiusThickness = 0.55f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            velocity.orbitalX = velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            velocity.radial = new ParticleSystem.MinMaxCurve(-2.6f, -0.8f);
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            ArenaWeatherBuilder.Fade(ps, (0f, 0f), (1f, 0.1f), (1f, 0.75f), (0f, 1f));
            return ps;
        }

        // 一條往上捲的旋風帶：兩頭尖、中間寬，前緣亮後緣暗（切面）
        static Mesh GustMesh(int index)
        {
            const int Seg = 16;
            var random = new System.Random(90 + index);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            float r0 = R(1.8f, 3f), r1 = r0 + R(1.4f, 3.4f), y0 = R(0.3f, 4.2f), y1 = y0 + R(2f, 4.6f), arc = R(150f, 235f) * Mathf.Deg2Rad, wide = R(0.26f, 0.62f), from = R(0f, 6.28f);
            var v = new List<Vector3>(); var colors = new List<Color>(); var tris = new List<int>();
            for (int i = 0; i < Seg; i++)
            {
                Vector3 P(int k, float side)
                {
                    float t = k / (float)Seg, a = from + t * arc, r = Mathf.Lerp(r0, r1, t), w = wide * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(t, 0.001f, 0.999f)), 0.8f) * (k % 2 == 0 ? 1.12f : 0.9f);
                    return new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(y0, y1, t * t) + side * w, Mathf.Cos(a) * r);
                }
                float bright = Mathf.Lerp(0.15f, 1f, (i + 1f) / Seg) * (i % 2 == 0 ? 1f : 0.78f);
                void Quad(float low, float high, float alpha)
                {
                    int b = v.Count;
                    v.AddRange(new[] { P(i, low), P(i + 1, low), P(i, high), P(i + 1, high) });
                    for (int k = 0; k < 4; k++) colors.Add(new Color(1f, 1f, 1f, alpha * bright));
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
                Quad(-1f, 0.45f, 0.32f);
                Quad(0.45f, 1f, 1f);
            }
            var mesh = GetMesh($"Fx_SpinGust{index}");
            mesh.SetVertices(v);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Mesh GetMesh(string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            return mesh;
        }

        // ---------- 大字 ----------

        static SpinLetters BuildLetters(Transform root, Camera camera)
        {
            var side = Material("SpinLetter_Side", "BossFight/MoonShell");
            var face = Material("SpinLetter_Face", "BossFight/MoonShell");
            side.SetColor("_BaseColor", new Color(0.09f, 0.012f, 0.018f));
            side.SetColor("_RimColor", new Color(0.5f, 0.05f, 0.04f));
            face.SetColor("_RimColor", Color.black);
            face.SetFloat("_Shade", 0.25f);
            EditorUtility.SetDirty(side);
            EditorUtility.SetDirty(face);

            var node = new GameObject("Letters").transform;
            node.SetParent(root, false);
            node.localPosition = Vector3.up * LetterBase;
            node.localScale = Vector3.one * LetterScale;
            var shapes = new[] { ShapeO(), ShapeI(), ShapeI(), ShapeA() };
            float[] widths = { 3.1f, 2f, 2f, 3.3f };
            float total = LetterGap * (widths.Length - 1), x;
            foreach (float w in widths) total += w;
            x = -total * 0.5f;

            var letters = node.gameObject.AddComponent<SpinLetters>();
            var so = new SerializedObject(letters);
            so.FindProperty("viewCamera").objectReferenceValue = camera != null ? camera.transform : null;
            var list = so.FindProperty("letters");
            list.arraySize = shapes.Length;
            string[] names = { "O", "I", "I", "A" };
            for (int i = 0; i < shapes.Length; i++)
            {
                var letter = new GameObject($"{names[i]}{i}").transform;
                letter.SetParent(node, false);
                letter.localPosition = Vector3.right * (x + widths[i] * 0.5f);
                x += widths[i] + LetterGap;
                var item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("root").objectReferenceValue = letter;
                var pieces = item.FindPropertyRelative("pieces");
                pieces.arraySize = shapes[i].Count;
                for (int k = 0; k < shapes[i].Count; k++)
                {
                    Vector2 centre = Vector2.zero;
                    foreach (var p in shapes[i][k]) centre += p / shapes[i][k].Length;
                    var piece = Draw(letter, $"Piece{k}", PieceMesh($"SpinLetter_{names[i]}{k}", shapes[i][k], centre, 0.42f + 0.1f * ((k * 7 + i) % 3)), side, face);
                    piece.transform.localPosition = centre;
                    pieces.GetArrayElementAtIndex(k).objectReferenceValue = piece;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return letters;
        }

        // 一個字 = 幾塊凸多邊形（逆時針，字高 LetterHeight、中心在原點）
        static List<Vector2[]> ShapeO()
        {
            var list = new List<Vector2[]>();
            Vector2 P(int i, float rx, float ry)
            {
                float a = (i + 0.5f) * Mathf.PI / 4f, c = Mathf.Cos(Mathf.PI / 8f);
                return new Vector2(Mathf.Cos(a) * rx / c, Mathf.Sin(a) * ry / c);
            }
            float h = LetterHeight * 0.5f;
            for (int i = 0; i < 8; i++) list.Add(new[] { P(i, 0.6f, h - 0.95f), P(i, 1.55f, h), P(i + 1, 1.55f, h), P(i + 1, 0.6f, h - 0.95f) });
            return list;
        }

        static List<Vector2[]> ShapeI()
        {
            float h = LetterHeight * 0.5f, s = 0.5f, w = 1f, t = 0.74f;
            return new List<Vector2[]>
            {
                new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w * 0.94f, -h + t), new Vector2(-w * 0.94f, -h + t) },
                new[] { new Vector2(-s, -h + t), new Vector2(s, -h + t), new Vector2(s, 0.18f), new Vector2(-s, -0.14f) },
                new[] { new Vector2(-s, -0.14f), new Vector2(s, 0.18f), new Vector2(s, h - t), new Vector2(-s, h - t) },
                new[] { new Vector2(-w * 0.94f, h - t), new Vector2(w * 0.94f, h - t), new Vector2(w, h), new Vector2(-w, h) },
            };
        }

        static List<Vector2[]> ShapeA()
        {
            float h = LetterHeight * 0.5f;
            Vector2 footOut = new Vector2(-1.65f, -h), footIn = new Vector2(-0.82f, -h), topOut = new Vector2(-0.44f, h), topIn = new Vector2(-0.02f, h * 0.62f);
            Vector2 midOut = Vector2.Lerp(footOut, topOut, 0.47f), midIn = Vector2.Lerp(footIn, topIn, 0.52f);
            var list = new List<Vector2[]>
            {
                new[] { footOut, footIn, midIn, midOut },
                new[] { midOut, midIn, topIn, new Vector2(0f, h), topOut },
                new[] { new Vector2(-0.62f, -0.92f), new Vector2(0.62f, -0.92f), new Vector2(0.42f, -0.26f), new Vector2(-0.42f, -0.26f) },
            };
            for (int i = 0; i < 2; i++)
            {
                var mirrored = new Vector2[list[i].Length];
                for (int k = 0; k < mirrored.Length; k++) { var p = list[i][mirrored.Length - 1 - k]; mirrored[k] = new Vector2(-p.x, p.y); }
                list.Add(mirrored);
            }
            return list;
        }

        // 凸多邊形擠成一塊：前面內縮一圈的斜邊（第 0 個材質）、正面（第 1 個材質）；正面朝 −Z
        static Mesh PieceMesh(string name, Vector2[] shape, Vector2 centre, float depth)
        {
            const float Seam = 0.02f, Bevel = 0.09f;
            var v = new List<Vector3>(); var side = new List<int>(); var face = new List<int>();
            void Tri(List<int> into, Vector3 a, Vector3 b, Vector3 c)
            {
                foreach (var p in new[] { a, b, c }) { into.Add(v.Count); v.Add(p); }
            }
            Vector2[] Inset(float by) // 每邊往內縮一樣的距離
            {
                var o = new Vector2[shape.Length];
                for (int i = 0; i < shape.Length; i++)
                {
                    Vector2 p = shape[i] - centre, a = (p - (shape[(i + shape.Length - 1) % shape.Length] - centre)).normalized, b = (shape[(i + 1) % shape.Length] - centre - p).normalized;
                    Vector2 na = new Vector2(-a.y, a.x), nb = new Vector2(-b.y, b.x), mid = (na + nb).normalized;
                    o[i] = p + mid * (by / Mathf.Max(0.45f, Vector2.Dot(mid, na)));
                }
                return o;
            }
            Vector3 At(Vector2 p, float z) => new Vector3(p.x, p.y, z);
            Vector2[] outer = Inset(Seam), inner = Inset(Seam + Bevel);
            float front = -depth, rim = -depth + 0.12f, back = depth;
            for (int i = 0; i < shape.Length; i++)
            {
                int j = (i + 1) % shape.Length;
                Tri(side, At(outer[i], rim), At(inner[i], front), At(inner[j], front));
                Tri(side, At(outer[i], rim), At(inner[j], front), At(outer[j], rim));
                Tri(side, At(outer[i], back), At(outer[i], rim), At(outer[j], rim));
                Tri(side, At(outer[i], back), At(outer[j], rim), At(outer[j], back));
                Tri(face, At(Vector2.zero, front - 0.05f), At(inner[j], front), At(inner[i], front));
                Tri(side, At(Vector2.zero, back), At(outer[i], back), At(outer[j], back));
            }
            var mesh = GetMesh(name);
            mesh.SetVertices(v);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(side, 0);
            mesh.SetTriangles(face, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
