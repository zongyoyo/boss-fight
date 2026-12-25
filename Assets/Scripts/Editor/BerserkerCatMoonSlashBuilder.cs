using System.Collections.Generic;
using BossFight.Boss;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 血月刃的刀光與劍氣（Dec 25）：一彎有稜角的血月——外緣一條白熱的刃口（白光 = 可格擋）、從血紅暗到黑的月身（跟血月刃的刀身一樣）、內緣像碎裂的刀背，後面浮著幾片碎片。
    /// 月身用會蓋色的半透明材質（加算疊在白色的地面提示上會洗成粉紅），刃口與紅光用加算。
    /// 揮砍、轉一圈、突刺各一個 TimedFx，尺寸跟鐵刀的刀光一樣，由 BerserkerCatBlade.Fx 在刀覺醒後換上；飛出去的劍氣是 BerserkerCatWaveFx。
    /// 顏色畫在網格的頂點上，招式的顏色照舊乘上去。HazardBuilder.BuildBerserkerFx 會呼叫，網格與 prefab 每次覆寫。
    /// </summary>
    static class BerserkerCatMoonSlashBuilder
    {
        // 招式的顏色大約是 3 倍（HDR），所以這裡的值看起來偏暗
        static readonly Color Edge = new Color(0.72f, 0.5f, 0.46f, 1f);    // 刃口：白熱（加算）
        static readonly Color Glow = new Color(0.4f, 0.014f, 0.006f, 1f);  // 刃口往內透的紅光（加算）
        static readonly Color Hot = new Color(0.13f, 0.003f, 0.002f, 0.96f); // 月身靠刃口的一側（蓋色）
        static readonly Color Deep = new Color(0.007f, 0.0006f, 0.0009f, 0.92f); // 月身靠內緣的一側（蓋色），跟血月刃的黑色刀身一樣
        static readonly Color Crack = new Color(0.55f, 0.02f, 0.01f, 1f);  // 月身上的裂紋（加算）
        static readonly Color None = new Color(0.1f, 0f, 0f, 0f);

        public static void Build(ref HazardBuilder.BerserkerFx result, Material additive, Material alpha)
        {
            var fade = new AnimationCurve(new Keyframe(0f, 1.1f), new Keyframe(0.45f, 0.95f), new Keyframe(1f, 0f));
            var slash = new Shape();
            AddCrescent(slash, 0f, 104f, 1.2f, 0.5f, 0.05f, 6, new System.Random(41), 0f, Vector3.zero);
            result.moonSlash = Fx("Fx_MoonSlash", slash, additive, alpha, 0.32f, new Vector3(0.7f, 1f, 0.7f), new Vector3(1.15f, 1f, 1.15f), fade);
            result.moonRing = Fx("Fx_MoonRing", Ring(0.36f), additive, alpha, 0.4f, new Vector3(0.3f, 1f, 0.3f), Vector3.one, fade);
            result.moonThrust = Fx("Fx_MoonThrust", Thrust(), additive, alpha, 0.28f, new Vector3(1f, 1f, 0.7f), new Vector3(0.45f, 0.45f, 1.12f), fade);
            result.moonDisc = Ring(0.3f).glow.Save("Fx_MoonDisc");

            var wave = new GameObject("Fx_BerserkerWave");
            var iron = Part(wave.transform, "Iron", HazardBuilder.BuildSlashMesh("Fx_BerserkerWave", 80f, 0.75f, 0.3f), additive);
            // 前緣在 z ≈ 0.12（劍氣的判定前緣就在原點），寬 1
            var moon = new Shape();
            AddCrescent(moon, 0f, 100f, 0.52f, 0.3f, 0.04f, 5, new System.Random(7), 0f, Vector3.back * 0.4f);
            var echo = new Shape();
            AddCrescent(echo, 0f, 88f, 0.5f, 0.09f, 0f, 0, new System.Random(3), 0f, Vector3.back * 0.4f);
            var body = Part(wave.transform, "MoonBody", moon.body.Save("Fx_MoonWaveBody"), alpha);
            var glow = Part(wave.transform, "MoonGlow", moon.glow.Save("Fx_MoonWaveGlow"), additive);
            var echoMesh = echo.glow.Save("Fx_MoonWaveEcho");
            var echoes = new Object[] { Part(wave.transform, "Echo_1", echoMesh, additive), Part(wave.transform, "Echo_2", echoMesh, additive) };
            for (int i = 0; i < echoes.Length; i++) ((Renderer)echoes[i]).transform.localScale = Vector3.one * (0.86f - i * 0.16f);
            var fx = wave.AddComponent<BerserkerCatWaveFx>();
            var so = new SerializedObject(fx);
            so.FindProperty("iron").objectReferenceValue = iron;
            SetList(so.FindProperty("moon"), body, glow);
            SetList(so.FindProperty("echoes"), echoes);
            so.ApplyModifiedPropertiesWithoutUndo();
            result.wave = HazardBuilder.SavePrefab(wave, "Fx_BerserkerWave").GetComponent<BerserkerCatWaveFx>();
        }

        static void SetList(SerializedProperty list, params Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // 發光的部分照 HazardBuilder 的一次性特效建，再疊上會蓋色的月身
        static TimedFx Fx(string name, Shape shape, Material additive, Material alpha, float duration, Vector3 from, Vector3 to, AnimationCurve fade)
        {
            var glow = HazardBuilder.BuildFx(name, shape.glow.Save(name), additive, duration, from, to, fade, 0f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(glow.gameObject);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var body = Part(go.transform, "Body", shape.body.Save(name + "Body"), alpha);
            var so = new SerializedObject(go.GetComponent<TimedFx>());
            SetList(so.FindProperty("renderers"), body, go.transform.Find("Visual").GetComponent<Renderer>());
            so.ApplyModifiedPropertiesWithoutUndo();
            return HazardBuilder.SavePrefab(go, name).GetComponent<TimedFx>();
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ---------- 網格 ----------

        class Faces
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> tris = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ab, Color cd)
            {
                int s = verts.Count;
                verts.AddRange(new[] { a, b, c, d });
                colors.AddRange(new[] { ab, ab, cd, cd });
                tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                int s = verts.Count;
                verts.AddRange(new[] { a, b, c });
                colors.AddRange(new[] { ca, cb, cc });
                tris.AddRange(new[] { s, s + 1, s + 2 });
            }

            public Mesh Save(string name) => HazardBuilder.SaveMesh(name, verts, colors, tris);
        }

        // 一個造型分兩張網格：蓋色的月身、加算的刃口與紅光
        class Shape
        {
            public readonly Faces body = new Faces(), glow = new Faces();
        }

        static Vector3 Dir(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // 一彎月牙：外緣是圓弧（半徑 radius、左右各 half 度），厚度往兩端收成尖角；中段鼓起 ridge（傾斜或從側面看也有厚度）；shards 片碎片浮在內緣後面
        static void AddCrescent(Shape s, float heading, float half, float radius, float thickness, float ridge, int shards, System.Random random, float swirl, Vector3 offset)
        {
            const int facets = 14;
            const float edgeShare = 0.11f, glowShare = 0.42f;
            float R(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
            var outer = new Vector3[facets + 1];
            var rim = new Vector3[facets + 1];
            var lit = new Vector3[facets + 1];
            var mid = new Vector3[facets + 1];
            var back = new Vector3[facets + 1];
            for (int i = 0; i <= facets; i++)
            {
                float t = (float)i / facets * 2f - 1f;
                float th = thickness * Mathf.Pow(Mathf.Cos(t * Mathf.PI * 0.5f), 0.75f);
                var d = Dir(heading + t * half);
                float rr = radius * (1f - swirl * (t * 0.5f + 0.5f));
                float chip = i % 2 == 0 ? 1f : R(0.82f, 0.93f); // 內緣一深一淺：碎裂的刀背
                outer[i] = offset + d * rr;
                rim[i] = offset + d * (rr - th * edgeShare);
                lit[i] = offset + d * (rr - th * glowShare);
                mid[i] = offset + d * (rr - th * 0.45f);
                back[i] = offset + d * (rr - th * chip);
            }
            for (int i = 0; i < facets; i++)
            {
                float k = R(0.75f, 1.2f); // 每一面深淺不同：低面數的切面
                float h0 = ridge * Mathf.Sin((float)i / facets * Mathf.PI), h1 = ridge * Mathf.Sin((float)(i + 1) / facets * Mathf.PI);
                s.glow.Quad(outer[i], outer[i + 1], rim[i + 1], rim[i], Edge, Edge);
                s.glow.Quad(rim[i], rim[i + 1], lit[i + 1], lit[i], Shade(Glow, k), None);
                for (int side = -1; side <= 1; side += 2)
                {
                    if (ridge <= 0f && side > 0) break;
                    Vector3 up0 = Vector3.up * (h0 * side), up1 = Vector3.up * (h1 * side);
                    s.body.Quad(rim[i], rim[i + 1], mid[i + 1] + up1, mid[i] + up0, Shade(Hot, k), Shade(Deep, k * 1.6f));
                    s.body.Quad(mid[i] + up0, mid[i + 1] + up1, back[i + 1], back[i], Shade(Deep, k), Shade(Deep, k * 0.8f));
                }
            }
            // 裂紋：從刃口往刀背岔進去的細線，越裡面越細
            for (int i = 3; i < facets - 1 && ridge > 0f; i += 3)
            {
                Vector3 bend = Vector3.Lerp(lit[i], lit[i + 1], R(-0.45f, 0.45f)), tip = Vector3.Lerp(mid[i], back[i], R(0.45f, 0.85f));
                Vector3 w = Vector3.Cross(Vector3.up, (tip - rim[i]).normalized) * (thickness * 0.028f), lift = Vector3.up * (ridge * 1.08f);
                for (int side = -1; side <= 1; side += 2)
                {
                    s.glow.Quad(rim[i] - w * 1.4f, rim[i] + w * 1.4f, bend + lift * side + w, bend + lift * side - w, Crack, Crack);
                    s.glow.Tri(bend + lift * side - w, bend + lift * side + w, tip + lift * (side * 0.5f), Crack, Crack, None);
                }
            }
            for (int i = 0; i < shards; i++)
            {
                float t = shards > 1 ? Mathf.Lerp(-0.62f, 0.62f, (float)i / (shards - 1)) + R(-0.07f, 0.07f) : 0f;
                float th = thickness * Mathf.Pow(Mathf.Cos(t * Mathf.PI * 0.5f), 0.75f);
                var d = Dir(heading + t * half);
                var side = Vector3.Cross(Vector3.up, d);
                Vector3 c = offset + d * (radius - th * R(1.12f, 1.35f)) + Vector3.up * R(-ridge, ridge);
                float size = thickness * R(0.08f, 0.16f), lean = R(-0.6f, 0.6f);
                s.body.Tri(c + d * size + side * (size * lean), c - d * (size * 0.6f) + side * (size * 0.7f), c - d * (size * 0.5f) - side * (size * 0.8f), Hot, Deep, Deep);
            }
        }

        // 轉一圈：三彎月牙首尾相接，往內旋（半徑 1）
        static Shape Ring(float thickness)
        {
            var s = new Shape();
            var random = new System.Random(17);
            for (int i = 0; i < 3; i++) AddCrescent(s, i * 120f, 66f, 1f, thickness, 0.03f, 2, random, 0.16f, Vector3.up * 0.05f);
            return s;
        }

        // 突刺：交叉的兩片長菱形，後段血紅、尖端白熱，套著一彎往前的小月牙（長 1，沿 +Z）
        static Shape Thrust()
        {
            var s = new Shape();
            float[] z = { 0f, 0.35f, 0.74f, 1f }, half = { 0.01f, 0.03f, 0.05f, 0f };
            Color[] c = { None, Shade(Glow, 0.6f), Glow, Edge };
            for (int blade = 0; blade < 2; blade++)
            {
                var side = blade == 0 ? Vector3.right : Vector3.up;
                for (int i = 0; i < z.Length - 1; i++)
                {
                    Vector3 a = Vector3.forward * z[i], b = Vector3.forward * z[i + 1];
                    s.glow.Quad(a - side * half[i], a + side * half[i], b + side * half[i + 1], b - side * half[i + 1], c[i], c[i + 1]);
                }
            }
            AddCrescent(s, 0f, 105f, 0.15f, 0.07f, 0.012f, 0, new System.Random(23), 0f, Vector3.forward * 0.7f);
            return s;
        }
    }
}
