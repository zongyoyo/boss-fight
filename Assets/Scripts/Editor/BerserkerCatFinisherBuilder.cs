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
            d.displayName = label;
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

            var moon = node.gameObject.AddComponent<BerserkerCatMoon>();
            var so = new SerializedObject(moon);
            so.FindProperty("sword").objectReferenceValue = swordPivot;
            so.FindProperty("orb").objectReferenceValue = orb;
            so.FindProperty("halo").objectReferenceValue = halo;
            so.FindProperty("moonLight").objectReferenceValue = light;
            so.FindProperty("strikeHitbox").objectReferenceValue = hitbox;
            so.ApplyModifiedPropertiesWithoutUndo();
            return moon;
        }

        // 黑暗中的兩點金色貓眼：在 Boss 根物件底下（不在 Model 底下，藏起模型時照樣看得到），招式每幀擺到頭上
        static Transform[] BuildEyes(Transform root)
        {
            var node = DaoDunDogBuilder.Node(root, "FinisherEyes", Vector3.zero);
            var mat = GetMat("BerserkerCat_EyeGlow", new Color(1f, 0.85f, 0.25f), 0.5f, new Color(8f, 5.5f, 1.2f));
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
            var body = node.gameObject.AddComponent<BoxCollider>();
            body.enabled = false;

            Transform Cube(string name, Material mat, ShadowCastingMode shadows)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(node, false);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadows;
                return go.transform;
            }
            // 外觀不投影子（畫面上的影子由影子方塊投，跟判定一致）；影子方塊只在刀月燈的渲染層
            var visual = Cube("Visual", GetMat("BerserkerCat_Slab", new Color(0.3f, 0.27f, 0.25f), 0.1f), ShadowCastingMode.Off);
            var proxy = Cube("ShadowProxy", GetMat("BerserkerCat_Slab", new Color(0.3f, 0.27f, 0.25f), 0.1f), ShadowCastingMode.ShadowsOnly);
            var proxyRenderer = proxy.GetComponent<Renderer>();
            proxyRenderer.renderingLayerMask = (1u << ShadowRenderingLayer) | 1u;
            proxyRenderer.receiveShadows = false;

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

            var slab = node.gameObject.AddComponent<BerserkerCatSlab>();
            var so = new SerializedObject(slab);
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("shadowProxy").objectReferenceValue = proxy;
            so.FindProperty("outline").objectReferenceValue = line;
            so.FindProperty("dustPrefab").objectReferenceValue = fx.dust;
            so.FindProperty("glowPrefab").objectReferenceValue = fx.crackGlow;
            so.ApplyModifiedPropertiesWithoutUndo();
            return slab;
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
            so.FindProperty("crescentPrefab").objectReferenceValue = parts.fx.wave;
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
