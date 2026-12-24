using System;
using System.Collections.Generic;
using System.Linq;
using BossFight.Core;
using BossFight.Hub;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 村長的正式模型（Dec 23，CH_Chief，照 Art/草圖/村長）：把 FBX 的部件掛成骨架、斗篷與鬍子加骨頭權重、提燈放點光源，
    /// 接好 VillageChiefPoser。HubBuilder 建村長時呼叫 Dress；只改模型時跑 Tools > Hub > Build Chief（原地重建外觀並存檔）。
    /// 站點、對話、碰撞與頭上標記的物件都不在這裡重建。
    /// </summary>
    public static class ChiefBuilder
    {
        const string ModelId = "CH_Chief";
        const string MeshFolder = "Assets/Models/Chief/Meshes";
        const string ModelName = "Model";
        /// <summary>到兜帽尖的身高 (m)，使用者決定。</summary>
        public const float Height = 1.8f;
        /// <summary>臉的高度 (m)：休息區醒來的鏡頭看這裡。</summary>
        public const float FaceHeight = 1.4f;
        const float MarkerGap = 0.42f;      // 頭上「!」「?」離兜帽尖多高
        const float BodyRadius = 0.5f;      // 擋路的膠囊：比斗篷下擺窄一點，走近時不會覺得被空氣擋住

        static readonly Vector3 Waist = new Vector3(0f, 0.42f, -0.02f); // CH_Chief.py 的 WAIST

        // 斗篷：背後往兩側一圈骨頭（0° = 背後，正值往村長的右手邊），權重從肩線往下擺漸增
        static readonly float[] CapeAngles = { -132f, -88f, -44f, 0f, 44f, 88f, 132f };
        const float CapeCenterZ = -0.03f, CapeTop = 0.6f, CapeSpan = 0.8f;
        static readonly Vector2 CapeShoulder = new Vector2(0.31f, 0.28f), CapeHem = new Vector2(0.68f, 0.55f);
        const float CapeShoulderY = 0.52f, CapeHemY = -0.22f;
        // 鬍子：下巴底下兩節（下巴本地）
        static readonly Vector3[] BeardJoints = { new Vector3(0f, -0.08f, 0.22f), new Vector3(0f, -0.30f, 0.30f), new Vector3(0f, -0.56f, 0.31f) };

        [MenuItem("Tools/Hub/Build Chief")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetActiveScene();
            var chief = scene.path == HubBuilder.ScenePath ? Object.FindAnyObjectByType<VillageChief>() : null;
            if (chief == null)
            {
                Debug.LogWarning("[Hub] 請先開啟有村長的 Hub 場景。");
                return;
            }
            Dress(chief);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hub] 村長的模型已重建。");
        }

        /// <summary>（重新）建立村長的外觀與動作；DialogueSession 之後才建立時由 HubUIBuilder 再呼叫 WireSession。</summary>
        public static void Dress(VillageChief chief)
        {
            var root = chief.transform;
            var old = root.Find(ModelName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var body = GetOrAdd<CapsuleCollider>(root.gameObject);
            body.radius = BodyRadius;
            body.height = Height;
            body.center = Vector3.up * (Height * 0.5f);
            var marker = Child(root, "MarkerAnchor");
            marker.localPosition = Vector3.up * (Height + MarkerGap);
            DaoDunDogBuilder.SetReference(chief, "markerAnchor", marker);
            var wake = root.Find("WakeFace"); // 休息區醒來的鏡頭（PrologueCutsceneBuilder）
            if (wake != null) wake.localPosition = Vector3.up * FaceHeight;

            var model = Child(root, ModelName);
            var source = ArtLibrary.Spawn(ModelId, model);
            if (source == null) throw new InvalidOperationException("找不到模型 " + ModelId + "（先跑 Art/Blender/assets/char/CH_Chief.py）。");
            PrefabUtility.UnpackPrefabInstance(source, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var parts = source.transform.Cast<Transform>().ToDictionary(t => t.name);

            var torso = Child(model, "Torso");
            torso.localPosition = Waist;
            Transform Attach(string name, Transform parent)
            {
                parts[name].SetParent(parent, true);
                return parts[name];
            }
            Attach("Body", torso);
            var cape = Attach("Cape", torso);
            var legs = new[] { Attach("Leg_L", model), Attach("Leg_R", model) };
            var armRight = Attach("Arm_R", torso);
            var armLeft = Attach("Arm_L", torso);
            var foreLeft = Attach("Fore_L", armLeft);
            var head = Attach("Head", torso);
            var lids = new[] { Attach("Lid_L", head), Attach("Lid_R", head) };
            foreach (var lid in lids) lid.localScale = Vector3.zero; // 模型的眼皮是閉著的；張開時收掉，眨眼由 VillageChiefPoser 放出來
            var brows = new[] { Attach("Brow_L", head), Attach("Brow_R", head) };
            var jaw = Attach("Jaw", head);
            var staff = Attach("Staff", model);
            var lantern = Attach("Lantern", staff);
            Object.DestroyImmediate(source);

            var dangles = new List<VillageChiefPoser.Dangle>();
            BuildCape(torso, cape, dangles);
            BuildBeard(jaw, dangles);
            dangles.Add(new VillageChiefPoser.Dangle { bone = lantern, tip = Vector3.down * 0.3f, gravity = 1f, stiffness = 34f, damping = 1.6f, wind = 0.006f });

            var layout = AssetDatabase.LoadAssetAtPath<HubLayoutData>(HubBuilder.LayoutPath);
            var light = Child(lantern, "LanternLight").gameObject.AddComponent<Light>();
            light.transform.localPosition = Vector3.down * 0.26f;
            light.type = LightType.Point;
            light.color = layout.lanternLightColor;
            light.intensity = layout.chiefLanternIntensity;
            light.range = layout.chiefLanternRange;
            light.shadows = LightShadows.None;

            Wire(chief, dangles, light, model, torso, head, jaw, legs, lids, brows, armLeft, foreLeft, armRight, staff);
            WireSession(chief, Object.FindAnyObjectByType<DialogueSession>());
        }

        /// <summary>接上對話管道（嘴巴與手勢）；HubUIBuilder 重建 DialogueSession 後也會呼叫。</summary>
        public static void WireSession(VillageChief chief, DialogueSession session)
        {
            var poser = chief != null ? chief.GetComponent<VillageChiefPoser>() : null;
            if (poser != null) DaoDunDogBuilder.SetReference(poser, "session", session);
        }

        // ---------------------------------------------------------------- 會飄的布

        static void BuildCape(Transform torso, Transform cape, List<VillageChiefPoser.Dangle> dangles)
        {
            var bones = new Transform[CapeAngles.Length + 1];
            bones[0] = torso;
            for (int i = 0; i < CapeAngles.Length; i++)
            {
                var direction = CapeDirection(CapeAngles[i]);
                Vector3 At(Vector2 r, float y) => new Vector3(direction.x * r.x, y, CapeCenterZ + direction.z * r.y);
                var pivot = At(CapeShoulder, CapeShoulderY);
                var bone = bones[i + 1] = Child(torso, "Cape_" + i);
                bone.localPosition = pivot;
                dangles.Add(new VillageChiefPoser.Dangle
                {
                    bone = bone, tip = At(CapeHem, CapeHemY) - pivot, gravity = 0.05f, stiffness = 62f, damping = 7f, wind = 0.022f,
                    inward = -direction, inwardLimit = 0.03f,
                });
            }
            Skin(cape, bones, p =>
            {
                float w = Mathf.Pow(Mathf.Clamp01((CapeTop - p.y) / CapeSpan), 1.25f);
                float angle = Mathf.Atan2(p.x, -(p.z - CapeCenterZ)) * Mathf.Rad2Deg;
                float at = Mathf.Clamp((angle - CapeAngles[0]) / (CapeAngles[1] - CapeAngles[0]), 0f, CapeAngles.Length - 1);
                int k = Mathf.Min((int)at, CapeAngles.Length - 2);
                float t = at - k;
                return Sorted((0, 1f - w), (k + 1, w * (1f - t)), (k + 2, w * t));
            });
        }

        static Vector3 CapeDirection(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, -Mathf.Cos(degrees * Mathf.Deg2Rad));

        static void BuildBeard(Transform jaw, List<VillageChiefPoser.Dangle> dangles)
        {
            var bones = new Transform[BeardJoints.Length];
            bones[0] = jaw;
            for (int i = 1; i < bones.Length; i++)
            {
                var bone = bones[i] = Child(i == 1 ? jaw : bones[i - 1], "Beard_" + i);
                bone.localPosition = BeardJoints[i - 1] - (i == 1 ? Vector3.zero : BeardJoints[i - 2]);
                dangles.Add(new VillageChiefPoser.Dangle
                {
                    bone = bone, tip = BeardJoints[i] - BeardJoints[i - 1], gravity = i == 1 ? 0.45f : 0.6f, stiffness = 80f, damping = 8f, wind = 0.006f,
                    inward = Vector3.back, inwardLimit = 0.015f,
                });
            }
            Skin(jaw, bones, p =>
            {
                float at = Mathf.Clamp(Mathf.InverseLerp(BeardJoints[0].y + 0.05f, BeardJoints[1].y - 0.05f, p.y) * (bones.Length - 1), 0f, bones.Length - 1);
                int k = Mathf.Min((int)at, bones.Length - 2);
                return Sorted((k, 1f - (at - k)), (k + 1, at - k));
            });
        }

        // Unity 要權重由大到小
        static BoneWeight Sorted(params (int bone, float weight)[] pairs)
        {
            Array.Sort(pairs, (a, b) => b.weight.CompareTo(a.weight));
            var result = new BoneWeight { boneIndex0 = pairs[0].bone, weight0 = pairs[0].weight };
            if (pairs.Length > 1) { result.boneIndex1 = pairs[1].bone; result.weight1 = pairs[1].weight; }
            if (pairs.Length > 2) { result.boneIndex2 = pairs[2].bone; result.weight2 = pairs[2].weight; }
            return result;
        }

        static void Skin(Transform part, Transform[] bones, Func<Vector3, BoneWeight> weight)
        {
            var filter = part.GetComponent<MeshFilter>();
            var bind = bones.Select(b => b.worldToLocalMatrix * part.localToWorldMatrix).ToArray();
            var mesh = SkinnedMeshCopy.Save(filter.sharedMesh, MeshFolder, bind, weight);
            var bounds = mesh.bounds;
            bounds.Expand(0.8f); // 飄起來時不會被視錐裁掉
            SkinnedMeshCopy.Replace(filter, mesh, bones, bounds);
        }

        // ---------------------------------------------------------------- 接線

        static void Wire(VillageChief chief, List<VillageChiefPoser.Dangle> dangles, Light light, Transform model, Transform torso, Transform head, Transform jaw,
                         Transform[] legs, Transform[] lids, Transform[] brows, Transform armLeft, Transform foreLeft, Transform armRight, Transform staff)
        {
            var so = new SerializedObject(GetOrAdd<VillageChiefPoser>(chief.gameObject));
            void Set(string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
            void Array(string field, Transform[] values)
            {
                var p = so.FindProperty(field);
                p.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            Set("chief", chief);
            Set("model", model);
            Set("torso", torso);
            Set("head", head);
            Set("jaw", jaw);
            Array("legs", legs);
            Array("lids", lids);
            Array("brows", brows);
            Set("armLeft", armLeft);
            Set("foreLeft", foreLeft);
            so.FindProperty("pawLeft").vector3Value = new Vector3(0.2f, -0.03f, 0.2f); // 手肘到手掌（CH_Chief.py 的 ELBOW_L → wrist）
            Set("armRight", armRight);
            Set("staff", staff);
            Set("lantern", light);
            var list = so.FindProperty("dangles");
            list.arraySize = dangles.Count;
            for (int i = 0; i < dangles.Count; i++)
            {
                var p = list.GetArrayElementAtIndex(i);
                var d = dangles[i];
                p.FindPropertyRelative("bone").objectReferenceValue = d.bone;
                p.FindPropertyRelative("tip").vector3Value = d.tip;
                p.FindPropertyRelative("gravity").floatValue = d.gravity;
                p.FindPropertyRelative("stiffness").floatValue = d.stiffness;
                p.FindPropertyRelative("damping").floatValue = d.damping;
                p.FindPropertyRelative("wind").floatValue = d.wind;
                p.FindPropertyRelative("inward").vector3Value = d.inward;
                p.FindPropertyRelative("inwardLimit").floatValue = d.inwardLimit;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();
    }
}
