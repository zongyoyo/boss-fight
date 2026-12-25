using System.Collections.Generic;
using BossFight.Battle;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的終結技「墜月」（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：BerserkerCatBuilder 的一部分（Build Boss／Build Arena 會跑）。
    /// 資產（只在不存在時建立）：`Moves/Finisher/Return.asset`（歸位：怒吼的另一份資料，先後躍到場地中央）、`Moves/Finisher/Moonfall.asset`（墜月的全部數值）。
    /// Boss prefab：刀月（BerserkerCatMoon：刀的複本、血紅的月、光暈、即時陰影的聚光燈〔只投渲染層 ShadowRenderingLayer〕、蓋住全場的判定）、
    /// 三塊岩板（BerserkerCatSlab：外觀、碰撞、只投影子的方塊〔渲染層 ShadowRenderingLayer〕、冷藍描邊）、兩點金色貓眼（不在 Model 底下）、
    /// 招式（歸位用 BerserkerCatRoarMove、墜月用 BerserkerCatMoonfallMove）與 Boss 根物件的 BerserkerCatFinisher（三裂用平常的跳斬）。
    /// 場景：BerserkerCatFinisherStage（Cutscene 層：場地轉暗、紅光，接場景的主光），接到 BattleManager 的 finisher。
    /// 外觀尺寸、顏色都是純視覺參數；玩法數值在 Moonfall.asset。
    /// </summary>
    public static partial class BerserkerCatBuilder
    {
        const string FinisherDir = AssetDir + "/Moves/Finisher";
        const string FinisherStageName = "BerserkerCatFinisherStage";
        /// <summary>刀月的燈只投這個渲染層的影子（Tags and Layers 的 Rendering Layers「Light Layer 5」）：岩板的影子方塊。</summary>
        const int ShadowRenderingLayer = 5;
        const int SlabCount = 3;

        struct FinisherParts
        {
            public BerserkerCatMoon moon;
            public Transform[] eyes;
            public BerserkerCatSlab[] slabs;
        }

        // 墜月的兩份資料（只在不存在時建立），加在招式清單最後
        static void AddFinisherData(List<BerserkerCatMoveData> list)
        {
            list.Add(GetOrCreate<BerserkerCatRoarData>($"{FinisherDir}/Return.asset", d =>
            {
                InitFinisherCommon(d, "墜月・歸位", BerserkerCatStance.Overhead, 0.5f, 0.1f, 0f);
                d.riseTime = 0.25f;
                d.roarTime = 0.4f;
                d.pushHitTime = 0.1f;
                d.pushRadius = 3.6f;    // 同怒吼 4 身位
                d.hitHeight = 3f;
                d.reaction = HitReaction.Heavy;
                d.leapToCenter = true;
                d.leapTime = 0.5f;      // 後躍 0.5 + 甩頭 0.25 + 停頓 0.25 + 咆哮 0.4 + 0.1 = 企劃書的歸位 1.5 秒
                d.leapHeight = 1.5f;
            }));
            list.Add(GetOrCreate<BerserkerCatMoonfallData>($"{FinisherDir}/Moonfall.asset", d =>
            {
                InitFinisherCommon(d, "墜月", BerserkerCatStance.Landed, 2f, 0f, 0.8f); // 升月 2 秒；傷害倍率是月巡撲擊
            }));
        }

        static void InitFinisherCommon(BerserkerCatMoveData d, string label, BerserkerCatStance end, float telegraph, float recovery, float multiplier)
        {
            d.displayName = GameTextEditor.BossName(d, label);
            d.phase = 2;
            d.minDistance = 0f;
            d.maxDistance = Mathf.Infinity;
            d.cooldown = 0f;
            d.weight = 0f;          // 不在權重表裡：只有 BerserkerCatFinisher 會出
            d.damage = 0f;
            d.canBlock = false;
            d.canParry = false;
            d.telegraphTime = telegraph;
            d.recoveryTime = recovery;
            d.startStances = new BerserkerCatStance[0];
            d.endStance = end;
            d.countsTowardCombo = false;
            d.phaseScaling = false;
            d.damageMultiplier = multiplier;
            d.blockImbalance = 0f;
        }

        // ---------- Boss prefab 上的物件 ----------

        static FinisherParts BuildFinisherParts(Transform root, BerserkerCatPoser poser, int hurtLayer, HazardBuilder.BerserkerFx fx)
        {
            var parts = new FinisherParts
            {
                moon = BuildMoon(root, poser, hurtLayer, fx),
                eyes = BuildEyes(root),
                slabs = new BerserkerCatSlab[SlabCount],
            };
            for (int i = 0; i < SlabCount; i++) parts.slabs[i] = BuildSlab(root, i, fx);
            return parts;
        }

        static BerserkerCatMoon BuildMoon(Transform root, BerserkerCatPoser poser, int hurtLayer, HazardBuilder.BerserkerFx fx)
        {
            var node = DaoDunDogBuilder.Node(root, "Moon", Vector3.zero);
            var swordPivot = DaoDunDogBuilder.Node(node, "Sword", Vector3.zero);
            if (poser.swordModel != null)
            {
                var blade = Object.Instantiate(poser.swordModel, swordPivot, false);
                blade.name = "Blade";
                // 刀柄在軸心：刀身往上，繞 Z 轉（刀月的「月」由刀轉出來）
                blade.transform.localPosition = new Vector3(0f, -1.2f, 0f);
                blade.transform.localRotation = Quaternion.identity;
                blade.SetActive(true);
                var look = new SerializedObject(blade.GetComponent<BerserkerCatBlade>()); // 墜月只在第二階段出現：一開始就是血月刃
                look.FindProperty("awakened").boolValue = true;
                look.ApplyModifiedPropertiesWithoutUndo();
                foreach (var r in blade.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Transform Ball(string name, Material mat)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(node, false);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                return go.transform;
            }
            var orb = Ball("Orb", GetMat("BerserkerCat_Moon", new Color(0.45f, 0.02f, 0.02f), 0.2f, new Color(5f, 0.35f, 0.25f)));
            var halo = fx.additive != null ? Ball("Halo", fx.additive) : null;

            var lightGo = new GameObject("MoonLight");
            lightGo.transform.SetParent(node, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.22f, 0.16f);
            light.intensity = 0f;
            light.range = 60f;
            light.spotAngle = 90f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            light.shadowBias = 0.03f;
            light.shadowNormalBias = 0.3f;
            light.enabled = false;
            var ad = light.GetUniversalAdditionalLightData();
            ad.customShadowLayers = true;
            ad.shadowRenderingLayers = 1u << ShadowRenderingLayer;
            var adso = new SerializedObject(ad); // 陰影解析度用高階（屬性是唯讀的，改序列化欄位）
            var tier = adso.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (tier != null)
            {
                tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
                adso.ApplyModifiedPropertiesWithoutUndo();
            }

            var hitNode = DaoDunDogBuilder.Node(node, "StrikeHitbox", Vector3.zero);
            var hitbox = HazardBuilder.AddHitbox(hitNode.gameObject, hurtLayer);
            DaoDunDogBuilder.SetReference(hitbox, "attacker", root);
            var wind = BuildMoonWind(node, fx);

            var moon = node.gameObject.AddComponent<BerserkerCatMoon>();
            var so = new SerializedObject(moon);
            so.FindProperty("sword").objectReferenceValue = swordPivot;
            so.FindProperty("orb").objectReferenceValue = orb;
            so.FindProperty("halo").objectReferenceValue = halo;
            so.FindProperty("moonLight").objectReferenceValue = light;
            so.FindProperty("strikeHitbox").objectReferenceValue = hitbox;
            so.FindProperty("wind").objectReferenceValue = wind;
            so.ApplyModifiedPropertiesWithoutUndo();
            return moon;
        }

        // 月亮膨脹時往球心吹的紅、白、黑三色風（細長的粒子；球殼半徑、壽命、初速由 BerserkerCatMoon 照月亮大小設定）
        static ParticleSystem BuildMoonWind(Transform parent, HazardBuilder.BerserkerFx fx)
        {
            var go = new GameObject("Wind");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = 0.5f;
            main.startSpeed = -14f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            var colors = new Gradient { mode = GradientMode.Fixed };
            colors.SetKeys(new[]
            {
                new GradientColorKey(new Color(3.5f, 0.12f, 0.08f), 0.4f),
                new GradientColorKey(new Color(3f, 3f, 3f), 0.7f),
                new GradientColorKey(new Color(0.02f, 0.01f, 0.01f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            main.maxParticles = 1500;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 4f;
            shape.radiusThickness = 0f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0.9f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 2f;
            renderer.sharedMaterial = fx.alpha != null ? fx.alpha : fx.additive;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        // 黑暗中的兩點金色貓眼：在 Boss 根物件底下（不在 Model 底下，藏起模型時照樣看得到），招式每幀擺到頭上
        static Transform[] BuildEyes(Transform root)
        {
            var node = DaoDunDogBuilder.Node(root, "FinisherEyes", Vector3.zero);
            var mat = GetMat("BerserkerCat_EyeGlow", new Color(1f, 0.12f, 0.08f), 0.5f, new Color(9f, 0.5f, 0.3f));
            var eyes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = i == 0 ? "EyeL" : "EyeR";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(node, false);
                go.transform.localScale = new Vector3(0.13f, 0.07f, 0.06f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                eyes[i] = go.transform;
            }
            return eyes;
        }

        static BerserkerCatSlab BuildSlab(Transform root, int index, HazardBuilder.BerserkerFx fx)
        {
            var node = DaoDunDogBuilder.Node(root, $"Slab{index + 1}", Vector3.zero);
            var rock = BuildSlabRockMesh(index);
            var mat = GetMat("BerserkerCat_Slab", new Color(0.3f, 0.27f, 0.25f), 0.1f);

            Transform Rock(string name, ShadowCastingMode shadows)
            {
                var go = new GameObject(name);
                go.transform.SetParent(node, false);
                go.AddComponent<MeshFilter>().sharedMesh = rock;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadows;
                return go.transform;
            }
            // 外觀不投影子（畫面上的影子由影子網格投，跟判定一致）；影子網格只在刀月燈的渲染層
            var visual = Rock("Visual", ShadowCastingMode.Off);
            var proxy = Rock("ShadowProxy", ShadowCastingMode.ShadowsOnly);
            var proxyRenderer = proxy.GetComponent<Renderer>();
            proxyRenderer.renderingLayerMask = (1u << ShadowRenderingLayer) | 1u;
            proxyRenderer.receiveShadows = false;

            // 實心碰撞與影子判定：同一個網格（不是凸包，判定跟外觀、影子一致）
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(node, false);
            var body = bodyGo.AddComponent<MeshCollider>();
            body.sharedMesh = rock;
            body.convex = false;
            body.enabled = false;

            var lineGo = new GameObject("Outline");
            lineGo.transform.SetParent(node, false);
            var line = lineGo.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = false;
            line.widthMultiplier = 0.08f;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.TransformZ;
            lineGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 平貼在地上
            line.sharedMaterial = fx.additive;
            var blue = new Color(0.45f, 0.75f, 2.2f, 1f);
            line.startColor = line.endColor = blue;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;

            // 炸碎用的碎石（平常關著）與火花
            var debrisRoot = DaoDunDogBuilder.Node(node, "Debris", Vector3.zero);
            var debris = new List<Transform>();
            for (int k = 0; k < DebrisPerSlab; k++)
            {
                var chunk = new GameObject($"Chunk{k + 1}");
                chunk.transform.SetParent(debrisRoot, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = BuildChunkMesh(k % ChunkMeshCount);
                var r = chunk.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                chunk.SetActive(false);
                debris.Add(chunk.transform);
            }
            var sparks = BuildBlastSparks(node, fx);

            var slab = node.gameObject.AddComponent<BerserkerCatSlab>();
            var so = new SerializedObject(slab);
            so.FindProperty("visual").objectReferenceValue = visual.GetComponent<MeshFilter>();
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("shadowProxy").objectReferenceValue = proxy;
            so.FindProperty("outline").objectReferenceValue = line;
            so.FindProperty("dustPrefab").objectReferenceValue = fx.dust;
            so.FindProperty("glowPrefab").objectReferenceValue = fx.crackGlow;
            IntroCutsceneBuilder.SetArray(so.FindProperty("debris"), debris);
            so.FindProperty("blastPrefab").objectReferenceValue = fx.blast;
            so.FindProperty("sparks").objectReferenceValue = sparks;
            so.ApplyModifiedPropertiesWithoutUndo();
            return slab;
        }

        const int DebrisPerSlab = 16;
        const int ChunkMeshCount = 3;

        // 炸碎時噴一次的火花（往外的細長亮點，受重力落下）
        static ParticleSystem BuildBlastSparks(Transform parent, HazardBuilder.BerserkerFx fx)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(4f, 1.6f, 0.4f), new Color(3f, 0.6f, 0.15f));
            main.gravityModifier = 1.1f;
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 1.5f;
            var ember = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/BerserkerCatArena/Materials/Ember.mat");
            renderer.sharedMaterial = ember != null ? ember : fx.additive;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        /// <summary>
        /// 碎石的網格：約 1 m 的不規則小岩塊（兩圈 5 邊形加上下兩個尖，隨機起伏，平面著色），存成 Models/BerserkerCat/Meshes/SlabChunk{n}.asset（每次覆寫內容）。
        /// </summary>
        static Mesh BuildChunkMesh(int index)
        {
            var mesh = GetMeshAsset($"Assets/Models/BerserkerCat/Meshes/SlabChunk{index + 1}.asset", $"SlabChunk{index + 1}");
            var rng = new System.Random(5531 + index * 17);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            const int sides = 5;
            var lo = new Vector3[sides];
            var hi = new Vector3[sides];
            for (int j = 0; j < sides; j++)
            {
                float a = (j + R(-0.25f, 0.25f)) * Mathf.PI * 2f / sides;
                lo[j] = new Vector3(Mathf.Cos(a) * R(0.38f, 0.52f), R(-0.22f, -0.1f), Mathf.Sin(a) * R(0.38f, 0.52f));
                float b = a + Mathf.PI / sides;
                hi[j] = new Vector3(Mathf.Cos(b) * R(0.28f, 0.45f), R(0.08f, 0.22f), Mathf.Sin(b) * R(0.28f, 0.45f));
            }
            var topPeak = new Vector3(R(-0.1f, 0.1f), R(0.38f, 0.5f), R(-0.1f, 0.1f));
            var bottomPeak = new Vector3(R(-0.1f, 0.1f), R(-0.45f, -0.35f), R(-0.1f, 0.1f));
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f) < 0f) (b, c) = (c, b);
                int k = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                tris.Add(k);
                tris.Add(k + 1);
                tris.Add(k + 2);
            }
            for (int j = 0; j < sides; j++)
            {
                int n = (j + 1) % sides;
                Tri(lo[j], hi[j], lo[n]);
                Tri(hi[j], hi[n], lo[n]);
                Tri(hi[j], topPeak, hi[n]);
                Tri(lo[j], lo[n], bottomPeak);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// 岩板的不規則岩石網格（試玩回饋 2）：腳底在 y = 0、頂在 y = 1、水平收在 ±0.5 的單位網格（BerserkerCatSlab 照寬、高、厚縮放），
        /// 一圈圈不規則的多邊形往上收、頂端參差加一個尖，低面數平面著色。每塊一個種子，存成 Models/BerserkerCat/Meshes/SlabRock{n}.asset（每次覆寫內容、GUID 不變）。
        /// 網格封閉、法線朝外（MeshCollider 的 Raycast 只打正面）。全是視覺參數。
        /// </summary>
        static Mesh BuildSlabRockMesh(int index)
        {
            var mesh = GetMeshAsset($"Assets/Models/BerserkerCat/Meshes/SlabRock{index + 1}.asset", $"SlabRock{index + 1}");
            var rng = new System.Random(9173 + index * 31);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            const int sides = 10;
            float[] ringY = { 0f, 0.14f, 0.38f, 0.62f, 0.82f };
            float[] taper = { 1f, 0.97f, 0.88f, 0.74f, 0.56f };
            float leanX = R(-0.07f, 0.07f), leanZ = R(-0.05f, 0.05f);
            var angle = new float[sides];
            var column = new float[sides];
            for (int j = 0; j < sides; j++)
            {
                angle[j] = (j + R(-0.3f, 0.3f)) * Mathf.PI * 2f / sides;
                column[j] = R(0.86f, 1f);
            }
            var rings = new List<Vector3[]>();
            for (int i = 0; i < ringY.Length; i++)
            {
                var ring = new Vector3[sides];
                for (int j = 0; j < sides; j++)
                {
                    float r = 0.5f * taper[i] * column[j] * (i == 0 ? 1f : R(0.94f, 1f));
                    ring[j] = new Vector3(Mathf.Cos(angle[j]) * r + leanX * ringY[i], ringY[i], Mathf.Sin(angle[j]) * r + leanZ * ringY[i]);
                }
                rings.Add(ring);
            }
            // 頂端：參差的一圈加一個尖
            var top = new Vector3[sides];
            for (int j = 0; j < sides; j++)
            {
                float y = R(0.86f, 0.96f);
                float r = 0.5f * 0.34f * column[j] * R(0.85f, 1f);
                top[j] = new Vector3(Mathf.Cos(angle[j]) * r + leanX * y, y, Mathf.Sin(angle[j]) * r + leanZ * y);
            }
            rings.Add(top);
            var apex = new Vector3(leanX + R(-0.06f, 0.06f), 1f, leanZ + R(-0.03f, 0.03f));
            var bottom = Vector3.zero;

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var inside = new Vector3(leanX * 0.35f, 0.35f, leanZ * 0.35f);
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
                int k = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                tris.Add(k);
                tris.Add(k + 1);
                tris.Add(k + 2);
            }
            for (int i = 0; i + 1 < rings.Count; i++)
            {
                var lo = rings[i];
                var hi = rings[i + 1];
                for (int j = 0; j < sides; j++)
                {
                    int n = (j + 1) % sides;
                    Tri(lo[j], hi[j], hi[n]);
                    Tri(lo[j], hi[n], lo[n]);
                }
            }
            for (int j = 0; j < sides; j++)
            {
                int n = (j + 1) % sides;
                Tri(top[j], apex, top[n]);
                Tri(rings[0][j], rings[0][n], bottom);
            }
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void WireMoonfallMove(SerializedObject so, GameObject go, Transform attacker, int hurtLayer, MoveParts parts)
        {
            var hitNode = DaoDunDogBuilder.Node(go.transform, "PounceHitbox", Vector3.zero);
            var hitbox = HazardBuilder.AddHitbox(hitNode.gameObject, hurtLayer);
            DaoDunDogBuilder.SetReference(hitbox, "attacker", attacker);
            so.FindProperty("moon").objectReferenceValue = parts.finisher.moon;
            so.FindProperty("pounceHitbox").objectReferenceValue = hitbox;
            so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
            so.FindProperty("afterimage").objectReferenceValue = parts.afterimage;
            IntroCutsceneBuilder.SetArray(so.FindProperty("eyes"), new List<Transform>(parts.finisher.eyes));
            so.FindProperty("blastPrefab").objectReferenceValue = parts.fx.blast;
            so.FindProperty("ringPrefab").objectReferenceValue = parts.fx.roar;
            so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
        }

        // Boss 根物件的 BerserkerCatFinisher：歸位、三裂（平常的跳斬）、墜月與三塊岩板
        static void AddFinisher(GameObject root, List<BossMove> moves, FinisherParts parts)
        {
            BossMove Find<T>(System.Func<BossMove, bool> extra = null) where T : BossMove
            {
                foreach (var m in moves) if (m is T && (extra == null || extra(m))) return m;
                return null;
            }
            var ret = Find<BerserkerCatRoarMove>(m => m.Data is BerserkerCatRoarData r && r.leapToCenter);
            var crack = Find<BerserkerCatJumpSlashMove>();
            var moonfall = Find<BerserkerCatMoonfallMove>();
            if (ret == null || crack == null || moonfall == null)
            {
                Debug.LogError("[BerserkerCat] 墜月需要歸位（leapToCenter 的怒吼資料）、跳斬與墜月招式，沒有接上 BerserkerCatFinisher。");
                return;
            }
            var finisher = root.AddComponent<BerserkerCatFinisher>();
            var so = new SerializedObject(finisher);
            so.FindProperty("returnMove").objectReferenceValue = ret;
            so.FindProperty("crackMove").objectReferenceValue = crack;
            so.FindProperty("moonfallMove").objectReferenceValue = moonfall;
            IntroCutsceneBuilder.SetArray(so.FindProperty("slabs"), new List<BerserkerCatSlab>(parts.slabs));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- 場景 ----------

        // 場地轉暗與紅光（Cutscene 層），接場景的主光；BattleManager 接 finisher
        static void WireFinisherScene(BattleManager battle, BossController boss)
        {
            var old = GameObject.Find(FinisherStageName);
            if (old != null) Object.DestroyImmediate(old);
            var finisher = boss.GetComponent<BerserkerCatFinisher>();
            if (finisher == null) return;
            DaoDunDogBuilder.SetReference(battle, "finisher", finisher);

            var sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { sun = l; break; }
                }
            }
            if (sun == null) Debug.LogWarning("[BerserkerCat] 找不到場景的主光，墜月轉暗時主光不會變暗。");
            var stage = new GameObject(FinisherStageName).AddComponent<BerserkerCatFinisherStage>();
            DaoDunDogBuilder.SetReference(stage, "finisher", finisher);
            DaoDunDogBuilder.SetReference(stage, "sun", sun);
        }
    }
}
