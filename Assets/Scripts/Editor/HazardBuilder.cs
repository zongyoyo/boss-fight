using System.Collections.Generic;
using BossFight.Core;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 建立 Boss 招式用的地面提示、Hazard 與特效（T4）：
    /// 1. 確認 PC_Renderer 有 Decal Renderer Feature（地面提示用 URP Decal Projector）。
    /// 2. 材質（只在不存在時建立）：TelegraphDecal（Shaders/TelegraphDecal.shadergraph）、Fx_Additive（Particles/Unlit 加算、雙面）。
    /// 3. 特效網格（每次重建覆寫）：環牆、地面衝擊環、爪痕、閃電柱。
    /// 4. Prefab（每次重建覆寫）：GroundTelegraph、ShockwaveRing、LightningStrike、Fx_ClawSlash、Fx_ImpactRing、Fx_Bolt、Fx_HitSpark、
    ///    Fx_DamageNumber（Boss 受擊跳的數字，TextMesh + 內建字型）；T8 加上 TornadoVortex（龍捲風）、SafeZone 與 GrandSpinField（大迴旋）；
    ///    序章修正加上刀盾狗的刀光 Fx_DogSlash／Fx_DogSlashHeavy 與種子爆炸 Fx_SeedBlast（BuildExtraFx 可單獨建）。
    /// 選單 Tools > Boss > Build Hazards；BossBuilder 建 Boss 時也會先呼叫這裡。尺寸、顏色、時間都是純視覺參數。
    /// </summary>
    public static class HazardBuilder
    {
        const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        const string ShaderPath = "Assets/Shaders/TelegraphDecal.shadergraph";
        const string Dir = "Assets/Models/Hazards";
        const string MatDir = Dir + "/Materials";
        const string MeshDir = Dir + "/Meshes";
        const string PrefabDir = "Assets/Prefabs/Hazards";

        /// <summary>建好的 prefab，給 BossBuilder 接到招式上。</summary>
        public struct Result
        {
            public GroundTelegraph telegraph;
            public ShockwaveRing shockwave;
            public LightningStrike lightning;
            public TimedFx clawSlash;
            public TimedFx impactRing;
            public TimedFx bolt;
            public TimedFx hitSpark;
            public DamageNumber damageNumber;
            public TornadoVortex tornado;
            public GrandSpinField grandSpin;
        }

        /// <summary>序章修正（A1、C8）加的特效：刀盾狗的刀光（輕攻擊、重擊）、種子炸彈的爆炸。</summary>
        public struct ExtraFx
        {
            public TimedFx dogSlash;
            public TimedFx dogSlashHeavy;
            public TimedFx seedBlast;
            /// <summary>試玩回饋 1：格擋、盾反成功時立在玩家與攻擊來源之間的雙圓（實心圓＋圓環），稍微放大後淡出。</summary>
            public TimedFx guardRing;
            /// <summary>墜月的灰飛煙滅：玩家被打死時從身上往上飄散的灰燼（粒子，播完自己銷毀）。</summary>
            public ParticleSystem ash;
        }

        /// <summary>只建 ExtraFx 那幾個（CombatFeedbackBuilder、GuardianBuilder 用），不重建其他 Hazard。網格與 prefab 每次覆寫。</summary>
        public static ExtraFx BuildExtraFx()
        {
            var result = new ExtraFx();
            var fxMat = GetFxMaterial();
            if (fxMat == null) return result;
            DaoDunDogBuilder.EnsureFolder(MeshDir);
            DaoDunDogBuilder.EnsureFolder(PrefabDir);
            var fade = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.35f, 0.9f), new Keyframe(1f, 0f));
            result.dogSlash = BuildFx("Fx_DogSlash", BuildSlashMesh("Fx_DogSlash", 150f, 1.05f, 0.26f), fxMat, 0.18f,
                                      new Vector3(0.75f, 1f, 0.75f), new Vector3(1.1f, 1f, 1.1f), fade, 0f);
            result.dogSlashHeavy = BuildFx("Fx_DogSlashHeavy", BuildSlashMesh("Fx_DogSlashHeavy", 200f, 1.2f, 0.42f), fxMat, 0.26f,
                                           new Vector3(0.7f, 1f, 0.7f), new Vector3(1.15f, 1f, 1.15f), fade, 0f);
            result.seedBlast = BuildFx("Fx_SeedBlast", GetBuiltinSphere(), fxMat, 0.4f, Vector3.one * 0.5f, Vector3.one * 2f,
                                       new AnimationCurve(new Keyframe(0f, 1.4f), new Keyframe(0.3f, 0.8f), new Keyframe(1f, 0f)), 6f);
            // 格擋雙圓（試玩回饋 1）：0.4 秒；前一半放大到 1.25 倍（先快後慢），後一半淡出
            result.guardRing = BuildFx("Fx_GuardRing", BuildGuardRingMesh("Fx_GuardRing"), fxMat, 0.4f, Vector3.one, Vector3.one * 1.25f,
                                       new AnimationCurve(new Keyframe(0f, 1.2f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)), 0f);
            SetScaleCurve(result.guardRing, new AnimationCurve(new Keyframe(0f, 0f, 3f, 3f), new Keyframe(0.5f, 1f, 0f, 0f), new Keyframe(1f, 1f)));
            result.ash = BuildAsh();
            return result;
        }

        // 灰燼：一次噴出一團黑灰與少量餘燼，往上飄、慢慢散開縮小（腳底為原點，大小約一隻刀盾狗）
        static ParticleSystem BuildAsh()
        {
            var alphaMat = GetAlphaMaterial();
            if (alphaMat == null) return null;
            var go = new GameObject("Fx_Ash");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var colors = new Gradient();
            colors.mode = GradientMode.Fixed;
            colors.SetKeys(new[]
            {
                new GradientColorKey(new Color(0.08f, 0.07f, 0.07f), 0.45f),
                new GradientColorKey(new Color(0.32f, 0.3f, 0.29f), 0.85f),
                new GradientColorKey(new Color(3f, 0.9f, 0.25f), 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            main.gravityModifier = -0.08f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 220), new ParticleSystem.Burst(0.25f, 120) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0.6f, 0f);
            shape.scale = new Vector3(0.7f, 1.1f, 0.9f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
            var rotate = ps.rotationOverLifetime;
            rotate.enabled = true;
            rotate.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = alphaMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return SavePrefab(go, "Fx_Ash").GetComponent<ParticleSystem>();
        }

        // 塵土：低面數的土塊一把噴開、減速、縮小（受光，才看得出塊面）；TimedFx 的 size 整組縮放
        static TimedFx BuildPuffs(string name)
        {
            var fx = ParticleFx(name, 1f, out var ps);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.04f;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.2f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            shape.scale = new Vector3(1f, 1f, 0.45f); // 貼著地往外，不往上噴
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0f;
            drag.dampen = 0f;
            drag.drag = 4f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.18f, 1f), new Keyframe(0.5f, 0.8f), new Keyframe(1f, 0f)));
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = BuildPuffMesh();
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.sharedMaterial = GetDustMaterial();
            renderer.receiveShadows = true;
            return SavePrefab(fx.gameObject, name).GetComponent<TimedFx>();
        }

        static TimedFx BuildSparks(string name, Material mat)
        {
            var fx = ParticleFx(name, 0.5f, out var ps);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = 1.6f;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.5f;
            renderer.velocityScale = 0.05f;
            renderer.sharedMaterial = mat;
            return SavePrefab(fx.gameObject, name).GetComponent<TimedFx>();
        }

        // TimedFx 帶一個只噴一次的粒子系統：顏色照舊由 TimedFx 寫進 _BaseColor，size 是整組的縮放
        static TimedFx ParticleFx(string name, float duration, out ParticleSystem ps)
        {
            var go = new GameObject(name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            ps = visual.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.duration = duration;
            main.maxParticles = 32;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var renderer = visual.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var fx = go.AddComponent<TimedFx>();
            var so = new SerializedObject(fx);
            var renderers = so.FindProperty("renderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("duration").floatValue = duration;
            so.FindProperty("intensityCurve").animationCurveValue = AnimationCurve.Constant(0f, 1f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return fx;
        }

        // 土塊：壓扁一點的二十面體，每面自己的法線
        static Mesh BuildPuffMesh()
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var p = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
                            new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            var t = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var vertices = new Vector3[t.Length];
            var triangles = new int[t.Length];
            for (int i = 0; i < t.Length; i++)
            {
                vertices[i] = Vector3.Scale(p[t[i]].normalized * 0.5f, new Vector3(1f, 0.8f, 0.9f));
                triangles[i] = i;
            }
            string path = $"{MeshDir}/Fx_Puff.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "Fx_Puff" };
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material GetDustMaterial()
        {
            string path = $"{MatDir}/Fx_DustLit.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")) { name = "Fx_DustLit" };
            mat.SetFloat("_Surface", 0f); // 不透明：縮小消失，不淡出
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_SpecColor", Color.black);
            mat.SetFloat("_Smoothness", 0f);
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            UnityEditor.Rendering.Universal.ShaderGUI.ParticleGUI.SetMaterialKeywords(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void SetScaleCurve(TimedFx fx, AnimationCurve curve)
        {
            if (fx == null) return;
            var so = new SerializedObject(fx);
            so.FindProperty("scaleCurve").animationCurveValue = curve;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SavePrefabAsset(fx.gameObject);
        }

        // 格擋雙圓：立在 XY 平面（法線 +Z = prefab 的前方），中間實心圓半徑 0.4，外圈圓環 0.5–0.9（實心圓半徑 = 圓環寬度，中間留 0.1 的空隙）
        static Mesh BuildGuardRingMesh(string assetName)
        {
            const int steps = 40;
            const float disc = 0.4f, ringInner = 0.5f, ringOuter = 0.9f;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            // 實心圓：中心點＋一圈
            verts.Add(Vector3.zero);
            colors.Add(new Color(1f, 1f, 1f, 1f));
            for (int i = 0; i <= steps; i++)
            {
                float a = (float)i / steps * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * disc);
                colors.Add(new Color(1f, 1f, 1f, 1f));
                if (i > 0) tris.AddRange(new[] { 0, i, i + 1 });
            }
            // 圓環
            int start = verts.Count;
            for (int i = 0; i <= steps; i++)
            {
                float a = (float)i / steps * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                verts.Add(dir * ringOuter);
                verts.Add(dir * ringInner);
                colors.Add(new Color(1f, 1f, 1f, 1f));
                colors.Add(new Color(1f, 1f, 1f, 1f));
                if (i == steps) continue;
                int b = start + i * 2;
                tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        /// <summary>狂戰貓 T40 的特效：跳斬的裂痕（約 5 秒）、握柄的龜裂發光、煙塵（約 1.5 秒）、劍氣月牙（招式自己移動）、擲刃的圓盤網格與材質；T41 的爪痕。網格與 prefab 每次覆寫。</summary>
        public struct BerserkerFx
        {
            public TimedFx crack;
            public TimedFx crackGlow;
            /// <summary>塵土：一把低面數的土塊往外噴開、縮小消失。</summary>
            public TimedFx dust;
            /// <summary>刮地、碰撞的火星：細長的光點噴出去往下掉。</summary>
            public TimedFx sparks;
            /// <summary>飛出去的劍氣（鐵刀的月牙與血月刃的血月，招式自己移動）。</summary>
            public BossFight.Boss.BerserkerCatWaveFx wave;
            /// <summary>Dec 25：血月刃的刀光（揮砍、轉一圈、突刺），刀覺醒後換上。</summary>
            public TimedFx moonSlash, moonRing, moonThrust;
            /// <summary>血月刃丟出去飛行時的圓盤。</summary>
            public Mesh moonDisc;
            /// <summary>T41：空手的三道細爪痕（直立在面前，招式轉向攻擊方向）。</summary>
            public TimedFx claw;
            /// <summary>T42：怒吼往外擴散的環狀衝擊波（立起來的圓環，半徑 1、高 1，招式用 size 放大成推開半徑）。</summary>
            public TimedFx roar;
            /// <summary>Dec 25：突刺的長矛形刀光（沿 +Z，長 1，招式用 size 放大成刺的長度）、肩撞推開的氣浪（開口朝後的淺碗，面向 +Z）。</summary>
            public TimedFx thrust, bash;
            /// <summary>Dec 3：墜月劈下時岩板炸碎的火光（加算的球往外脹，帶點光源；半徑 1，岩板用 size 放大）。</summary>
            public TimedFx blast;
            public Mesh disc;
            public Material additive;
            public Material alpha;
        }

        public static BerserkerFx BuildBerserkerFx()
        {
            var result = new BerserkerFx();
            var fxMat = GetFxMaterial();
            var alphaMat = GetAlphaMaterial();
            if (fxMat == null || alphaMat == null) return result;
            DaoDunDogBuilder.EnsureFolder(MeshDir);
            DaoDunDogBuilder.EnsureFolder(PrefabDir);
            var crackMesh = BuildCrackMesh("Fx_BerserkerCrack");
            result.crack = BuildFx("Fx_BerserkerCrack", crackMesh, alphaMat, 5f, Vector3.one, Vector3.one,
                                   new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)), 0f);
            result.crackGlow = BuildFx("Fx_BerserkerCrackGlow", crackMesh, fxMat, 0.8f, Vector3.one * 0.6f, Vector3.one,
                                       new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1.2f), new Keyframe(1f, 0f)), 2f);
            result.dust = BuildPuffs("Fx_BerserkerDust");
            result.sparks = BuildSparks("Fx_BerserkerSparks", fxMat);

            BerserkerCatMoonSlashBuilder.Build(ref result, fxMat, alphaMat); // 劍氣（鐵刀、血月刃）與血月刃的刀光
            result.disc = BuildDiscMesh("Fx_BerserkerDisc", 0.3f);
            result.claw = BuildFx("Fx_BerserkerClaw", BuildClawMesh("Fx_BerserkerClaw"), fxMat, 0.3f, new Vector3(0.85f, 0.85f, 1f), new Vector3(1.1f, 1.1f, 1f),
                                  new AnimationCurve(new Keyframe(0f, 1.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)), 0f);
            result.roar = BuildFx("Fx_BerserkerRoar", BuildRingWallMesh(), fxMat, 0.45f, new Vector3(0.1f, 0.5f, 0.1f), new Vector3(1f, 0.15f, 1f),
                                  new AnimationCurve(new Keyframe(0f, 1.2f), new Keyframe(0.4f, 0.8f), new Keyframe(1f, 0f)), 0f);
            result.thrust = BuildFx("Fx_BerserkerThrust", BuildThrustMesh("Fx_BerserkerThrust"), fxMat, 0.24f, new Vector3(1f, 1f, 0.7f), new Vector3(0.35f, 0.35f, 1.12f),
                                    new AnimationCurve(new Keyframe(0f, 1.3f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)), 0f);
            result.bash = BuildFx("Fx_BerserkerBash", BuildBashMesh("Fx_BerserkerBash"), fxMat, 0.26f, new Vector3(0.45f, 0.45f, 0.5f), new Vector3(1.2f, 1.2f, 1.1f),
                                  new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 0.5f), new Keyframe(1f, 0f)), 0f);
            result.blast = BuildFx("Fx_BerserkerBlast", GetBuiltinSphere(), fxMat, 0.65f, Vector3.one * 0.3f, Vector3.one,
                                   new AnimationCurve(new Keyframe(0f, 1.2f), new Keyframe(0.15f, 0.9f), new Keyframe(0.5f, 0.3f), new Keyframe(1f, 0f)), 16f);
            result.additive = fxMat;
            result.alpha = alphaMat;
            return result;
        }

        /// 半透明（Alpha）、雙面的 Particles/Unlit：裂痕、煙塵這種要蓋暗的特效。
        static Material GetAlphaMaterial()
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/Fx_AlphaBlend.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            mat = new Material(shader) { name = "Fx_AlphaBlend" };
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_Cull", 0f);    // 雙面
            mat.SetColor("_BaseColor", Color.white);
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            UnityEditor.Rendering.Universal.ShaderGUI.ParticleGUI.SetMaterialKeywords(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // 地上的裂痕：從中心往外的 7 條鋸齒細線（半徑 1，平放在 XZ 平面），越外面越細越淡
        static Mesh BuildCrackMesh(string assetName)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var random = new System.Random(4021);
            const int cracks = 7, steps = 5;
            for (int c = 0; c < cracks; c++)
            {
                float angle = (c + (float)random.NextDouble() * 0.6f) / cracks * Mathf.PI * 2f;
                float length = 0.6f + (float)random.NextDouble() * 0.4f;
                Vector3 p = Vector3.zero;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float a = angle + ((float)random.NextDouble() - 0.5f) * 0.6f;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    if (i > 0) p += dir * (length / steps);
                    var side = Vector3.Cross(Vector3.up, dir) * Mathf.Lerp(0.05f, 0.008f, t);
                    verts.Add(p - side);
                    verts.Add(p + side);
                    float alpha = 1f - t * 0.7f;
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                    if (i == steps) continue;
                    int b = verts.Count - 2;
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        // 空手的爪痕（T41）：直立在 XY 平面的三道平行細線，從左上斜到右下（長 1），中間粗、兩端細而淡
        static Mesh BuildClawMesh(string assetName)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            const int marks = 3, steps = 6;
            var along = new Vector3(0.7f, -0.714f, 0f).normalized;
            var side = new Vector3(-along.y, along.x, 0f);
            for (int m = 0; m < marks; m++)
            {
                Vector3 origin = side * ((m - 1) * 0.22f) - along * 0.5f;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float width = Mathf.Sin(t * Mathf.PI) * 0.045f + 0.004f;
                    Vector3 p = origin + along * t + Vector3.forward * (Mathf.Sin(t * Mathf.PI) * -0.08f);
                    verts.Add(p - side * width);
                    verts.Add(p + side * width);
                    float alpha = Mathf.Sin(t * Mathf.PI) * 0.8f + 0.2f;
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                    colors.Add(new Color(1f, 1f, 1f, alpha));
                    if (i == steps) continue;
                    int b = verts.Count - 2;
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        // 突刺：兩片交叉的細長菱形，尾巴淡、尖端亮（長 1，沿 +Z）
        static Mesh BuildThrustMesh(string assetName)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            float[] z = { 0f, 0.35f, 0.72f, 1f }, half = { 0.012f, 0.03f, 0.05f, 0f }, alpha = { 0f, 0.45f, 1f, 0.9f };
            for (int blade = 0; blade < 2; blade++)
            {
                var side = blade == 0 ? Vector3.right : Vector3.up;
                for (int i = 0; i < z.Length; i++)
                {
                    verts.Add(new Vector3(0f, 0f, z[i]) - side * half[i]);
                    verts.Add(new Vector3(0f, 0f, z[i]) + side * half[i]);
                    colors.Add(new Color(1f, 1f, 1f, alpha[i]));
                    colors.Add(new Color(1f, 1f, 1f, alpha[i]));
                    if (i == z.Length - 1) continue;
                    int b = verts.Count - 2;
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        // 肩撞：往後翻的十二邊形氣浪，內圈亮、外圈淡（半徑 1，前緣在 +Z）
        static Mesh BuildBashMesh(string assetName)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            const int sides = 12;
            for (int i = 0; i <= sides; i++)
            {
                float a = (float)i / sides * Mathf.PI * 2f, far = i % 2 == 0 ? 1f : 0.86f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(dir * 0.62f + Vector3.forward * 0.22f);
                verts.Add(dir * 0.8f);
                verts.Add(dir * far - Vector3.forward * 0.3f);
                colors.Add(new Color(1f, 1f, 1f, 0f));
                colors.Add(new Color(1f, 1f, 1f, 0.85f));
                colors.Add(new Color(1f, 1f, 1f, 0f));
                if (i == sides) continue;
                int v = verts.Count - 3;
                for (int k = 0; k < 2; k++) tris.AddRange(new[] { v + k, v + k + 1, v + k + 3, v + k + 1, v + k + 4, v + k + 3 });
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        // 擲刃的圓盤殘影：半徑 1 的平環，內緣透明、外緣最亮
        static Mesh BuildDiscMesh(string assetName, float inner)
        {
            const int steps = 32;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float a = (float)i / steps * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                verts.Add(dir);
                verts.Add(dir * inner);
                colors.Add(new Color(1f, 1f, 1f, 1f));
                colors.Add(new Color(1f, 1f, 1f, 0f));
                if (i == steps) continue;
                int b = i * 2;
                tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        [MenuItem("Tools/Boss/Build Hazards")]
        public static void BuildFromMenu()
        {
            var r = Build();
            if (r.telegraph != null) Selection.activeObject = r.telegraph.gameObject;
        }

        public static Result Build()
        {
            var result = new Result();
            int hurtLayer = LayerMask.NameToLayer(DaoDunDogBuilder.HurtboxLayer);
            if (hurtLayer < 0)
            {
                Debug.LogError($"[Hazard] 找不到 Layer「{DaoDunDogBuilder.HurtboxLayer}」，請先在 Project Settings > Tags and Layers 加上。");
                return result;
            }
            EnsureDecalFeature();

            var decalMat = GetDecalMaterial();
            var fxMat = GetFxMaterial();
            if (decalMat == null || fxMat == null) return result;

            DaoDunDogBuilder.EnsureFolder(MeshDir);
            DaoDunDogBuilder.EnsureFolder(PrefabDir);
            var ringWall = BuildRingWallMesh();
            var flatRing = BuildFlatRingMesh();
            var claw = BuildClawMesh();
            var bolt = BuildBoltMesh();
            var sphere = GetBuiltinSphere();

            result.telegraph = BuildTelegraph(decalMat);
            result.hitSpark = BuildFx("Fx_HitSpark", sphere, fxMat, 0.3f, Vector3.one * 0.6f, Vector3.one * 1.4f, null, 0f);
            result.impactRing = BuildFx("Fx_ImpactRing", flatRing, fxMat, 0.35f, new Vector3(0.3f, 1f, 0.3f), Vector3.one, null, 0f);
            result.clawSlash = BuildFx("Fx_ClawSlash", claw, fxMat, 0.25f, new Vector3(1.1f, 1f, 1f), new Vector3(1.5f, 1.5f, 1f), null, 0f);
            result.bolt = BuildFx("Fx_Bolt", bolt, fxMat, 0.3f, new Vector3(2.2f, 14f, 2.2f), new Vector3(1f, 14f, 1f),
                                  new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.35f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0f)),
                                  10f);
            result.shockwave = BuildShockwave(result.telegraph, ringWall, fxMat, hurtLayer);
            BuildExtraFx();
            result.lightning = BuildLightning(result.telegraph, result.bolt, result.impactRing, hurtLayer);
            result.damageNumber = BuildDamageNumber();
            result.tornado = BuildTornado(result.telegraph, hurtLayer);
            result.grandSpin = BuildGrandSpin(result.telegraph, BuildSafeZone(result.telegraph), hurtLayer);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Hazard] 地面提示、Hazard 與特效已建立：{PrefabDir}");
            return result;
        }

        /// <summary>貼著地面掃過去的一大片弧光（OIIA 貓的甩尾、陀螺連爪）：張角 200 度、外半徑 1，生成時乘判定半徑。</summary>
        internal static TimedFx BuildSweepFx()
        {
            var fxMat = GetFxMaterial();
            if (fxMat == null) return null;
            return BuildFx("Fx_OiiaSweep", BuildSlashMesh("Fx_OiiaSweep", 200f, 1f, 0.3f), fxMat, 0.3f, new Vector3(0.82f, 1f, 0.82f), new Vector3(1.04f, 1f, 1.04f),
                           new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.85f), new Keyframe(1f, 0f)), 0f);
        }

        // ---------- Renderer ----------

        /// 地面提示用 Decal Projector，PC_Renderer 要有 Decal Renderer Feature。
        public static void EnsureDecalFeature()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null)
            {
                Debug.LogWarning($"[Hazard] 找不到 {RendererPath}，請手動加上 Decal Renderer Feature。");
                return;
            }
            foreach (var f in data.rendererFeatures)
            {
                if (f is DecalRendererFeature) return;
            }

            var feature = ScriptableObject.CreateInstance<DecalRendererFeature>();
            feature.name = "Decal";
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            Debug.Log($"[Hazard] 已在 {RendererPath} 加上 Decal Renderer Feature。");
        }

        // ---------- 材質 ----------

        static Material GetDecalMaterial()
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/TelegraphDecal.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogError($"[Hazard] 找不到 {ShaderPath}。");
                return null;
            }
            mat = new Material(shader) { name = "TelegraphDecal" };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// 加算、雙面、吃頂點色的 Particles/Unlit；顏色由 TimedFx／ShockwaveRing 用 MaterialPropertyBlock 改 _BaseColor。
        internal static Material GetFxMaterial()
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/Fx_Additive.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                Debug.LogError("[Hazard] 找不到 Universal Render Pipeline/Particles/Unlit。");
                return null;
            }
            mat = new Material(shader) { name = "Fx_Additive" };
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 2f);   // Additive
            mat.SetFloat("_Cull", 0f);    // 雙面
            mat.SetColor("_BaseColor", Color.white);
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            UnityEditor.Rendering.Universal.ShaderGUI.ParticleGUI.SetMaterialKeywords(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ---------- Prefab ----------

        static GroundTelegraph BuildTelegraph(Material decalMat)
        {
            var go = new GameObject("GroundTelegraph");
            var projector = go.AddComponent<DecalProjector>();
            projector.material = decalMat;
            projector.size = new Vector3(4f, 4f, 0.3f);
            projector.pivot = new Vector3(0f, 0f, 0.15f);
            // 只投在朝上的面：角色身體的側面不會被染色
            projector.startAngleFade = 40f;
            projector.endAngleFade = 70f;
            var telegraph = go.AddComponent<GroundTelegraph>();
            DaoDunDogBuilder.SetReference(telegraph, "projector", projector);
            DaoDunDogBuilder.SetReference(telegraph, "palette", CombatFeedbackBuilder.EnsureTelegraphPalette());
            return SavePrefab(go, "GroundTelegraph").GetComponent<GroundTelegraph>();
        }

        internal static TimedFx BuildFx(string name, Mesh mesh, Material mat, float duration, Vector3 startScale, Vector3 endScale,
                               AnimationCurve intensity, float lightIntensity)
        {
            var go = new GameObject(name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Light light = null;
            if (lightIntensity > 0f)
            {
                var lightGo = new GameObject("Flash");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.15f, 0f); // 縮放後在離地約 2 m 處
                light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 12f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
            }

            var fx = go.AddComponent<TimedFx>();
            var so = new SerializedObject(fx);
            var renderers = so.FindProperty("renderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("flashLight").objectReferenceValue = light;
            so.FindProperty("duration").floatValue = duration;
            so.FindProperty("startScale").vector3Value = startScale;
            so.FindProperty("endScale").vector3Value = endScale;
            if (intensity != null) so.FindProperty("intensityCurve").animationCurveValue = intensity;
            so.FindProperty("lightIntensity").floatValue = lightIntensity;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, name).GetComponent<TimedFx>();
        }

        static ShockwaveRing BuildShockwave(GroundTelegraph telegraphPrefab, Mesh ringWall, Material fxMat, int hurtLayer)
        {
            var go = new GameObject("ShockwaveRing");
            var hitbox = AddHitbox(go, hurtLayer);

            var band = (GroundTelegraph)PrefabUtility.InstantiatePrefab(telegraphPrefab);
            band.name = "Band";
            band.transform.SetParent(go.transform, false);

            var wall = new GameObject("Wall");
            wall.transform.SetParent(go.transform, false);
            wall.AddComponent<MeshFilter>().sharedMesh = ringWall;
            var renderer = wall.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fxMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var ring = go.AddComponent<ShockwaveRing>();
            var so = new SerializedObject(ring);
            so.FindProperty("hitbox").objectReferenceValue = hitbox;
            so.FindProperty("band").objectReferenceValue = band;
            so.FindProperty("wall").objectReferenceValue = wall.transform;
            so.FindProperty("wallRenderer").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "ShockwaveRing").GetComponent<ShockwaveRing>();
        }

        static LightningStrike BuildLightning(GroundTelegraph telegraphPrefab, TimedFx bolt, TimedFx impact, int hurtLayer)
        {
            var go = new GameObject("LightningStrike");
            var hitbox = AddHitbox(go, hurtLayer);

            var circle = (GroundTelegraph)PrefabUtility.InstantiatePrefab(telegraphPrefab);
            circle.name = "Circle";
            circle.transform.SetParent(go.transform, false);

            var strike = go.AddComponent<LightningStrike>();
            var so = new SerializedObject(strike);
            so.FindProperty("hitbox").objectReferenceValue = hitbox;
            so.FindProperty("circle").objectReferenceValue = circle;
            so.FindProperty("boltPrefab").objectReferenceValue = bolt;
            so.FindProperty("impactPrefab").objectReferenceValue = impact;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "LightningStrike").GetComponent<LightningStrike>();
        }

        /// 龍捲風：地上的紅圈、一張網格的風（CatTornadoBuilder）、甩出去的碎石。
        static TornadoVortex BuildTornado(GroundTelegraph telegraphPrefab, int hurtLayer)
        {
            var go = new GameObject("TornadoVortex");
            var hitbox = AddHitbox(go, hurtLayer);
            var circle = (GroundTelegraph)PrefabUtility.InstantiatePrefab(telegraphPrefab);
            circle.name = "Circle";
            circle.transform.SetParent(go.transform, false);

            var vortex = go.AddComponent<TornadoVortex>();
            var so = new SerializedObject(vortex);
            so.FindProperty("hitbox").objectReferenceValue = hitbox;
            so.FindProperty("circle").objectReferenceValue = circle;
            so.FindProperty("wind").objectReferenceValue = Draw(go.transform, "Wind", CatTornadoBuilder.BuildMesh(), GetShaderMaterial("Fx_CatTornado", "BossFight/Cat Tornado"));
            so.FindProperty("debris").objectReferenceValue = BuildDebris(go.transform, "Debris", BuildSlabMesh(), GetDustMaterial(), new Color(0.24f, 0.22f, 0.28f), new Vector2(0.12f, 0.34f), new Vector2(0.5f, 0.95f), 1.7f, 90);
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "TornadoVortex").GetComponent<TornadoVortex>();
        }

        /// 大迴旋的安全圈：地上的圓圈（顏色在 SafeZone 上指定）、圈中央的漂浮盾牌、最後撐起來的低面數護罩。
        static SafeZone BuildSafeZone(GroundTelegraph telegraphPrefab)
        {
            var go = new GameObject("SafeZone");
            var circle = (GroundTelegraph)PrefabUtility.InstantiatePrefab(telegraphPrefab);
            circle.name = "Circle";
            circle.transform.SetParent(go.transform, false);
            var shield = BuildShieldMarker(go.transform);
            var dome = Draw(go.transform, "Dome", BuildDomeMesh(), GetShaderMaterial("Fx_ShieldDome", "BossFight/Shield Dome"));
            var zone = go.AddComponent<SafeZone>();
            DaoDunDogBuilder.SetReference(zone, "dome", dome);
            DaoDunDogBuilder.SetReference(zone, "circle", circle);
            DaoDunDogBuilder.SetReference(zone, "shield", shield);
            DaoDunDogBuilder.SetReference(zone, "curtain", Draw(go.transform, "Curtain", BuildRingWallMesh(), GetFxMaterial()));
            DaoDunDogBuilder.SetReference(zone, "beam", Draw(go.transform, "Beam", BuildRingWallMesh(), GetFxMaterial()));
            DaoDunDogBuilder.SetReference(zone, "shards", BuildDebris(go.transform, "Shards", BuildSlabMesh(), GetGlowMat("Fx_ShieldFace", Color.blue, Color.blue), Color.white, new Vector2(0.16f, 0.36f), new Vector2(0.5f, 0.85f), 1.9f, 60));
            return SavePrefab(go, "SafeZone").GetComponent<SafeZone>();
        }

        /// 佔位的發光圓盾（直立、約 0.9 m）：外框、盾面、中間的十字紋與盾心，正反兩面都有（會自轉），都是基本形體、沒有碰撞。高度與動作由 SafeZone 執行時擺。
        static Transform BuildShieldMarker(Transform parent)
        {
            var rimMat = GetGlowMat("Fx_ShieldRim", new Color(0.75f, 0.85f, 0.95f), new Color(0.45f, 0.75f, 1.1f));
            var faceMat = GetGlowMat("Fx_ShieldFace", new Color(0.1f, 0.3f, 0.75f), new Color(0.03f, 0.18f, 0.6f));
            var emblemMat = GetGlowMat("Fx_ShieldEmblem", Color.white, new Color(1.1f, 1.2f, 1.3f));

            var root = DaoDunDogBuilder.Node(parent, "ShieldMarker", Vector3.zero);
            Part(root, "Rim", PrimitiveType.Cylinder, rimMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.9f, 0.03f, 0.9f));
            foreach (float side in new[] { 1f, -1f })
            {
                string suffix = side > 0f ? "Front" : "Back";
                Part(root, "Face" + suffix, PrimitiveType.Cylinder, faceMat, new Vector3(0f, 0f, 0.035f * side), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.78f, 0.03f, 0.78f));
                Part(root, "CrossV" + suffix, PrimitiveType.Cube, emblemMat, new Vector3(0f, 0f, 0.08f * side), Quaternion.identity, new Vector3(0.12f, 0.6f, 0.04f));
                Part(root, "CrossH" + suffix, PrimitiveType.Cube, emblemMat, new Vector3(0f, 0.05f, 0.08f * side), Quaternion.identity, new Vector3(0.5f, 0.12f, 0.04f));
                Part(root, "Center" + suffix, PrimitiveType.Sphere, rimMat, new Vector3(0f, 0.05f, 0.1f * side), Quaternion.identity, new Vector3(0.16f, 0.16f, 0.08f));
            }
            return root;
        }

        static void Part(Transform parent, string name, PrimitiveType type, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// 自己發光的 URP Lit 材質（HDR Emission，配合 Bloom 看起來發亮）；只在不存在時建立。
        static Material GetGlowMat(string name, Color color, Color emission)
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.6f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Renderer Draw(Transform parent, string name, Mesh mesh, Material mat)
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

        // 自製 shader 的材質（顏色是 shader 的預設值，之後在材質上調）；只在不存在時建立
        internal static Material GetShaderMaterial(string name, string shader)
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // 半徑 1、高 1 的半球，切成一片一片的菱形面板：UV = (每片的亂數, 邊線的亮度)
        static Mesh BuildDomeMesh()
        {
            const int Around = 9, Up = 4;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Vector3 P(int row, float col)
            {
                float up = Mathf.Min(row / (float)Up, 1f) * Mathf.PI * 0.5f, a = (col + (row % 2) * 0.5f) * Mathf.PI * 2f / Around;
                return new Vector3(Mathf.Cos(up) * Mathf.Sin(a), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(a));
            }
            var random = new System.Random(77);
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 mid = (a + b + c) / 3f, normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, mid) < 0f) normal = -normal;
                float tone = (float)random.NextDouble();
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) // 往面中心收一圈，外圈是亮邊
                {
                    Vector3 pi = Vector3.Lerp(p, mid, 0.13f), qi = Vector3.Lerp(q, mid, 0.13f);
                    int i = v.Count;
                    v.AddRange(new[] { p, q, qi, pi, mid });
                    uv.AddRange(new[] { new Vector2(tone, 1f), new Vector2(tone, 1f), new Vector2(tone, 0f), new Vector2(tone, 0f), new Vector2(tone, 0f) });
                    for (int k = 0; k < 5; k++) n.Add(normal);
                    tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i + 3, i + 2, i + 4 });
                }
            }
            for (int row = 0; row < Up; row++)
                for (int col = 0; col < Around; col++)
                {
                    int shift = row % 2; // 單數排往旁邊錯半格
                    Tri(P(row, col), P(row, col + 1), P(row + 1, col + shift));
                    if (row + 1 < Up) Tri(P(row + 1, col), P(row + 1, col + 1), P(row, col + 1 - shift));
                }
            return SaveShaded("Fx_ShieldDome", v, n, uv, tris);
        }

        // 半徑 1、高 1 的一圈浪：一片片往旋轉方向倒的尖牙，前後兩排；UV = (這一面的熱度, 亂數)
        static Mesh BuildSpinWaveMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var random = new System.Random(41);
            float R() => (float)random.NextDouble();
            void Tri(Vector3 a, Vector3 b, Vector3 c, float heat)
            {
                var look = new Vector2(heat, R());
                foreach (var p in new[] { a, b, c }) { tris.Add(v.Count); v.Add(p); n.Add(Vector3.up); uv.Add(look); }
            }
            Vector3 P(float turn, float r, float y) => new Vector3(Mathf.Sin(turn) * r, y, Mathf.Cos(turn) * r);
            void Row(int count, float radius, float height, float lean, float heat)
            {
                float step = Mathf.PI * 2f / count;
                for (int i = 0; i < count; i++)
                {
                    float a = i * step, tall = height * Mathf.Lerp(0.62f, 1f, R()), over = lean * step * Mathf.Lerp(0.8f, 1.25f, R());
                    Vector3 left = P(a - step * 0.12f, radius, 0f), right = P(a + step * 1.12f, radius, 0f), belly = P(a + step * 0.5f, radius + 0.035f, tall * 0.34f);
                    Vector3 shoulder = P(a + step * 0.35f + over * 0.5f, radius - 0.015f, tall * 0.7f), tip = P(a + step * 0.5f + over, radius + 0.06f, tall);
                    Tri(left, belly, shoulder, heat * 0.55f);
                    Tri(belly, tip, shoulder, heat * 0.8f);
                    Tri(right, tip, belly, heat * 0.3f);
                    Tri(left, right, belly, heat * 1.15f);
                    // 浪背的一條亮邊
                    Vector3 edge = P(a + step * 0.28f + over * 0.45f, radius - 0.015f, tall * 0.76f);
                    Tri(shoulder, tip, edge, 1.1f);
                }
            }
            Row(22, 1f, 1f, 2.3f, 0.75f);
            Row(17, 0.93f, 0.6f, 1.9f, 0.5f);
            return SaveShaded("Fx_SpinWave", v, n, uv, tris);
        }

        // 翹起來的石板碎塊：不規則的扁方塊，每面自己的法線
        static Mesh BuildSlabMesh()
        {
            var top = new[] { new Vector3(-0.55f, 0.09f, -0.34f), new Vector3(-0.42f, 0.1f, 0.4f), new Vector3(0.2f, 0.08f, 0.47f), new Vector3(0.58f, 0.1f, 0.02f), new Vector3(0.3f, 0.09f, -0.45f) };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                foreach (var p in new[] { a, b, c }) { tris.Add(v.Count); v.Add(p); n.Add(normal); uv.Add(Vector2.zero); }
            }
            Vector3 Under(Vector3 p) => new Vector3(p.x * 0.82f, -p.y, p.z * 0.8f);
            for (int i = 0; i < top.Length; i++)
            {
                Vector3 a = top[i], b = top[(i + 1) % top.Length];
                Tri(new Vector3(0f, 0.12f, 0f), a, b);
                Tri(new Vector3(0f, -0.13f, 0f), Under(b), Under(a));
                Tri(a, Under(a), b);
                Tri(b, Under(a), Under(b));
            }
            return SaveShaded("Fx_Slab", v, n, uv, tris);
        }

        static Mesh SaveShaded(string assetName, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            string path = $"{MeshDir}/{assetName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // 由 GrandSpinField 一顆一顆放（Emit），這裡只負責飛、翻、縮小
        static ParticleSystem BuildDebris(Transform parent, string name, Mesh mesh, Material mat, Color color, Vector2 size, Vector2 life, float gravity, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation3D = true;
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            spin.y = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0f)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mesh != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = mesh;
                renderer.alignment = ParticleSystemRenderSpace.World;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch; // 水花：沿著飛的方向拉長
                renderer.lengthScale = 1.6f;
                renderer.velocityScale = 0.06f;
            }
            return ps;
        }

        /// 大迴旋的場地：判定、圈外的紅色地面提示、落地的衝擊波（波牆、石板碎塊、積水）；安全圈執行時生成在底下。
        static GrandSpinField BuildGrandSpin(GroundTelegraph telegraphPrefab, SafeZone zonePrefab, int hurtLayer)
        {
            var go = new GameObject("GrandSpinField");
            var hitbox = AddHitbox(go, hurtLayer);

            var floor = (GroundTelegraph)PrefabUtility.InstantiatePrefab(telegraphPrefab);
            floor.name = "Floor";
            floor.transform.SetParent(go.transform, false);

            var field = go.AddComponent<GrandSpinField>();
            var so = new SerializedObject(field);
            so.FindProperty("hitbox").objectReferenceValue = hitbox;
            so.FindProperty("floor").objectReferenceValue = floor;
            so.FindProperty("wave").objectReferenceValue = Draw(go.transform, "Wave", BuildSpinWaveMesh(), GetShaderMaterial("Fx_SpinWave", "BossFight/Spin Wave"));
            so.FindProperty("slabs").objectReferenceValue = BuildDebris(go.transform, "Slabs", BuildSlabMesh(), GetDustMaterial(), new Color(0.2f, 0.22f, 0.27f), new Vector2(0.5f, 1.15f), new Vector2(0.55f, 0.85f), 1.6f, 300);
            so.FindProperty("splash").objectReferenceValue = BuildDebris(go.transform, "Splash", null, ArenaWeatherBuilder.Particle("Fx_Rain", null, true), new Color(0.75f, 0.85f, 1f, 0.55f), new Vector2(0.05f, 0.12f), new Vector2(0.35f, 0.65f), 1.8f, 800);
            so.FindProperty("zonePrefab").objectReferenceValue = zonePrefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "GrandSpinField").GetComponent<GrandSpinField>();
        }

        /// 傷害數字：粗體白字，加一層往右下、往後偏一點的黑色陰影；字型用 Unity 內建的 LegacyRuntime.ttf。
        static DamageNumber BuildDamageNumber()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Fx_DamageNumber");
            var shadow = AddText(go.transform, "Shadow", font, new Color(0f, 0f, 0f, 0.85f), new Vector3(0.025f, -0.025f, 0.01f));
            var text = AddText(go.transform, "Text", font, Color.white, Vector3.zero);

            var number = go.AddComponent<DamageNumber>();
            var so = new SerializedObject(number);
            so.FindProperty("text").objectReferenceValue = text;
            so.FindProperty("shadow").objectReferenceValue = shadow;
            so.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(go, "Fx_DamageNumber").GetComponent<DamageNumber>();
        }

        static TextMesh AddText(Transform parent, string name, Font font, Color color, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 64;
            text.characterSize = 0.06f;
            text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            text.text = "0";
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        /// 掃 Hurtbox Layer 的 Hitbox；攻擊方在生成時由招式指定（Hazard.SetAttacker）。
        internal static Hitbox AddHitbox(GameObject go, int hurtLayer)
        {
            var hitbox = go.AddComponent<Hitbox>();
            var so = new SerializedObject(hitbox);
            so.FindProperty("targetMask").intValue = 1 << hurtLayer;
            so.ApplyModifiedPropertiesWithoutUndo();
            return hitbox;
        }

        internal static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------- 網格 ----------

        /// 半徑 1、高 1 的開口圓柱（底部不透明、往上淡出），衝擊波的環牆。
        static Mesh BuildRingWallMesh()
        {
            const int segments = 64;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                verts.Add(d);
                verts.Add(d + Vector3.up);
                colors.Add(Color.white);
                colors.Add(new Color(1f, 1f, 1f, 0f));
                if (i == segments) continue;
                int b = i * 2;
                tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
            }
            return SaveMesh("Fx_RingWall", verts, colors, tris);
        }

        /// 平放的環（內外緣透明、中間最亮），落地與撞牆的衝擊環；半徑 1。
        static Mesh BuildFlatRingMesh()
        {
            const int segments = 64;
            float[] radii = { 0.7f, 0.9f, 1f };
            float[] alpha = { 0f, 1f, 0f };
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int r = 0; r < radii.Length; r++)
                {
                    verts.Add(d * radii[r] + Vector3.up * 0.05f);
                    colors.Add(new Color(1f, 1f, 1f, alpha[r]));
                }
                if (i == segments) continue;
                int b = i * radii.Length;
                for (int r = 0; r < radii.Length - 1; r++)
                {
                    int p = b + r, q = b + r + radii.Length;
                    tris.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                }
            }
            return SaveMesh("Fx_FlatRing", verts, colors, tris);
        }

        /// 三道微彎的爪痕，立在 XY 平面（面向 ±Z），兩端尖、中間粗；高約 1.8 m。
        /// 水平的新月形刀光：在 XZ 平面、往 +Z 張開 arc 度、外半徑 radius，中間最寬 thickness、兩端收尖；外緣不透明、往內淡出。
        internal static Mesh BuildSlashMesh(string assetName, float arc, float radius, float thickness)
        {
            const int steps = 24;
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float angle = Mathf.Lerp(-arc * 0.5f, arc * 0.5f, t) * Mathf.Deg2Rad;
                float width = thickness * Mathf.Sin(t * Mathf.PI) + 0.01f;
                var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                verts.Add(dir * radius);
                verts.Add(dir * (radius - width));
                float a = Mathf.Sin(t * Mathf.PI);
                colors.Add(new Color(1f, 1f, 1f, a));
                colors.Add(new Color(1f, 1f, 1f, 0f));
                if (i == steps) continue;
                int b = i * 2;
                tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            return SaveMesh(assetName, verts, colors, tris);
        }

        static Mesh BuildClawMesh()
        {
            const int steps = 12;
            float[] offsets = { -0.38f, 0f, 0.38f };
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            foreach (float ox in offsets)
            {
                int start = verts.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    float y = Mathf.Lerp(0.9f, -0.9f, t);
                    float x = ox + Mathf.Sin(t * Mathf.PI) * 0.18f;
                    float half = Mathf.Sin(t * Mathf.PI) * 0.1f + 0.005f;
                    verts.Add(new Vector3(x - half, y, 0f));
                    verts.Add(new Vector3(x + half, y, 0f));
                    var c = new Color(1f, 1f, 1f, Mathf.Sin(t * Mathf.PI));
                    colors.Add(c);
                    colors.Add(c);
                    if (i == steps) continue;
                    int b = start + i * 2;
                    tris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
                }
            }
            return SaveMesh("Fx_ClawSlash", verts, colors, tris);
        }

        /// 鋸齒狀的閃電柱與兩條分岔，兩片十字交叉、走同一條折線的面，高 1（底部在 0）、左右擺動約 ±0.3；中線亮、兩側淡出（頂點色），由 TimedFx 拉長到天上。
        internal static Mesh BuildBoltMesh()
        {
            var random = new System.Random(4);
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            float R(float range) => (float)(random.NextDouble() * 2.0 - 1.0) * range;

            // 一條折線：每段左右交替擺，寬度往尾端收細
            Vector3[] Path(Vector3 from, Vector3 to, int steps, float sway)
            {
                var path = new Vector3[steps + 1];
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                for (int i = 0; i <= steps; i++)
                {
                    path[i] = Vector3.Lerp(from, to, (float)i / steps);
                    if (i == 0 || i == steps) continue;
                    path[i] += new Vector3(side * sway * (0.45f + 0.55f * (float)random.NextDouble()), R(0.3f / steps), R(sway * 0.6f));
                    side = -side;
                }
                return path;
            }

            void Ribbon(Vector3[] path, float widthFrom, float widthTo, float alphaFrom, float alphaTo)
            {
                for (int plane = 0; plane < 2; plane++)
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    int s = verts.Count;
                    for (int end = 0; end < 2; end++)
                    {
                        float t = (float)(i + end) / (path.Length - 1);
                        float w = Mathf.Lerp(widthFrom, widthTo, t);
                        var p = path[i + end];
                        for (int k = -1; k <= 1; k++)
                        {
                            verts.Add(p + (plane == 0 ? Vector3.right : Vector3.forward) * (k * w)); // 兩片走同一條折線，從哪邊看都是一道
                            colors.Add(new Color(1f, 1f, 1f, k == 0 ? Mathf.Lerp(alphaFrom, alphaTo, t) : 0f));
                        }
                    }
                    tris.AddRange(new[] { s, s + 3, s + 1, s + 1, s + 3, s + 4, s + 1, s + 4, s + 2, s + 2, s + 4, s + 5 });
                }
            }

            var main = Path(Vector3.zero, new Vector3(0.05f, 1f, 0f), 9, 0.26f);
            Ribbon(main, 0.085f, 0.07f, 1f, 0.75f);
            foreach (int from in new[] { 4, 7 })
            {
                var start = main[from];
                var end = start + new Vector3(from == 4 ? 0.62f : -0.55f, -0.24f, 0f);
                Ribbon(Path(start, end, 4, 0.1f), 0.05f, 0.01f, 0.8f, 0.1f);
            }
            return SaveMesh("Fx_Bolt", verts, colors, tris);
        }

        internal static Mesh SaveMesh(string assetName, List<Vector3> verts, List<Color> colors, List<int> tris)
        {
            string path = $"{MeshDir}/{assetName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = assetName };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Mesh GetBuiltinSphere()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            return mesh;
        }
    }
}
