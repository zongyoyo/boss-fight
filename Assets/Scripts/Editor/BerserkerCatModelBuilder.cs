using System;
using System.Collections.Generic;
using System.Linq;
using BossFight.Boss;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的正式模型（Dec 24，CH_BerserkerCat）：把 FBX 的部件掛到 BerserkerCatPoser 擺姿勢的骨架上，軀幹、四肢、尾巴加骨頭權重。
    /// 關節位置跟 CH_BerserkerCat.py 開頭的常數一樣（那邊是 Blender 座標：x、z 反號），改一邊要改另一邊。
    /// </summary>
    public static partial class BerserkerCatBuilder
    {
        const string ModelId = "CH_BerserkerCat";
        const string FaceAimName = "FaceAim";
        const string SkinFolder = "Assets/Models/BerserkerCat/Meshes";

        static readonly Vector3 HipsAt = new Vector3(0f, 1.25f, 0f), ChestAt = new Vector3(0f, 2.05f, 0.05f), HeadAt = new Vector3(0f, 2.4f, 0.15f);
        static readonly Vector3 ShoulderAt = new Vector3(0.62f, 2.1f, 0.1f), HipAt = new Vector3(0.33f, 1.13f, 0f), TailAt = new Vector3(0f, 1.3f, -0.44f);
        const float UpperArm = 0.72f, Forearm = 0.68f, Thigh = 0.62f, Shin = 0.58f;
        const float TailSegment = 0.32f;
        const int ShardCount = 6;                   // 血月刃旁邊浮著幾片碎鐵
        const int TailCount = 7, TailRings = 3;     // 一節幾圈（炸毛時一圈凸、一圈凹）
        const float BellDrop = 0.64f;               // 柄尾離握點多遠
        const float JointBlend = 0.15f;             // 手肘、膝蓋上下各多長的一段混合

        const float FlashIntensity = 0.4f;          // 色票材質本來就亮，預兆閃光比膠囊佔位時低，閃的時候還看得到切面
        // 只有毛皮（和肩甲）跟著預兆閃光亮；布、刀、眼睛不閃
        static readonly string[] FlashParts =
        {
            "Torso", "Head", "Jaw", "Ear_L", "Ear_R", "Arm_L", "Arm_R", "Leg_L", "Leg_R", "Paw_L", "Paw_R", "Fist_L", "Fist_R", "Foot_L", "Foot_R", "Tail", "Pauldron",
        };

        // 外觀：+Z 是前方，支點在腳底。關節由 BerserkerCatPoser 每幀擺姿勢（手臂與雙腿是兩段式 IK）
        static void BuildModel(Transform root, BerserkerCatPoser poser, List<Renderer> flash, HazardBuilder.BerserkerFx fx)
        {
            // 獨立材質槽：匯入 FBX 時照名稱對應
            GetMat("BerserkerCat_Eye", new Color(1f, 0.85f, 0.3f), 0.8f, new Color(1.2f, 0.95f, 0.3f));
            GetMat("BerserkerCat_Pupil", new Color(0.02f, 0.005f, 0.005f), 0.2f);        // 黑色細瞳，襯在發紅光的眼睛上
            GetMat("BerserkerCat_Crack", new Color(0.3f, 0.04f, 0.02f), 0.3f);           // 刀上發光的部分，紅光由 BerserkerCatBlade 加

            Transform Joint(Transform parent, string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = root.TransformPoint(at);
                return t;
            }
            var model = Joint(root, "Model", Vector3.zero);
            var source = ArtLibrary.Spawn(ModelId, model);
            if (source == null) throw new InvalidOperationException("找不到模型 " + ModelId + "（先跑 Art/Blender/assets/char/CH_BerserkerCat.py）。");
            PrefabUtility.UnpackPrefabInstance(source, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var parts = source.transform.Cast<Transform>().ToDictionary(t => t.name);

            // 照模型裡的位置掛上去
            Transform Attach(string name, Transform parent)
            {
                parts[name].SetParent(parent, true);
                return parts[name];
            }
            // 以關節為原點的部件（手、腳、刀）：模型裡放在預覽的位置，掛上去時歸零
            Transform Mount(string name, Transform parent)
            {
                parts[name].SetParent(parent, false);
                parts[name].localPosition = Vector3.zero;
                return parts[name];
            }

            var hips = Joint(model, "Hips", HipsAt);
            var chest = Joint(hips, "Chest", ChestAt);
            var head = Joint(chest, "Head", HeadAt);
            Joint(head, FaceAimName, new Vector3(0f, 2.68f, 0.55f)); // 演出的臉部特寫看這裡（頭的支點在脖子）
            Attach("Belt", hips);
            SkinPart(Attach("Torso", hips), new[] { hips, chest }, p => Split(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.72f, p.y))));

            BerserkerCatPoser.Limb Limb(Transform parent, string s, float side, Vector3 at, float upperLength, float lowerLength, string part, string[] names)
            {
                at.x *= side;
                var upper = Joint(parent, names[0] + s, at);
                var lower = Joint(upper, names[1] + s, at + Vector3.down * upperLength);
                var end = Joint(lower, names[2] + s, at + Vector3.down * (upperLength + lowerLength));
                SkinPart(Attach(part + "_" + s, upper), new[] { upper, lower },
                         p => Split(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-upperLength + JointBlend, -upperLength - JointBlend, p.y))));
                return new BerserkerCatPoser.Limb { upper = upper, lower = lower, end = end };
            }
            string[] arm = { "Shoulder", "Elbow", "Hand" }, leg = { "Hip", "Knee", "Foot" };
            poser.armL = Limb(chest, "L", -1f, ShoulderAt, UpperArm, Forearm, "Arm", arm);
            poser.armR = Limb(chest, "R", 1f, ShoulderAt, UpperArm, Forearm, "Arm", arm);
            poser.legL = Limb(hips, "L", -1f, HipAt, Thigh, Shin, "Leg", leg);
            poser.legR = Limb(hips, "R", 1f, HipAt, Thigh, Shin, "Leg", leg);
            poser.pawL = Mount("Paw_L", poser.armL.end);
            poser.pawR = Mount("Paw_R", poser.armR.end);
            poser.fistL = Mount("Fist_L", poser.armL.end);
            poser.fistR = Mount("Fist_R", poser.armR.end);
            Mount("Foot_L", poser.legL.end);
            Mount("Foot_R", poser.legR.end);
            poser.pawR.gameObject.SetActive(false); // 右手拿著刀、左手空著
            poser.fistL.gameObject.SetActive(false);

            var tail = new Transform[TailCount];
            for (int i = 0; i < TailCount; i++) tail[i] = Joint(i == 0 ? hips : tail[i - 1], "Tail" + i, TailAt + Vector3.back * (TailSegment * i));
            poser.tail = tail;
            poser.tailSkin = BuildTail(Attach("Tail", hips), tail, poser.tailBristlePuff);

            Attach("Head", head);
            poser.earL = Attach("Ear_L", head);
            poser.earR = Attach("Ear_R", head);
            poser.jaw = Attach("Jaw", head);
            poser.eyes = new[] { Attach("Eye_L", head), Attach("Eye_R", head) }.Select(t => t.GetComponent<Renderer>()).ToArray();
            poser.roundPupils = new[] { Attach("Pupil_L", head).gameObject, Attach("Pupil_R", head).gameObject };
            poser.slitPupils = new[] { Attach("Slit_L", head).gameObject, Attach("Slit_R", head).gameObject };
            poser.eyelids = new[] { Attach("Lid_L", head).gameObject, Attach("Lid_R", head).gameObject };
            poser.pauldron = Attach("Pauldron", chest);
            poser.clothFront = Attach("Cloth_F", hips);
            poser.clothBack = Attach("Cloth_B", hips);

            // 第二階段的毛刺：跟著各自的關節，平常縮成 0
            poser.bristleFur = new[]
            {
                Attach("Bristle_Chest", chest), Attach("Bristle_Head", head), Attach("Bristle_Arm_L", poser.armL.upper), Attach("Bristle_Arm_R", poser.armR.upper),
                Attach("Bristle_Leg_L", poser.legL.upper), Attach("Bristle_Leg_R", poser.legR.upper),
            }.Select(t => t.gameObject).ToArray();

            // 重刃刀：支點 = 右手握的位置，+Y 刀尖、+Z 刃口。擲刃、刀月複製的是 SwordModel（外觀由它身上的 BerserkerCatBlade 管，場上的刀照名字找 Bell）
            var sword = Joint(model, "Sword", Vector3.zero);
            var swordModel = Joint(sword, "SwordModel", Vector3.zero);
            Vector3 gripAt = parts["Sword"].localPosition;
            Mount("Sword", swordModel);
            // 刀的部件：保留離握點的位置（碎鐵片各有自己的中心）
            Transform MountSword(string name)
            {
                Vector3 at = parts[name].localPosition - gripAt;
                Mount(name, swordModel).localPosition = at;
                return parts[name];
            }
            var spine = Mount("Spine", swordModel);
            var blade = Mount("Blade", swordModel).GetComponent<Renderer>();
            var moon = Mount("Moon", swordModel).GetComponent<Renderer>();
            var swordBlade = BuildBlade(swordModel, MountSword, spine, blade, moon, fx);
            var bell = Mount("Bell", swordModel);
            bell.localPosition = Vector3.down * BellDrop;
            Object.DestroyImmediate(source);

            poser.model = model;
            poser.hips = hips;
            poser.chest = chest;
            poser.head = head;
            poser.sword = sword;
            poser.swordModel = swordModel.gameObject;
            poser.blade = new[] { blade, moon };
            poser.swordBlade = swordBlade;
            poser.eyeLight = BuildEyeLight(head);
            poser.eyeTrails = poser.eyes.Select(e => BuildEyeTrail(e.transform, head, fx.additive)).ToArray();
            poser.bell = bell;
            foreach (var g in poser.bristleFur.Concat(poser.slitPupils).Concat(poser.eyelids)) g.SetActive(false);
            foreach (var r in poser.eyes) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var name in FlashParts) flash.Add(parts[name].GetComponent<Renderer>());

            var pose = poser.stancePoses[(int)BerserkerCatStance.None];
            sword.localPosition = pose.grip;
            sword.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(pose.edgeDirection, pose.bladeDirection.normalized).normalized, pose.bladeDirection.normalized);
        }

        // 刀的外觀：平常的鐵刀（刀背、刀身、裂紋）與炸開後的血月刃（刀身、發光的刃口與熱區、碎鐵片、火星）
        static BerserkerCatBlade BuildBlade(Transform swordModel, Func<string, Transform> mount, Transform spine, Renderer blade, Renderer moon, HazardBuilder.BerserkerFx fx)
        {
            var crack = mount("Crack").GetComponent<Renderer>();
            var glow = mount("MoonGlow").GetComponent<Renderer>();
            var heat = mount("MoonHeat").GetComponent<Renderer>();
            var shards = new List<Transform>();
            for (int i = 1; i <= ShardCount; i++) shards.Add(mount($"Shard_{i}"));
            var embers = BuildEmbers(swordModel, fx.additive);

            var look = swordModel.gameObject.AddComponent<BerserkerCatBlade>();
            var moonParts = new List<GameObject> { moon.gameObject, glow.gameObject, heat.gameObject };
            moonParts.AddRange(shards.Select(s => s.gameObject));
            var so = new SerializedObject(look);
            SetObjects(so.FindProperty("ironParts"), new Object[] { spine.gameObject, blade.gameObject });
            SetObjects(so.FindProperty("moonParts"), moonParts.ToArray());
            SetObjects(so.FindProperty("shards"), shards.ToArray());
            so.FindProperty("cracks").objectReferenceValue = crack;
            so.FindProperty("glow").objectReferenceValue = glow;
            so.FindProperty("heat").objectReferenceValue = heat;
            so.FindProperty("embers").objectReferenceValue = embers;
            SetObjects(so.FindProperty("ironFx"), new Object[] { LoadFx<TimedFx>(SlashFxPath), LoadFx<TimedFx>(RingFxPath), fx.thrust });
            SetObjects(so.FindProperty("moonFx"), new Object[] { fx.moonSlash, fx.moonRing, fx.moonThrust });
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (var r in new[] { crack, glow, heat }) r.shadowCastingMode = ShadowCastingMode.Off;
            crack.gameObject.SetActive(false);
            embers.gameObject.SetActive(false);
            foreach (var g in moonParts) g.SetActive(false);
            return look;
        }

        static void SetObjects(SerializedProperty list, Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // 血月刃冒的火星：沿著刃口出生、留在世界座標，揮刀時拖在後面
        static ParticleSystem BuildEmbers(Transform swordModel, Material additive)
        {
            var node = DaoDunDogBuilder.Node(swordModel, "Embers", new Vector3(0f, 1.6f, 0.42f));
            var ps = node.gameObject.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.16f, 0.05f, 1f), new Color(1f, 0.42f, 0.12f, 1f));
            main.gravityModifier = -0.08f; // 慢慢往上飄
            main.maxParticles = 160;
            main.playOnAwake = true;
            var emission = ps.emission;
            emission.rateOverTime = 14f;
            emission.rateOverDistance = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.06f, 2.5f, 0.3f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = node.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = additive;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        // 第二階段的紅眼照在臉上的光（範圍只到臉，不投影子）
        static Light BuildEyeLight(Transform head)
        {
            var node = DaoDunDogBuilder.Node(head, "EyeLight", Vector3.zero);
            node.position = head.TransformPoint(new Vector3(0f, 0.5f, 0.75f));
            var light = node.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.08f, 0.05f);
            light.range = 1.1f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        // 第二階段的眼睛拖出的紅色光軌（預設不畫，Poser 在細瞳時打開）
        static TrailRenderer BuildEyeTrail(Transform eye, Transform head, Material additive)
        {
            var node = DaoDunDogBuilder.Node(head, eye.name.Replace("Eye", "EyeTrail"), Vector3.zero);
            node.position = eye.position + head.forward * 0.02f;
            var trail = node.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.minVertexDistance = 0.04f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.075f), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.1f, 0.05f), 0f), new GradientColorKey(new Color(0.7f, 0f, 0.02f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            trail.sharedMaterial = additive;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
            return trail;
        }

        // ---------------------------------------------------------------- 骨頭權重

        static BoneWeight Split(float second) => second > 0.5f
            ? new BoneWeight { boneIndex0 = 1, weight0 = second, boneIndex1 = 0, weight1 = 1f - second }
            : new BoneWeight { boneIndex0 = 0, weight0 = 1f - second, boneIndex1 = 1, weight1 = second };

        static SkinnedMeshRenderer SkinPart(Transform part, Transform[] bones, Func<Vector3, BoneWeight> weight)
        {
            var filter = part.GetComponent<MeshFilter>();
            var mesh = SkinnedMeshCopy.Save(filter.sharedMesh, SkinFolder, bones.Select(b => b.worldToLocalMatrix * part.localToWorldMatrix).ToArray(), weight);
            var bounds = mesh.bounds;
            bounds.Expand(1.2f); // 手腳彎過去也不會被視錐裁掉
            return SkinnedMeshCopy.Replace(filter, mesh, bones, bounds);
        }

        /// 尾巴：每節關節的中段權重全給那一節、關節處平滑混合。blend shape「Puff」是炸毛：一圈凸得多、一圈凸得少，變成一根瓶刷。
        static SkinnedMeshRenderer BuildTail(Transform part, Transform[] bones, float puff)
        {
            var skin = SkinPart(part, bones, p =>
            {
                float u = Mathf.Clamp(-p.z / TailSegment - 0.5f, 0f, bones.Length - 1f);
                int k = Mathf.Min((int)u, bones.Length - 2);
                float t = Mathf.SmoothStep(0f, 1f, u - k);
                return t > 0.5f ? new BoneWeight { boneIndex0 = k + 1, weight0 = t, boneIndex1 = k, weight1 = 1f - t }
                                : new BoneWeight { boneIndex0 = k, weight0 = 1f - t, boneIndex1 = k + 1, weight1 = t };
            });
            var mesh = skin.sharedMesh;
            var deltas = mesh.vertices.Select(v =>
            {
                int ring = Mathf.RoundToInt(-v.z * TailRings / TailSegment);
                return new Vector3(v.x, v.y, 0f) * (puff * (ring % 2 != 0 ? 1.25f : 0.7f));
            }).ToArray();
            mesh.ClearBlendShapes();
            mesh.AddBlendShapeFrame("Puff", 100f, deltas, null, null);
            EditorUtility.SetDirty(mesh);
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * (TailSegment * TailCount * 2.4f)); // 尾巴往哪邊彎都包得住
            return skin;
        }
    }
}
