using BossFight.Core;
using BossFight.Hub;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// Tools > Hub > Build Photo Mode：營火的拍照模式（Dec 4）。
    /// 資產 ScriptableObjects/Hub/PhotoMode.asset（沒有才建）；營火底下的 `PhotoMode` 物件（每次重建：PhotoMode 元件與拍照鏡頭 `PhotoCamera`，
    /// 鏡頭平常優先度 0、鏡頭設定照營火站點鏡頭），接上 HubManager、Campfire、VillageChief、GamePause，並把 HubManager.photoMode 接回來。
    /// Build Hub 在建介面之前會跑；從選單跑時接著重建介面裡的拍照模式（HubUIBuilder.BuildPhotoModeInScene）並存檔。
    /// </summary>
    public static class PhotoModeBuilder
    {
        public const string DataPath = HubBuilder.DataDir + "/PhotoMode.asset";
        const string ObjectName = "PhotoMode";

        [MenuItem("Tools/Hub/Build Photo Mode")]
        public static void BuildFromMenu()
        {
            var photo = Build();
            if (photo == null) return;
            HubUIBuilder.BuildPhotoModeInScene();
            EditorSceneManager.SaveScene(photo.gameObject.scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = photo.gameObject;
        }

        public static PhotoMode Build()
        {
            var hub = Object.FindAnyObjectByType<HubManager>();
            var campfire = Object.FindAnyObjectByType<Campfire>();
            if (hub == null || campfire == null || campfire.StationCamera == null)
            {
                Debug.LogError("[PhotoMode] 需要場景裡的 HubManager 與有站點鏡頭的 Campfire（Tools > Hub > Build Hub）。");
                return null;
            }
            var data = AssetDatabase.LoadAssetAtPath<PhotoModeData>(DataPath);
            if (data == null)
            {
                DaoDunDogBuilder.EnsureFolder(HubBuilder.DataDir);
                data = ScriptableObject.CreateInstance<PhotoModeData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            var old = campfire.transform.Find(ObjectName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ObjectName);
            root.transform.SetParent(campfire.transform, false);

            var station = campfire.StationCamera;
            var camGo = new GameObject("PhotoCamera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.SetPositionAndRotation(station.transform.position, station.transform.rotation);
            var cam = camGo.AddComponent<CinemachineCamera>();
            cam.Priority = 0; // 比站點鏡頭（進介面時 20）與自由視角（10）都低，進入拍照模式時才調高
            cam.Lens = station.Lens;

            var photo = root.AddComponent<PhotoMode>();
            var so = new SerializedObject(photo);
            so.FindProperty("data").objectReferenceValue = data;
            so.FindProperty("hub").objectReferenceValue = hub;
            so.FindProperty("campfire").objectReferenceValue = campfire;
            so.FindProperty("chief").objectReferenceValue = Object.FindAnyObjectByType<VillageChief>();
            so.FindProperty("pause").objectReferenceValue = Object.FindAnyObjectByType<GamePause>();
            so.FindProperty("photoCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();
            DaoDunDogBuilder.SetReference(hub, "photoMode", photo);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[PhotoMode] 拍照模式已建立：{DataPath}");
            return photo;
        }
    }
}
