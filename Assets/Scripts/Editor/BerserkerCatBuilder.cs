using System.Collections.Generic;
using System.IO;
using BossFight.Battle;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Hazards;
using BossFight.Progression;
using BossFight.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的佔位 Boss 與戰鬥流程（T36，`docs/boss-berserker-cat.md`）：Tools > Berserker Cat > Build Boss。
    /// 1. 數值資產（只在不存在時建立）：`ScriptableObjects/Boss/BerserkerCat/` 的 Stats（血量 2400）、Phases（第一階段 2400、第二階段 1200 的佔位轉階段）、
    ///    BerserkerCat（尺寸與鎖定構圖）、Arena（半徑 16.2 m = 序章佈景的隱形牆）；`Battle/BerserkerCatBattle.asset`（勝敗節奏照 OIIA、Boss 定義 berserker_cat）、
    ///    `UI/BerserkerCatBattleUI.asset`（複製 OIIA 的戰鬥 UI 資料，名稱「狂戰貓」、刻度 50% 與 25%）。
    /// 2. 佔位模型（`Assets/Prefabs/BerserkerCat.prefab`，每次重建覆寫）：膠囊、球、方塊拼的站立約 3.1 m 的持刀貓——深灰長毛、胸口白毛、右眼刀疤、左耳缺角、
    ///    左肩肩甲、腰布、粗長尾巴，重刃刀（刀長約 3.4 m、刀背極厚、刃口缺口、纏布刀柄、柄尾金色鈴鐺）。關節接到 BerserkerCatPoser（7 種架式與肢體提示）。
    ///    元件照 OIIA：實心碰撞、Hurtbox、BossHealth、BossController（還沒有招式，T37 起）、BossStagger、ExecutionTarget、LockOnTarget、
    ///    BossTelegraphFlash、BossHitFeedback、BossDamageFeedback、BossStunVisual（不放星星，暈眩是跪地插刀）。材質只在不存在時建立。
    /// 3. 場景（`BerserkerCatArena.unity`）：Boss 放在中心面向南方；BattleManager（沒有登場與轉階段演出，直接開打）；
    ///    拿掉 T35 的輸入鎖仲裁（BattleManager 自己上鎖，跟 BossArena 一樣）；開發者工具（DebugToolsBuilder：F1–F7、F12 與 BerserkerCatDebugTools 的 F8–F10）；
    ///    戰鬥 UI（BattleUIBuilder：HUD、鎖定與處決標記、勝敗畫面）與 BossArena 版的 ESC 選單（重新挑戰、返回休息區、難度）。
    /// 4. 架式選招（T37）：`Stances.asset`（架式維持上限、第一階段權重表、連段規則，只在不存在時建立）、
    ///    `Moves/Phase1/` 的 12 個假招式（BerserkerCatPlaceholderData：只有時間與起訖架式，只在不存在時建立），
    ///    Boss 根物件的 BerserkerCatMoveSelector 接到 BossController.moveSelector，Moves 底下一招一個 BerserkerCatPlaceholderMove。
    ///    T39 起持刀招式、T40 跳斬／擲刃／取刀技、T41 貓爪連擊與飛撲壓制換成真招式（GetOrMigrate 換掉假招式資產的類別，GUID 不變），之後只剩怒吼是假招式。
    ///    建好後檢查權重表：每個候選招式的啟動架式都要包含它所在的架式（企劃書的轉換表）。
    /// 5. 第二階段（T43）：Phase2 寫入階段倍率（前搖 × 0.8、維持 × 0.7、後搖 × 0.75、收刀／拔刀權重減半）與「轉階段清空失衡」（只套一次）；
    ///    `Moves/Phase2/` 的回旋擲刃與狂嵐旋斬（只在不存在時建立），跳斬加上從落地啟動；權重表補上第二階段的候選（只補一次）；
    ///    模型加第二階段外觀（毛刺、細瞳、刀身裂紋，預設關著）與 BerserkerCatTransition（外觀切換、跪地、咆哮推開）；
    ///    場景加轉階段演出（BerserkerCatTransitionCutscene：CutsceneDirector、鏡頭組、`Timelines/BerserkerCat/Transition.playable` 只在不存在時建立）與跳過提示，接到 BattleManager。
    /// 6. 終結技墜月（T44，BerserkerCatFinisherBuilder.cs）：`Moves/Finisher/` 的歸位與墜月資料、刀月、三塊岩板、黑暗中的貓眼、BerserkerCatFinisher，
    ///    場景加 BerserkerCatFinisherStage（場地轉暗）並接到 BattleManager。
    /// Build Arena 會在複製完序章場景後接著跑這裡（BuildInScene）。從選單跑時，目前不是狂戰貓場景就先存好再打開它。
    /// 外觀尺寸、顏色都是純視覺參數；玩法尺寸（碰撞、構圖）讀 BerserkerCatData。
    /// </summary>
    public static partial class BerserkerCatBuilder
    {
        public const string MusicId = "music.berserker_cat.battle";
        const string RootName = "BerserkerCat";
        const string BattleName = "BattleManager";
        const string PrefabPath = "Assets/Prefabs/BerserkerCat.prefab";
        const string MatDir = "Assets/Models/BerserkerCat/Materials";
        const string TailMeshPath = "Assets/Models/BerserkerCat/Meshes/Tail.asset";
        const string AssetDir = "Assets/ScriptableObjects/Boss/BerserkerCat";
        const string StatsPath = AssetDir + "/Stats.asset";
        const string Phase1Path = AssetDir + "/Phases/Phase1.asset";
        const string Phase2Path = AssetDir + "/Phases/Phase2.asset";
        const string DataPath = AssetDir + "/BerserkerCat.asset";
        const string ArenaPath = AssetDir + "/Arena.asset";
        const string StancesPath = AssetDir + "/Stances.asset";
        const string MoveDir = AssetDir + "/Moves/Phase1";
        const string Move2Dir = AssetDir + "/Moves/Phase2";
        const string TransitionName = "BerserkerCatTransitionCutscene";
        const string TransitionPromptName = "BerserkerCatSkipPrompt";
        const string TransitionTimelinePath = "Assets/Timelines/BerserkerCat/Transition.playable";
        const string CutsceneSettingsPath = "Assets/ScriptableObjects/Cutscene/IntroCutsceneSettings.asset";
        // 轉階段演出（T43）的鏡頭名稱（Cinemachine 片段用同樣的名稱對應）與 Timeline 長度
        const string ShotKneel = "BC Kneel", ShotFace = "BC Face", ShotRoar = "BC Roar", ShotBlade = "BC Blade";
        const double TransitionDuration = 4.6;
        const string GuardianArenaPath = "Assets/ScriptableObjects/Boss/Guardian/Arena.asset";
        public const string BattleSettingsPath = "Assets/ScriptableObjects/Battle/BerserkerCatBattle.asset";
        public const string BattleUIDataPath = "Assets/ScriptableObjects/UI/BerserkerCatBattleUI.asset";
        const string HitSparkPath = "Assets/Prefabs/Hazards/Fx_HitSpark.prefab";
        const string TelegraphPath = "Assets/Prefabs/Hazards/GroundTelegraph.prefab";
        const string SlashFxPath = "Assets/Prefabs/Hazards/Fx_DogSlashHeavy.prefab";
        const string RingFxPath = "Assets/Prefabs/Hazards/Fx_ImpactRing.prefab";
        const string DamageNumberPath = "Assets/Prefabs/Hazards/Fx_DamageNumber.prefab";

        const float DefaultYaw = 180f;   // 面向南方的玩家出生點
        const float ArenaRadius = 16.2f; // 序章佈景的隱形牆
        // 模型尺寸（純視覺）：骨盆、肢體長度要跟 BerserkerCatPoser 的姿勢一起看
        const float HipHeight = 1.25f;
        const float TailSegment = 0.32f;
        const int TailCount = 7;

        struct Mats
        {
            public Material fur, furLight, dark, earInner, scar, eye, metal, metalDark, brass, cloth, wrap, steel, steelDark, gold, pupil, crack;
        }

        [MenuItem("Tools/Berserker Cat/Build Boss")]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("請先停止 Play。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != BerserkerCatArenaBuilder.ScenePath)
            {
                for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                {
                    if (EditorSceneManager.GetSceneAt(i).isDirty) throw new System.InvalidOperationException("目前的場景有未存的變更，請先存檔再建立狂戰貓。");
                }
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(BerserkerCatArenaBuilder.ScenePath) == null)
                    throw new System.InvalidOperationException("還沒有狂戰貓場景，請先跑 Tools > Berserker Cat > Build Arena。");
                scene = EditorSceneManager.OpenScene(BerserkerCatArenaBuilder.ScenePath, OpenSceneMode.Single);
            }
            var boss = BuildInScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (boss != null) Selection.activeGameObject = boss.gameObject;
        }

        /// <summary>在目前開著的狂戰貓場景建 Boss、戰鬥流程、UI、ESC 選單與開發者工具（不存場景）。</summary>
        public static BossController BuildInScene()
        {
            int hurtLayer = LayerMask.NameToLayer(DaoDunDogBuilder.HurtboxLayer);
            if (hurtLayer < 0) throw new System.InvalidOperationException($"找不到 Layer「{DaoDunDogBuilder.HurtboxLayer}」。");

            var data = GetOrCreate<BerserkerCatData>(DataPath, _ => { });
            var bell = BerserkerCatAudioBuilder.BuildBell(); // 鈴鐺的佔位音（T40）登記在音效對照表（只補沒有的）
            if (data.bellSound.IsEmpty)
            {
                data.bellSound = bell;
                EditorUtility.SetDirty(data);
            }
            // 戰鬥音樂（音效 ID music.berserker_cat.battle；檔案還沒有，放進來後在音效對照表指定）
            SoundTableEditor.Ensure(MusicId, (AudioClip)null, 1f, e => e.placeholder = false);
            var sceneAudio = Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (sceneAudio != null && string.IsNullOrEmpty(new SerializedObject(sceneAudio).FindProperty("battleMusic.id").stringValue))
                SoundTableEditor.SetSound(sceneAudio, "battleMusic", MusicId);
            SoundTableEditor.Save();
            var stats = GetStats();
            var arena = GetArena();
            var settings = GetBattleSettings();
            GetBattleUIData();
            var moves = GetMoves();
            var stances = GetStances(moves);
            ValidateStances(stances);

            RemoveOld();
            var root = BuildRoot(data, stats, arena, hurtLayer, stances, moves);
            DaoDunDogBuilder.EnsureFolder(PrefabPath.Substring(0, PrefabPath.LastIndexOf('/')));
            // 場景裡只照狂戰貓的補光（BerserkerCatSceneryBuilder.BuildBossLights）認這個渲染層；刀月與岩板不算
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.GetComponentInParent<BerserkerCatMoon>(true) == null && r.GetComponentInParent<BerserkerCatSlab>(true) == null) r.renderingLayerMask |= 1u << ArtTools.BossLightLayer;
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, DefaultYaw, 0f));
            var boss = root.GetComponent<BossController>();

            var mainCamera = Camera.main;
            DaoDunDogBuilder.SetReference(root.GetComponent<BossDamageFeedback>(), "viewCamera", mainCamera != null ? mainCamera.transform : null);
            var audioManager = Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            CombatFeedbackBuilder.WireBossAudio(root, audioManager); // 招式的音效與震動（T39）
            DaoDunDogBuilder.SetReference(root.GetComponent<BerserkerCatBell>(), "audioManager", audioManager); // 鈴鐺（T40，3D）
            DaoDunDogBuilder.SetReference(root.GetComponent<BerserkerCatBell>(), "options", Object.FindAnyObjectByType<GameOptions>()); // 鈴聲開關（試玩回饋 1）

            var battle = new GameObject(BattleName).AddComponent<BattleManager>();
            DaoDunDogBuilder.SetReference(battle, "boss", boss);
            DaoDunDogBuilder.SetReference(battle, "settings", settings);
            DaoDunDogBuilder.SetReference(battle, "bossHealth", boss.GetComponent<BossHealth>());
            DaoDunDogBuilder.SetReference(battle, "cameraController", Object.FindAnyObjectByType<CameraController>());
            DaoDunDogBuilder.SetReference(battle, "audioManager", Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include));
            var transition = BuildTransitionCutscene(boss); // 轉階段演出（T43）：BattleManager 播完才套用第二階段
            if (transition != null) DaoDunDogBuilder.SetReference(battle, "transition", transition);
            WireFinisherScene(battle, boss); // 墜月（T44）：場地轉暗、BattleManager 的流程狀態與「月落」
            var intro = BuildIntroCutscene(boss, audioManager); // 登場演出（T45）：BattleManager 播完才開打；戰鬥 UI 接字卡與 HUD
            if (intro != null) DaoDunDogBuilder.SetReference(battle, "intro", intro);
            BuildCameraCues(boss); // 鏡頭重點（T45）：上斬、跳斬、狂嵐旋斬、暈眩、墜月
            UpgradeFeedbackT45(); // 跳斬落地的震動 0.3 秒（T45，只寫一次）

            DebugToolsBuilder.Wire(); // DebugTools：BossDebugTools、F12、玩家狀態、F8–F10 架式；DeveloperMode
            // 戰鬥 UI 與 ESC 選單（BossArena 版：場景裡有 BattleManager），也會重接 SceneFlow、暫停、難度、PlayerSpawner 與 F12
            if (BattleUIBuilder.Build(BattleSettingsPath, BattleUIDataPath) == null) Debug.LogError("[BerserkerCat] 戰鬥 UI 沒有建立（見上面的錯誤）。");
            BerserkerCatSceneryBuilder.WireScene(); // 熔岩山頂：重建的墜月轉暗接回閃電、掉落接回鏡頭與黑幕（還沒有熔岩山頂時不做）
            AssetDatabase.SaveAssets();
            Debug.Log($"[BerserkerCat] 狂戰貓佔位已建立：{PrefabPath}（血量 {stats.maxHealth:0}、站立約 {data.bodyHeight:0.0} m），BattleManager、戰鬥 UI、ESC 選單與開發者工具已接上");
            return boss;
        }

        // 舊的狂戰貓、BattleManager、T35 的輸入鎖仲裁（BattleManager 自己上鎖）
        static void RemoveOld()
        {
            foreach (var old in Object.FindObjectsByType<BossController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            foreach (var old in Object.FindObjectsByType<BattleManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);
            foreach (var arbiter in Object.FindObjectsByType<InputLockArbiter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var go = arbiter.gameObject;
                if (go.transform.parent == null && go.GetComponents<Component>().Length <= 2) Object.DestroyImmediate(go); // 只有 Transform 與仲裁的物件整個刪
                else Object.DestroyImmediate(arbiter);
            }
        }

        // ---------- 數值資產 ----------

        static BossStats GetStats()
        {
            // 企劃書「階段設計」與「失衡與暈眩」；出招間隔 = 連段間的喘息；移動速度企劃書沒寫，先照 OIIA，T37 起再調
            var phase1 = GetOrCreate<BossPhaseData>(Phase1Path, p =>
            {
                SetPhase(p, "第一階段「重刃」", 2400f, 1, 0f, 1f, 1.5f, 100f);
            });
            // 第二階段的轉階段演出是 T43；在那之前血量到 1200 時無敵 2 秒（佔位）後自動換階段
            var phase2 = GetOrCreate<BossPhaseData>(Phase2Path, p =>
            {
                SetPhase(p, "第二階段「狂戰」", 1200f, 2, 2f, 0.5f, 1f, 130f);
                p.imbalanceDecayRateOverride = 15f; // 企劃書「失衡與暈眩」：第二階段每秒 −15（T42）
            });
            UpgradePhase2(phase2);
            return GetOrCreate<BossStats>(StatsPath, s =>
            {
                s.maxHealth = 2400f;
                s.turnSpeed = 360f;
                s.imbalanceDecayDelay = 3f;
                s.imbalanceDecayRate = 10f;
                s.stunDamageMultiplier = 2f;
                s.phases = new[] { phase1, phase2 };
            });
        }

        // 企劃書「階段設計」（T43）：轉階段清空失衡；前搖 × 0.8（不低於 0.2）、架式維持 × 0.7、後搖與懲罰窗口 × 0.75（不低於 0.5）、右後與落地的收刀／拔刀權重減半。
        // 只套一次（resetImbalanceOnTransition 已經打開就不動，之後在資產調）；transitionTime 2 秒留著當沒接演出時的備用
        static void UpgradePhase2(BossPhaseData p)
        {
            if (p.resetImbalanceOnTransition) return;
            p.resetImbalanceOnTransition = true;
            p.windupScale = 0.8f;
            p.windupFloor = 0.2f;
            p.holdScale = 0.7f;
            p.recoveryScale = 0.75f;
            p.recoveryFloor = 0.5f;
            p.holdWeightScale = 0.5f;
            EditorUtility.SetDirty(p);
            Debug.Log("[BerserkerCat] 第二階段寫入 T43 的階段倍率與轉階段清空失衡");
        }

        static void SetPhase(BossPhaseData p, string label, float threshold, int pool, float transition, float intervalMin, float intervalMax, float imbalanceMax)
        {
            p.displayName = GameTextEditor.BossName(p, label);
            p.healthThreshold = threshold;
            p.movePool = pool;
            p.transitionTime = transition;
            p.moveSpeed = 3f;
            p.moveIntervalMin = intervalMin;
            p.moveIntervalMax = intervalMax;
            p.cooldownMultiplier = 1f;
            p.imbalanceMax = imbalanceMax;
            p.stunDuration = 3f;
            p.contactDamage = 0f;
            p.musicSpeed = 1f;
        }

        // 場地沿用序章佈景：複製大樹守衛的 ArenaData，半徑改成隱形牆的位置
        static ArenaData GetArena()
        {
            var arena = AssetDatabase.LoadAssetAtPath<ArenaData>(ArenaPath);
            if (arena != null) return arena;
            var source = AssetDatabase.LoadAssetAtPath<ArenaData>(GuardianArenaPath);
            arena = source != null ? Object.Instantiate(source) : ScriptableObject.CreateInstance<ArenaData>();
            arena.radius = ArenaRadius;
            DaoDunDogBuilder.EnsureFolder(AssetDir);
            AssetDatabase.CreateAsset(arena, ArenaPath);
            return arena;
        }

        static BattleSettings GetBattleSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<BattleSettings>(BattleSettingsPath);
            if (settings == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<BattleSettings>(BattleUIBuilder.SettingsPath);
                settings = source != null ? Object.Instantiate(source) : ScriptableObject.CreateInstance<BattleSettings>();
                DaoDunDogBuilder.EnsureFolder(BattleSettingsPath.Substring(0, BattleSettingsPath.LastIndexOf('/')));
                AssetDatabase.CreateAsset(settings, BattleSettingsPath);
            }
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BerserkerCatArenaBuilder.DefinitionPath);
            if (definition == null) definition = BerserkerCatArenaBuilder.EnsureDefinition();
            if (settings.boss != definition)
            {
                settings.boss = definition;
                EditorUtility.SetDirty(settings);
            }
            return settings;
        }

        static BattleUIData GetBattleUIData()
        {
            var data = AssetDatabase.LoadAssetAtPath<BattleUIData>(BattleUIDataPath);
            if (data != null) return data;
            var source = AssetDatabase.LoadAssetAtPath<BattleUIData>(BattleUIBuilder.DataPath);
            data = source != null ? Object.Instantiate(source) : ScriptableObject.CreateInstance<BattleUIData>();
            data.fallbackBossName = GameTextEditor.Ensure("ui_battle.berserker_cat_battle_ui.fallback_boss_name", "狂戰貓");
            data.bossHealthTicks = new[] { 0.5f, 0.25f }; // 第二階段、終結技「墜月」
            DaoDunDogBuilder.EnsureFolder(BattleUIDataPath.Substring(0, BattleUIDataPath.LastIndexOf('/')));
            AssetDatabase.CreateAsset(data, BattleUIDataPath);
            return data;
        }

        // ---------- 架式選招（T37） ----------

        // 假招式：檔名、名稱、啟動架式、結束架式、算不算連段、刀的用途、可格擋、預兆、出招（最短、最長）、後搖、豎尾巴、搖臀、回到刀旁
        // 時間照企劃書「數值尺度」的描述詞估（極快 0.1–0.15、快 0.2–0.3、中 0.4–0.5、慢 0.7–0.9、小停頓 0.2–0.3）
        struct MoveSpec
        {
            public string file, name;
            public BerserkerCatStance[] from;
            public BerserkerCatStance to;
            public bool combo;
            public BerserkerCatSwordUse sword;
            public bool block;
            public float telegraph, activeMin, activeMax, recovery;
            public bool bristle, wiggle;
            public BerserkerCatPlaceholderTravel travel;
        }

        static MoveSpec Spec(string file, string name, BerserkerCatStance[] from, BerserkerCatStance to, float telegraph, float active, float recovery,
            bool block = true, bool combo = true, BerserkerCatSwordUse sword = BerserkerCatSwordUse.None, float activeMax = -1f,
            bool bristle = false, bool wiggle = false, BerserkerCatPlaceholderTravel travel = BerserkerCatPlaceholderTravel.None) => new MoveSpec
        {
            file = file, name = name, from = from, to = to, combo = combo, sword = sword, block = block,
            telegraph = telegraph, activeMin = active, activeMax = activeMax < 0f ? active : activeMax, recovery = recovery,
            bristle = bristle, wiggle = wiggle, travel = travel,
        };

        static BerserkerCatStance[] S(params BerserkerCatStance[] s) => s;

        static readonly MoveSpec[] PlaceholderSpecs =
        {
            // 架刀：（中）抬刀 → 維持 0.3–1.5 秒，沒有傷害，不計入連段
            Spec("Guard", "架刀", S(BerserkerCatStance.None), BerserkerCatStance.LeftShoulder, 0.45f, 0.3f, 0f, combo: false, activeMax: 1.5f),
            // 斜砍：（快）抬手 → （小）停頓 → （快）揮刀
            Spec("Slash", "斜砍", S(BerserkerCatStance.None, BerserkerCatStance.LeftShoulder), BerserkerCatStance.RightBack, 0.5f, 0.15f, 0.4f),
            // 反手斬：（小）停頓 → （快）撩斬
            Spec("Backhand", "反手斬", S(BerserkerCatStance.RightBack), BerserkerCatStance.LeftShoulder, 0.25f, 0.15f, 0.3f),
            // 上斬：（小）停頓 → （極快）上斬；尾巴豎直炸毛
            Spec("Upswing", "上斬", S(BerserkerCatStance.RightBack), BerserkerCatStance.Overhead, 0.3f, 0.12f, 0.4f, bristle: true),
            // 跳斬：（快）起跳 → 停頓 0.6 → 劈砍 0.2；不可格擋
            Spec("JumpSlash", "跳斬", S(BerserkerCatStance.Overhead), BerserkerCatStance.Landed, 0.3f, 1.3f, 0f, block: false),
            // 水平斬：（快）後伸 → （小）停頓 → （極快）一圈；踉蹌 0.8
            Spec("HorizontalSlash", "水平斬", S(BerserkerCatStance.Landed, BerserkerCatStance.RightBack), BerserkerCatStance.None, 0.55f, 0.15f, 0.8f, bristle: true),
            // 擲刃：（中）後仰 → （小）停頓 → （快）擲出；回正 0.5
            Spec("SwordThrow", "擲刃", S(BerserkerCatStance.Overhead, BerserkerCatStance.RightBack), BerserkerCatStance.Thrown, 0.7f, 0.25f, 0.5f, sword: BerserkerCatSwordUse.Throw),
            // 貓爪連擊：左爪、右爪、停頓、撲抓；撲抓後 0.5
            Spec("ClawCombo", "貓爪連擊", S(BerserkerCatStance.Thrown), BerserkerCatStance.Thrown, 0.25f, 0.9f, 0.5f, sword: BerserkerCatSwordUse.BareHand),
            // 飛撲壓制：（中）伏低搖臀 → （小）停頓 → （極快）飛撲；不可格擋；撲空滑行 1.0
            Spec("PouncePin", "飛撲壓制", S(BerserkerCatStance.Thrown), BerserkerCatStance.Thrown, 0.75f, 0.4f, 1f, block: false, sword: BerserkerCatSwordUse.BareHand, wiggle: true),
            // 拔刃斬：（快）四足衝刺到刀 → （小）握柄 → （極快）上撩
            Spec("DrawSlash", "拔刃斬", S(BerserkerCatStance.Thrown), BerserkerCatStance.Overhead, 0.5f, 0.12f, 0.4f, sword: BerserkerCatSwordUse.Retrieve, travel: BerserkerCatPlaceholderTravel.DashToSword),
            // 瞬刃劍氣：（快）殘影瞬移到刀旁 → （小）瞄準 → 劍氣推進 0.5
            Spec("BladeWave", "瞬刃劍氣", S(BerserkerCatStance.Thrown), BerserkerCatStance.RightBack, 0.5f, 0.5f, 0.4f, sword: BerserkerCatSwordUse.Retrieve, travel: BerserkerCatPlaceholderTravel.BlinkToSword),
            // 怒吼：（中）甩頭起身 → （小）停頓 → 咆哮 1.0；只推開（T42），不計入連段
            Spec("Roar", "怒吼", S(BerserkerCatStance.Recover), BerserkerCatStance.None, 0.7f, 1f, 0.3f, block: false, combo: false),
        };

        // 招式資料：T39 的五招是真招式（第一次跑時把 T37 的假招式資產換成真的類別，GUID 不變、權重表的引用不斷），其他照舊是假招式
        static List<BerserkerCatMoveData> GetMoves()
        {
            var list = new List<BerserkerCatMoveData>();
            foreach (var spec in PlaceholderSpecs)
            {
                var sp = spec;
                string path = $"{MoveDir}/{sp.file}.asset";
                switch (sp.file)
                {
                    case "Guard": list.Add(GetOrMigrate<BerserkerCatGuardData>(path, d => InitGuard(d, sp))); continue;
                    case "Slash": list.Add(GetOrMigrate<BerserkerCatSlashData>(path, d => InitSlash(d, sp))); continue;
                    case "Backhand": list.Add(GetOrMigrate<BerserkerCatSwordData>(path, d => InitBackhand(d, sp))); continue;
                    case "Upswing": list.Add(GetOrMigrate<BerserkerCatUpswingData>(path, d => InitUpswing(d, sp))); continue;
                    case "HorizontalSlash": list.Add(GetOrMigrate<BerserkerCatHorizontalSlashData>(path, d => InitHorizontal(d, sp))); continue;
                    // T40：跳斬、擲刃、取刀技
                    case "JumpSlash": list.Add(GetOrMigrate<BerserkerCatJumpSlashData>(path, d => InitJump(d, sp))); continue;
                    case "SwordThrow": list.Add(GetOrMigrate<BerserkerCatSwordThrowData>(path, d => InitThrow(d, sp))); continue;
                    case "DrawSlash": list.Add(GetOrMigrate<BerserkerCatDrawSlashData>(path, d => InitDraw(d, sp))); continue;
                    case "BladeWave": list.Add(GetOrMigrate<BerserkerCatBladeWaveData>(path, d => InitWave(d, sp))); continue;
                    // T41：空手招
                    case "ClawCombo": list.Add(GetOrMigrate<BerserkerCatClawComboData>(path, d => InitClaw(d, sp))); continue;
                    case "PouncePin": list.Add(GetOrMigrate<BerserkerCatPounceData>(path, d => InitPounce(d, sp))); continue;
                    // T42：怒吼
                    case "Roar": list.Add(GetOrMigrate<BerserkerCatRoarData>(path, d => InitRoar(d, sp))); continue;
                }
                list.Add(GetOrCreate<BerserkerCatPlaceholderData>(path, d =>
                {
                    d.displayName = GameTextEditor.BossName(d, sp.name);
                    d.phase = 1;
                    d.minDistance = 0f;
                    d.maxDistance = Mathf.Infinity;
                    d.cooldown = 0f;
                    d.weight = 0f; // 權重在架式表
                    d.telegraphTime = sp.telegraph;
                    d.recoveryTime = sp.recovery;
                    d.damage = 0f; // 假招式不造成傷害
                    d.canBlock = sp.block;
                    d.canParry = sp.block;
                    d.startStances = sp.from;
                    d.endStance = sp.to;
                    d.countsTowardCombo = sp.combo;
                    d.swordUse = sp.sword;
                    d.activeTimeMin = sp.activeMin;
                    d.activeTimeMax = sp.activeMax;
                    d.bristleTail = sp.bristle;
                    d.hipWiggle = sp.wiggle;
                    d.travel = sp.travel;
                }));
            }

            // T43：第二階段新招（只在不存在時建立）；跳斬第二階段也能從落地啟動（連續跳斬），不套階段倍率（鎖定時間不變）
            list.Add(GetOrCreate<BerserkerCatBoomerangData>($"{Move2Dir}/BoomerangThrow.asset", InitBoomerang));
            list.Add(GetOrCreate<BerserkerCatWhirlwindData>($"{Move2Dir}/Whirlwind.asset", InitWhirlwind));
            // 後撤劍氣（Dec 4）：第二階段墊步改成往後墊之後由選擇器直接出，不在權重表上
            list.Add(GetOrCreate<BerserkerCatBladeWaveData>($"{Move2Dir}/BackstepWave.asset", InitBackstepWave));
            var jumpSlash = list.Find(d => d.name == "JumpSlash");
            if (jumpSlash != null && !jumpSlash.StartsFrom(BerserkerCatStance.Landed))
            {
                jumpSlash.startStances = S(BerserkerCatStance.Overhead, BerserkerCatStance.Landed);
                jumpSlash.phaseScaling = false;
                EditorUtility.SetDirty(jumpSlash);
            }

            // 上斬被格擋 → 跳斬權重 +20；只在還沒接的時候接（跳斬剛換過類別時記憶體裡的引用讀起來是 null，這裡也會接回來）
            var upswing = list.Find(d => d.name == "Upswing");
            var jump = list.Find(d => d.name == "JumpSlash");
            if (upswing != null && upswing.bonusMoveIfBlocked == null && jump != null)
            {
                upswing.bonusMoveIfBlocked = jump;
                EditorUtility.SetDirty(upswing);
            }
            // 跳劈追擊（Dec 11）：上斬命中擊飛後由選擇器立刻出，不在權重表上；只在還沒接的時候接
            var chase = GetOrCreate<BerserkerCatLaunchChaseData>($"{MoveDir}/LaunchChase.asset", InitLaunchChase);
            list.Add(chase);
            if (upswing != null && upswing.followUpIfLaunched == null)
            {
                upswing.followUpIfLaunched = chase;
                EditorUtility.SetDirty(upswing);
            }
            AddFinisherData(list); // T44：墜月的歸位與墜月（不在權重表裡）
            return list;
        }

        // 真招式的共通欄位（照假招式表的名稱、架式、預兆與後搖）
        static void InitCommon(BerserkerCatMoveData d, MoveSpec sp, float telegraph, float recovery, float multiplier, float imbalance)
        {
            d.displayName = GameTextEditor.BossName(d, sp.name);
            d.phase = 1;
            d.minDistance = 0f;
            d.maxDistance = Mathf.Infinity;
            d.cooldown = 0f;
            d.weight = 0f; // 權重在架式表
            d.damage = 0f; // 狂戰貓用基準傷害 × damageMultiplier
            d.canBlock = sp.block;
            d.canParry = sp.block;
            d.telegraphTime = telegraph;
            d.recoveryTime = recovery;
            d.startStances = sp.from;
            d.endStance = sp.to;
            d.countsTowardCombo = sp.combo;
            d.swordUse = sp.sword;
            d.damageMultiplier = multiplier;
            d.blockImbalance = imbalance;
        }

        static void InitSword(BerserkerCatSwordData d, float swing, float reach, float arc, float height, float lunge, HitReaction reaction, bool bristle)
        {
            d.swingTime = swing;
            d.reach = reach;
            d.arcAngle = arc;
            d.hitHeight = height;
            d.lungeDistance = lunge;
            d.lungeDuration = 0.15f;
            d.lungeStopGap = 0.6f;
            d.reaction = reaction;
            d.blockPushDistance = 0f; // 照玩家那個等級的預設（極大擋下後滑 3.6 m）
            d.bristleTail = bristle;
        }

        // 架刀：（中）抬刀 0.45 → 維持 0.3–1.5 秒，放刀前 0.15 秒反光；沒有傷害
        static void InitGuard(BerserkerCatGuardData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.45f, 0f, 0f, 0f);
            d.holdTimeMin = 0.3f;
            d.holdTimeMax = 1.5f;
            d.glintLead = 0.15f;
            d.approachWhileHolding = true;
            d.mustFollowUp = true; // 放刀前的反光之後一定接快速斜砍（Dec 4）
        }

        // 斜砍：無架式（快）抬手 0.25 ＋（小）停頓 0.25；左上（快速版）0.25 只有反光；（快）揮刀 0.2；扇形 3.6 m、120°；小；突進 1.8 m
        static void InitSlash(BerserkerCatSlashData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.5f, 0.3f, 1f, 10f);
            InitSword(d, 0.2f, 3.6f, 120f, 3f, 0.45f, HitReaction.Light, false);
            d.quickTelegraphTime = 0.25f;
            d.dashDistance = 1.8f;
            d.dashDuration = 0.2f;
        }

        // 反手斬：（小）停頓 0.25 翻腕 →（快）撩斬 0.15；扇形 3.3 m、120°；小；懲罰窗口短
        static void InitBackhand(BerserkerCatSwordData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.25f, 0.2f, 0.8f, 8f);
            InitSword(d, 0.15f, 3.3f, 120f, 3f, 0.45f, HitReaction.Light, false);
        }

        // 上斬：（小）停頓 0.3（重踏、刮地、炸毛）→（極快）上斬 0.12；扇形 3.8 m、60°；極大；停頓 0.10／0.15 ＋ 0.3 秒 0.3 倍速；命中擊飛改理毛或收刀
        static void InitUpswing(BerserkerCatUpswingData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.3f, 0.35f, 1.6f, 20f);
            InitSword(d, 0.12f, 3.8f, 60f, 4f, 0.45f, HitReaction.Extreme, true);
            d.blockedHitStop = 0.1f;
            d.launchHitStop = 0.15f;
            d.slowMotionScale = 0.3f;
            d.slowMotionTime = 0.3f;
            d.launchHangTime = 0.5f; // Dec 11：接跳劈追擊時在最高點滯空
            d.bonusWeightIfBlocked = 20f;
            d.tauntIfLaunched = true;
        }

        // 水平斬：（快）後伸 0.25 ＋（小）停頓 0.25 →（極快）一圈 0.15；圓 2.7 m；大；轉完踉蹌 0.8
        static void InitHorizontal(BerserkerCatHorizontalSlashData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.5f, 0.8f, 1.4f, 15f);
            InitSword(d, 0.15f, 2.7f, 360f, 3f, 0f, HitReaction.Heavy, true);
            d.turns = 1;
            d.recoveryIsPunishWindow = true; // 踉蹌 0.8 是懲罰窗口（T42）
        }

        // 跳斬：（快）起跳 0.3 →（小）停頓 0.6 →（快）劈砍 0.2，追蹤 0.6、鎖定 0.5；不可格擋；落點圈 2.25 m；大；2.0 倍；不累積失衡；落地架式由選擇器接拔刀
        static void InitJump(BerserkerCatJumpSlashData d, MoveSpec sp)
        {
            InitCommon(d, sp, 1.1f, 0f, 2f, 0f);
            d.trackTime = 0.6f;
            d.riseTime = 0.3f;
            d.chopTime = 0.2f;
            d.hitTime = 0.1f;
            d.jumpHeight = 6.2f;
            d.areaRadius = 2.25f;
            d.hitHeight = 3f;
            d.landOffset = 1.6f;
            d.reaction = HitReaction.Heavy;
            d.chainTrackTime = 0.4f; // T43：連續跳斬的第二次追蹤 0.4、鎖定不變
            d.startStances = S(BerserkerCatStance.Overhead, BerserkerCatStance.Landed);
            d.phaseScaling = false;
        }

        // 跳劈追擊（Dec 11，使用者決定）：上斬命中擊飛、玩家在最高點滯空 → 起跳到比玩家高 2.2 m 0.45 → 上方停 0.15 → 俯衝劈下 0.15（0.06 開判定）→ 落地 0.3 → 後搖 0.5；
        // 不可格擋、不可盾反、不理受擊後無敵；跳斬的一半 = 1.0 倍（14.4）；擊落；不累積失衡、不計入連段、不套階段倍率；結束架式落地
        static void InitLaunchChase(BerserkerCatLaunchChaseData d)
        {
            var sp = Spec("LaunchChase", "跳劈追擊", S(BerserkerCatStance.Overhead), BerserkerCatStance.Landed, 0.45f, 0.45f, 0.5f, block: false, combo: false);
            InitCommon(d, sp, 0.45f, 0.5f, 1f, 0f);
            d.phaseScaling = false;
            d.topPause = 0.15f;
            d.chopTime = 0.15f;
            d.chopHitDelay = 0.06f;
            d.chopEndHeight = -0.4f;
            d.fallTime = 0.3f;
            d.backOffset = 1.0f;
            d.heightAbove = 2.2f;
            d.arcHeight = 0f; // 不拱：直接升到玩家上方（拱起來會先衝過頭再往下沉，看起來像飄）
            d.hitRadius = 1.4f;
            d.hitHeight = 3f;
            d.reaction = HitReaction.Slam;
            d.ignoreHitInvulnerability = true;
        }

        // 擲刃：（中）後仰 0.45 ＋（小）停頓 0.25 →（快）擲出；每秒 18 m、最遠 7.2 m；被格擋插在玩家前方 1.8 m；中；1.2 倍；失衡 15；後仰回正 0.5
        static void InitThrow(BerserkerCatSwordThrowData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.7f, 0.5f, 1.2f, 15f);
            d.flightSpeed = 18f;
            d.maxRange = 7.2f;
            d.wallMargin = 0.6f;
            d.deflectDistance = 1.8f;
            d.hitRadius = 0.9f;
            d.hitHeight = 2.4f;
            d.reaction = HitReaction.Medium;
            d.recoveryIsPunishWindow = true; // 後仰回正 0.5 是懲罰窗口（T42）
        }

        // 拔刃斬：（快）四足衝刺 12 m/s →（小）握柄 0.25 →（極快）上撩 0.12；以刀插點為圓心 2.25 m；地面擊飛；1.5 倍；失衡 18；命中擊飛改理毛或收刀
        static void InitDraw(BerserkerCatDrawSlashData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.25f, 0.4f, 1.5f, 18f);
            d.dashSpeed = 12f;
            d.dashMinDistance = 0.3f;
            d.swingTime = 0.12f;
            d.areaRadius = 2.25f;
            d.hitHeight = 3f;
            d.reaction = HitReaction.Launch;
            d.tauntIfLaunched = true;
        }

        // 瞬刃劍氣：（快）消失 0.25 →（小）握柄瞄準 0.25 →（極快）劍氣 0.5 秒推到 10.8 m、寬 1.8 m；中；1.3 倍；失衡 15；刀痕 2 秒
        static void InitWave(BerserkerCatBladeWaveData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.5f, 0.4f, 1.3f, 15f);
            d.vanishTime = 0.25f;
            d.waveWidth = 1.8f;
            d.waveLength = 10.8f;
            d.waveTime = 0.5f;
            d.hitHeight = 2.5f;
            d.swingTime = 0.12f;
            d.scarTime = 2f;
            d.reaction = HitReaction.Medium;
        }

        // 後撤劍氣（Dec 4，使用者決定）：第二階段墊步改成往後墊 2.7 m 之後接；拿著刀直接發，不消失、不找場上的刀。
        // 握柄瞄準 0.25 → 劍氣 0.5 秒推到底；範圍、傷害、失衡照瞬刃劍氣（試玩回饋 1 之後的寬 2.7、長 16.2）；結束架式右後；不套階段倍率（數值本來就是第二階段的）
        static void InitBackstepWave(BerserkerCatBladeWaveData d)
        {
            var sp = Spec("BackstepWave", "後撤劍氣", S(BerserkerCatStance.None), BerserkerCatStance.RightBack, 0.25f, 0.5f, 0.4f);
            InitCommon(d, sp, 0.25f, 0.4f, 1.3f, 15f);
            d.phase = 2;
            d.phaseScaling = false;
            d.fromHand = true;
            d.vanishTime = 0f;
            d.waveWidth = 2.7f;
            d.waveLength = 16.2f;
            d.waveTime = 0.5f;
            d.hitHeight = 2.5f;
            d.swingTime = 0.12f;
            d.scarTime = 2f;
            d.reaction = HitReaction.Medium;
        }

        // 貓爪連擊：（快）左爪 0.25 →（快）右爪 0.2 →（小）停頓 0.25 →（快）撲抓 0.15；每下 0.4 倍、失衡 4；小、小、中；共往前 1.8 m；撲抓後懲罰 0.5
        static void InitClaw(BerserkerCatClawComboData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.25f, 0.5f, 0.4f, 4f);
            d.swipeTime = 0.1f;
            d.secondWindup = 0.2f;
            d.pounceWindup = 0.25f;
            d.pounceTime = 0.15f;
            d.swipeReach = 2.4f;
            d.swipeArc = 100f;
            d.pounceReach = 2.7f;
            d.pounceArc = 80f;
            d.hitHeight = 2.2f;
            d.swipeLunge = 0.45f;
            d.pounceLunge = 0.9f;
            d.lungeDuration = 0.12f;
            d.lungeStopGap = 0.4f;
            d.swipeReaction = HitReaction.Light;
            d.pounceReaction = HitReaction.Medium;
            d.recoveryIsPunishWindow = true; // 撲抓後 0.5 是懲罰窗口（T42）
        }

        // 飛撲壓制：（中）伏低搖臀 0.45 →（小）停頓 0.25（鎖定、哈氣）→（極快）飛撲 0.15，最遠 5.4 m；不可格擋；撲中 0.4、連抓 0.4 × 3、踢開 0.6（大）；撲空滑行 1.0；不累積失衡
        static void InitPounce(BerserkerCatPounceData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.7f, 1f, 0.4f, 0f);
            d.wiggleTime = 0.45f;
            d.leapTime = 0.15f;
            d.pounceDistance = 5.4f;
            d.pathWidth = 1.4f;
            d.hitHeight = 2f;
            d.leapArcHeight = 0.5f;
            d.pinStandOff = 1f;
            d.rakeCount = 3;
            d.rakeInterval = 0.35f;
            d.rakeMultiplier = 0.4f;
            d.kickDelay = 0.35f;
            d.kickMultiplier = 0.6f;
            d.kickReaction = HitReaction.Heavy;
            d.pinnedRecovery = 0.5f;
            d.whiffSlideDistance = 1.5f;
            d.recoveryIsPunishWindow = true; // 撲空滑行 1.0 是懲罰窗口（撲中踢開後不算，T42）
        }

        // 回旋擲刃（T43）：（快）後仰 0.25 →（小）停頓 0.25 →（快）擲出，去 0.75、回 0.75；每段 1.0 倍、中、失衡 10；接刀後 0.3；第二階段、不套階段倍率
        static void InitBoomerang(BerserkerCatBoomerangData d)
        {
            var sp = Spec("BoomerangThrow", "回旋擲刃", S(BerserkerCatStance.Overhead, BerserkerCatStance.RightBack), BerserkerCatStance.RightBack, 0.5f, 1.5f, 0.3f);
            InitCommon(d, sp, 0.5f, 0.3f, 1f, 10f);
            d.phase = 2;
            d.phaseScaling = false;
            d.leanTime = 0.25f;
            d.outTime = 0.75f;
            d.returnTime = 0.75f;
            d.maxRange = 9f;
            d.overshoot = 2.7f;
            d.sideOffset = 1.8f;
            d.returnCurve = 2f;
            d.flightHeight = 1.3f;
            d.wallMargin = 0.8f;
            d.returnWarning = 0.3f;
            d.hitRadius = 0.9f;
            d.hitHeight = 2.4f;
            d.reaction = HitReaction.Medium;
            d.approachSpeed = 1.2f;
            d.approachStopGap = 1f;
        }

        // 狂嵐旋斬（T43）：（中）蓄力 0.45 →（小）停頓 0.25 → 旋轉 3 圈（每圈 0.35、推進 1.35、半徑 2.4、0.8 倍、中、格擋只推 0.45、失衡 8）
        // →（快）上撩收尾（3.8 m、60°、1.6 倍、極大、失衡 20）；冷卻 20；沒派生時頭暈搖晃 1.2；命中擊飛照上斬改理毛或收刀；第二階段、不套階段倍率
        static void InitWhirlwind(BerserkerCatWhirlwindData d)
        {
            var sp = Spec("Whirlwind", "狂嵐旋斬", S(BerserkerCatStance.Landed, BerserkerCatStance.RightBack), BerserkerCatStance.Overhead, 0.7f, 1.17f, 0.3f);
            InitCommon(d, sp, 0.7f, 0.3f, 0.8f, 8f);
            d.phase = 2;
            d.phaseScaling = false;
            d.cooldown = 20f;
            d.chargeTime = 0.45f;
            d.sparkInterval = 0.08f;
            d.spinCount = 3;
            d.spinTime = 0.35f;
            d.spinAdvance = 1.35f;
            d.hitWindow = 0.1f;
            d.spinRadius = 2.4f;
            d.hitHeight = 3f;
            d.turnSpeed = 60f;
            d.stopGap = 0.3f;
            d.spinReaction = HitReaction.Medium;
            d.blockPushDistance = 0.45f;
            d.finisherTime = 0.12f;
            d.finisherReach = 3.8f;
            d.finisherArc = 60f;
            d.finisherMultiplier = 1.6f;
            d.finisherImbalance = 20f;
            d.finisherReaction = HitReaction.Extreme;
            d.dizzyIfNoFollowUp = 1.2f;
            d.tauntIfLaunched = true;
        }

        // 怒吼：（中）甩頭起身 0.45 →（小）停頓 0.25 → 咆哮 1.0；半徑 3.6 m 內推開（大、傷害 0、不可格擋）；不累積失衡、不計入連段
        static void InitRoar(BerserkerCatRoarData d, MoveSpec sp)
        {
            InitCommon(d, sp, 0.7f, 0.3f, 0f, 0f);
            d.riseTime = 0.45f;
            d.roarTime = 1f;
            d.pushHitTime = 0.1f;
            d.pushRadius = 3.6f;
            d.hitHeight = 3f;
            d.reaction = HitReaction.Heavy;
        }

        /// <summary>
        /// 有就用；是 T37 的假招式時換成真的類別（改 .asset 裡的腳本 GUID，資產本身的 GUID 不變，權重表的引用不斷）並寫入預設值；沒有就建立。
        /// </summary>
        static bool migratedThisRun;

        static T GetOrMigrate<T>(string path, System.Action<T> init) where T : BerserkerCatMoveData
        {
            var existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (existing is T typed) return typed;
            if (existing == null) return GetOrCreate(path, init);

            var temp = ScriptableObject.CreateInstance<T>();
            string newGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(temp)));
            Object.DestroyImmediate(temp);
            string oldGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(existing)));
            string oldClass = existing.GetType().FullName;
            string text = File.ReadAllText(path)
                .Replace($"guid: {oldGuid}", $"guid: {newGuid}")
                .Replace($"::{oldClass}", $"::{typeof(T).FullName}");
            File.WriteAllText(path, text);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var migrated = AssetDatabase.LoadAssetAtPath<T>(path);
            if (migrated == null) throw new System.InvalidOperationException($"{path} 換成 {typeof(T).Name} 失敗。");
            init(migrated);
            EditorUtility.SetDirty(migrated);
            Debug.Log($"[BerserkerCat] {path}：假招式換成 {typeof(T).Name}，寫入預設值");
            migratedThisRun = true;
            return migrated;
        }

        static BerserkerCatCandidate M(Dictionary<string, BerserkerCatMoveData> m, string file, float w) =>
            new BerserkerCatCandidate { kind = BerserkerCatChoiceKind.Move, move = m[file], weight = w };

        static BerserkerCatCandidate K(BerserkerCatChoiceKind kind, float w) => new BerserkerCatCandidate { kind = kind, weight = w };

        static BerserkerCatStanceEntry E(BerserkerCatStance stance, BerserkerCatTimeout timeout,
            BerserkerCatCandidate[] near, BerserkerCatCandidate[] mid, BerserkerCatCandidate[] far) =>
            new BerserkerCatStanceEntry { stance = stance, timeout = timeout, near = near, mid = mid, far = far };

        // 企劃書「AI 出招邏輯」第一階段起始權重；「突進斜砍」「斜砍（快速版）」都是同一招斜砍（版本由招式依距離與架式決定，T39）
        static BerserkerCatStanceData GetStances(List<BerserkerCatMoveData> moves)
        {
            var m = new Dictionary<string, BerserkerCatMoveData>();
            foreach (var d in moves) m[d.name] = d;
            const BerserkerCatChoiceKind Hold = BerserkerCatChoiceKind.Hold;
            if (migratedThisRun)
            {
                // 招式資產剛換過類別：記憶體裡的權重表還指著舊的物件（讀起來是 null），從檔案重新載入
                migratedThisRun = false;
                var loaded = AssetDatabase.LoadAssetAtPath<BerserkerCatStanceData>(StancesPath);
                if (loaded != null) Resources.UnloadAsset(loaded);
            }
            var stances = GetOrCreate<BerserkerCatStanceData>(StancesPath, s =>
            {
                s.healPunishMove = m["Slash"];
                s.retrieveNear = m["DrawSlash"];
                s.retrieveFar = m["BladeWave"];
                s.stances = new[]
                {
                    E(BerserkerCatStance.None, BerserkerCatTimeout.None,
                        new[] { M(m, "Slash", 50f), M(m, "Guard", 35f), K(BerserkerCatChoiceKind.Pace, 15f) },
                        new[] { M(m, "Slash", 40f), M(m, "Guard", 30f), K(BerserkerCatChoiceKind.Approach, 30f) },
                        new[] { K(BerserkerCatChoiceKind.Dash, 70f), M(m, "Guard", 30f) }),
                    E(BerserkerCatStance.LeftShoulder, BerserkerCatTimeout.Sheath,
                        new[] { M(m, "Slash", 100f) },
                        new[] { M(m, "Slash", 100f) },
                        new[] { K(BerserkerCatChoiceKind.SlowApproach, 100f) }),
                    E(BerserkerCatStance.RightBack, BerserkerCatTimeout.Sheath,
                        new[] { M(m, "Upswing", 35f), M(m, "HorizontalSlash", 30f), M(m, "Backhand", 25f), K(Hold, 10f) },
                        new[] { M(m, "Upswing", 30f), M(m, "SwordThrow", 30f), M(m, "Backhand", 20f), K(Hold, 20f) },
                        new[] { M(m, "SwordThrow", 60f), K(Hold, 40f) }),
                    E(BerserkerCatStance.Overhead, BerserkerCatTimeout.Sheath,
                        new[] { M(m, "JumpSlash", 50f), K(Hold, 40f), M(m, "SwordThrow", 10f) },
                        new[] { M(m, "JumpSlash", 70f), M(m, "SwordThrow", 30f) },
                        new[] { M(m, "JumpSlash", 60f), M(m, "SwordThrow", 40f) }),
                    E(BerserkerCatStance.Landed, BerserkerCatTimeout.PullOut,
                        new[] { M(m, "HorizontalSlash", 60f), K(Hold, 40f) },
                        new[] { M(m, "HorizontalSlash", 30f), K(Hold, 70f) },
                        new[] { K(Hold, 100f) }),
                    E(BerserkerCatStance.Thrown, BerserkerCatTimeout.Retrieve,
                        new[] { M(m, "ClawCombo", 50f), K(BerserkerCatChoiceKind.Retrieve, 50f) },
                        new[] { M(m, "PouncePin", 50f), K(BerserkerCatChoiceKind.Retrieve, 50f) },
                        new[] { M(m, "PouncePin", 30f), K(BerserkerCatChoiceKind.Retrieve, 70f) }),
                    E(BerserkerCatStance.Recover, BerserkerCatTimeout.None,
                        new[] { M(m, "Roar", 100f) },
                        new[] { M(m, "Roar", 100f) },
                        new[] { M(m, "Roar", 100f) }),
                };
            });
            // T37 建的資產沒有補血派生的招式：補上斜砍
            if (stances.healPunishMove == null)
            {
                stances.healPunishMove = m["Slash"];
                EditorUtility.SetDirty(stances);
            }
            // Dec 4：往後墊之後出的後撤劍氣
            if (stances.backstepMove == null && m.TryGetValue("BackstepWave", out var backstepWave))
            {
                stances.backstepMove = backstepWave;
                EditorUtility.SetDirty(stances);
            }
            UpgradeStancesPhase2(stances, m);
            return stances;
        }

        // 第二階段的候選（T43，計畫確認過的預設）：新招的資料 phase 是 2，第一階段自動排除；落地 → 跳斬是候選的 minPhase 2。
        // 右後與落地的收刀／拔刀權重乘上階段的 holdWeightScale（第二階段 0.5）。表上已經有狂嵐旋斬就不動（之後在資產調）
        static void UpgradeStancesPhase2(BerserkerCatStanceData stances, Dictionary<string, BerserkerCatMoveData> m)
        {
            if (!m.TryGetValue("Whirlwind", out var whirl) || !m.TryGetValue("BoomerangThrow", out var boomerang) || !m.TryGetValue("JumpSlash", out var jump)) return;
            foreach (var e in stances.stances)
            {
                foreach (var list in new[] { e.near, e.mid, e.far })
                {
                    foreach (var c in list)
                    {
                        if (c != null && c.move == whirl) return;
                    }
                }
            }
            BerserkerCatCandidate Phase2(BerserkerCatMoveData d, float w) =>
                new BerserkerCatCandidate { kind = BerserkerCatChoiceKind.Move, move = d, weight = w, minPhase = 2 };
            BerserkerCatCandidate[] Add(BerserkerCatCandidate[] list, params BerserkerCatCandidate[] more)
            {
                var result = new List<BerserkerCatCandidate>(list);
                result.AddRange(more);
                return result.ToArray();
            }
            foreach (var e in stances.stances)
            {
                switch (e.stance)
                {
                    case BerserkerCatStance.RightBack:
                        e.holdWeightScaled = true;
                        e.near = Add(e.near, Phase2(whirl, 20f), Phase2(boomerang, 15f));
                        e.mid = Add(e.mid, Phase2(boomerang, 25f), Phase2(whirl, 20f));
                        e.far = Add(e.far, Phase2(boomerang, 40f));
                        break;
                    case BerserkerCatStance.Overhead:
                        e.near = Add(e.near, Phase2(boomerang, 10f));
                        e.mid = Add(e.mid, Phase2(boomerang, 20f));
                        e.far = Add(e.far, Phase2(boomerang, 30f));
                        break;
                    case BerserkerCatStance.Landed:
                        e.holdWeightScaled = true;
                        e.near = Add(e.near, Phase2(whirl, 25f), Phase2(jump, 20f));
                        e.mid = Add(e.mid, Phase2(jump, 40f), Phase2(whirl, 25f));
                        e.far = Add(e.far, Phase2(jump, 50f), Phase2(whirl, 10f));
                        break;
                }
            }
            EditorUtility.SetDirty(stances);
            Debug.Log("[BerserkerCat] 架式表補上第二階段的候選（回旋擲刃、狂嵐旋斬、落地 → 跳斬）");
        }

        /// <summary>權重表檢查：每個候選招式的啟動架式都要包含它所在的架式（企劃書的轉換表），取刀技要從丟出啟動。有錯寫 Console。</summary>
        static void ValidateStances(BerserkerCatStanceData data)
        {
            int errors = 0, checkedCount = 0;
            void Error(string message)
            {
                errors++;
                Debug.LogError($"[BerserkerCat] 架式表：{message}", data);
            }
            foreach (var e in data.stances)
            {
                if (e == null) continue;
                string stance = BerserkerCatText.Stance(e.stance);
                foreach (var list in new[] { e.near, e.mid, e.far })
                {
                    foreach (var c in list)
                    {
                        if (c == null || c.kind != BerserkerCatChoiceKind.Move) continue;
                        checkedCount++;
                        if (c.move == null) Error($"{stance} 有一個空的招式候選");
                        else if (!c.move.StartsFrom(e.stance)) Error($"{c.move.displayName} 不能從{stance}啟動，卻在{stance}的候選裡");
                    }
                }
            }
            foreach (var r in new[] { data.retrieveNear, data.retrieveFar })
            {
                if (r == null) Error("取刀技沒有設定");
                else if (!r.StartsFrom(BerserkerCatStance.Thrown) || r.swordUse != BerserkerCatSwordUse.Retrieve) Error($"取刀技 {r.displayName} 要從丟出啟動、刀的用途是取刀");
            }
            if (errors == 0) Debug.Log($"[BerserkerCat] 架式表檢查通過：{checkedCount} 個招式候選的啟動架式都符合");
        }

        static T GetOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            DaoDunDogBuilder.EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
            asset = ScriptableObject.CreateInstance<T>();
            GameTextEditor.CreatingAsset(path, () => init(asset));
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---------- 物件 ----------

        static GameObject BuildRoot(BerserkerCatData data, BossStats stats, ArenaData arena, int hurtLayer,
            BerserkerCatStanceData stances, List<BerserkerCatMoveData> moveData)
        {
            var m = GetMats();
            var root = new GameObject(RootName);

            // 實心碰撞：玩家和鏡頭會被擋住；Boss 用 transform 移動，所以加 kinematic Rigidbody
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var body = root.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, data.bodyHeight * 0.5f, 0f);
            body.height = data.bodyHeight;
            body.radius = data.bodyRadius;

            var flash = new List<Renderer>();
            var poser = root.AddComponent<BerserkerCatPoser>();
            BuildModel(root.transform, poser, m, flash);

            // T40：鈴鐺（3D 音效）、瞬刃劍氣的殘影、擲刃丟到場上的刀
            var fx = HazardBuilder.BuildBerserkerFx();
            var bell = root.AddComponent<BerserkerCatBell>();
            DaoDunDogBuilder.SetReference(bell, "data", data);
            DaoDunDogBuilder.SetReference(bell, "poser", poser);
            var afterimage = root.AddComponent<BerserkerCatAfterimage>();
            DaoDunDogBuilder.SetReference(afterimage, "model", poser.model);
            DaoDunDogBuilder.SetReference(afterimage, "ghostMaterial", GetGhostMaterial());
            var fieldSword = BuildFieldSword(root.transform, poser, hurtLayer, bell, data, fx);
            var finisherParts = BuildFinisherParts(root.transform, poser, hurtLayer, fx); // T44：刀月、岩板、貓眼

            // 受擊範圍：比實心碰撞大一點的 trigger 膠囊
            var hurt = DaoDunDogBuilder.Node(root.transform, "Hurtbox", Vector3.zero);
            hurt.gameObject.layer = hurtLayer;
            var hurtCol = hurt.gameObject.AddComponent<CapsuleCollider>();
            hurtCol.isTrigger = true;
            hurtCol.center = body.center;
            hurtCol.height = data.bodyHeight + data.hurtboxPadding * 2f;
            hurtCol.radius = data.bodyRadius + data.hurtboxPadding;
            var hurtbox = hurt.gameObject.AddComponent<Hurtbox>();

            var aimPoint = DaoDunDogBuilder.Node(root.transform, "AimPoint", new Vector3(0f, data.aimHeight, 0f));
            var markerPoint = DaoDunDogBuilder.Node(root.transform, "MarkerPoint", new Vector3(0f, data.markerHeight, data.bodyRadius * 0.5f));

            var health = root.AddComponent<BossHealth>();
            DaoDunDogBuilder.SetReference(health, "stats", stats);
            DaoDunDogBuilder.SetReference(hurtbox, "owner", health);
            var movesNode = DaoDunDogBuilder.Node(root.transform, "Moves", Vector3.zero);

            var controller = root.AddComponent<BossController>();
            var selector = root.AddComponent<BerserkerCatMoveSelector>();
            DaoDunDogBuilder.SetReference(selector, "data", stances);
            DaoDunDogBuilder.SetReference(selector, "poser", poser);
            DaoDunDogBuilder.SetReference(selector, "fieldSword", fieldSword);
            DaoDunDogBuilder.SetReference(selector, "sidestepDust", fx.dust); // 墊步的塵土（Dec 4）
            // 失衡規則（T42）：BossStagger 用 GetComponent 拿到後改照企劃書的規則累積
            var imbalanceRule = root.AddComponent<BerserkerCatImbalanceRule>();
            DaoDunDogBuilder.SetReference(imbalanceRule, "data", data);
            DaoDunDogBuilder.SetReference(imbalanceRule, "selector", selector);
            DaoDunDogBuilder.SetReference(imbalanceRule, "fieldSword", fieldSword);
            // 第二階段外觀與轉階段的動作（T43）：加在選擇器之後（轉階段時選擇器先換回無，這裡才跪地）
            var transition = root.AddComponent<BerserkerCatTransition>();
            DaoDunDogBuilder.SetReference(transition, "data", data);
            DaoDunDogBuilder.SetReference(transition, "poser", poser);
            DaoDunDogBuilder.SetReference(transition, "fieldSword", fieldSword);
            var pushHitbox = HazardBuilder.AddHitbox(DaoDunDogBuilder.Node(root.transform, "TransitionPush", Vector3.zero).gameObject, hurtLayer);
            DaoDunDogBuilder.SetReference(pushHitbox, "attacker", root.transform);
            DaoDunDogBuilder.SetReference(transition, "pushHitbox", pushHitbox);
            DaoDunDogBuilder.SetReference(transition, "wavePrefab", fx.roar);
            DaoDunDogBuilder.SetReference(transition, "ringPrefab", LoadFx<TimedFx>(RingFxPath));
            DaoDunDogBuilder.SetReference(transition, "dustPrefab", fx.dust);
            DaoDunDogBuilder.SetReference(transition, "emberPrefab", LoadFx<TimedFx>(HitSparkPath));
            // 登場（T45）：趴在刀上睡覺 → 伸懶腰、打哈欠 → 拔刀扛肩 → 咆哮；低沉呼嚕（踱步、理毛、喘息、睡覺、月巡）
            var purr = root.AddComponent<BerserkerCatPurr>();
            DaoDunDogBuilder.SetReference(purr, "data", data);
            DaoDunDogBuilder.SetReference(purr, "selector", selector);
            DaoDunDogBuilder.SetReference(purr, "source", poser.head);
            var intro = root.AddComponent<BerserkerCatIntro>();
            DaoDunDogBuilder.SetReference(intro, "poser", poser);
            DaoDunDogBuilder.SetReference(intro, "purr", purr);

            // 招式：一招一個子物件；T39 的持刀招式帶 Hitbox（以 Boss 根物件為攻擊方）與地面範圍，其他是 T37 的假招式
            var moves = new List<BossMove>();
            var parts = new MoveParts { bell = bell, fieldSword = fieldSword, afterimage = afterimage, fx = fx, finisher = finisherParts };
            foreach (var d in moveData) moves.Add(AddMove(movesNode, d, root.transform, hurtLayer, poser, selector, data, parts));
            AddFinisher(root, moves, finisherParts); // T44：墜月的觸發與流程

            var cso = new SerializedObject(controller);
            cso.FindProperty("stats").objectReferenceValue = stats;
            cso.FindProperty("arena").objectReferenceValue = arena;
            cso.FindProperty("body").objectReferenceValue = body;
            IntroCutsceneBuilder.SetArray(cso.FindProperty("moves"), moves);
            cso.FindProperty("moveSelector").objectReferenceValue = selector;
            cso.ApplyModifiedPropertiesWithoutUndo();

            var flashComp = root.AddComponent<BossTelegraphFlash>();
            var fso = new SerializedObject(flashComp);
            fso.FindProperty("boss").objectReferenceValue = controller;
            fso.FindProperty("palette").objectReferenceValue = CombatFeedbackBuilder.EnsureTelegraphPalette();
            IntroCutsceneBuilder.SetArray(fso.FindProperty("renderers"), flash);
            fso.ApplyModifiedPropertiesWithoutUndo();

            var lockOn = root.AddComponent<LockOnTarget>();
            var lso = new SerializedObject(lockOn);
            lso.FindProperty("aimPoint").objectReferenceValue = aimPoint;
            lso.FindProperty("markerPoint").objectReferenceValue = markerPoint;
            lso.FindProperty("framingRadius").floatValue = data.framingRadius;
            lso.FindProperty("lockOnPitch").floatValue = data.lockOnPitch;
            lso.FindProperty("lockOnDistance").floatValue = data.lockOnDistance;
            lso.ApplyModifiedPropertiesWithoutUndo();

            var spark = AssetDatabase.LoadAssetAtPath<GameObject>(HitSparkPath);
            var sparkFx = spark != null ? spark.GetComponent<TimedFx>() : null;
            var numberGo = AssetDatabase.LoadAssetAtPath<GameObject>(DamageNumberPath);
            if (sparkFx == null || numberGo == null) Debug.LogWarning("[BerserkerCat] 找不到 Fx_HitSpark／Fx_DamageNumber（Tools > Hazards > Build Hazards），受擊火花與傷害數字不會出現。");

            var hitFeedback = root.AddComponent<BossHitFeedback>();
            DaoDunDogBuilder.SetReference(hitFeedback, "boss", controller);
            DaoDunDogBuilder.SetReference(hitFeedback, "sparkPrefab", sparkFx);

            var damageFeedback = root.AddComponent<BossDamageFeedback>();
            var dso = new SerializedObject(damageFeedback);
            dso.FindProperty("health").objectReferenceValue = health;
            dso.FindProperty("flash").objectReferenceValue = flashComp;
            dso.FindProperty("poser").objectReferenceValue = poser;
            dso.FindProperty("sparkPrefab").objectReferenceValue = sparkFx;
            dso.FindProperty("numberPrefab").objectReferenceValue = numberGo != null ? numberGo.GetComponent<DamageNumber>() : null;
            dso.FindProperty("sparkHeight").floatValue = data.hitSparkHeight;
            dso.FindProperty("sparkOffset").floatValue = data.bodyRadius + 0.15f;
            dso.FindProperty("numberHeight").floatValue = data.damageNumberHeight;
            dso.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<ExecutionTarget>();
            var stagger = root.AddComponent<BossStagger>();
            DaoDunDogBuilder.SetReference(stagger, "stats", stats);
            var stunVisual = root.AddComponent<BossStunVisual>();
            DaoDunDogBuilder.SetReference(stunVisual, "stagger", stagger);
            DaoDunDogBuilder.SetReference(stunVisual, "poser", poser);
            CombatFeedbackBuilder.SetupBossFeedback(root); // 預兆音效、招式衝擊、頭暈與倒下的音效與震動（T39）
            return root;
        }

        // T40 的招式共用的物件
        struct MoveParts
        {
            public BerserkerCatBell bell;
            public BerserkerCatFieldSword fieldSword;
            public BerserkerCatAfterimage afterimage;
            public HazardBuilder.BerserkerFx fx;
            public FinisherParts finisher;
        }

        // 一招一個子物件：依資料的類別掛招式元件，持刀招式加 Hitbox、地面範圍、刀光與火花
        static BossMove AddMove(Transform movesNode, BerserkerCatMoveData d, Transform attacker, int hurtLayer,
                                BerserkerCatPoser poser, BerserkerCatMoveSelector selector, BerserkerCatData catData, MoveParts parts)
        {
            var go = DaoDunDogBuilder.Node(movesNode, d.name, Vector3.zero).gameObject;
            BossMove move;
            BerserkerCatMovePose windup = BerserkerCatMovePose.BackhandWindup, follow = BerserkerCatMovePose.BackhandFollow;
            float tilt = -35f, size = 3f, height = 1.6f;
            string fxPath = SlashFxPath;
            switch (d)
            {
                case BerserkerCatGuardData _: move = go.AddComponent<BerserkerCatGuardMove>(); break;
                case BerserkerCatSlashData _:
                    move = go.AddComponent<BerserkerCatSlashMove>();
                    windup = BerserkerCatMovePose.SlashRaise;
                    follow = BerserkerCatMovePose.SlashFollow;
                    break;
                case BerserkerCatUpswingData _:
                    move = go.AddComponent<BerserkerCatUpswingMove>();
                    windup = BerserkerCatMovePose.UpswingWindup;
                    follow = BerserkerCatMovePose.UpswingFollow;
                    tilt = 90f;
                    size = 3.3f;
                    height = 1.4f;
                    break;
                case BerserkerCatHorizontalSlashData _:
                    move = go.AddComponent<BerserkerCatHorizontalSlashMove>();
                    windup = BerserkerCatMovePose.SpinWindup;
                    follow = BerserkerCatMovePose.SpinStrike;
                    fxPath = RingFxPath;
                    size = 2.7f;
                    height = 1.2f;
                    break;
                case BerserkerCatSwordData _: move = go.AddComponent<BerserkerCatSwordMove>(); break; // 反手斬
                case BerserkerCatJumpSlashData _: move = go.AddComponent<BerserkerCatJumpSlashMove>(); break;
                case BerserkerCatLaunchChaseData _: move = go.AddComponent<BerserkerCatLaunchChaseMove>(); break;
                case BerserkerCatSwordThrowData _: move = go.AddComponent<BerserkerCatSwordThrowMove>(); break;
                case BerserkerCatDrawSlashData _: move = go.AddComponent<BerserkerCatDrawSlashMove>(); break;
                case BerserkerCatBladeWaveData _: move = go.AddComponent<BerserkerCatBladeWaveMove>(); break;
                case BerserkerCatClawComboData _: move = go.AddComponent<BerserkerCatClawComboMove>(); break;
                case BerserkerCatPounceData _: move = go.AddComponent<BerserkerCatPounceMove>(); break;
                case BerserkerCatRoarData _: move = go.AddComponent<BerserkerCatRoarMove>(); break;
                case BerserkerCatBoomerangData _: move = go.AddComponent<BerserkerCatBoomerangMove>(); break;
                case BerserkerCatWhirlwindData _: move = go.AddComponent<BerserkerCatWhirlwindMove>(); break;
                case BerserkerCatMoonfallData _: move = go.AddComponent<BerserkerCatMoonfallMove>(); break;
                default: move = go.AddComponent<BerserkerCatPlaceholderMove>(); break;
            }

            var so = new SerializedObject(move);
            so.FindProperty("data").objectReferenceValue = d;
            so.FindProperty("poser").objectReferenceValue = poser;
            so.FindProperty("selector").objectReferenceValue = selector;
            so.FindProperty("catData").objectReferenceValue = catData;
            so.FindProperty("bell").objectReferenceValue = parts.bell;
            so.FindProperty("fieldSword").objectReferenceValue = parts.fieldSword;
            Hitbox OwnHitbox(GameObject host)
            {
                var hb = HazardBuilder.AddHitbox(host, hurtLayer);
                DaoDunDogBuilder.SetReference(hb, "attacker", attacker);
                return hb;
            }
            switch (move)
            {
                case BerserkerCatJumpSlashMove _:
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(go);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("crackPrefab").objectReferenceValue = parts.fx.crack;
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    so.FindProperty("ringPrefab").objectReferenceValue = LoadFx<TimedFx>(RingFxPath);
                    break;
                case BerserkerCatLaunchChaseMove _:
                    // 判定每幀擺到玩家身上，放在自己的子物件上
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(DaoDunDogBuilder.Node(go.transform, "ChaseHitbox", Vector3.zero).gameObject);
                    so.FindProperty("slashPrefab").objectReferenceValue = LoadFx<TimedFx>(SlashFxPath);
                    so.FindProperty("crackPrefab").objectReferenceValue = parts.fx.crack;
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    so.FindProperty("ringPrefab").objectReferenceValue = LoadFx<TimedFx>(RingFxPath);
                    break;
                case BerserkerCatSwordThrowMove _:
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    break;
                case BerserkerCatDrawSlashMove _:
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(go);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("crackGlowPrefab").objectReferenceValue = parts.fx.crackGlow;
                    so.FindProperty("slashPrefab").objectReferenceValue = LoadFx<TimedFx>(SlashFxPath);
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    break;
                case BerserkerCatBladeWaveMove _:
                    // 劍氣的判定每幀擺到前緣，放在自己的子物件上（不動招式物件本身）
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(DaoDunDogBuilder.Node(go.transform, "WaveHitbox", Vector3.zero).gameObject);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("afterimage").objectReferenceValue = parts.afterimage;
                    so.FindProperty("glowPrefab").objectReferenceValue = parts.fx.crackGlow;
                    so.FindProperty("wavePrefab").objectReferenceValue = parts.fx.wave;
                    so.FindProperty("emberPrefab").objectReferenceValue = LoadFx<TimedFx>(HitSparkPath); // 第二階段的紅色火星（T43）
                    break;
                case BerserkerCatBoomerangMove _:
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("emberPrefab").objectReferenceValue = LoadFx<TimedFx>(HitSparkPath);
                    break;
                case BerserkerCatWhirlwindMove _:
                    // 每圈的判定擺到那一圈的落點，放在自己的子物件上
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(DaoDunDogBuilder.Node(go.transform, "WhirlHitbox", Vector3.zero).gameObject);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("ringPrefab").objectReferenceValue = LoadFx<TimedFx>(RingFxPath);
                    so.FindProperty("slashPrefab").objectReferenceValue = LoadFx<TimedFx>(SlashFxPath);
                    so.FindProperty("sparkPrefab").objectReferenceValue = LoadFx<TimedFx>(HitSparkPath);
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    break;
                case BerserkerCatClawComboMove _:
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(go);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("clawPrefab").objectReferenceValue = parts.fx.claw;
                    break;
                case BerserkerCatPounceMove _:
                    // 飛撲的判定每幀擺到 Boss 前緣、連抓擺到玩家身上，放在自己的子物件上
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(DaoDunDogBuilder.Node(go.transform, "PounceHitbox", Vector3.zero).gameObject);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("afterimage").objectReferenceValue = parts.afterimage;
                    so.FindProperty("clawPrefab").objectReferenceValue = parts.fx.claw;
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    break;
                case BerserkerCatMoonfallMove _:
                    WireMoonfallMove(so, go, attacker, hurtLayer, parts);
                    break;
                case BerserkerCatRoarMove _:
                    so.FindProperty("hitbox").objectReferenceValue = OwnHitbox(go);
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("wavePrefab").objectReferenceValue = parts.fx.roar;
                    so.FindProperty("ringPrefab").objectReferenceValue = LoadFx<TimedFx>(RingFxPath);
                    so.FindProperty("dustPrefab").objectReferenceValue = parts.fx.dust;
                    break;
            }
            if (move is BerserkerCatSwordMove)
            {
                var hitbox = HazardBuilder.AddHitbox(go, hurtLayer);
                DaoDunDogBuilder.SetReference(hitbox, "attacker", attacker);
                so.FindProperty("hitbox").objectReferenceValue = hitbox;
                so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                so.FindProperty("windupPose").enumValueIndex = (int)windup;
                so.FindProperty("followPose").enumValueIndex = (int)follow;
                so.FindProperty("slashPrefab").objectReferenceValue = LoadFx<TimedFx>(fxPath);
                so.FindProperty("sparkPrefab").objectReferenceValue = LoadFx<TimedFx>(HitSparkPath);
                so.FindProperty("slashTilt").floatValue = tilt;
                so.FindProperty("slashSize").floatValue = size;
                so.FindProperty("slashHeight").floatValue = height;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return move;
        }

        // ---------- 轉階段演出（T43） ----------

        // 狂戰貓的轉階段演出：CutsceneDirector + PlayableDirector + BerserkerCatTransitionStage，鏡頭組（ShotRig）開始播時擺到狂戰貓腳下。
        // Timeline 只在不存在時建立（之後在 Timeline 視窗調時間）；鏡頭片段依名稱接到同名的鏡頭。跳過提示另建一個 Canvas（只聽這段演出）。
        static CutsceneDirector BuildTransitionCutscene(BossController boss)
        {
            var old = GameObject.Find(TransitionName);
            if (old != null) Object.DestroyImmediate(old);
            var oldPrompt = GameObject.Find(TransitionPromptName);
            if (oldPrompt != null) Object.DestroyImmediate(oldPrompt);

            var brain = Object.FindAnyObjectByType<CinemachineBrain>();
            var cameraController = Object.FindAnyObjectByType<CameraController>();
            var actor = boss.GetComponent<BerserkerCatTransition>();
            var poser = boss.GetComponent<BerserkerCatPoser>();
            if (brain == null || cameraController == null || actor == null || poser == null)
            {
                Debug.LogError("[BerserkerCat] 轉階段演出需要場景裡的 CinemachineBrain、CameraController 與狂戰貓的 BerserkerCatTransition；沒有建立，轉階段照 transitionTime 自動結束。");
                return null;
            }

            var root = new GameObject(TransitionName);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            var cutscene = root.AddComponent<CutsceneDirector>();
            DaoDunDogBuilder.SetReference(cutscene, "cameraController", cameraController);
            DaoDunDogBuilder.SetReference(cutscene, "faceTarget", boss.transform);
            var settings = AssetDatabase.LoadAssetAtPath<IntroCutsceneSettings>(CutsceneSettingsPath);
            if (settings != null) DaoDunDogBuilder.SetReference(cutscene, "settings", settings); // 只用長按跳過的秒數
            else Debug.LogWarning($"[BerserkerCat] 找不到 {CutsceneSettingsPath}，轉階段演出不能跳過。");

            // 鏡頭組：建立時擺在狂戰貓目前的位置（+Z = 狂戰貓的正面），進 Play 後每次開始播由 Stage 重新擺
            var rig = DaoDunDogBuilder.Node(root.transform, "ShotRig", Vector3.zero);
            rig.SetPositionAndRotation(new Vector3(boss.transform.position.x, 0f, boss.transform.position.z), boss.transform.rotation);
            var freeLook = new SerializedObject(cameraController).FindProperty("freeLookCamera").objectReferenceValue as CinemachineCamera;
            var lens = freeLook != null ? freeLook.Lens : LensSettings.Default;
            var head = poser.head != null ? poser.head : boss.transform;
            var body = DaoDunDogBuilder.Node(rig, "BodyTarget", new Vector3(0f, 1.6f, 0f));
            var low = DaoDunDogBuilder.Node(rig, "RoarTarget", new Vector3(0f, 2.2f, 0f));
            var sword = poser.sword != null ? poser.sword : boss.transform;
            var shots = new Dictionary<string, CinemachineCamera>();
            void Shot(string name, Vector3 local, Transform lookAt, float fov) =>
                shots[name] = IntroCutsceneBuilder.Shot(rig, name, rig.TransformPoint(local), lookAt, fov, lens);
            // 1. 跪地的中景 → 2. 臉部特寫（瞳孔）→ 3. 仰拍咆哮 → 4. 刀身裂紋，最後混回戰鬥視角（企劃書：臉部特寫，結束後拉回戰鬥視角）
            Shot(ShotKneel, new Vector3(3.4f, 2f, 5.2f), body, 45f);
            Shot(ShotFace, new Vector3(0.25f, 2.25f, 1.9f), head, 32f);
            Shot(ShotRoar, new Vector3(-3.6f, 0.8f, 5.6f), low, 52f);
            Shot(ShotBlade, new Vector3(2.4f, 1.7f, 2.8f), sword, 40f);

            var stage = root.AddComponent<BerserkerCatTransitionStage>();
            DaoDunDogBuilder.SetReference(stage, "actor", actor);
            DaoDunDogBuilder.SetReference(stage, "shotRig", rig);

            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TransitionTimelinePath);
            if (timeline == null) timeline = CreateTransitionTimeline();
            director.playableAsset = timeline;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is CinemachineTrack cams)) continue;
                director.SetGenericBinding(track, brain);
                foreach (var clip in cams.GetClips())
                {
                    var shot = (CinemachineShot)clip.asset;
                    if (!shots.TryGetValue(clip.displayName, out var cam))
                    {
                        Debug.LogWarning($"[BerserkerCat] 轉階段鏡頭片段「{clip.displayName}」找不到同名的鏡頭，請在 Timeline 手動指定。");
                        continue;
                    }
                    if (PropertyName.IsNullOrEmpty(shot.VirtualCamera.exposedName))
                    {
                        shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase> { exposedName = new PropertyName(GUID.Generate().ToString()) };
                        EditorUtility.SetDirty(shot);
                    }
                    director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
                }
            }

            GuardianChallengeBuilder.BuildSkipPrompt(cutscene, TransitionPromptName);
            return cutscene;
        }

        // 企劃書「轉階段演出」：跪地 → 臉部特寫、瞳孔縮成細線 → 全身炸毛、仰天咆哮（推開）→ 刀身裂紋亮起，4.6 秒
        static TimelineAsset CreateTransitionTimeline()
        {
            DaoDunDogBuilder.EnsureFolder(TransitionTimelinePath.Substring(0, TransitionTimelinePath.LastIndexOf('/')));
            var tl = ScriptableObject.CreateInstance<TimelineAsset>();
            tl.name = "Transition";
            AssetDatabase.CreateAsset(tl, TransitionTimelinePath);
            tl.durationMode = TimelineAsset.DurationMode.FixedLength;
            tl.fixedDuration = TransitionDuration;

            var cams = tl.CreateTrack<CinemachineTrack>(null, "Cameras");
            IntroCutsceneBuilder.ShotClip(cams, ShotKneel, 0.0, 1.0);
            IntroCutsceneBuilder.ShotClip(cams, ShotFace, 1.0, 1.3);
            IntroCutsceneBuilder.ShotClip(cams, ShotRoar, 2.3, 1.3);
            IntroCutsceneBuilder.ShotClip(cams, ShotBlade, 3.6, 1.0).easeOutDuration = 0.6;

            tl.CreateMarkerTrack();
            void Cue(double at, CutsceneCue kind) => tl.markerTrack.CreateMarker<CutsceneCueMarker>(at).kind = kind;
            Cue(1.5, CutsceneCue.BerserkerPupils);
            Cue(2.4, CutsceneCue.BerserkerRoar);
            Cue(3.7, CutsceneCue.BerserkerBladeGlow);

            EditorUtility.SetDirty(tl);
            AssetDatabase.SaveAssets();
            return tl;
        }

        // 擲刃丟到場上的刀：重刃刀模型的複本（轉軸 Model → 刀 Blade）、飛行時的圓盤殘影、判定（attacker = Boss 根物件）；Awake 時脫離 Boss
        static BerserkerCatFieldSword BuildFieldSword(Transform root, BerserkerCatPoser poser, int hurtLayer, BerserkerCatBell bell,
                                                      BerserkerCatData data, HazardBuilder.BerserkerFx fx)
        {
            var node = DaoDunDogBuilder.Node(root, "FieldSword", Vector3.zero);
            var pivot = DaoDunDogBuilder.Node(node, "Model", Vector3.zero);
            var blade = Object.Instantiate(poser.swordModel, pivot, false);
            blade.name = "Blade";
            blade.transform.localPosition = Vector3.zero;
            blade.transform.localRotation = Quaternion.identity;
            blade.SetActive(true);

            Renderer discRenderer = null;
            if (fx.disc != null && fx.additive != null)
            {
                var disc = new GameObject("Disc");
                disc.transform.SetParent(node, false);
                disc.transform.localScale = Vector3.one * 1.7f; // 刀身一半長再多一點（視覺）
                disc.AddComponent<MeshFilter>().sharedMesh = fx.disc;
                discRenderer = disc.AddComponent<MeshRenderer>();
                discRenderer.sharedMaterial = fx.additive;
                discRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                discRenderer.receiveShadows = false;
            }

            var hitNode = DaoDunDogBuilder.Node(node, "Hitbox", Vector3.zero);
            var hitbox = HazardBuilder.AddHitbox(hitNode.gameObject, hurtLayer);
            DaoDunDogBuilder.SetReference(hitbox, "attacker", root);

            var sword = node.gameObject.AddComponent<BerserkerCatFieldSword>();
            var so = new SerializedObject(sword);
            so.FindProperty("model").objectReferenceValue = pivot;
            so.FindProperty("blade").objectReferenceValue = blade.transform;
            so.FindProperty("disc").objectReferenceValue = discRenderer;
            so.FindProperty("bell").objectReferenceValue = blade.transform.Find("Bell");
            so.FindProperty("hitbox").objectReferenceValue = hitbox;
            so.FindProperty("bellSound").objectReferenceValue = bell;
            so.FindProperty("data").objectReferenceValue = data;
            // 插地時握點的高度 = 拔刃斬握柄姿勢的握點高度，Boss 握上去才對得準
            so.FindProperty("stuckHeight").floatValue = poser.MovePoseGrip(BerserkerCatMovePose.DrawGrip).y;
            so.ApplyModifiedPropertiesWithoutUndo();
            return sword;
        }

        // 殘影材質（瞬刃劍氣消失時留在原地）：半透明 Particles/Unlit，顏色由 BerserkerCatAfterimage 改
        static Material GetGhostMaterial()
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/BerserkerCat_Ghost.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "BerserkerCat_Ghost" };
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1.1f, 0.5f));
            BaseShaderGUI.SetupMaterialBlendMode(mat);
            UnityEditor.Rendering.Universal.ShaderGUI.ParticleGUI.SetMaterialKeywords(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static T LoadFx<T>(string path) where T : Component
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var c = go != null ? go.GetComponent<T>() : null;
            if (c == null) Debug.LogWarning($"[BerserkerCat] 找不到 {path}（Tools > Hazards > Build Hazards），招式的範圍或特效不會出現。");
            return c;
        }

        // 外觀：+Z 是前方，支點在腳底。關節由 BerserkerCatPoser 每幀擺姿勢（手臂與雙腿是兩段式 IK）
        static void BuildModel(Transform root, BerserkerCatPoser poser, Mats m, List<Renderer> flash)
        {
            GameObject P(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null, bool flashes = true)
            {
                var go = DaoDunDogBuilder.Prim(type, parent, name, pos, scale, mat, euler.HasValue ? Quaternion.Euler(euler.Value) : (Quaternion?)null);
                if (flashes) flash.Add(go.GetComponent<Renderer>());
                return go;
            }

            var model = DaoDunDogBuilder.Node(root, "Model", Vector3.zero);
            var hips = DaoDunDogBuilder.Node(model, "Hips", new Vector3(0f, HipHeight, 0f));

            // 軀幹：圓滾的肚子、腰布
            P(PrimitiveType.Capsule, hips, "Belly", new Vector3(0f, 0.3f, -0.02f), new Vector3(1.25f, 0.62f, 1.05f), m.fur);
            P(PrimitiveType.Cylinder, hips, "WaistBand", Vector3.zero, new Vector3(1.32f, 0.07f, 1.12f), m.cloth);
            P(PrimitiveType.Cube, hips, "ClothFront", new Vector3(0.12f, -0.34f, 0.5f), new Vector3(0.45f, 0.58f, 0.05f), m.cloth, new Vector3(-10f, 0f, 4f));
            P(PrimitiveType.Cube, hips, "ClothBack", new Vector3(-0.1f, -0.3f, -0.52f), new Vector3(0.5f, 0.5f, 0.05f), m.cloth, new Vector3(10f, 0f, -3f));
            P(PrimitiveType.Cube, hips, "ClothKnot", new Vector3(0.5f, -0.12f, 0.32f), new Vector3(0.16f, 0.42f, 0.05f), m.cloth, new Vector3(0f, 50f, 12f));

            // 胸口、白毛、左肩肩甲與斜背帶
            var chest = DaoDunDogBuilder.Node(hips, "Chest", new Vector3(0f, 0.8f, 0.05f));
            P(PrimitiveType.Sphere, chest, "Torso", new Vector3(0f, -0.02f, 0f), new Vector3(1.35f, 1f, 1.05f), m.fur);
            P(PrimitiveType.Sphere, chest, "ChestFur", new Vector3(0f, -0.1f, 0.42f), new Vector3(0.7f, 0.75f, 0.32f), m.furLight);
            P(PrimitiveType.Sphere, chest, "ChestTuft", new Vector3(0.05f, -0.45f, 0.4f), new Vector3(0.4f, 0.42f, 0.22f), m.furLight);
            var pauldron = DaoDunDogBuilder.Node(chest, "Pauldron", new Vector3(-0.64f, 0.24f, 0f));
            pauldron.localRotation = Quaternion.Euler(0f, 0f, 22f);
            P(PrimitiveType.Sphere, pauldron, "PlateTop", Vector3.zero, new Vector3(0.82f, 0.3f, 0.9f), m.metal);
            P(PrimitiveType.Sphere, pauldron, "PlateLow", new Vector3(-0.1f, -0.17f, 0f), new Vector3(0.72f, 0.24f, 0.82f), m.metalDark);
            for (int i = 0; i < 3; i++)
                P(PrimitiveType.Sphere, pauldron, $"Rivet{i + 1}", new Vector3(0.05f, 0.14f, -0.25f + i * 0.25f), Vector3.one * 0.08f, m.brass);
            P(PrimitiveType.Cube, chest, "Strap", new Vector3(-0.14f, -0.2f, 0.47f), new Vector3(0.2f, 1.1f, 0.05f), m.cloth, new Vector3(-12f, 0f, -38f));
            // 第二階段（T43）：全身炸毛的毛刺（背上、肩上、手臂外側的菱形方塊，預設關著，炸毛時長出來）
            var bristle = new List<GameObject>();
            for (int i = 0; i < 7; i++)
            {
                float a = (i - 3) * 24f;
                var pos = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 0.62f, 0.12f + Mathf.Abs(i - 3) * -0.07f, -Mathf.Cos(a * Mathf.Deg2Rad) * 0.5f);
                bristle.Add(P(PrimitiveType.Cube, chest, $"BristleBack{i + 1}", pos, new Vector3(0.14f, 0.36f, 0.14f), m.fur, new Vector3(-35f, a, 45f)));
            }
            for (int i = 0; i < 4; i++)
            {
                float side = i < 2 ? -1f : 1f;
                var pos = new Vector3(0.6f * side, 0.38f - (i % 2) * 0.22f, -0.15f + (i % 2) * 0.1f);
                bristle.Add(P(PrimitiveType.Cube, chest, $"BristleShoulder{i + 1}", pos, new Vector3(0.12f, 0.3f, 0.12f), m.fur, new Vector3(0f, 0f, 45f - side * 30f)));
            }

            // 頭：圓臉、口鼻白毛、刀疤（右眼）、耳朵（左耳缺角）
            var head = DaoDunDogBuilder.Node(chest, "Head", new Vector3(0f, 0.35f, 0.1f));
            P(PrimitiveType.Sphere, head, "Skull", new Vector3(0f, 0.27f, 0.05f), new Vector3(0.82f, 0.74f, 0.78f), m.fur);
            var headBristle = new List<GameObject>();
            for (int i = 0; i < 3; i++)
                headBristle.Add(P(PrimitiveType.Cube, head, $"BristleHead{i + 1}", new Vector3((i - 1) * 0.16f, 0.58f, -0.2f), new Vector3(0.1f, 0.26f, 0.1f), m.fur,
                                  new Vector3(-40f, 0f, 45f + (i - 1) * 15f)));
            P(PrimitiveType.Sphere, head, "Cheeks", new Vector3(0f, 0.14f, 0.1f), new Vector3(0.98f, 0.48f, 0.7f), m.fur);
            P(PrimitiveType.Sphere, head, "Muzzle", new Vector3(0f, 0.12f, 0.4f), new Vector3(0.38f, 0.26f, 0.26f), m.furLight);
            P(PrimitiveType.Sphere, head, "Nose", new Vector3(0f, 0.2f, 0.53f), new Vector3(0.1f, 0.07f, 0.07f), m.dark, flashes: false);
            // 嘴（T45）：口鼻下面的下巴往下轉就張開，裡面的暗色方塊跟著張開的比例放大（打哈欠、咆哮）
            var jaw = DaoDunDogBuilder.Node(head, "Jaw", new Vector3(0f, 0.07f, 0.3f));
            P(PrimitiveType.Sphere, jaw, "Chin", new Vector3(0f, -0.02f, 0.08f), new Vector3(0.3f, 0.1f, 0.2f), m.furLight);
            var mouthInside = P(PrimitiveType.Cube, head, "MouthInside", new Vector3(0f, 0.04f, 0.42f), new Vector3(0.2f, 0.16f, 0.06f), m.dark,
                                flashes: false).transform;
            mouthInside.gameObject.SetActive(false);
            var eyes = new List<Renderer>();
            for (int side = -1; side <= 1; side += 2)
                eyes.Add(P(PrimitiveType.Sphere, head, side < 0 ? "EyeL" : "EyeR", new Vector3(0.17f * side, 0.32f, 0.37f),
                           new Vector3(0.15f, 0.09f, 0.07f), m.eye, new Vector3(0f, 0f, -8f * side), false).GetComponent<Renderer>());
            P(PrimitiveType.Cube, head, "Scar", new Vector3(0.17f, 0.32f, 0.415f), new Vector3(0.035f, 0.38f, 0.03f), m.scar, new Vector3(0f, 0f, -25f), false);
            // 第二階段（T43）：瞳孔縮成細線、泛金光（預設關著）
            var pupils = new List<GameObject>();
            for (int side = -1; side <= 1; side += 2)
                pupils.Add(P(PrimitiveType.Cube, head, side < 0 ? "PupilL" : "PupilR", new Vector3(0.17f * side, 0.32f, 0.405f),
                             new Vector3(0.022f, 0.085f, 0.02f), m.pupil, new Vector3(0f, 0f, -8f * side), false));

            // 耳朵：外層節點拉高，裡面轉 45° 的方塊就變成上尖的菱形（貓耳）；左耳兩片錯開，尖端留一個缺口
            Transform Ear(string name, float side, float tilt)
            {
                var pivot = DaoDunDogBuilder.Node(head, name, new Vector3(0.25f * side, 0.52f, 0f));
                pivot.localRotation = Quaternion.Euler(0f, 0f, tilt);
                var shape = DaoDunDogBuilder.Node(pivot, "Shape", Vector3.zero);
                shape.localScale = new Vector3(0.8f, 1.5f, 1f);
                return shape;
            }
            var earLShape = Ear("EarL", -1f, 14f);
            P(PrimitiveType.Cube, earLShape, "EarInnerHalf", new Vector3(0.04f, 0.1f, 0f), new Vector3(0.19f, 0.19f, 0.09f), m.fur, new Vector3(0f, 0f, 45f));
            P(PrimitiveType.Cube, earLShape, "EarOuterHalf", new Vector3(-0.07f, 0.055f, 0f), new Vector3(0.19f, 0.19f, 0.09f), m.fur, new Vector3(0f, 0f, 45f));
            P(PrimitiveType.Cube, earLShape, "EarPink", new Vector3(0.02f, 0.06f, 0.05f), new Vector3(0.12f, 0.12f, 0.02f), m.earInner, new Vector3(0f, 0f, 45f), false);
            var earRShape = Ear("EarR", 1f, -14f);
            P(PrimitiveType.Cube, earRShape, "Ear", new Vector3(0f, 0.09f, 0f), new Vector3(0.26f, 0.26f, 0.09f), m.fur, new Vector3(0f, 0f, 45f));
            P(PrimitiveType.Cube, earRShape, "EarPink", new Vector3(0f, 0.08f, 0.05f), new Vector3(0.15f, 0.15f, 0.02f), m.earInner, new Vector3(0f, 0f, 45f), false);
            var earL = earLShape.parent;
            var earR = earRShape.parent;

            // 手臂：肩 → 肘 → 爪（區域 −Y 往下延伸）
            BerserkerCatPoser.Limb Arm(float side)
            {
                string s = side < 0 ? "L" : "R";
                var upper = DaoDunDogBuilder.Node(chest, "Shoulder" + s, new Vector3(0.62f * side, 0.05f, 0.05f));
                P(PrimitiveType.Capsule, upper, "UpperArm", new Vector3(0f, -0.36f, 0f), new Vector3(0.36f, 0.45f, 0.36f), m.fur);
                var lower = DaoDunDogBuilder.Node(upper, "Elbow" + s, new Vector3(0f, -0.72f, 0f));
                P(PrimitiveType.Capsule, lower, "Forearm", new Vector3(0f, -0.34f, 0f), new Vector3(0.3f, 0.42f, 0.3f), m.fur);
                var end = DaoDunDogBuilder.Node(lower, "Hand" + s, new Vector3(0f, -0.68f, 0f));
                P(PrimitiveType.Sphere, end, "Paw", Vector3.zero, new Vector3(0.34f, 0.3f, 0.36f), m.fur);
                P(PrimitiveType.Sphere, end, "PawTip", new Vector3(0f, -0.08f, 0.06f), new Vector3(0.24f, 0.16f, 0.24f), m.furLight);
                return new BerserkerCatPoser.Limb { upper = upper, lower = lower, end = end };
            }

            // 雙腿：髖 → 膝 → 腳踝
            BerserkerCatPoser.Limb Leg(float side)
            {
                string s = side < 0 ? "L" : "R";
                var upper = DaoDunDogBuilder.Node(hips, "Hip" + s, new Vector3(0.33f * side, -0.12f, 0f));
                P(PrimitiveType.Capsule, upper, "Thigh", new Vector3(0f, -0.32f, 0f), new Vector3(0.48f, 0.42f, 0.5f), m.fur);
                var lower = DaoDunDogBuilder.Node(upper, "Knee" + s, new Vector3(0f, -0.62f, 0f));
                P(PrimitiveType.Capsule, lower, "Shin", new Vector3(0f, -0.3f, 0f), new Vector3(0.32f, 0.38f, 0.32f), m.fur);
                var end = DaoDunDogBuilder.Node(lower, "Foot" + s, new Vector3(0f, -0.58f, 0f));
                P(PrimitiveType.Sphere, end, "Foot", new Vector3(0f, -0.04f, 0.15f), new Vector3(0.36f, 0.2f, 0.6f), m.fur);
                P(PrimitiveType.Sphere, end, "Toes", new Vector3(0f, -0.05f, 0.38f), new Vector3(0.3f, 0.14f, 0.2f), m.furLight);
                return new BerserkerCatPoser.Limb { upper = upper, lower = lower, end = end };
            }

            // 尾巴：一節一節往後（−Z）的關節，外觀是一條連續的蒙皮管子（越後面越細，尖端白毛）
            var tail = new Transform[TailCount];
            Transform parent = hips;
            for (int i = 0; i < TailCount; i++)
            {
                tail[i] = DaoDunDogBuilder.Node(parent, $"Tail{i}", i == 0 ? new Vector3(0f, 0.05f, -0.5f) : new Vector3(0f, 0f, -TailSegment));
                parent = tail[i];
            }
            var tailSkin = BuildTailSkin(hips, tail, m.fur, m.furLight, poser.tailBristlePuff);
            flash.Add(tailSkin);

            // 重刃刀：支點 = 右手握的位置，+Y 刀尖、+Z 刃口
            var sword = DaoDunDogBuilder.Node(model, "Sword", Vector3.zero);
            var blade = DaoDunDogBuilder.Node(sword, "SwordModel", Vector3.zero);
            P(PrimitiveType.Cylinder, blade, "Handle", new Vector3(0f, -0.27f, 0f), new Vector3(0.1f, 0.3f, 0.1f), m.wrap, flashes: false);
            for (int i = 0; i < 4; i++)
                P(PrimitiveType.Cylinder, blade, $"Wrap{i + 1}", new Vector3(0f, -0.06f - i * 0.14f, 0f), new Vector3(0.12f, 0.02f, 0.12f), m.cloth, flashes: false);
            P(PrimitiveType.Sphere, blade, "Pommel", new Vector3(0f, -0.6f, 0f), Vector3.one * 0.14f, m.metalDark, flashes: false);
            P(PrimitiveType.Cube, blade, "BellCord", new Vector3(0f, -0.68f, 0f), new Vector3(0.025f, 0.1f, 0.025f), m.cloth, flashes: false);
            P(PrimitiveType.Sphere, blade, "Bell", new Vector3(0f, -0.77f, 0f), Vector3.one * 0.17f, m.gold, flashes: false);
            P(PrimitiveType.Cube, blade, "BellSlit", new Vector3(0f, -0.81f, 0.075f), new Vector3(0.1f, 0.015f, 0.03f), m.dark, flashes: false);
            P(PrimitiveType.Cube, blade, "Guard", new Vector3(0f, 0.06f, 0f), new Vector3(0.2f, 0.08f, 0.52f), m.metalDark, flashes: false);
            P(PrimitiveType.Cube, blade, "Blade", new Vector3(0f, 1.3f, 0.02f), new Vector3(0.06f, 2.4f, 0.44f), m.steel, flashes: false);
            P(PrimitiveType.Cube, blade, "Spine", new Vector3(0f, 1.3f, -0.2f), new Vector3(0.16f, 2.4f, 0.11f), m.steelDark, flashes: false);
            P(PrimitiveType.Cube, blade, "Tip", new Vector3(0f, 2.55f, -0.03f), new Vector3(0.06f, 0.42f, 0.34f), m.steel, new Vector3(38f, 0f, 0f), false);
            for (int i = 0; i < 3; i++) // 刃口的缺口
                P(PrimitiveType.Cube, blade, $"Notch{i + 1}", new Vector3(0f, 0.85f + i * 0.62f, 0.23f), new Vector3(0.075f, 0.1f + i * 0.03f, 0.09f), m.dark,
                  new Vector3(0f, 0f, 0f), false);
            // 第二階段（T43）：刀身兩面的裂紋（預設關著，亮起時發暗紅光；名字以 Crack 開頭，場上的刀的複本照名字找）
            var cracks = new List<Renderer>();
            for (int face = -1; face <= 1; face += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    var crack = P(PrimitiveType.Cube, blade, $"Crack{(face < 0 ? "L" : "R")}{i + 1}", new Vector3(0.032f * face, 0.55f + i * 0.5f, 0.02f + (i % 2) * 0.07f),
                                  new Vector3(0.012f, 0.3f + (i % 2) * 0.12f, 0.035f), m.crack, new Vector3((i % 2 == 0 ? 28f : -22f), 0f, 0f), false);
                    crack.SetActive(false);
                    cracks.Add(crack.GetComponent<Renderer>());
                }
            }

            poser.model = model;
            poser.hips = hips;
            poser.chest = chest;
            poser.head = head;
            poser.earL = earL;
            poser.earR = earR;
            poser.armL = Arm(-1f);
            poser.armR = Arm(1f);
            poser.legL = Leg(-1f);
            poser.legR = Leg(1f);
            poser.tail = tail;
            poser.tailFur = new Transform[0];
            poser.tailSkin = tailSkin;
            poser.sword = sword;
            poser.swordModel = blade.gameObject;
            poser.bell = blade.Find("Bell");
            poser.jaw = jaw;
            poser.mouthInside = mouthInside;
            poser.blade = new[] { blade.Find("Blade").GetComponent<Renderer>(), blade.Find("Tip").GetComponent<Renderer>() };
            poser.eyes = eyes.ToArray();
            bristle.AddRange(headBristle);
            foreach (var g in bristle) g.SetActive(false);
            foreach (var g in pupils) g.SetActive(false);
            poser.bristleFur = bristle.ToArray();
            poser.slitPupils = pupils.ToArray();
            poser.bladeCracks = cracks.ToArray();
            var pose = poser.stancePoses[(int)BerserkerCatStance.None];
            sword.localPosition = pose.grip;
            sword.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(pose.edgeDirection, pose.bladeDirection.normalized).normalized, pose.bladeDirection.normalized);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.sharedMaterial == m.eye) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------- 尾巴 ----------

        /// 尾巴的蒙皮網格：沿 −Z 的圓管，每節關節的中段權重全給那一節、關節處平滑混合，彎起來是一條連續的尾巴；
        /// 尾端一小段用白毛材質（第二個 submesh），尖端是半球蓋。blend shape「Puff」把半徑放大 puff 倍（炸毛，BerserkerCatPoser 調權重）。
        /// 網格存成 Models/BerserkerCat/Meshes/Tail.asset（每次覆寫內容、GUID 不變）。全是視覺參數。
        static SkinnedMeshRenderer BuildTailSkin(Transform hips, Transform[] bones, Material fur, Material tip, float puff)
        {
            const int Sides = 14, RingsPerSegment = 6, CapRings = 4;
            const float RootRadius = 0.17f, EndRadius = 0.1f, TipLength = 0.34f;
            float length = bones.Length * TailSegment;

            var go = new GameObject("TailSkin");
            go.transform.SetParent(hips, false);
            go.transform.localPosition = bones[0].localPosition; // 區域座標 = 第一節（建立時尾巴是直的、關節都沒有旋轉）

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var deltas = new List<Vector3>();
            var furTris = new List<int>();
            var tipTris = new List<int>();

            BoneWeight Weight(float d)
            {
                float u = Mathf.Clamp(d / TailSegment - 0.5f, 0f, bones.Length - 1f);
                int i0 = Mathf.Min(Mathf.FloorToInt(u), bones.Length - 1);
                int i1 = Mathf.Min(i0 + 1, bones.Length - 1);
                float w = Mathf.SmoothStep(0f, 1f, u - i0);
                return i0 == i1 ? new BoneWeight { boneIndex0 = i0, weight0 = 1f }
                                : new BoneWeight { boneIndex0 = i0, weight0 = 1f - w, boneIndex1 = i1, weight1 = w };
            }

            void Ring(float d, float radius)
            {
                for (int s = 0; s <= Sides; s++)
                {
                    float a = s * Mathf.PI * 2f / Sides;
                    var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    verts.Add(n * radius + new Vector3(0f, 0f, -d));
                    normals.Add(n);
                    weights.Add(Weight(d));
                    deltas.Add(n * radius * puff);
                }
            }

            int ringCount = bones.Length * RingsPerSegment + 1;
            for (int r = 0; r < ringCount; r++)
            {
                float d = length * r / (ringCount - 1);
                Ring(d, Mathf.Lerp(RootRadius, EndRadius, d / length));
            }
            float capLength = EndRadius * 1.3f;
            for (int k = 1; k <= CapRings; k++)
            {
                float a = k * Mathf.PI * 0.5f / (CapRings + 1);
                Ring(length + capLength * Mathf.Sin(a), EndRadius * Mathf.Cos(a));
            }
            int stride = Sides + 1;
            int rings = ringCount + CapRings;
            for (int r = 0; r < rings - 1; r++)
            {
                float d = r < ringCount ? length * r / (ringCount - 1) : length;
                var list = d >= length - TipLength - 1e-4f ? tipTris : furTris;
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * stride + s, b = a + 1, c = a + stride, e = c + 1;
                    list.AddRange(new[] { a, c, b, b, c, e }); // 從外面看是順時針（Unity 的正面）
                }
            }
            int apex = verts.Count;
            verts.Add(new Vector3(0f, 0f, -(length + capLength)));
            normals.Add(Vector3.back);
            weights.Add(Weight(length));
            deltas.Add(Vector3.zero);
            int last = (rings - 1) * stride;
            for (int s = 0; s < Sides; s++) tipTris.AddRange(new[] { last + s, apex, last + s + 1 });

            // 已經有資產時直接在那個 Mesh 上重填（GUID 不變）；不要用 CopySerialized 複製 Mesh，存檔時會讓 Editor 當掉
            var mesh = GetMeshAsset(TailMeshPath, "BerserkerCat_Tail");
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(furTris, 0);
            mesh.SetTriangles(tipTris, 1);
            mesh.boneWeights = weights.ToArray();
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            mesh.AddBlendShapeFrame("Puff", 100f, deltas.ToArray(), null, null);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.sharedMaterials = new[] { fur, tip };
            float reach = length + capLength + RootRadius * (1f + puff);
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * reach * 2f); // 尾巴往哪邊彎都包得住
            return skin;
        }

        // 網格資產：不存在就建一個空的，存在就清空（含 blend shape）讓呼叫端重填
        static Mesh GetMeshAsset(string path, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                DaoDunDogBuilder.EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            mesh.Clear();
            mesh.ClearBlendShapes();
            mesh.bindposes = new Matrix4x4[0];
            return mesh;
        }

        // ---------- 材質 ----------

        static Mats GetMats() => new Mats
        {
            fur = GetMat("BerserkerCat_Fur", new Color(0.24f, 0.24f, 0.27f), 0.15f),
            furLight = GetMat("BerserkerCat_FurWhite", new Color(0.9f, 0.88f, 0.84f), 0.15f),
            dark = GetMat("BerserkerCat_Dark", new Color(0.04f, 0.04f, 0.04f), 0.6f),
            earInner = GetMat("BerserkerCat_EarInner", new Color(0.72f, 0.45f, 0.5f), 0.2f),
            scar = GetMat("BerserkerCat_Scar", new Color(0.78f, 0.56f, 0.55f), 0.2f),
            eye = GetMat("BerserkerCat_Eye", new Color(1f, 0.85f, 0.3f), 0.8f, new Color(1.2f, 0.95f, 0.3f)),
            metal = GetMat("BerserkerCat_Metal", new Color(0.36f, 0.37f, 0.4f), 0.6f),
            metalDark = GetMat("BerserkerCat_MetalDark", new Color(0.18f, 0.18f, 0.2f), 0.5f),
            brass = GetMat("BerserkerCat_Brass", new Color(0.75f, 0.58f, 0.25f), 0.7f),
            cloth = GetMat("BerserkerCat_Cloth", new Color(0.5f, 0.17f, 0.13f), 0.1f),
            wrap = GetMat("BerserkerCat_Wrap", new Color(0.58f, 0.5f, 0.36f), 0.1f),
            steel = GetMat("BerserkerCat_Steel", new Color(0.88f, 0.9f, 0.94f), 0.85f, new Color(0.12f, 0.12f, 0.13f)),
            steelDark = GetMat("BerserkerCat_SteelBack", new Color(0.55f, 0.57f, 0.6f), 0.7f),
            gold = GetMat("BerserkerCat_Bell", new Color(1f, 0.78f, 0.25f), 0.85f, new Color(0.35f, 0.25f, 0.05f)),
            // 第二階段（T43）：細瞳（金光由 BerserkerCatPoser 用 MaterialPropertyBlock 加）、刀身裂紋（暗紅光由 Poser 加）
            pupil = GetMat("BerserkerCat_Pupil", new Color(0.08f, 0.05f, 0.02f), 0.8f, new Color(1.5f, 1f, 0.2f)),
            crack = GetMat("BerserkerCat_Crack", new Color(0.3f, 0.04f, 0.02f), 0.3f),
        };

        /// 有 Emission 的 URP Lit 材質（預兆閃光用 MaterialPropertyBlock 改 _EmissionColor）；只在不存在時建立。
        static Material GetMat(string name, Color color, float smoothness, Color? emission = null)
        {
            DaoDunDogBuilder.EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
