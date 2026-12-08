using System;
using System.Collections.Generic;
using System.IO;
using BossFight.Core;
using BossFight.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的 Boss 戰場景（T35，`docs/boss-berserker-cat.md`）：Tools > Berserker Cat > Build Arena。
    /// 1. 把 `Prologue.unity` 整份複製成 `BerserkerCatArena.unity`（使用者決定：場地先沿用序章，之後再換）；場景已存在時覆寫內容、保留 .meta（GUID 不變）。
    /// 2. 拿掉序章專屬的物件：教學、菊花與小樹精、大樹守衛的戰鬥與 UI、序章演出、序章結局、Debug 工具、菊花的土包與守衛重複挑戰的出生點，
    ///    以及序章的輸入鎖仲裁（`Prologue` 物件；T36 起由 BattleManager 自己上鎖，跟 BossArena 一樣）。
    ///    保留佈景（Level：地面、森林、草叢、遠山、隱形牆）、天色與後處理、主光、鏡頭、PlayerSpawner、GameOptions、AudioManager、SceneFlow。
    /// 3. Boss 定義 `Progression/Bosses/BerserkerCat.asset`（id berserker_cat；首通獎勵 T46 起寫在資產裡：技能點 ×3；Dec 4 起擊敗 OIIA 貓才解鎖、上鎖時只是變灰），加進 GameDatabase.bosses 排在 OIIA 貓後面。
    /// 4. 接著重建這個場景的戰鬥（BerserkerCatBuilder.BuildInScene，T36：狂戰貓、BattleManager、戰鬥 UI、BossArena 版 ESC 選單、開發者工具）、存檔，
    ///    把場景排進 Build Settings（Title、Hub、BossArena、Prologue 之後）。之後各任務在這個場景加的物件也由 BuildInScene 接著建。
    /// 5. 最後把序章的佈景換成熔岩山頂（BerserkerCatSceneryBuilder：黑紅色山頂、熔岩裂痕、懸崖沒有空氣牆、雷雨、掉進虛空）。
    /// 開始前目前的場景要先存檔（不跳對話框，背景跑 CLI 時會卡住主執行緒）。
    /// </summary>
    public static class BerserkerCatArenaBuilder
    {
        public const string ScenePath = "Assets/Scenes/BerserkerCatArena.unity";
        public const string SceneName = "BerserkerCatArena";
        public const string DefinitionPath = "Assets/ScriptableObjects/Progression/Bosses/BerserkerCat.asset";
        const string OiiaDefinitionPath = "Assets/ScriptableObjects/Progression/Bosses/OiiaCat.asset";
        const string DatabasePath = "Assets/ScriptableObjects/Progression/GameDatabase.asset";

        // 序章專屬、狂戰貓場景用不到的根物件
        static readonly string[] RemovedRoots =
        {
            "Tutorial", "PrologueActors", "PrologueActorsUI", "ActorAnchors", "GuardianBattle", "GuardianUI", "GuardianResultUI",
            "PrologueCutscenes", "ChallengeSkipPrompt", "DebugTools", "Prologue",
        };

        // 根物件底下序章專屬的子物件（路徑）
        static readonly string[] RemovedChildren = { "Level/MentorSoil", "Spawns/GuardianChallenge" };

        [MenuItem("Tools/Berserker Cat/Build Arena")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("請先停止 Play。");
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                if (EditorSceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("目前的場景有未存的變更，請先存檔再建立狂戰貓場景。");
            }

            CopyPrologueScene();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            StripPrologue(scene);
            var definition = EnsureDefinition();
            BerserkerCatBuilder.BuildInScene(); // 狂戰貓與戰鬥流程；ESC 選單（BossArena 版）也會重接 SceneFlow（prologueSkippable 依場景路徑關掉）與 PlayerSpawner
            BerserkerCatSceneryBuilder.Build(); // 熔岩山頂：換掉序章的佈景與天色，雷雨與掉進虛空
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BerserkerCat] 狂戰貓場景已建立：{ScenePath}（複製自序章，狂戰貓與戰鬥流程已接上）；Boss 定義 {definition.id}（開發者模式才列進傳送門）");
        }

        // 整份複製序章場景；已存在時直接覆寫檔案內容，保留 .meta（Build Settings 與其他引用不斷）
        static void CopyPrologueScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                if (!AssetDatabase.CopyAsset(PrologueBuilder.ScenePath, ScenePath)) throw new InvalidOperationException($"無法複製 {PrologueBuilder.ScenePath}。");
                return;
            }
            File.Copy(PrologueBuilder.ScenePath, ScenePath, true);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
        }

        static void StripPrologue(UnityEngine.SceneManagement.Scene scene)
        {
            var roots = new Dictionary<string, GameObject>();
            foreach (var root in scene.GetRootGameObjects()) roots[root.name] = root;

            foreach (var name in RemovedRoots)
            {
                if (roots.TryGetValue(name, out var go)) Object.DestroyImmediate(go);
                else Debug.LogWarning($"[BerserkerCat] 序章場景裡沒有 {name}，略過。");
            }
            foreach (var path in RemovedChildren)
            {
                int slash = path.IndexOf('/');
                if (roots.TryGetValue(path.Substring(0, slash), out var parent))
                {
                    var child = parent.transform.Find(path.Substring(slash + 1));
                    if (child != null) Object.DestroyImmediate(child.gameObject);
                }
            }

            // 出生點清單：拿掉被刪掉的點（守衛重複挑戰）
            var spawner = PlayerSpawnerBuilder.Find();
            if (spawner != null)
            {
                var list = new SerializedObject(spawner).FindProperty("spawnPoints");
                var kept = new List<(string, Transform)>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    var element = list.GetArrayElementAtIndex(i);
                    var point = element.FindPropertyRelative("point").objectReferenceValue as Transform;
                    if (point != null) kept.Add((element.FindPropertyRelative("id").stringValue, point));
                }
                PlayerSpawnerBuilder.SetSpawnPoints(spawner, kept.ToArray());
            }
        }

        // Title、Hub、BossArena、Prologue 的順序照 HubBuilder，狂戰貓排在後面
        static void AddToBuildSettings()
        {
            HubBuilder.SetBuildScenes();
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        internal static BossDefinition EnsureDefinition()
        {
            DaoDunDogBuilder.EnsureFolder(DefinitionPath.Substring(0, DefinitionPath.LastIndexOf('/')));
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(DefinitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<BossDefinition>();
                definition.id = "berserker_cat";
                definition.displayName = GameTextEditor.Ensure("boss.berserker_cat.display_name", "狂戰貓");
                definition.portalDescription = GameTextEditor.Ensure("boss.berserker_cat.portal_description", "扛著一把缺口重刃刀的獨耳老貓。刀在哪裡，下一招就從哪裡來。");
                definition.showInPortal = true;
                // 使用者決定（Dec 4）：一般玩家也列出，擊敗 OIIA 貓才解鎖，上鎖時只是變灰（沒有鎖鏈）；首通獎勵在資產調
                definition.unlockBoss = AssetDatabase.LoadAssetAtPath<BossDefinition>(OiiaDefinitionPath);
                definition.portalLockChains = false;
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            definition.sceneName = SceneName;
            EditorUtility.SetDirty(definition);

            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (database == null) database = ProgressionBuilder.EnsureAssets();
            if (!database.bosses.Contains(definition))
            {
                // 清單順序：OIIA 貓 → 狂戰貓 → 大樹守衛（使用者決定）
                int oiia = database.bosses.FindIndex(b => b != null && AssetDatabase.GetAssetPath(b) == OiiaDefinitionPath);
                if (oiia >= 0) database.bosses.Insert(oiia + 1, definition);
                else database.bosses.Add(definition);
                EditorUtility.SetDirty(database);
            }
            return definition;
        }
    }
}
