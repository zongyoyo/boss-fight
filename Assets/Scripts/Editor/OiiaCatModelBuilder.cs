using System;
using System.Collections.Generic;
using System.Linq;
using BossFight.Boss;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossFight.EditorTools
{
    /// <summary>
    /// OIIA 貓的正式模型（BossBuilder 的 partial）：把 Assets/Art/Models/Char/CH_OiiaCat.fbx 的部件掛上骨架、身體與尾巴做成蒙皮網格，接到 OiiaCatPoser。
    /// 本體、幻影、投擲物用同一個模型。關節位置要跟 Art/Blender/assets/char/CH_OiiaCat.py 一致（設計圖的公尺，乘 Unit 是遊戲的公尺；+X 右、+Z 前）。
    /// </summary>
    public static partial class BossBuilder
    {
        const string CatModelId = "CH_OiiaCat";
        const string SkinFolder = "Assets/Models/OiiaCat/Meshes";
        const string FurTexture = "Assets/Art/Textures/T_OiiaCat.png";
        const string GlowTexture = "Assets/Art/Textures/T_OiiaCat_Glow.png";

        internal const float Unit = 1.2f; // 貓的大小只改這裡與 CH_OiiaCat.py 的 SCALE（兩邊要一樣）
        static readonly Vector3 HipsAt = new Vector3(0f, 1.45f, -0.80f), WaistAt = new Vector3(0f, 1.42f, -0.09f), ChestAt = new Vector3(0f, 1.42f, 0.62f), NeckAt = new Vector3(0f, 1.66f, 0.92f),
                                TailAt = new Vector3(0f, 1.68f, -1.12f);
        // 左前、右前、左後、右後；x 是右邊的值
        static readonly OiiaCatPoser.Leg FrontLeg = new OiiaCatPoser.Leg
        {
            socket = new Vector3(0.35f, 1.30f, 0.69f), joint = new Vector3(0.36f, 0.80f, 0.72f), ankle = new Vector3(0.34f, 0.24f, 0.77f), ground = new Vector3(0.35f, 0f, 0.84f),
        };
        static readonly OiiaCatPoser.Leg HindLeg = new OiiaCatPoser.Leg
        {
            socket = new Vector3(0.38f, 1.42f, -0.78f), joint = new Vector3(0.42f, 0.86f, -0.72f), ankle = new Vector3(0.36f, 0.42f, -1.0f), ground = new Vector3(0.355f, 0f, -0.90f),
        };
        const int TailBones = 8;
        const float TailLength = 1.80f;
        const float CatFlash = 0.4f; // 有貼圖的毛皮本來就亮，預兆閃光比膠囊佔位時低，閃的時候還看得到花紋

        static readonly string[] FurParts = { "Body", "Head", "Jaw", "Ear_L", "Ear_R", "Tail" };
        static readonly string[] EyeParts = { "Eyes_Half", "Eyes_Wide", "Eyes_Closed", "Eyes_Dizzy", "Eyes_Rage" }; // 順序照 OiiaCatEyes

        /// <summary>組好的模型。</summary>
        class CatModel
        {
            public Transform root, head;
            public GameObject collar;
            public List<Renderer> fur = new List<Renderer>(), all = new List<Renderer>();
        }

        /// 外觀：+Z 是前方，支點在腳底。ghost = 幻影：全部換成半透明的材質。
        static CatModel BuildCat(Transform root, OiiaCatPoser poser, bool ghost)
        {
            var body = GetCatMaterial();
            var glow = GetGlowMaterial();
            GetMat("OiiaCat_Collar", new Color(1f, 0.8f, 0.25f), 0.6f, new Color(3f, 2.2f, 0.5f)); // 項圈的材質槽，匯入 FBX 時照名稱對應

            var model = DaoDunDogBuilder.Node(root, "Model", Vector3.zero);
            var source = ArtLibrary.Spawn(CatModelId, model);
            if (source == null) throw new InvalidOperationException("找不到模型 " + CatModelId + "（先跑 Art/Blender/assets/char/CH_OiiaCat.py）。");
            PrefabUtility.UnpackPrefabInstance(source, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var parts = source.transform.Cast<Transform>().ToDictionary(t => t.name);

            Transform Joint(Transform parent, string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = model.TransformPoint(at * Unit);
                return t;
            }
            Transform Attach(string name, Transform parent)
            {
                parts[name].SetParent(parent, true);
                return parts[name];
            }

            poser.model = model;
            poser.unit = Unit;
            poser.hipsRest = HipsAt;
            poser.waistRest = WaistAt;
            poser.chestRest = ChestAt;
            poser.headRest = NeckAt;
            poser.tailRest = TailAt;
            poser.tailSegment = TailLength * Unit / TailBones;
            poser.hips = Joint(model, "Hips", HipsAt);
            poser.waist = Joint(model, "Waist", WaistAt);
            poser.chest = Joint(model, "Chest", ChestAt);
            poser.head = Joint(model, "Head", NeckAt);
            poser.legs = new[] { ("FrontL", FrontLeg, -1f), ("FrontR", FrontLeg, 1f), ("HindL", HindLeg, -1f), ("HindR", HindLeg, 1f) }.Select(l =>
            {
                Vector3 Side(Vector3 v) => new Vector3(v.x * l.Item3, v.y, v.z);
                var leg = new OiiaCatPoser.Leg { socket = Side(l.Item2.socket), joint = Side(l.Item2.joint), ankle = Side(l.Item2.ankle), ground = Side(l.Item2.ground) };
                leg.upper = Joint(model, l.Item1 + "_Upper", leg.socket);
                leg.lower = Joint(model, l.Item1 + "_Lower", leg.joint);
                leg.foot = Joint(model, l.Item1 + "_Foot", leg.ankle);
                return leg;
            }).ToArray();
            poser.tail = Enumerable.Range(0, TailBones).Select(i => Joint(model, "Tail" + i, TailAt + Vector3.back * (TailLength / TailBones * i))).ToArray();

            var bones = new List<Transform> { poser.hips, poser.waist, poser.chest };
            foreach (var leg in poser.legs) bones.AddRange(new[] { leg.upper, leg.lower, leg.foot });
            Skin(Attach("Body", model), bones.ToArray(), p => BodyWeight(p / Unit));
            var tailPart = Attach("Tail", model);
            Vector3 tailOrigin = model.InverseTransformPoint(tailPart.position) / Unit;
            Skin(tailPart, poser.tail, p =>
            {
                float u = Mathf.Clamp((TailAt.z - (tailOrigin.z + p.z / Unit)) * TailBones / TailLength - 0.5f, 0f, TailBones - 1f);
                int k = Mathf.Min((int)u, TailBones - 2);
                return Weights((k, 1f - Mathf.SmoothStep(0f, 1f, u - k)), (k + 1, Mathf.SmoothStep(0f, 1f, u - k)));
            });

            Attach("Head", poser.head).name = "Skull"; // 骨頭已經叫 Head
            foreach (var name in new[] { "Teeth", "Whiskers" }) Attach(name, poser.head);
            poser.eyes = EyeParts.Select(n => Attach(n, poser.head).gameObject).ToArray();
            poser.jaw = Attach("Jaw", poser.head);
            Attach("JawTeeth", poser.jaw);
            poser.earL = Attach("Ear_L", poser.head);
            poser.earR = Attach("Ear_R", poser.head);
            var collar = Attach("Collar", poser.chest).gameObject;
            collar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(source);

            var cat = new CatModel { root = model, head = poser.head, collar = collar };
            var striped = new List<Renderer>();
            foreach (var pair in parts)
            {
                if (pair.Key == "Collar") continue;
                var r = pair.Value.GetComponent<Renderer>();
                bool rage = pair.Key == "Eyes_Rage", fur = FurParts.Contains(pair.Key) && !ghost; // 幻影的條紋不發光，只有眼睛
                cat.all.Add(r);
                if (fur) cat.fur.Add(r);
                if (fur || rage) striped.Add(r);
                if (pair.Key == "Whiskers" && !ghost)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    continue;
                }
                var skin = ghost ? GetPhantomMaterial() : body;
                r.sharedMaterials = fur || rage ? new[] { skin, glow } : new[] { skin };
                if (ghost) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < poser.eyes.Length; i++)
            {
                poser.eyes[i].GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                poser.eyes[i].SetActive(i == (ghost ? (int)OiiaCatEyes.Rage : 0));
            }
            poser.glowRenderers = striped.ToArray();
            if (ghost) poser.glowColor = new Color(2.2f, 1.8f, 4.2f, 1f);
            poser.spinTrails = ghost ? Array.Empty<TrailRenderer>() : new[]
            {
                SpinTrail(poser.tail[TailBones - 1], new Vector3(0f, 0f, -TailLength / TailBones), 0.11f),
                SpinTrail(poser.chest, new Vector3(0f, -0.25f, 0.55f), 0.09f),
                SpinTrail(poser.hips, new Vector3(0f, -0.55f, -0.45f), 0.09f),
            };
            collar.SetActive(false);
            return cat;
        }

        // 轉得快時拖出來的光弧（預設不畫，Poser 依轉速打開）
        static TrailRenderer SpinTrail(Transform bone, Vector3 at, float width)
        {
            var node = DaoDunDogBuilder.Node(bone, "SpinTrail", at * Unit);
            var trail = node.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.16f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, width * Unit), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(0.75f, 0.8f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.6f, 0.95f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.4f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            trail.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxMaterialPath);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        // ---------------------------------------------------------------- 骨頭權重

        static void Skin(Transform part, Transform[] bones, Func<Vector3, BoneWeight> weight)
        {
            var filter = part.GetComponent<MeshFilter>();
            var mesh = SkinnedMeshCopy.Save(filter.sharedMesh, SkinFolder, bones.Select(b => b.worldToLocalMatrix * part.localToWorldMatrix).ToArray(), weight);
            var skin = SkinnedMeshCopy.Replace(filter, mesh, bones, new Bounds(Vector3.zero, Vector3.one * 6f)); // 怎麼伸展都不會被視錐裁掉
            skin.quality = SkinQuality.Bone4;
        }

        static float Ramp(float from, float to, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, v));

        /// p：設計圖的公尺。骨頭順序：臀、腰、胸，再來每條腿 上段、下段、腳掌（左前、右前、左後、右後）。
        static BoneWeight BodyWeight(Vector3 p)
        {
            bool front = p.z > 0f;
            float x = Mathf.Abs(p.x), below = Ramp(0.74f, 0.56f, p.y), leg, lower, foot; // 肚子以下全是腿
            if (front)
            {
                leg = Mathf.Max(Ramp(1.32f, 0.92f, p.y) * Ramp(0.08f, 0.24f, x) * Ramp(0.46f, 0.22f, Mathf.Abs(p.z - 0.72f)), below);
                lower = Ramp(0.92f, 0.68f, p.y);
                foot = Ramp(0.34f, 0.18f, p.y);
            }
            else
            {
                leg = Mathf.Max(Ramp(1.62f, 1.05f, p.y) * Ramp(0.06f, 0.26f, x) * Ramp(0.62f, 0.34f, Mathf.Abs(p.z + 0.80f)), below);
                lower = Ramp(0.98f, 0.74f, p.y);
                foot = Ramp(0.52f, 0.34f, p.y);
            }
            int first = 3 + (front ? 0 : 6) + (p.x < 0f ? 0 : 3);
            float upper = leg * (1f - lower), low = leg * lower * (1f - foot), paw = leg * lower * foot, spine = 1f - leg;
            // 脊椎：胸口 → 腰 → 臀
            float toChest = Ramp(-0.02f, 0.52f, p.z), toHips = Ramp(-0.12f, -0.66f, p.z);
            return Weights((0, spine * toHips), (1, spine * Mathf.Max(0f, 1f - toChest - toHips)), (2, spine * toChest), (first, upper), (first + 1, low), (first + 2, paw));
        }

        // 取最重的四根，加起來是 1
        static BoneWeight Weights(params (int bone, float weight)[] all)
        {
            var top = all.OrderByDescending(w => w.weight).Take(4).ToArray();
            float sum = top.Sum(w => w.weight);
            var b = new BoneWeight { boneIndex0 = top[0].bone, weight0 = top[0].weight / sum };
            if (top.Length > 1) { b.boneIndex1 = top[1].bone; b.weight1 = top[1].weight / sum; }
            if (top.Length > 2) { b.boneIndex2 = top[2].bone; b.weight2 = top[2].weight / sum; }
            if (top.Length > 3) { b.boneIndex3 = top[3].bone; b.weight3 = top[3].weight / sum; }
            return b;
        }

        // ---------------------------------------------------------------- 材質（只在不存在時建立）

        static Material GetCatMaterial()
        {
            var mat = GetMat("OiiaCat_Body", Color.white, 0.12f);
            var fur = AssetDatabase.LoadAssetAtPath<Texture2D>(FurTexture);
            if (mat.GetTexture("_BaseMap") != fur)
            {
                mat.SetTexture("_BaseMap", fur);
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        /// 條紋的紅光：畫在毛皮上面的第二層，加算；顏色由 OiiaCatPoser 用 MaterialPropertyBlock 改（平常全黑 = 看不到）。
        static Material GetGlowMaterial()
        {
            string path = $"{MatDir}/OiiaCat_Glow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(FxMaterialPath)) { name = "OiiaCat_Glow" };
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexture));
            mat.SetColor("_BaseColor", Color.black);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// 幻影：紫色鬼火（草圖 OIIA-幻影），看得到花紋。
        static Material GetPhantomMaterial() => GetGhost("OiiaCat_Phantom", new Color(0.72f, 0.58f, 1.9f, 0.62f), 1f, 1.1f, 3.2f);

        /// 第二階段的殘影：單色，顏色由 BossPhaseVisual 改。
        static Material GetGhostMaterial() => GetGhost("OiiaCat_Ghost", new Color(1f, 0.15f, 0.12f, 0.45f), 0f, 1f, 2.5f);

        static Material GetGhost(string name, Color color, float fur, float rim, float rimPower)
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("BossFight/CatGhost");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && mat.shader == shader) return mat;
            var made = new Material(shader) { name = name };
            made.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FurTexture));
            made.SetColor("_BaseColor", color);
            made.SetFloat("_Fur", fur);
            made.SetFloat("_Rim", rim);
            made.SetFloat("_RimPower", rimPower);
            if (mat == null)
            {
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            EditorUtility.CopySerialized(made, mat); // 換掉舊的 Particles 材質，GUID 不變
            Object.DestroyImmediate(made);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- 碰撞、星星、鬼火

        /// 屁股與頭的受擊範圍：根物件的膠囊只蓋得住前半身。掛在骨頭底下，姿勢怎麼動都跟看到的身體一致。
        static void BuildCatHurtboxes(OiiaCatPoser poser, Object owner, int hurtLayer)
        {
            void Along(string name, Transform bone, Vector3 boneAt, Vector3 center, float radius, float length)
            {
                var c = DaoDunDogBuilder.Node(bone, name, Vector3.zero).gameObject.AddComponent<CapsuleCollider>();
                c.gameObject.layer = hurtLayer;
                c.isTrigger = true;
                c.direction = 2;
                c.center = (center - boneAt) * Unit;
                c.radius = radius * Unit;
                c.height = length * Unit;
                DaoDunDogBuilder.SetReference(c.gameObject.AddComponent<Core.Hurtbox>(), "owner", owner);
            }
            Along("HurtRear", poser.hips, HipsAt, new Vector3(0f, 1.25f, -0.55f), 0.72f, 1.9f);
            Along("HurtHead", poser.head, NeckAt, new Vector3(0f, 1.75f, 1.0f), 0.62f, 1.6f);
        }

        /// 擋住玩家的身體：軀幹一段（臀 → 胸）、頭一段。半徑照模型俯視的寬度。
        static BossBodyBlocker BuildCatBlocker(GameObject root, OiiaCatPoser poser, BossController boss)
        {
            var blocker = root.AddComponent<BossBodyBlocker>();
            var so = new SerializedObject(blocker);
            so.FindProperty("boss").objectReferenceValue = boss;
            var list = so.FindProperty("parts");
            var parts = new (Transform from, Vector3 a, Transform to, Vector3 b, float radius)[]
            {
                (poser.hips, new Vector3(0f, 0f, 0.10f), poser.chest, new Vector3(0f, 0f, 0.12f), 0.66f),
                (poser.head, Vector3.zero, poser.head, new Vector3(0f, 0f, 0.18f), 0.52f),
            };
            list.arraySize = parts.Length;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = list.GetArrayElementAtIndex(i);
                part.FindPropertyRelative("from").objectReferenceValue = parts[i].from;
                part.FindPropertyRelative("fromOffset").vector3Value = parts[i].a * Unit;
                part.FindPropertyRelative("to").objectReferenceValue = parts[i].to;
                part.FindPropertyRelative("toOffset").vector3Value = parts[i].b * Unit;
                part.FindPropertyRelative("radius").floatValue = parts[i].radius * Unit;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return blocker;
        }

        /// 幻影身上往上飄的鬼火與碎片（草圖 OIIA-幻影）：拉長的八面體，從身體冒出來、往上收尖。
        static void BuildPhantomFlames(Transform model)
        {
            var node = DaoDunDogBuilder.Node(model, "Flames", new Vector3(0f, 1.25f, -0.1f) * Unit);
            var fx = node.gameObject.AddComponent<ParticleSystem>();
            var main = fx.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = main.startSizeZ = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.18f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.32f, 1f, 0.75f), new Color(0.75f, 0.68f, 1f, 0.9f));
            main.startRotation3D = true;
            main.startRotationX = main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.prewarm = false;
            var emission = fx.emission;
            emission.rateOverTime = 46f;
            var shape = fx.shape;
            shape.shapeType = ParticleSystemShapeType.BoxShell;
            shape.scale = new Vector3(1.05f, 1.3f, 2.3f) * Unit;
            var velocity = fx.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
            velocity.x = velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var size = fx.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            var render = fx.GetComponent<ParticleSystemRenderer>();
            render.renderMode = ParticleSystemRenderMode.Mesh;
            render.mesh = GetFlameMesh();
            render.alignment = ParticleSystemRenderSpace.World;
            render.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(FxMaterialPath);
            render.shadowCastingMode = ShadowCastingMode.Off;
        }

        // 拉長的八面體：下面鈍、上面尖
        static Mesh GetFlameMesh()
        {
            string path = SkinFolder + "/GhostFlame.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            DaoDunDogBuilder.EnsureFolder(SkinFolder);
            Vector3 top = new Vector3(0f, 0.7f, 0f), bottom = new Vector3(0f, -0.3f, 0f);
            Vector3[] ring = { new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0f, -0.5f) };
            var points = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                points.AddRange(new[] { a, top, b, b, bottom, a });
            }
            mesh = new Mesh { name = "GhostFlame" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, points.Select(_ => new Vector2(0.5f, 0.5f)).ToList());
            mesh.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
