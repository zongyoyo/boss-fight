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
    /// Boss prefab：刀月（BerserkerCatMoon：刀的複本、血月的模型 SM_BloodMoon、天空與爆炸的特效〔BerserkerCatMoonSkyBuilder、BerserkerCatMoonBlastBuilder〕、即時陰影的聚光燈〔只投渲染層 ShadowRenderingLayer〕、蓋住全場的判定）、
    /// 三塊岩板（BerserkerCatSlab：神殿石碑的外觀與碑文、外殼網格的碰撞與只投影子的複本〔渲染層 ShadowRenderingLayer〕、冷藍描邊）、兩點金色貓眼（不在 Model 底下）、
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
                InitFinisherCommon(d, "墜月", BerserkerCatStance.Landed, 2.2f, 0f, 0.8f); // 升月 2.2 秒；傷害倍率是月巡撲擊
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
            var orb = BuildMoonModel(node, out var shell, out var cracks, out var core, out var rings);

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
            var sky = BerserkerCatMoonSkyBuilder.Build(node);
            var blast = BerserkerCatMoonBlastBuilder.Build(node);

            var moon = node.gameObject.AddComponent<BerserkerCatMoon>();
            var so = new SerializedObject(moon);
            so.FindProperty("sword").objectReferenceValue = swordPivot;
            so.FindProperty("orb").objectReferenceValue = orb;
            IntroCutsceneBuilder.SetArray(so.FindProperty("shell"), shell);
            IntroCutsceneBuilder.SetArray(so.FindProperty("cracks"), cracks);
            so.FindProperty("core").objectReferenceValue = core;
            IntroCutsceneBuilder.SetArray(so.FindProperty("rings"), rings);
            so.FindProperty("sky").objectReferenceValue = sky;
            so.FindProperty("blast").objectReferenceValue = blast;
            so.FindProperty("moonLight").objectReferenceValue = light;
            so.FindProperty("strikeHitbox").objectReferenceValue = hitbox;
            so.ApplyModifiedPropertiesWithoutUndo();
            return moon;
        }

        // 血月的模型（Art/Blender/assets/fx/SM_BloodMoon.py，直徑 1、正面朝 +Z）：外殼一片片、三組裂痕、核心、三段符文環，照名稱分給 BerserkerCatMoon。
        // 全部換成 MoonShell 著色器：不吃場景的光與霧（遠處的濃霧會把月亮洗成一片灰），顏色由 BerserkerCatMoon 逐片改
        static Transform BuildMoonModel(Transform parent, out List<Renderer> shell, out List<Renderer> cracks, out Renderer core, out List<Renderer> rings)
        {
            shell = new List<Renderer>();
            cracks = new List<Renderer>();
            rings = new List<Renderer>();
            core = null;
            var model = ArtLibrary.Spawn("SM_BloodMoon", parent);
            if (model == null)
            {
                Debug.LogError("[BerserkerCat] 找不到血月的模型 SM_BloodMoon：先跑 Art/Blender/assets/fx/SM_BloodMoon.py、Unity 匯入，再重建。");
                return DaoDunDogBuilder.Node(parent, "Orb", Vector3.zero);
            }
            model.name = "Orb";
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var palette = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Palette.mat");
            var rock = GetMoonMaterial("BerserkerCat_MoonShell", palette != null ? palette.mainTexture : null, 0.85f, CullMode.Back);
            var glow = GetMoonMaterial("BerserkerCat_MoonGlow", null, 0f, CullMode.Off);
            var parts = new List<Renderer>(model.GetComponentsInChildren<Renderer>(true));
            parts.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var r in parts)
            {
                bool isShell = r.name.StartsWith("Moon_Shell");
                if (isShell) shell.Add(r);
                else if (r.name.StartsWith("Moon_Crack")) cracks.Add(r);
                else if (r.name.StartsWith("Moon_Ring")) rings.Add(r);
                else if (r.name.StartsWith("Moon_Core")) core = r;
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = isShell ? rock : glow;
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if (shell.Count == 0 || cracks.Count != 3 || rings.Count != 3 || core == null)
                Debug.LogError($"[BerserkerCat] 血月的部件不對：外殼 {shell.Count}、裂痕 {cracks.Count}（要 3）、符文環 {rings.Count}（要 3）、核心 {(core != null ? 1 : 0)}。");
            return model.transform;
        }

        // 每次照這裡的值寫回（純視覺）
        static Material GetMoonMaterial(string name, Texture texture, float shade, CullMode cull)
        {
            string path = $"Assets/Models/BerserkerCat/Materials/{name}.mat";
            var shader = Shader.Find("BossFight/MoonShell");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Shade", shade);
            mat.SetFloat("_Cull", (float)cull);
            mat.SetColor("_RimColor", new Color(0.55f, 0.03f, 0.02f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // 黑暗中的兩點金色貓眼：在 Boss 根物件底下（不在 Model 底下，藏起模型時照樣看得到），招式每幀擺到頭上
        static Transform[] BuildEyes(Transform root)
        {
            var node = DaoDunDogBuilder.Node(root, "FinisherEyes", Vector3.zero);
            var mat = GetMoonMaterial("BerserkerCat_FinisherEye", null, 0f, CullMode.Back); // 不吃光、不吃霧：在黑暗裡從遠處也看得到
            mat.SetColor("_BaseColor", new Color(5f, 0.05f, 0.03f)); // 綠、藍再高就會變橘
            var eyes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = i == 0 ? "EyeL" : "EyeR";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(node, false);
                go.transform.localScale = new Vector3(0.34f, 0.15f, 0.12f);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                var trail = go.AddComponent<TrailRenderer>(); // 繞著玩家走時拖一小段紅光
                trail.sharedMaterial = mat;
                trail.time = 0.28f;
                trail.widthMultiplier = 0.11f;
                trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                trail.minVertexDistance = 0.08f;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                go.SetActive(false);
                eyes[i] = go.transform;
            }
            return eyes;
        }

        static BerserkerCatSlab BuildSlab(Transform root, int index, HazardBuilder.BerserkerFx fx)
        {
            var node = DaoDunDogBuilder.Node(root, $"Slab{index + 1}", Vector3.zero);
            var model = LoadStele(index);
            var visual = DaoDunDogBuilder.Node(node, "Visual", Vector3.zero);
            // 外觀不投影子（畫面上的影子由影子網格投，跟判定一致）
            Transform Part(string name, Transform parent, Mesh mesh, Material[] mats, ShadowCastingMode shadows)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows;
                return go.transform;
            }
            var glyphMat = GetMoonMaterial("BerserkerCat_SteleGlyph", null, 0f, CullMode.Back);
            Part("Stone", visual, model.stone, model.stoneMaterials, ShadowCastingMode.Off);
            var glyphs = new List<Renderer>();
            if (model.glow != null) glyphs.Add(Part("Glyphs", visual, model.glow, new[] { glyphMat }, ShadowCastingMode.Off).GetComponent<Renderer>());

            // 影子網格：簡化的外殼，只在刀月燈的渲染層
            var proxy = Part("ShadowProxy", node, model.hull, model.stoneMaterials, ShadowCastingMode.ShadowsOnly);
            var proxyRenderer = proxy.GetComponent<Renderer>();
            proxyRenderer.renderingLayerMask = (1u << ShadowRenderingLayer) | 1u;
            proxyRenderer.receiveShadows = false;

            // 實心碰撞與影子判定：同一個外殼（不是凸包，判定跟影子一致）
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(node, false);
            bodyGo.layer = 2; // Ignore Raycast：擋人、不擋鏡頭
            var body = bodyGo.AddComponent<MeshCollider>();
            body.sharedMesh = model.hull;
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

            // 石碑背後（遠離爆炸那一面）的冷藍小燈：躲的人看得到自己
            var beaconGo = new GameObject("BeaconLight");
            beaconGo.transform.SetParent(node, false);
            beaconGo.transform.localPosition = new Vector3(0f, 1.7f, -2.2f);
            var beacon = beaconGo.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = new Color(0.4f, 0.75f, 1f);
            beacon.range = 6.5f;
            beacon.intensity = 0f;
            beacon.shadows = LightShadows.None;
            beacon.enabled = false;

            // 炸碎用的碎石（平常關著）與火花
            var debrisRoot = DaoDunDogBuilder.Node(node, "Debris", Vector3.zero);
            var debris = new List<Transform>();
            for (int k = 0; k < DebrisPerSlab; k++)
            {
                var chunk = new GameObject($"Chunk{k + 1}");
                chunk.transform.SetParent(debrisRoot, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = model.chunks[k % model.chunks.Length];
                var r = chunk.AddComponent<MeshRenderer>();
                r.sharedMaterials = model.stoneMaterials;
                r.shadowCastingMode = ShadowCastingMode.Off;
                chunk.SetActive(false);
                debris.Add(chunk.transform);
            }
            var sparks = BuildBlastSparks(node, fx);

            var slab = node.gameObject.AddComponent<BerserkerCatSlab>();
            var so = new SerializedObject(slab);
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("body").objectReferenceValue = body;
            IntroCutsceneBuilder.SetArray(so.FindProperty("glyphs"), glyphs);
            so.FindProperty("shadowProxy").objectReferenceValue = proxy;
            so.FindProperty("beaconLight").objectReferenceValue = beacon;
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

        struct Stele
        {
            public Mesh stone, glow, hull;
            public Material[] stoneMaterials;
            public Mesh[] chunks;
        }

        // 三塊神殿石碑（Art/Blender/assets/env/SM_MoonStele.py，實際大小 SteleSize）：石頭、發光的碑文、外殼（碰撞、影子判定、投影子）換算成單位網格
        // （腳底 y = 0、頂 y = 1、水平 ±0.5），BerserkerCatSlab 再照寬、高、厚縮放。碎塊在 A 的檔案裡，三塊共用。
        static readonly Vector3 SteleSize = new Vector3(2.7f, 2.5f, 0.9f);

        static Stele LoadStele(int index)
        {
            string letter = ((char)('A' + index)).ToString();
            string id = $"SM_MoonStele_{letter}";
            var stele = new Stele
            {
                stone = UnitMesh(id, id, $"Stele{letter}_Stone", out var mats),
                glow = UnitMesh(id, $"{id}_Glow", $"Stele{letter}_Glow", out _),
                hull = UnitMesh(id, $"{id}_Hull", $"Stele{letter}_Hull", out _),
                stoneMaterials = mats,
                chunks = new Mesh[3],
            };
            for (int i = 0; i < 3; i++) stele.chunks[i] = PartMesh("SM_MoonStele_A", $"Chunk_{i + 1}", out _, out _);
            return stele;
        }

        static Mesh PartMesh(string id, string part, out Material[] materials, out Matrix4x4 toModel)
        {
            materials = new Material[0];
            toModel = Matrix4x4.identity;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Models/Env/{id}.fbx");
            if (asset != null)
            {
                foreach (var filter in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.name != part) continue;
                    materials = filter.GetComponent<Renderer>().sharedMaterials;
                    toModel = asset.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    return filter.sharedMesh;
                }
            }
            Debug.LogError($"[BerserkerCat] 找不到石碑的部件 {id}/{part}：先跑 Art/Blender/assets/env/SM_MoonStele.py、Unity 匯入，再重建。");
            return null;
        }

        // 複製成單位網格，存成 Models/BerserkerCat/Meshes/{assetName}.asset（每次覆寫內容、GUID 不變）
        static Mesh UnitMesh(string id, string part, string assetName, out Material[] materials)
        {
            var source = PartMesh(id, part, out materials, out var toModel);
            if (source == null) return null;
            var mesh = GetMeshAsset($"Assets/Models/BerserkerCat/Meshes/{assetName}.asset", assetName);
            var verts = source.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = toModel.MultiplyPoint3x4(verts[i]);
                verts[i] = new Vector3(p.x / SteleSize.x, p.y / SteleSize.y, p.z / SteleSize.z);
            }
            mesh.indexFormat = source.indexFormat;
            mesh.vertices = verts;
            mesh.uv = source.uv;
            mesh.subMeshCount = source.subMeshCount;
            for (int s = 0; s < source.subMeshCount; s++) mesh.SetTriangles(source.GetTriangles(s), s);
            mesh.RecalculateNormals(); // 頂點本來就照切面分開，算出來還是平面著色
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
