using System.Collections.Generic;
using BossFight.Boss;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 建 BerserkerCatMoonBlast 的物件、材質與網格（Dec 25）。BerserkerCatBuilder 建刀月時呼叫。
    /// 每一種效果是一個網格：碎塊的起點、初速、壽命寫在 UV，由 MoonBlastPieces.shader 移動；光的形狀用 MoonBlastLight.shader。
    /// </summary>
    public static class BerserkerCatMoonBlastBuilder
    {
        const string MeshDir = "Assets/Models/BerserkerCat/Meshes";
        const string MatDir = "Assets/Models/BerserkerCat/Materials";
        const string PieceShader = "BossFight/Moon Blast Pieces", LightShader = "BossFight/Moon Blast Light";

        static readonly Color White = new Color(9f, 7.8f, 7f), Crimson = new Color(2.6f, 0.06f, 0.035f), Glow = new Color(7f, 0.9f, 0.6f);
        static readonly Color Rock = new Color(0.17f, 0.1f, 0.1f), Black = new Color(0f, 0f, 0f);

        /// <summary>在 parent（刀月的節點，不縮放）底下建一份，回傳接好的元件。</summary>
        public static BerserkerCatMoonBlast Build(Transform parent)
        {
            DaoDunDogBuilder.EnsureFolder(MeshDir);
            DaoDunDogBuilder.EnsureFolder(MatDir);
            var keep = Random.state;
            Random.InitState(1225);
            var node = new GameObject("MoonBlast").transform;
            node.SetParent(parent, false);
            var blast = node.gameObject.AddComponent<BerserkerCatMoonBlast>();
            var so = new SerializedObject(blast);
            void Part(string field, Mesh mesh, Material mat) => so.FindProperty(field).objectReferenceValue = Draw(node, field, mesh, mat);

            var burstMat = PieceMat("Burst", 0, Rock, Glow, 0.2f);
            Part("cut", CutMesh(), LightMat("Cut", 2, White * 2.5f, new Color(0.3f, 0.004f, 0.004f), 0.6f, 1f));
            Part("cutSparks", CutSparksMesh(), burstMat);
            var starMat = LightMat("Star", 3, White, Crimson, 0.55f, 1f);
            var star = StarMesh();
            Part("cutGlint", star, starMat);
            Part("implodeBits", ImplodeMesh(), PieceMat("Implode", 2, Rock, Glow, 0.3f));
            Part("lens", LensMesh(), LightMat("Lens", 3, Black, Crimson * 1.6f, 0.86f, 0.7f));
            Part("implodeStar", star, starMat);
            Part("cracks", CracksMesh(), LightMat("Ground", 4, White, Crimson, 0.45f, 1f));
            Part("scorch", ScorchMesh(), LightMat("Ground", 4, White, Crimson, 0.45f, 1f));
            Part("flash", FlashMesh(), LightMat("Flash", 0, new Color(14f, 12f, 11f), new Color(9f, 1.2f, 0.7f), 0.75f, 1f));
            Part("burst", BurstMesh(), burstMat);
            Part("halo", HaloMesh(), LightMat("Halo", 3, White, Crimson, 0.5f, 0.6f));
            Part("blades", BladesMesh(), LightMat("Blade", 1, White, Crimson, 0.45f, 0.9f));
            Part("wave", WaveMesh(), PieceMat("Wave", 1, Rock, Glow, 0.2f));
            Part("crest", CrestMesh(), PieceMat("Crest", 4, new Color(0.36f, 0.15f, 0.14f), Glow, 1.3f));
            Part("ash", AshMesh(), PieceMat("Ash", 3, new Color(0.52f, 0.42f, 0.42f), Glow, 1f));

            var lightGo = new GameObject("BlastLight");
            lightGo.transform.SetParent(node, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 42f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            so.FindProperty("blastLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();
            Random.state = keep;
            return blast;
        }

        // ---------- 物件與材質 ----------

        static Renderer Draw(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        static Material Mat(string name, string shader, string prop, string[] modes, int mode)
        {
            string path = $"{MatDir}/MoonBlast_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader)) { name = "MoonBlast_" + name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shader);
            mat.SetFloat(prop, mode);
            for (int i = 0; i < modes.Length; i++)
                if (i == mode) mat.EnableKeyword(prop.ToUpperInvariant() + "_" + modes[i]); else mat.DisableKeyword(prop.ToUpperInvariant() + "_" + modes[i]);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material PieceMat(string name, int mode, Color stone, Color glow, float ambient)
        {
            var mat = Mat(name, PieceShader, "_Mode", new[] { "BURST", "WAVE", "IMPLODE", "FALL", "CREST" }, mode);
            mat.SetColor("_Stone", stone);
            mat.SetColor("_Hot", White);
            mat.SetColor("_Red", Crimson);
            mat.SetColor("_GlowColor", glow);
            mat.SetFloat("_Ambient", ambient);
            return mat;
        }

        static Material LightMat(string name, int shape, Color hot, Color red, float core, float alpha)
        {
            var mat = Mat(name, LightShader, "_Shape", new[] { "SOLID", "BLADE", "CUT", "BOARD", "GROUND" }, shape);
            mat.SetColor("_Hot", hot);
            mat.SetColor("_Red", red);
            mat.SetFloat("_Core", core);
            mat.SetFloat("_Alpha", alpha);
            return mat;
        }

        // ---------- 網格 ----------

        // 頂點加四組 UV；Save 時寫進資產
        class Shape
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector4> a = new List<Vector4>(), b = new List<Vector4>(), c = new List<Vector4>(), d = new List<Vector4>();
            readonly List<int> t = new List<int>();
            public int Vert(Vector3 p, Vector4 uv0, Vector4 uv1 = default, Vector4 uv2 = default, Vector4 uv3 = default)
            {
                v.Add(p); a.Add(uv0); b.Add(uv1); c.Add(uv2); d.Add(uv3);
                return v.Count - 1;
            }
            public void Tri(int i, int j, int k) { t.Add(i); t.Add(j); t.Add(k); }
            public void Tri(Vector3 p, Vector3 q, Vector3 r, Vector4 uvP, Vector4 uvQ, Vector4 uvR, Vector4 uv1 = default, Vector4 uv2 = default, Vector4 uv3 = default) =>
                Tri(Vert(p, uvP, uv1, uv2, uv3), Vert(q, uvQ, uv1, uv2, uv3), Vert(r, uvR, uv1, uv2, uv3));

            /// 一塊碎石：不規則的八面體（size = 半徑；long 是沿 z 拉長）
            public void Piece(float size, float stretch, Vector3 start, Vector3 move, float delay, Vector4 life, Vector4 look)
            {
                var uv0 = new Vector4(start.x, start.y, start.z, Random.value);
                var uv1 = new Vector4(move.x, move.y, move.z, delay);
                var ends = new[] { Vector3.right, Vector3.up, Vector3.left, Vector3.down, new Vector3(0, 0, stretch), new Vector3(0, 0, -stretch) };
                int first = v.Count;
                foreach (var e in ends) Vert(Vector3.Scale(e, Vector3.one * (size * Random.Range(0.7f, 1.25f))) + Random.insideUnitSphere * (size * 0.22f), uv0, uv1, life, look);
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Tri(first + i, first + j, first + 4); Tri(first + j, first + i, first + 5); }
            }

            public Mesh Save(string name)
            {
                string path = $"{MeshDir}/MoonBlast_{name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool made = mesh == null;
                if (made) mesh = new Mesh { name = "MoonBlast_" + name }; else mesh.Clear();
                mesh.SetVertices(v);
                mesh.SetUVs(0, a);
                mesh.SetUVs(1, b);
                mesh.SetUVs(2, c);
                mesh.SetUVs(3, d);
                mesh.SetTriangles(t, 0);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 120f); // 位置在頂點程式算，不能照網格的大小裁切
                if (made) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                return mesh;
            }
        }

        static Vector3 Dir(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));
        static float R(float a, float b) => Random.Range(a, b);

        // 正二十面體切 level 次，單位球面上的三角形
        static List<Vector3[]> Ico(int level)
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var tris = new List<Vector3[]>();
            for (int i = 0; i < f.Length; i += 3) tris.Add(new[] { p[f[i]].normalized, p[f[i + 1]].normalized, p[f[i + 2]].normalized });
            for (; level > 0; level--)
            {
                var next = new List<Vector3[]>();
                foreach (var t in tris)
                {
                    Vector3 a = (t[0] + t[1]).normalized, b = (t[1] + t[2]).normalized, c = (t[2] + t[0]).normalized;
                    next.Add(new[] { t[0], a, c }); next.Add(new[] { a, t[1], b }); next.Add(new[] { c, b, t[2] }); next.Add(new[] { a, b, c });
                }
                tris = next;
            }
            return tris;
        }

        // 刀痕：x = -1..1（月半徑的倍數由縮放決定）、微彎，兩端尖；extra.x = 上下邊（參差的寬度）
        static float CutArc(float x) => 0.17f * (1f - x * x) - 0.09f;

        static Mesh CutMesh()
        {
            var s = new Shape();
            const int n = 22;
            var row = new int[n + 1, 3];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, x = u * 2f - 1f, y = CutArc(x), wide = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)), 0.8f);
                if (i == 0 || i == n) wide = 0f;
                row[i, 0] = s.Vert(new Vector3(x, y, 0), new Vector4(1, u, 0, 0), new Vector4(wide * R(0.75f, 1.3f), 0, 0, 0));
                row[i, 1] = s.Vert(new Vector3(x, y, 0), new Vector4(0, u, 0, 0));
                row[i, 2] = s.Vert(new Vector3(x, y, 0), new Vector4(1, u, 0, 0), new Vector4(-wide * R(0.6f, 1.05f), 0, 0, 0));
                if (i == 0) continue;
                for (int k = 0; k < 2; k++) { s.Tri(row[i - 1, k], row[i, k], row[i, k + 1]); s.Tri(row[i - 1, k], row[i, k + 1], row[i - 1, k + 1]); }
            }
            return s.Save("Cut");
        }

        // 沿著刀痕噴出去的火花與月面碎片（跟刀痕同一個座標：x = -1..1、z 朝觀看的人）
        static Mesh CutSparksMesh()
        {
            var s = new Shape();
            for (int i = 0; i < 84; i++)
            {
                float u = Random.value, x = u * 2f - 1f, side = Random.value < 0.6f ? -1f : 1f, far = Random.value * Random.value;
                var move = new Vector3(R(1.2f, 4.5f), side * Mathf.Lerp(0.1f, 2.4f, far), R(0f, 0.9f)); // 順著刀的方向掃出去
                s.Piece(R(0.004f, 0.01f) * (1.3f - far), 1.6f, new Vector3(x * 0.95f, CutArc(x), 0), move, u * 0.06f, new Vector4(R(0.1f, 0.36f), 5f, 0f, 1.1f), new Vector4(R(0.75f, 1.15f), R(0.6f, 1f), 0, 1));
            }
            return s.Save("CutSparks");
        }

        // 四芒星：中間到尖端都是平的切面
        static Mesh StarMesh()
        {
            var s = new Shape();
            float[] tip = { 1f, 0.62f, 1f, 0.62f };
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Vector3 P(float deg, float r) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0) * r;
                Vector3 t = P(a, tip[i]), l = P(a - 45f, 0.075f), r = P(a + 45f, 0.075f);
                s.Tri(Vector3.zero, l, t, new Vector4(0, 0), new Vector4(1, 0), new Vector4(0.6f, 0));
                s.Tri(Vector3.zero, t, r, new Vector4(0, 0), new Vector4(0.6f, 0), new Vector4(1, 0));
            }
            return s.Save("Star");
        }

        // 吸入的黑環：11 邊形的薄環（內緣透到外緣），最外圈一線紅
        static Mesh LensMesh()
        {
            var s = new Shape();
            const int n = 11;
            for (int i = 0; i < n; i++)
            {
                Vector3 P(int k, float r) { float a = k * 2f * Mathf.PI / n; return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r; }
                Vector3 a0 = P(i, 0.72f), a1 = P(i + 1, 0.72f), b0 = P(i, 1f), b1 = P(i + 1, 1f);
                s.Tri(a0, b0, b1, new Vector4(0, 0), new Vector4(1, 0), new Vector4(1, 0));
                s.Tri(a0, b1, a1, new Vector4(0, 0), new Vector4(1, 0), new Vector4(0, 0));
            }
            return s.Save("Lens");
        }

        // 爆炸往天上推開的氣浪：一圈寬窄不一的薄環
        static Mesh HaloMesh()
        {
            var s = new Shape();
            const int n = 26;
            var rim = new float[n + 1, 2];
            for (int i = 0; i <= n; i++) { rim[i, 0] = R(0.95f, 0.985f); rim[i, 1] = R(0.99f, 1.025f); }
            rim[n, 0] = rim[0, 0]; rim[n, 1] = rim[0, 1];
            for (int i = 0; i < n; i++)
            {
                Vector3 P(int k, float r) { float a = k * 2f * Mathf.PI / n; return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * r; }
                Vector3 a0 = P(i, rim[i, 0]), a1 = P(i + 1, rim[i + 1, 0]), b0 = P(i, rim[i, 1]), b1 = P(i + 1, rim[i + 1, 1]);
                s.Tri(a0, b0, b1, new Vector4(1, 0), new Vector4(0, 0), new Vector4(0, 0));
                s.Tri(a0, b1, a1, new Vector4(1, 0), new Vector4(0, 0), new Vector4(1, 0));
            }
            return s.Save("Halo");
        }

        // 吸入：紅白的光絲從 6–10 m 外衝進來，加上從地上被扯起的碎石
        static Mesh ImplodeMesh()
        {
            var s = new Shape();
            for (int i = 0; i < 240; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) * 0.9f - 0.08f;
                s.Piece(R(0.05f, 0.13f), 3f, d.normalized * R(5f, 13f), Vector3.zero, R(0f, 0.5f), new Vector4(1, 0, 0, 15f), new Vector4(R(0.45f, 0.85f), 0, R(0.3f, 1f), 1));
            }
            for (int i = 0; i < 80; i++)
            {
                var p = Dir(R(0f, 360f)) * R(3f, 10f);
                p.y = -1.2f + R(0f, 0.8f);
                s.Piece(R(0.14f, 0.4f), 1f, p, Vector3.zero, R(0f, 0.35f), Vector4.zero, new Vector4(i % 4 == 0 ? 0.4f : 0.12f, 0, R(0.4f, 1.3f), Random.value));
            }
            return s.Save("Implode");
        }

        // 閃光：不是圓球，是長短不一的稜刺（上半多、朝四面）
        static Mesh FlashMesh()
        {
            var s = new Shape();
            foreach (var t in Ico(1))
            {
                var c = (t[0] + t[1] + t[2]).normalized;
                if (c.y < -0.35f) continue;
                float spike = Random.value < 0.3f ? R(0.85f, 1.15f) : R(0.36f, 0.6f);
                if (c.y < 0.2f) spike = Mathf.Min(spike, 0.5f); // 貼地的刺不要長到蓋住玩家
                var tip = (c + Random.insideUnitSphere * 0.18f).normalized * spike;
                for (int i = 0; i < 3; i++) s.Tri(t[i] * 0.3f, t[(i + 1) % 3] * 0.3f, tip, new Vector4(0, 0), new Vector4(0, 0), new Vector4(1, 0));
            }
            return s.Save("Flash");
        }

        // 光刃：7 道，往上往外，長短寬窄都不同
        static Mesh BladesMesh()
        {
            var s = new Shape();
            float[] yaw = { 8f, 62f, 118f, 171f, 222f, 281f, 325f }, up = { 74f, 34f, 52f, 30f, 60f, 27f, 46f }, len = { 38f, 24f, 30f, 20f, 34f, 26f, 23f }, wide = { 2.3f, 1.1f, 1.7f, 1f, 2f, 1.1f, 1.4f };
            float[] along = { 0f, 0.06f, 0.22f, 0.6f, 1f }, w = { 0.1f, 0.65f, 1f, 0.5f, 0f };
            for (int i = 0; i < yaw.Length; i++)
            {
                var axis = Dir(yaw[i]) * Mathf.Cos(up[i] * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(up[i] * Mathf.Deg2Rad);
                var row = new int[along.Length, 3];
                for (int k = 0; k < along.Length; k++)
                    for (int side = -1; side <= 1; side++)
                    {
                        row[k, side + 1] = s.Vert(axis, new Vector4(Mathf.Abs(side), along[k], 0, 0), new Vector4(len[i], wide[i] * w[k] * (side < 0 ? 0.8f : 1.15f), side, i % 3 * 0.016f));
                        if (k > 0 && side >= 0) { int q = side; s.Tri(row[k - 1, q], row[k, q], row[k, q + 1 > 2 ? 2 : q + 1]); }
                    }
                for (int k = 1; k < along.Length; k++) for (int q = 0; q < 2; q++) { s.Tri(row[k - 1, q], row[k, q + 1], row[k - 1, q + 1]); s.Tri(row[k - 1, q], row[k, q], row[k, q + 1]); }
            }
            return s.Save("Blades");
        }

        // 爆炸：碎開的光罩、往上翻的火塊（冷成黑煙）、拖長的火星
        static Mesh BurstMesh()
        {
            var s = new Shape();
            foreach (var t in Ico(2))
            {
                var c = (t[0] + t[1] + t[2]) / 3f;
                if (c.y < -0.12f) continue;
                const float r0 = 2.4f;
                float out_ = R(58f, 78f);
                var uv0 = new Vector4(c.x * r0, c.y * r0, c.z * r0, Random.value);
                var uv1 = new Vector4(c.x * out_, c.y * out_ * 1.1f, c.z * out_, 0);
                var life = new Vector4(R(0.3f, 0.46f), 6.5f, 0, -1);
                var look = new Vector4(1.25f, 1.15f, R(4f, 12f), 1);
                s.Tri((t[0] - c) * r0, (t[1] - c) * r0, (t[2] - c) * r0, uv0, uv0, uv0, uv1, life, look);
            }
            for (int i = 0; i < 210; i++)
            {
                // 三種：貼地翻滾的火、往上衝的火柱、最後才露出來的黑煙
                int kind = i % 3;
                var d = Dir(R(0f, 360f));
                var move = kind == 0 ? d * R(22f, 48f) + Vector3.up * R(4f, 18f) : d * R(2f, 17f) + Vector3.up * R(24f, 92f);
                float size = kind == 0 ? R(0.5f, 1.2f) : Mathf.Lerp(1.35f, 0.5f, move.y / 92f) * R(0.75f, 1.25f), late = kind == 2 ? R(0.03f, 0.12f) : 0f;
                s.Piece(size, 1f, d * R(0.2f, 1.4f), move, late, new Vector4(R(0.4f, 0.75f) + (kind == 2 ? 0.45f : 0f), 5.2f, -3f, 0), new Vector4(R(0.8f, 1.3f), kind == 2 ? 3.4f : R(1.3f, 2.6f), R(1f, 5f), Random.value));
            }
            for (int i = 0; i < 130; i++)
            {
                var d = (Random.onUnitSphere + Vector3.up * 0.7f).normalized;
                d.y = Mathf.Abs(d.y) + 0.05f;
                s.Piece(R(0.04f, 0.09f), 2.5f, d * 1.2f, d * R(22f, 62f), R(0f, 0.05f), new Vector4(R(0.5f, 1.3f), 1.9f, 20f, 0.28f), new Vector4(1.1f, R(0.6f, 1f), 0, 1));
            }
            return s.Save("Burst");
        }

        // 衝擊波掀起來的東西：碎石、低矮的塵塊、火星（經過 r 的那一刻才彈起）
        static Mesh WaveMesh()
        {
            var s = new Shape();
            for (int i = 0; i < 250; i++)
            {
                var d = Dir(R(0f, 360f));
                float r = Mathf.Sqrt(R(1.5f, 300f)), big = Random.value * Random.value;
                s.Piece(Mathf.Lerp(0.14f, 0.75f, big), 1f, d * r, d * R(2f, 11f) + Vector3.up * R(4f, 11f) + Random.insideUnitSphere * 2f, R(0f, 0.03f), new Vector4(R(0.55f, 1.1f), 0.4f, 24f, 0), new Vector4(Random.value < 0.12f ? 0.7f : 0f, 1.6f, R(4f, 14f), Random.value));
            }
            for (int i = 0; i < 130; i++)
            {
                var d = Dir(R(0f, 360f));
                s.Piece(R(0.4f, 1f), 1f, d * Mathf.Sqrt(R(4f, 300f)) + Vector3.up * 0.1f, d * R(12f, 24f) + Vector3.up * R(2f, 8f), R(0.01f, 0.05f), new Vector4(R(0.25f, 0.5f), 4f, 0, 0), new Vector4(0, 0, R(1f, 4f), R(0f, 0.5f)));
            }
            for (int i = 0; i < 140; i++)
            {
                var d = Dir(R(0f, 360f));
                s.Piece(R(0.03f, 0.06f), 2.5f, d * Mathf.Sqrt(R(2f, 310f)), d * R(6f, 22f) + Vector3.up * R(3f, 12f), 0f, new Vector4(R(0.3f, 0.7f), 1.5f, 18f, 0.45f), new Vector4(1f, 0.8f, 0, 1));
            }
            return s.Save("Wave");
        }

        // 浪頭：前緣是往前撲、高低成群的石牙，腳下一線白熱；後面拖著一片由熱到暗的石浪（面都是大塊的）
        static Mesh CrestMesh()
        {
            var s = new Shape();
            float Surge(float a) => 0.62f + 0.2f * Mathf.Sin(a * 0.0873f + 1f) + 0.18f * Mathf.Sin(a * 0.192f + 2.4f); // 一圈幾次起伏：不是整齊的柵欄
            void Hot(Vector3 p, Vector3 q, Vector3 r, float hp, float hq, float hr, float seed, float shade)
            {
                int V(Vector3 x, float hot) { var d = Dir(x.x); return s.Vert(new Vector3(0, x.z, 0), new Vector4(d.x, d.z, x.y, seed), default, default, new Vector4(hot, 0, 0, shade)); }
                s.Tri(V(p, hp), V(q, hq), V(r, hr));
            }
            void F(Vector3 p, Vector3 q, Vector3 r, float hot, float seed, float shade) => Hot(p, q, r, hot, hot, hot, seed, shade);
            void Row(int count, float rho, float lean, float low, float high, float over, float heat)
            {
                float step = 360f / count;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + R(-0.3f, 0.3f)) * step, h = R(low, high) * (0.25f + Surge(a)), seed = Random.value, off = rho + R(-0.12f, 0.12f), shade = Random.value;
                    Vector3 L = new Vector3(a - step * over * R(0.8f, 1.2f), off - 0.1f, 0), Q = new Vector3(a + step * over * R(0.8f, 1.2f), off - 0.1f, 0), T = new Vector3(a + step * R(-0.4f, 0.4f), off + lean * h, h);
                    Vector3 M = new Vector3(a + step * R(-0.2f, 0.2f), off + 0.24f, h * R(0.2f, 0.42f)), B = new Vector3(a, off - 1.5f, h * 0.25f);
                    Hot(L, M, T, heat, heat * 0.62f, -0.35f, seed, shade); Hot(M, Q, T, heat * 0.62f, heat, -0.35f, seed, shade); Hot(L, Q, M, heat, heat, heat * 0.62f, seed, shade); // 腳下燒白，往上冷成石頭 F(L, T, B, 0f, seed, shade); F(T, Q, B, 0f, seed, shade * 0.6f);
                }
            }
            Row(36, -0.75f, 0.3f, 0.7f, 1.05f, 0.75f, 0.45f);
            Row(56, -0.05f, 0.4f, 0.35f, 0.7f, 0.72f, 1.15f);
            // 浪後面被掀翻的石板：零散、暗的，只有幾片還燒著
            for (int i = 0; i < 90; i++)
            {
                float a = R(0f, 360f), back = R(-1.2f, -4.2f), h = R(0.15f, 0.6f) * (1f + back / 5f), w = R(2f, 5f);
                F(new Vector3(a, back, h), new Vector3(a + w, back - R(-0.3f, 0.5f), h * R(0f, 0.7f)), new Vector3(a + w * R(0.2f, 0.8f), back - R(0.7f, 1.4f), 0.02f), i % 9 == 0 ? 0.5f : 0f, 0.5f, Random.value);
            }
            for (int i = 0; i < 120; i++) F(new Vector3(i * 3f, -0.4f, 0.03f), new Vector3(i * 3f + 1.5f, R(0.16f, 0.4f), 0.03f), new Vector3(i * 3f + 3f, -0.4f, 0.03f), 1f, 0, 1);
            return s.Save("Crest");
        }

        // 地上的裂紋：從中央往外的折線，越外面越細，中途分岔
        static Mesh CracksMesh()
        {
            var s = new Shape();
            void Line(float yaw, float from, float to, float wide, bool fork)
            {
                Vector3 last = Dir(yaw) * from;
                float r = from, w = wide;
                Vector3 lastSide = Vector3.Cross(Vector3.up, Dir(yaw));
                while (r < to)
                {
                    float step = R(0.7f, 1.7f), next = Mathf.Min(to, r + step), wn = next >= to ? 0f : wide * (1f - (next - from) / (to - from + 2f)) * R(0.6f, 1.25f);
                    yaw += R(-1f, 1f) * 40f / Mathf.Max(3f, next);
                    Vector3 p = Dir(yaw) * next, side = Vector3.Cross(Vector3.up, (p - last).normalized);
                    int a = s.Vert(last + lastSide * w, new Vector4(1, r)), b = s.Vert(last, new Vector4(0, r)), c = s.Vert(last - lastSide * w, new Vector4(1, r));
                    int d = s.Vert(p + side * wn, new Vector4(1, next)), e = s.Vert(p, new Vector4(0, next)), f = s.Vert(p - side * wn, new Vector4(1, next));
                    s.Tri(a, d, e); s.Tri(a, e, b); s.Tri(b, e, f); s.Tri(b, f, c);
                    if (fork && next < to - 2f && Random.value < 0.4f) Line(yaw + (Random.value < 0.5f ? -1f : 1f) * 50f / next, next, Mathf.Min(to, next + R(2f, 5f)), wn * 0.7f, false);
                    last = p; lastSide = side; r = next; w = wn;
                }
            }
            for (int i = 0; i < 17; i++) Line(i * 360f / 17f + R(-7f, 7f), 1.2f, R(12f, 17f), R(0.15f, 0.3f), true);
            // 衝擊波掃過時燙紅的地板碎面（uv.w = 1：只發光、不留黑）
            for (int i = 0; i < 380; i++)
            {
                float r = Mathf.Sqrt(R(2f, 290f)), a = R(0f, 6.283f);
                Vector3 c = Dir(R(0f, 360f)) * r;
                Vector3 P(float k) => c + new Vector3(Mathf.Cos(a + k), 0, Mathf.Sin(a + k)) * R(0.25f, 0.75f);
                var uv = new Vector4(R(0f, 0.9f), r, Random.value, 1);
                s.Tri(P(0f), P(2.1f), P(4.2f), uv, uv, uv);
            }
            return s.Save("Cracks");
        }

        // 中央的焦痕：彎月，外緣參差；一片一片各自冷卻
        static Mesh ScorchMesh()
        {
            var s = new Shape();
            const int n = 26, rows = 3;
            var p = new Vector3[n + 1, rows + 1];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, thick = Mathf.Sin(Mathf.PI * u), a = Mathf.Lerp(-112f, 112f, u) + 205f;
                Vector3 outer = Dir(a) * 4.4f, inner = Dir(205f) * -1.65f + Dir(Mathf.Lerp(-90f, 90f, u) + 205f) * 4.07f; // 兩個錯開的圓：兩端是尖角
                for (int k = 0; k <= rows; k++) p[i, k] = Vector3.Lerp(inner, outer * (1f + (k == rows ? R(-0.05f, 0.09f) * thick : 0f)), k / (float)rows) + (k > 0 && k < rows ? Random.insideUnitSphere * 0.22f * thick : Vector3.zero);
            }
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                a.y = b.y = c.y = 0f;
                float mid = Mathf.Abs((a + b + c).magnitude / 3f - 3.4f) * 0.6f;
                var uv = new Vector4(mid, -1, Random.value, 0);
                s.Tri(a, b, c, uv, uv, uv);
            }
            for (int i = 0; i < n; i++) for (int k = 0; k < rows; k++) { Face(p[i, k], p[i, k + 1], p[i + 1, k + 1]); Face(p[i, k], p[i + 1, k + 1], p[i + 1, k]); }
            return s.Save("Scorch");
        }

        // 餘燼：月亮的灰（薄片）與火星，稀疏地落滿整個場地
        static Mesh AshMesh()
        {
            var s = new Shape();
            for (int i = 0; i < 230; i++)
            {
                var p = Dir(R(0f, 360f)) * Mathf.Sqrt(R(0f, 330f)) + Vector3.up * R(0.8f, 11f);
                bool ember = i % 5 < 2;
                var move = new Vector3(R(-0.25f, 0.35f), ember ? R(0.5f, 1.1f) : R(0.9f, 1.9f), R(-0.3f, 0.3f));
                s.Piece(ember ? R(0.045f, 0.085f) : R(0.1f, 0.22f), ember ? 1f : 0.12f, p, move, R(0f, 0.6f), new Vector4(R(3f, 4.4f), 0, 0, 0), new Vector4(ember ? R(0.6f, 0.8f) : 0f, 0, R(1f, 3.5f), Random.value));
            }
            return s.Save("Ash");
        }
    }
}
