using System.Collections.Generic;
using BossFight.Boss;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 建 BerserkerCatMoonSky 的物件、材質與網格（Dec 25）。BerserkerCatBuilder 建刀月時呼叫。
    /// 網格的「頂點位置」大多不是公尺，而是各 shader 自己的座標（見 Art/Shaders/MoonSky*.shader 檔頭），每次覆寫；形狀用固定亂數，重建結果一樣。
    /// </summary>
    public static class BerserkerCatMoonSkyBuilder
    {
        const string MeshDir = "Assets/Models/BerserkerCat/Meshes", MatDir = "Assets/Models/BerserkerCat/Materials";
        const int Arms = 8;

        /// <summary>在 parent（刀月的節點，不縮放）底下建一份，回傳接好的元件。</summary>
        public static BerserkerCatMoonSky Build(Transform parent)
        {
            var node = new GameObject("MoonSky").transform;
            node.SetParent(parent, false);
            var shard = ShardMesh();
            var parts = new (string field, Object value)[]
            {
                ("vortex", Part(node, "Vortex", VortexMesh())),
                ("ring", Part(node, "Ring", RingMesh())),
                ("wind", Part(node, "Wind", WindMesh())),
                ("helix", Part(node, "Helix", HelixMesh())),
                ("star", Part(node, "Star", StarMesh())),
                ("comet", Part(node, "Comet", CometMesh())),
                ("floorWave", Part(node, "Floor", FloorMesh(), "Floor")),
                ("sparks", Shards(node, "Sparks", shard, new Color(5f, 0.25f, 0.17f), 400, 0.25f)),
                ("flakes", Shards(node, "Flakes", shard, new Color(6f, 0.6f, 0.25f), 300, 0.4f)),
            };
            var sky = node.gameObject.AddComponent<BerserkerCatMoonSky>();
            var so = new SerializedObject(sky);
            foreach (var (field, value) in parts) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return sky;
        }

        // ---------- 物件 ----------

        static Renderer Part(Transform parent, string name, Mesh mesh, string shader = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(name, shader ?? name);
            Plain(r);
            r.enabled = false;
            return r;
        }

        static void Plain(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static Material Mat(string name, string shader)
        {
            string path = $"{MatDir}/MoonSky_{name}.mat", file = $"Assets/Art/Shaders/MoonSky{shader}.shader";
            var s = AssetDatabase.LoadAssetAtPath<Shader>(file);
            if (s == null) throw new System.InvalidOperationException($"[MoonSky] 找不到 shader：{file}");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                DaoDunDogBuilder.EnsureFolder(MatDir);
                mat = new Material(s) { name = $"MoonSky_{name}" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = s;
            return mat;
        }

        // 由程式一顆一顆放的切面碎片（Emit），只負責飛、轉、縮小
        static ParticleSystem Shards(Transform parent, string name, Mesh mesh, Color color, int max, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation3D = true;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.drag = 1.6f;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(4f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 0.75f), new Keyframe(1f, 0f)));
            var tint = ps.colorOverLifetime;
            tint.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.5f, 0.4f), 0.4f), new GradientColorKey(new Color(0.25f, 0.08f, 0.06f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            tint.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.enableGPUInstancing = false;
            var mat = Mat(name, "Spark");
            mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            Plain(r);
            return ps;
        }

        // ---------- 網格 ----------

        static Mesh Save(string name, List<Vector3> v, List<Vector4> uv0, List<Vector4> uv1, List<int> tris, bool huge = true)
        {
            string path = $"{MeshDir}/MoonSky_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                DaoDunDogBuilder.EnsureFolder(MeshDir);
                mesh = new Mesh { name = $"MoonSky_{name}" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            if (uv0 != null) mesh.SetUVs(0, uv0);
            if (uv1 != null) mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            if (huge) mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f); // 位置在 shader 裡算，不能被視野裁掉
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static float Hash(int a, int b = 0, int c = 0)
        {
            float n = Mathf.Sin(a * 127.1f + b * 311.7f + c * 74.7f + 3.1f) * 43758.5453f;
            return n - Mathf.Floor(n);
        }

        // 雲渦：8 條雲臂鋪滿天空（每條由外到內 5 階，最裡面一階是被月亮照亮的邊），上面再疊一層流得比較快的彎月形碎雲，最後是吹開才看得到的星星
        static Mesh VortexMesh()
        {
            Vector3 range = BerserkerCatMoonSky.VortexRange;
            var v = new List<Vector3>(); var face = new List<Vector4>(); var look = new List<Vector4>(); var tris = new List<int>();
            void Face(Vector2 a, Vector2 b, Vector2 c, float tone, float rim, float rnd, float speed, float alpha, Vector2 centre)
            {
                foreach (var p in new[] { a, b, c })
                {
                    tris.Add(v.Count);
                    v.Add(new Vector3(p.x, p.y, tone));
                    face.Add(new Vector4(centre.x, centre.y, rnd, speed));
                    look.Add(new Vector4(rim, alpha, 0f, 0f));
                }
            }
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float tone, float rim, float rnd, float speed, float alpha, float facet)
            {   // a、b 在外側，c、d 在內側；兩個三角形差一點明暗 = 切面
                Vector2 m = (a + b + c + d) * 0.25f;
                Face(a, b, c, tone * (1f + facet), rim, rnd, speed, alpha, m);
                Face(b, d, c, tone * (1f - facet), rim, rnd, speed, alpha, m);
            }

            const int Steps = 34;
            float dq = (range.y - range.x) / Steps;
            float[] rows = { 0f, 0.3f, 0.56f, 0.78f, 0.93f, 1f };
            float[] tones = { 0.04f, 0.2f, 0.42f, 0.74f, 1f };
            Vector2 At(int arm, int row, int i)
            {
                if (row == rows.Length - 1) { row = 0; arm++; }
                arm %= Arms; int k = i % Steps; // 首尾相接：流動時整面繞回外圈接得起來
                float jag = row == 0 ? (k % 2 == 0 ? 0.13f : -0.1f) * (0.4f + Hash(arm, k, 1)) : row == rows.Length - 2 ? (k % 2 == 0 ? 0.11f : -0.09f) * (0.4f + Hash(arm, k, 1)) : (Hash(arm, k, row + 2) - 0.5f) * 0.12f;
                float c = arm + rows[row] + jag + (Hash(arm, 7) - 0.5f) * 0.35f * (row == 0 || row == rows.Length - 2 ? 1f : 0.5f);
                float q = range.x + (i + (Hash(arm, k, row + 9) - 0.5f) * 0.35f) * dq;
                return new Vector2(q, c * Mathf.PI * 2f / Arms + range.z * q);
            }
            for (int arm = 0; arm < Arms; arm++)
                for (int i = 0; i < Steps; i++)
                {
                    float patch = Mathf.Lerp(0.6f, 1.2f, Hash(arm, i / 3, 5)); // 一段一段的明暗，不是一格一格
                    for (int row = 0; row < rows.Length - 1; row++)
                    {
                        Vector2 a = At(arm, row, i), b = At(arm, row, i + 1), c = At(arm, row + 1, i), d = At(arm, row + 1, i + 1);
                        if (arm == Arms - 1 && row == rows.Length - 2) { c.y += Mathf.PI * 2f; d.y += Mathf.PI * 2f; }
                        Quad(a, b, c, d, Mathf.Clamp01(tones[row] * patch), row == rows.Length - 2 ? Mathf.Lerp(0.25f, 1f, Hash(arm, i / 2, 6)) : 0f, Hash(arm, i, 20), 1f, 1f, 0.14f);
                    }
                }

            // 彎月形的碎雲：兩頭尖，內側一條亮邊
            for (int n = 0; n < 18; n++)
            {
                float q0 = range.x + (range.y - range.x) * ((n + 0.6f * Hash(n, 1, 30)) / 18f), len = Mathf.Lerp(0.7f, 1.25f, Hash(n, 2, 30)), wide = Mathf.Lerp(0.3f, 0.55f, Hash(n, 3, 30)), c0 = (n * 3 % Arms) + Hash(n, 4, 30), speed = Mathf.Lerp(1.5f, 2.1f, Hash(n, 5, 30));
                const int Seg = 9;
                float[] cut = { 0f, 0.5f, 0.86f, 1f }, tone = { 0.02f, 0.22f, 0.9f };
                Vector2 P(int row, int i)
                {
                    float t = i / (float)Seg, bulge = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(t, 0.001f, 0.999f)), 0.7f), jag = 1f + (i % 2 == 0 ? 0.16f : -0.12f) * (row > 0 ? 1f : 0.5f);
                    float c = c0 + (cut[row] - 0.35f) * wide * bulge * jag, q = q0 + (t - 0.5f) * len;
                    return new Vector2(q, c * Mathf.PI * 2f / Arms + range.z * q);
                }
                float rnd = Hash(n, 6, 30);
                for (int i = 0; i < Seg; i++)
                    for (int row = 0; row < 3; row++)
                    {
                        Vector2 a = P(row, i), b = P(row, i + 1), c = P(row + 1, i), d = P(row + 1, i + 1);
                        int from = v.Count;
                        Quad(a, b, c, d, tone[row], row == 2 ? 0.9f : 0f, rnd, speed, 0.96f, 0.12f);
                        for (int k = from; k < v.Count; k++) face[k] = new Vector4(q0, c0 * Mathf.PI * 2f / Arms + range.z * q0, rnd, speed); // 一整片一起流、一起撕
                    }
            }

            // 星星：小小的四角星
            for (int n = 0; n < 110; n++)
            {
                float q = Mathf.Lerp(-2.6f, 0.4f, Mathf.Sqrt(Hash(n, 1, 50))), phi = Hash(n, 2, 50) * Mathf.PI * 2f, big = Hash(n, 3, 50);
                float s = Mathf.Lerp(0.007f, 0.03f, big * big * big * big) * (Mathf.Exp(q) + Mathf.Exp(-q)) * 0.5f; // 換成 q、phi 的大小
                var m = new Vector2(q, phi); float rnd = Hash(n, 5, 50), turn = Hash(n, 6, 50) * Mathf.PI;
                Vector2 Tip(int k) => m + new Vector2(Mathf.Cos(turn + k * Mathf.PI / 4f), Mathf.Sin(turn + k * Mathf.PI / 4f)) * (s * (k % 2 == 0 ? 1f : 0.28f));
                for (int k = 0; k < 8; k++) Face(m, Tip(k), Tip(k + 1), 1f, 0f, rnd, 0f, -1f, m);
            }
            return Save("Vortex", v, face, look, tris);
        }

        // 三圈鋸齒環：前緣亮而利、後面兩階拖尾
        static Mesh RingMesh()
        {
            var v = new List<Vector3>(); var uv = new List<Vector4>(); var tris = new List<int>();
            const int Seg = 84;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < Seg; i++)
                {
                    float thick = ring == 0 ? 1.7f : 0.8f;
                    Vector3 P(int k, int row, float light)
                    {
                        int h = k % Seg; float tooth = (h % 2 == 0 ? 1f : -0.6f) * Hash(h, ring, 70), swell = 0.55f + 0.45f * Hash(h / 6, ring, 71);
                        float q = row == 0 ? 0.035f + 0.03f * tooth : row == 1 ? 0.012f * tooth : -(0.05f + 0.07f * Hash(h, ring, 72));
                        return new Vector3(q * thick * swell * (row == 2 ? 1.6f : 1f), k * Mathf.PI * 2f / Seg, light);
                    }
                    void Q(int r0, int r1, float l0, float l1)
                    {
                        int b = v.Count;
                        v.Add(P(i, r0, l0)); v.Add(P(i + 1, r0, l0)); v.Add(P(i, r1, l1)); v.Add(P(i + 1, r1, l1));
                        for (int k = 0; k < 4; k++) uv.Add(new Vector4(ring, 0f, 0f, 0f));
                        tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                    }
                    Q(0, 1, 1f, 1f);
                    Q(1, 2, 0.22f, 0f);
                }
            return Save("Ring", v, uv, null, tris);
        }

        static Mesh WindMesh()
        {
            var v = new List<Vector3>(); var a = new List<Vector4>(); var b = new List<Vector4>(); var tris = new List<int>();
            const int Count = 22, Seg = 16;
            for (int n = 0; n < Count; n++)
            {
                var one = new Vector4(Hash(n, 1, 80), Mathf.Lerp(0.8f, 1.25f, Hash(n, 2, 80)), (n + 0.5f * Hash(n, 3, 80)) * 2.4f, Mathf.Lerp(-0.35f, 0.3f, Hash(n, 4, 80)));
                var two = new Vector4(Mathf.Lerp(0.09f, 0.24f, Hash(n, 5, 80)) * (n % 3 == 2 ? 2.2f : 1f), Mathf.Lerp(0.35f, 0.6f, Hash(n, 6, 80)), Mathf.Lerp(0.45f, 0.75f, Hash(n, 7, 80)), n % 3 == 2 ? 2f : n % 3 == 1 ? (n % 2 == 0 ? 1f : 0f) : 0f);
                Strip(v, tris, Seg, (n * 7 % Count) / (float)Count, (_, _) => { a.Add(one); b.Add(two); });
            }
            return Save("Wind", v, a, b, tris);
        }

        static Mesh HelixMesh()
        {
            var v = new List<Vector3>(); var a = new List<Vector4>(); var tris = new List<int>();
            Strip(v, tris, 60, 1f, (_, _) => a.Add(new Vector4(0f, 1f, 0.24f)));
            Strip(v, tris, 60, 1f, (_, _) => a.Add(new Vector4(Mathf.PI, 1f, 0.24f)));
            Strip(v, tris, 60, 0.3f, (_, _) => a.Add(new Vector4(0.8f, 1.7f, 0.045f)));
            Strip(v, tris, 8, 0.8f, (_, _) => a.Add(new Vector4(0f, 0f, 0.07f)));
            return Save("Helix", v, a, null, tris);
        }

        // 一條帶子：x = 沿著長度 0..1、y = 左右 ±1、z = 固定值
        static void Strip(List<Vector3> v, List<int> tris, int seg, float z, System.Action<float, float> each)
        {
            int from = v.Count;
            for (int i = 0; i <= seg; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    v.Add(new Vector3(i / (float)seg, s, z));
                    each(i / (float)seg, s);
                }
            for (int i = 0; i < seg; i++)
            {
                int b = from + i * 2;
                tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
        }

        // 四角星：長尖、深凹，每個尖角分成明暗兩面；加一顆橫的細長菱形
        static Mesh StarMesh()
        {
            var v = new List<Vector3>(); var uv = new List<Vector4>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, float kind)
            {
                foreach (var p in new[] { a, b, c }) { tris.Add(v.Count); v.Add(p); uv.Add(new Vector4(kind, 0f, 0f, 0f)); }
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f, reach = i % 2 == 1 ? 1f : 0.72f;
                Vector3 tip = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * reach, left = new Vector3(Mathf.Cos(a + Mathf.PI / 4f), Mathf.Sin(a + Mathf.PI / 4f), 0f) * 0.15f, right = new Vector3(Mathf.Cos(a - Mathf.PI / 4f), Mathf.Sin(a - Mathf.PI / 4f), 0f) * 0.13f;
                Vector3 L(Vector3 p, float light) { p.z = light; return p; }
                Tri(L(Vector3.zero, 1f), L(tip, 0.9f), L(left, 0.9f), 0f);
                Tri(L(Vector3.zero, 0.12f), L(tip, 0f), L(right, 0f), 0f);
            }
            Tri(new Vector3(-1f, 0f, 0f), new Vector3(0f, 1f, 1f), new Vector3(1f, 0f, 0f), 1f);
            Tri(new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, -1f, 1f), 1f);
            return Save("Star", v, uv, null, tris);
        }

        // 火尾：外、中、內三層火舌，兩邊再各飄幾條細的
        static Mesh CometMesh()
        {
            var v = new List<Vector3>(); var a = new List<Vector4>(); var tris = new List<int>();
            void Tongue(int layer, int seg, float phase, float width, float length, float bend)
            {
                int from = v.Count;
                for (int i = 0; i <= seg; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        v.Add(new Vector3(s, i / (float)seg, layer));
                        a.Add(new Vector4(phase + (s > 0 ? 0.5f : 0f), width, length, bend));
                    }
                for (int i = 0; i < seg; i++) { int b = from + i * 2; tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
            }
            Tongue(0, 12, 0.1f, 0.34f, 0.85f, 1.5f);
            Tongue(0, 12, 0.6f, 0.3f, 0.7f, -1.6f);
            Tongue(0, 18, 0f, 1f, 1f, 0f);
            Tongue(1, 16, 0.3f, 0.5f, 0.8f, 0.1f);
            Tongue(2, 14, 0.7f, 0.24f, 0.7f, 0f);
            return Save("Comet", v, a, null, tris);
        }

        // 地上的紅波：貼地的環（前緣亮、往後暗）加上一片片朝外倒的浪尖
        static Mesh FloorMesh()
        {
            var v = new List<Vector3>(); var a = new List<Vector4>(); var tris = new List<int>();
            const int Seg = 96;
            void Add(float angle, float y, float back, float light) { v.Add(new Vector3(Mathf.Sin(angle), y, Mathf.Cos(angle))); a.Add(new Vector4(back, light, 0f, 0f)); }
            for (int i = 0; i < Seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / Seg, a1 = (i + 1) * Mathf.PI * 2f / Seg;
                float B(int k) => -(0.35f + 0.65f * Hash(k % Seg, 1, 90));
                int b = v.Count;
                Add(a0, 0f, 0f, 1f); Add(a1, 0f, 0f, 1f); Add(a0, 0f, B(i) * 0.25f, 0.7f); Add(a1, 0f, B(i + 1) * 0.25f, 0.7f);
                Add(a0, 0f, B(i) * 0.25f, 0.2f); Add(a1, 0f, B(i + 1) * 0.25f, 0.2f); Add(a0, 0f, B(i), 0f); Add(a1, 0f, B(i + 1), 0f);
                tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2, b + 4, b + 5, b + 6, b + 5, b + 7, b + 6 });
                float h = Hash(i, 2, 90);
                if (h < 0.35f || Hash(i / 2, 4, 90) < 0.4f) continue; // 留空隙，看起來是碎浪不是牆
                b = v.Count;
                Add(a0, 0f, 0f, 0.9f); Add(a1, 0f, 0f, 0.6f); Add(Mathf.Lerp(a0, a1, 1.6f * Hash(i, 3, 90) - 0.3f), h * h, 0.18f, 0.35f);
                tris.AddRange(new[] { b, b + 1, b + 2 });
            }
            return Save("Floor", v, a, null, tris);
        }

        // 火屑：兩頭尖的扁碎片
        static Mesh ShardMesh()
        {
            var p = new[] { new Vector3(0f, 0.5f, 0f), new Vector3(0.2f, 0.05f, 0.06f), new Vector3(-0.16f, -0.1f, 0.08f), new Vector3(0.02f, 0f, -0.14f), new Vector3(0.04f, -0.42f, 0f) };
            return Save("Shard", new List<Vector3>(p), null, null, new List<int> { 0, 1, 2, 0, 2, 3, 0, 3, 1, 4, 2, 1, 4, 3, 2, 4, 1, 3 }, false).WithBounds();
        }

        static Mesh WithBounds(this Mesh mesh)
        {
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
