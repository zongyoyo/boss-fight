using System.Collections.Generic;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// OIIA 貓的連招與六個新招（使用者確認的方案）：招式資料、連招規則、階段的連招節奏、毛球的 prefab 與元件的接線。
    /// 資產都只在不存在時建立，之後在資產調；階段與貓掌的節奏在連招規則第一次建立時寫一次。
    /// 第一階段：甩尾橫掃（背後、側面）、頭槌（中距離）、吐毛球（遠距離）、炸毛後跳（拉開距離）；第二階段另外有陀螺連爪、殘影爪。
    /// </summary>
    public static partial class BossBuilder
    {
        const string ComboPath = BossDir + "/OiiaCatCombos.asset";
        const string HairballMesh = SkinFolder + "/Hairball.asset";
        const string DustPath = "Assets/Prefabs/Hazards/Fx_BerserkerDust.prefab";

        /// 新招的資料與連招規則。
        struct MoveSet
        {
            public TailSweepData tail;
            public HeadButtData butt;
            public HairballData hairball;
            public BackHopData hop;
            public SpinClawData spinClaw;
            public AfterimageData after;
            public OiiaCatComboData combos;
        }

        static MoveSet GetMoveSet(Phase1Moves p1, Phase2Moves p2, BossStats stats)
        {
            var m = new MoveSet
            {
                // 甩尾：平常很少當第一招（權重在連招規則），玩家在背後、側面時才優先
                tail = GetOrCreate<TailSweepData>($"{Phase1MoveDir}/TailSweep.asset", d => SetMove(d, "甩尾橫掃", 0f, 4.2f, 6.5f, 0.55f, 1f, 16f, true, true)),
                butt = GetOrCreate<HeadButtData>($"{Phase1MoveDir}/HeadButt.asset", d => SetMove(d, "頭槌", 2.4f, 6f, 5.5f, 0.5f, 1f, 16f, true, true)),
                hairball = GetOrCreate<HairballData>($"{Phase1MoveDir}/Hairball.asset", d => SetMove(d, "吐毛球", 4.5f, Mathf.Infinity, 6f, 0.88f, 0.8f, 15f, true, true)),
                hop = GetOrCreate<BackHopData>($"{Phase1MoveDir}/BackHop.asset", d => SetMove(d, "炸毛後跳", 0f, 3.4f, 7f, 0.16f, 0.1f, 0f, false, false)),
                spinClaw = GetOrCreate<SpinClawData>($"{Phase2MoveDir}/SpinClaw.asset", d => SetMove(d, "陀螺連爪", 0f, 5.5f, 8f, 0.65f, 1.2f, 14f, true, true, 2)),
                after = GetOrCreate<AfterimageData>($"{Phase2MoveDir}/Afterimage.asset", d => SetMove(d, "殘影爪", 2f, 9f, 8f, 0.55f, 1.1f, 16f, true, true, 2)),
            };
            m.combos = AssetDatabase.LoadAssetAtPath<OiiaCatComboData>(ComboPath);
            if (m.combos != null) return m;
            m.combos = GetOrCreate<OiiaCatComboData>(ComboPath, c => InitCombos(c, p1, p2, m));

            // 一輪幾招：第一階段最多 2、第二階段 2–4、狂暴 3–5；只在這裡寫一次
            SetRhythm(stats.phases[0], 1, 2, 0.65f, 0.3f, 0.25f, 0.5f);
            SetRhythm(stats.phases[1], 2, 4, 0.6f, 0.3f, 0.2f, 0.45f);
            SetRhythm(stats.phases[2], 3, 5, 0.65f, 0.2f, 0.15f, 0.35f);
            p1.paw.heldChance = 0.4f;
            p1.paw.heldInterval = 0.95f;
            p2.paw.heldChance = 0.3f;
            p2.paw.heldInterval = 0.9f;
            EditorUtility.SetDirty(p1.paw);
            EditorUtility.SetDirty(p2.paw);
            Debug.Log("[Boss] OIIA 貓的連招規則已建立，階段的連招節奏與貓掌的慢半拍已寫入");
            return m;
        }

        static void SetRhythm(BossPhaseData p, int min, int max, float chance, float slow, float slowMin, float slowMax)
        {
            p.comboMin = min;
            p.comboMax = max;
            p.chainChance = chance;
            p.slowLinkChance = slow;
            p.slowLinkMin = slowMin;
            p.slowLinkMax = slowMax;
            EditorUtility.SetDirty(p);
        }

        // 每招：當第一招的權重、接招時留多少破綻、可以接哪些招（權重）；沒列接招的是破綻大的收尾招
        static void InitCombos(OiiaCatComboData c, Phase1Moves p1, Phase2Moves p2, MoveSet m)
        {
            OiiaCatComboData.Rule R(BossMoveData move, float opener, float link, params (BossMoveData move, float weight)[] follows)
            {
                var rule = new OiiaCatComboData.Rule { move = move, opener = opener, linkRecovery = link, counts = move != m.hop, follows = new OiiaCatComboData.Follow[follows.Length] };
                for (int i = 0; i < follows.Length; i++) rule.follows[i] = new OiiaCatComboData.Follow { move = follows[i].move, weight = follows[i].weight };
                return rule;
            }
            c.rearMove = m.tail;
            c.retreatMove = m.hop;
            c.pools = new[]
            {
                new OiiaCatComboData.Pool { rules = new[]
                {
                    R(p1.paw, 1.2f, 0.3f, (m.hop, 1f), (m.butt, 0.9f), (m.tail, 0.7f), (p1.shockwave, 0.5f)),
                    R(p1.charge, 1f, 0f),
                    R(p1.shockwave, 0.7f, 0.4f, (p1.charge, 1f), (m.butt, 0.9f), (p1.paw, 0.7f), (m.hairball, 0.6f)),
                    R(p1.thunder, 1.6f, 0.15f, (p1.pounce, 1f), (p1.charge, 1f), (m.hairball, 0.6f)),
                    R(p1.pounce, 1f, 0.35f, (p1.paw, 1f), (m.tail, 0.8f), (m.hop, 0.5f)),
                    R(m.tail, 0.35f, 0.3f, (p1.paw, 1f), (m.butt, 0.8f), (p1.pounce, 0.8f), (m.hop, 0.4f)),
                    R(m.butt, 1.1f, 0.3f, (p1.paw, 1.1f), (m.hop, 0.7f), (m.tail, 0.5f)),
                    R(m.hairball, 0.9f, 0.25f, (m.butt, 1f), (p1.pounce, 1f), (p1.charge, 0.8f)),
                    R(m.hop, 0.8f, 0.08f, (p1.pounce, 1f), (m.hairball, 1f), (p1.thunder, 1f), (p1.charge, 0.8f), (m.butt, 0.7f)),
                } },
                new OiiaCatComboData.Pool { rules = new[]
                {
                    R(p2.paw, 1.2f, 0.3f, (m.hop, 0.8f), (m.butt, 0.8f), (m.tail, 0.6f), (m.spinClaw, 0.5f)),
                    R(p2.charge, 1f, 0f),
                    R(p2.shockwave, 0.7f, 0.4f, (m.spinClaw, 1f), (p2.charge, 1f), (m.butt, 0.8f), (m.after, 0.8f)),
                    R(p2.thunder, 1.4f, 0.15f, (m.after, 1.2f), (p2.phantom, 0.8f), (p2.charge, 0.8f), (m.hairball, 0.5f)),
                    R(p2.tornado, 0.8f, 0f),
                    R(p2.phantom, 1f, 0.35f, (p2.paw, 1f), (m.tail, 0.7f), (m.spinClaw, 0.7f)),
                    R(m.tail, 0.35f, 0.25f, (p2.paw, 0.9f), (m.butt, 0.8f), (m.after, 0.7f)),
                    R(m.butt, 0.9f, 0.25f, (p2.paw, 1f), (m.spinClaw, 0.9f), (m.tail, 0.8f), (m.hop, 0.5f)),
                    R(m.hairball, 0.6f, 0.2f, (m.after, 1.1f), (m.butt, 0.9f), (p2.phantom, 0.8f)),
                    R(m.hop, 0.8f, 0.08f, (m.after, 1.1f), (p2.charge, 0.9f), (p2.thunder, 0.9f), (m.hairball, 0.8f), (p2.phantom, 0.8f)),
                    R(m.spinClaw, 1.1f, 0.4f, (p2.paw, 0.9f), (m.butt, 0.8f), (p2.shockwave, 0.6f), (m.hop, 0.5f)),
                    R(m.after, 1.1f, 0.35f, (m.tail, 1f), (p2.paw, 0.8f), (m.spinClaw, 0.8f)),
                } },
            };
        }

        static void AddMoveSet(List<BossMove> moves, Transform movesRoot, Transform root, int hurtLayer, OiiaCatPoser poser, HazardBuilder.Result hazards, BossPhantom phantom, MoveSet m)
        {
            var dust = AssetDatabase.LoadAssetAtPath<TimedFx>(DustPath);
            if (dust == null) Debug.LogWarning($"[Boss] 找不到 {DustPath}（Tools > Berserker Cat > Build Boss 會建立），新招沒有塵土。");
            var sweep = HazardBuilder.BuildSweepFx();
            moves.Add(AddMove<TailSweepMove>(movesRoot, m.tail, root, hurtLayer, true, poser, hazards.telegraph, ("sweepPrefab", sweep), ("dustPrefab", dust)));
            moves.Add(AddMove<HeadButtMove>(movesRoot, m.butt, root, hurtLayer, true, poser, hazards.telegraph, ("impactPrefab", hazards.impactRing), ("dustPrefab", dust)));
            moves.Add(AddMove<HairballMove>(movesRoot, m.hairball, root, hurtLayer, false, poser, hazards.telegraph, ("shotPrefab", BuildHairball(hurtLayer, dust))));
            moves.Add(AddMove<BackHopMove>(movesRoot, m.hop, root, hurtLayer, false, poser, null, ("dustPrefab", dust)));
            moves.Add(AddMove<SpinClawMove>(movesRoot, m.spinClaw, root, hurtLayer, true, poser, hazards.telegraph, ("slashPrefab", sweep), ("dustPrefab", dust)));
            moves.Add(AddMove<AfterimageMove>(movesRoot, m.after, root, hurtLayer, true, poser, hazards.telegraph, ("phantomPrefab", phantom), ("slashPrefab", hazards.clawSlash), ("dustPrefab", dust)));
        }

        static OiiaCatMoveSelector AddSelector(GameObject root, OiiaCatPoser poser, OiiaCatComboData combos)
        {
            var selector = root.AddComponent<OiiaCatMoveSelector>();
            DaoDunDogBuilder.SetReference(selector, "data", combos);
            DaoDunDogBuilder.SetReference(selector, "poser", poser);
            return selector;
        }

        // ---------- 毛球 ----------

        static HairballShot BuildHairball(int hurtLayer, TimedFx dust)
        {
            var go = new GameObject("Hairball");
            var hitbox = HazardBuilder.AddHitbox(go, hurtLayer);
            var ball = DaoDunDogBuilder.Node(go.transform, "Ball", Vector3.zero).gameObject;
            ball.AddComponent<MeshFilter>().sharedMesh = BuildHairballMesh();
            ball.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ArtTools.PaletteMaterial);

            var trailNode = DaoDunDogBuilder.Node(go.transform, "ReturnTrail", Vector3.zero).gameObject;
            var trail = trailNode.AddComponent<TrailRenderer>();
            trail.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxMaterialPath);
            trail.time = 0.22f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 0f));
            trail.startColor = new Color(1f, 0.8f, 0.35f, 0.9f); // 盾反的金色
            trail.endColor = new Color(1f, 0.6f, 0.2f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;

            var shot = go.AddComponent<HairballShot>();
            DaoDunDogBuilder.SetReference(shot, "hitbox", hitbox);
            DaoDunDogBuilder.SetReference(shot, "ball", ball.transform);
            DaoDunDogBuilder.SetReference(shot, "returnTrail", trail);
            DaoDunDogBuilder.SetReference(shot, "burstPrefab", dust);
            ArtTools.SetBossLightLayer(go); // 跟貓吃同一組補光，不然背光時是一團黑
            return HazardBuilder.SavePrefab(go, "Hairball").GetComponent<HairballShot>();
        }

        // 半徑約 1 的低面數毛團：二十面體切一次，每個面自己一個色格，外面翹出幾撮毛
        static Mesh BuildHairballMesh()
        {
            var random = new System.Random(7);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var corners = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var bumps = new Dictionary<Vector3Int, Vector3>();
            Vector3 Bump(Vector3 v) // 同一個頂點推同樣遠，面才接得起來
            {
                v.Normalize();
                var key = Vector3Int.RoundToInt(v * 1000f);
                if (!bumps.TryGetValue(key, out var p)) bumps[key] = p = v * R(0.78f, 1.04f);
                return p;
            }
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            string[] cells = { "cat_fur.l", "leather.l", "cat_fur.m", "thatch.d", "cat_fur.l" };
            void Face(Vector3 a, Vector3 b, Vector3 c, string cell)
            {
                int i = verts.Count;
                verts.AddRange(new[] { a, b, c });
                var uv = ArtTools.PaletteUV(cell);
                uvs.AddRange(new[] { uv, uv, uv });
                tris.AddRange(new[] { i, i + 1, i + 2 });
            }
            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector3 a = corners[faces[f]].normalized, b = corners[faces[f + 1]].normalized, c = corners[faces[f + 2]].normalized;
                Vector3 ab = Bump(a + b), bc = Bump(b + c), ca = Bump(c + a), pa = Bump(a), pb = Bump(b), pc = Bump(c);
                string Cell() => cells[random.Next(cells.Length)];
                Face(pa, ab, ca, Cell());
                Face(ab, pb, bc, Cell());
                Face(ca, bc, pc, Cell());
                Face(ab, bc, ca, Cell());
            }
            for (int i = 0; i < 34; i++) // 翹出來的毛：細細的三角片，兩面都畫
            {
                var n = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized;
                Vector3 side = Vector3.Cross(n, new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f))).normalized;
                Vector3 root = n * 0.8f, tip = n * R(1.02f, 1.3f) + Vector3.Cross(side, n) * R(-0.6f, 0.6f);
                Face(root - side * 0.07f, root + side * 0.07f, tip, i % 4 == 0 ? "beard.m" : i % 2 == 0 ? "cat_fur.l" : "dead_wood.l");
                Face(root + side * 0.07f, root - side * 0.07f, tip, i % 4 == 0 ? "beard.m" : i % 2 == 0 ? "cat_fur.l" : "dead_wood.l");
            }
            DaoDunDogBuilder.EnsureFolder(SkinFolder);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HairballMesh);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Hairball" };
                AssetDatabase.CreateAsset(mesh, HairballMesh);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
