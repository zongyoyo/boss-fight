using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// OIIA 龍捲風的網格（Shaders/CatTornado.shader，頂點格式寫在 shader 開頭）：往上捲的風帶、腳邊的一圈浪、繞著飛的碎石落葉、預兆時吸進來的塵土。
    /// HazardBuilder 建 TornadoVortex 時呼叫，每次覆寫。
    /// </summary>
    static class CatTornadoBuilder
    {
        const string MeshPath = "Assets/Models/Hazards/Meshes/Fx_CatTornado.asset";

        static List<Vector3> verts;
        static List<Vector4> a, b, look;
        static List<int> tris;
        static System.Random random;

        static float R(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

        public static Mesh BuildMesh()
        {
            verts = new List<Vector3>(); a = new List<Vector4>(); b = new List<Vector4>(); look = new List<Vector4>(); tris = new List<int>();
            random = new System.Random(20);

            // 灰黑的寬帶：三條錯開，從腳邊捲到頂；紅色的條紋疊在外面、轉得快一點
            for (int i = 0; i < 3; i++) Ribbon(i * Mathf.PI * 2f / 3f, 0.02f, R(0.94f, 1f), 1.35f, 0.5f, 1f, 1f, 0f, 20);
            for (int i = 0; i < 3; i++) Ribbon((i + 0.45f) * Mathf.PI * 2f / 3f, 0.04f + 0.03f * i, R(0.86f, 0.96f), 1.35f, 0.12f, 1.03f, 1f, 0.5f, 20);
            // 甩出去的短紅線
            for (int i = 0; i < 6; i++)
            {
                float low = Mathf.Lerp(0.08f, 0.8f, i / 5f) + R(-0.03f, 0.03f);
                Ribbon(R(0f, 6.28f), low, low + R(0.08f, 0.18f), R(0.3f, 0.5f), R(0.05f, 0.08f), R(1.1f, 1.18f), R(1.25f, 1.5f), i % 3 == 0 ? 1f : 0.5f, 9);
            }
            Wave(17, 1f, 0.95f, 1.7f, 1.05f);
            Wave(13, 0.84f, 0.62f, 1.5f, 1.25f);
            for (int i = 0; i < 15; i++) Chunk(R(0f, 6.28f), R(1.7f, 2.5f), Mathf.Lerp(0.3f, 4.4f, i / 14f), R(0.09f, 0.2f), R(0.75f, 1.15f), i % 5 == 4);
            for (int i = 0; i < 16; i++) Leaf(R(0f, 6.28f), R(1.8f, 3f), R(0.5f, 4.8f), R(0.11f, 0.17f), R(0.8f, 1.3f));
            for (int i = 0; i < 22; i++) Streak(i * 6.28f / 22f + R(-0.1f, 0.1f), R(0.5f, 0.9f), R(0f, 1f), R(0.05f, 0.11f), R(0.05f, 0.5f));

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Fx_CatTornado" };
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, a);
            mesh.SetUVs(1, b);
            mesh.SetUVs(2, look);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.up * 3f, new Vector3(16f, 8f, 16f)); // 形狀在 shader 裡算
            EditorUtility.SetDirty(mesh);
            verts = null; a = b = look = null; tris = null;
            return mesh;
        }

        static void Tri(Vector3 p, Vector3 q, Vector3 r, Vector4 uv0, Vector4 uv1, Vector4 uv2)
        {
            foreach (var v in new[] { p, q, r }) { tris.Add(verts.Count); verts.Add(v); a.Add(uv0); b.Add(uv1); look.Add(uv2); }
        }

        // 一條風帶：下半片暗、上半片往外翻比較亮，邊緣參差；往上爬的方向跟轉的方向相反，看起來才會一直往上捲
        static void Ribbon(float start, float low, float high, float turns, float half, float radius, float speed, float heat, int seg)
        {
            var uv0 = new Vector4(start, low, high, -turns * Mathf.PI * 2f);
            var uv1 = new Vector4(half, radius, speed, 0f);
            var top = new float[seg + 1]; var bottom = new float[seg + 1]; var mid = new float[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                top[i] = R(0.75f, 1.2f);
                bottom[i] = -R(0.7f, 1.15f);
                mid[i] = R(0.05f, 0.3f);
            }
            float thick = heat > 0f ? 0f : 0.1f;
            for (int i = 0; i < seg; i++)
            {
                float u = i / (float)seg, w = (i + 1f) / seg;
                Vector3 a0 = new Vector3(u, bottom[i], 0f), a1 = new Vector3(w, bottom[i + 1], 0f), m0 = new Vector3(u, mid[i], thick), m1 = new Vector3(w, mid[i + 1], thick), t0 = new Vector3(u, top[i], 0f), t1 = new Vector3(w, top[i + 1], 0f);
                float tone = R(0f, 0.55f);
                Tri(a0, a1, m0, uv0, uv1, new Vector4(0f, tone, heat, R(0f, 1f)));
                Tri(a1, m1, m0, uv0, uv1, new Vector4(0f, tone + R(-0.1f, 0.15f), heat, R(0f, 1f)));
                tone = R(0.5f, 1f);
                Tri(m0, m1, t0, uv0, uv1, new Vector4(0f, tone, heat, R(0f, 1f)));
                Tri(m1, t1, t0, uv0, uv1, new Vector4(0f, tone + R(-0.15f, 0.1f), heat, R(0f, 1f)));
            }
        }

        // 腳邊一圈往旋轉方向倒的浪，尖端是紅的：外緣就是判定的範圍
        static void Wave(int count, float radius, float height, float lean, float speed)
        {
            var uv1 = new Vector4(0f, 0f, speed, 0f);
            float step = Mathf.PI * 2f / count;
            for (int i = 0; i < count; i++)
            {
                float at = i * step, tall = height * R(0.6f, 1f), over = lean * step * R(0.8f, 1.2f);
                Vector3 left = new Vector3(at - step * 0.15f, radius * 0.93f, 0f), right = new Vector3(at + step * 1.15f, radius * 0.93f, 0f), belly = new Vector3(at + step * 0.5f, radius, tall * 0.35f);
                Vector3 shoulder = new Vector3(at + step * 0.35f + over * 0.5f, radius * 0.96f, tall * 0.7f), tip = new Vector3(at + step * 0.5f + over, radius, tall), edge = new Vector3(at + step * 0.2f + over * 0.45f, radius * 0.97f, tall * 0.84f);
                Tri(left, belly, shoulder, default, uv1, new Vector4(1f, R(0.55f, 1f), 0f, 0f));
                Tri(left, right, belly, default, uv1, new Vector4(1f, R(0f, 0.4f), 0f, 0f));
                Tri(right, tip, belly, default, uv1, new Vector4(1f, R(0.1f, 0.5f), 0f, 0f));
                Tri(belly, tip, shoulder, default, uv1, new Vector4(1f, R(0.5f, 0.9f), 0.5f, 0f));
                Tri(shoulder, tip, edge, default, uv1, new Vector4(1f, 1f, 0.8f, 0f));
            }
        }

        static void Chunk(float angle, float radius, float height, float size, float speed, bool hot)
        {
            var uv0 = new Vector4(angle, radius, height, R(0f, 1f));
            var uv1 = new Vector4(0f, 0f, speed, 0f);
            Vector3 up = Vector3.up * size * R(0.8f, 1.2f), down = -Vector3.up * size * R(0.6f, 1f);
            var ring = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float t = (i + R(-0.2f, 0.2f)) * Mathf.PI * 0.5f, r = size * R(0.7f, 1.15f);
                ring[i] = new Vector3(Mathf.Sin(t) * r, R(-0.2f, 0.2f) * size, Mathf.Cos(t) * r);
            }
            for (int i = 0; i < 4; i++)
            {
                Tri(up, ring[i], ring[(i + 1) % 4], uv0, uv1, new Vector4(2f, R(0.4f, 0.9f), hot ? 0.5f : 0f, 0f));
                Tri(down, ring[(i + 1) % 4], ring[i], uv0, uv1, new Vector4(2f, R(0f, 0.4f), 0f, 0f));
            }
        }

        static void Leaf(float angle, float radius, float height, float size, float speed)
        {
            var uv0 = new Vector4(angle, radius, height, R(0f, 1f));
            var uv1 = new Vector4(0f, 0f, speed, 0f);
            Vector3 root = new Vector3(0f, -size, 0f), tip = new Vector3(0f, size, size * 0.3f), left = new Vector3(-size * 0.45f, 0f, 0f), right = new Vector3(size * 0.45f, 0f, 0f);
            float tone = R(0f, 0.5f);
            Tri(root, left, tip, uv0, uv1, new Vector4(2f, tone, 0f, 0f));
            Tri(root, tip, right, uv0, uv1, new Vector4(2f, tone + 0.3f, 0f, 0f));
        }

        static void Streak(float angle, float arc, float phase, float half, float lift)
        {
            const int Seg = 5;
            var uv0 = new Vector4(angle, arc, phase, half);
            var look = new Vector4(3f, R(0.5f, 1f), 0f, R(0f, 1f));
            for (int i = 0; i < Seg; i++)
            {
                Vector3 p0 = new Vector3(i / (float)Seg, -1f, lift), p1 = new Vector3((i + 1f) / Seg, -1f, lift), q0 = new Vector3(p0.x, 1f, lift), q1 = new Vector3(p1.x, 1f, lift);
                Tri(p0, p1, q0, uv0, default, look);
                Tri(p1, q1, q0, uv0, default, look);
            }
        }
    }
}
