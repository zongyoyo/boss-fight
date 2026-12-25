using System.Collections.Generic;
using BossFight.Boss;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的登場演出與鏡頭重點（T45，`docs/boss-berserker-cat.md`「登場」「鏡頭重點」「音效提示規範」）：BerserkerCatBuilder 的一部分（Build Boss／Build Arena 會跑）。
    /// 登場：場景物件 BerserkerCatIntroCutscene（CutsceneDirector + PlayableDirector + BerserkerCatIntroStage，演出鏡頭組 ShotRig 擺在狂戰貓腳下、+Z = 狂戰貓的正面），
    /// Timeline `Timelines/BerserkerCat/Intro.playable`（只在不存在時建立，之後在 Timeline 視窗調）、字卡與跳過提示（IntroCutsceneBuilder.BuildUI，另一個 Canvas），
    /// 字卡與長按秒數的資產 `ScriptableObjects/Cutscene/BerserkerCatIntroSettings.asset`（只在不存在時建立）。
    /// 鏡頭重點：場景物件 BerserkerCatCameraCues（Cutscene 層，資料 `ScriptableObjects/Cutscene/BerserkerCatCamera.asset`，只在不存在時建立），F12 換成複本。
    /// </summary>
    public static partial class BerserkerCatBuilder
    {
        const string IntroName = "BerserkerCatIntroCutscene";
        const string IntroUiName = "BerserkerCatIntroUI";
        const string IntroTimelinePath = "Assets/Timelines/BerserkerCat/Intro.playable";
        const string IntroSettingsPath = "Assets/ScriptableObjects/Cutscene/BerserkerCatIntroSettings.asset";
        const string CameraCuesName = "BerserkerCatCameraCues";
        const string CameraDataPath = "Assets/ScriptableObjects/Cutscene/BerserkerCatCamera.asset";
        const string FeedbackPath = "Assets/ScriptableObjects/Feedback/CombatFeedback.asset";
        // 登場的鏡頭名稱（Cinemachine 片段用同樣的名稱對應）與 Timeline 長度
        const string ShotIntroWide = "BCI Wide", ShotIntroEar = "BCI Ear", ShotIntroStretch = "BCI Stretch", ShotIntroDraw = "BCI Draw", ShotIntroRoar = "BCI Roar";
        const double IntroDuration = 10.5;
        const float IntroWalkDistance = 4f; // 狗從出生點往狂戰貓走幾公尺（演出的走位）

        // ---------- 登場演出 ----------

        static CutsceneDirector BuildIntroCutscene(BossController boss, AudioManager audio)
        {
            var old = GameObject.Find(IntroName);
            if (old != null) Object.DestroyImmediate(old);
            var oldUi = GameObject.Find(IntroUiName);
            if (oldUi != null) Object.DestroyImmediate(oldUi);

            var brain = Object.FindAnyObjectByType<CinemachineBrain>();
            var cameraController = Object.FindAnyObjectByType<CameraController>();
            var actor = boss.GetComponent<BerserkerCatIntro>();
            var poser = boss.GetComponent<BerserkerCatPoser>();
            var spawner = PlayerSpawnerBuilder.Find();
            if (brain == null || cameraController == null || actor == null || poser == null || spawner == null)
            {
                Debug.LogError("[BerserkerCat] 登場演出需要場景裡的 CinemachineBrain、CameraController、PlayerSpawner 與狂戰貓的 BerserkerCatIntro；沒有建立，直接開打。");
                return null;
            }

            var root = new GameObject(IntroName);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            var cutscene = root.AddComponent<CutsceneDirector>();
            var settings = GetIntroSettings();
            DaoDunDogBuilder.SetReference(cutscene, "settings", settings);
            DaoDunDogBuilder.SetReference(cutscene, "cameraController", cameraController);
            DaoDunDogBuilder.SetReference(cutscene, "faceTarget", boss.transform);
            var stage = root.AddComponent<BerserkerCatIntroStage>();
            DaoDunDogBuilder.SetReference(stage, "actor", actor);

            // 鏡頭組：狂戰貓開打前一定在場地中央，鏡頭位置固定（+Z = 狂戰貓的正面 = 玩家走進來的方向）
            var rig = DaoDunDogBuilder.Node(root.transform, "ShotRig", Vector3.zero);
            rig.SetPositionAndRotation(new Vector3(boss.transform.position.x, 0f, boss.transform.position.z), boss.transform.rotation);
            var freeLook = new SerializedObject(cameraController).FindProperty("freeLookCamera").objectReferenceValue as CinemachineCamera;
            var lens = freeLook != null ? freeLook.Lens : LensSettings.Default;
            var head = poser.head != null ? poser.head : boss.transform;
            var sleeping = DaoDunDogBuilder.Node(rig, "SleepTarget", new Vector3(0f, 0.7f, 0.8f));
            var body = DaoDunDogBuilder.Node(rig, "BodyTarget", new Vector3(0f, 1.4f, 0.4f));
            var high = DaoDunDogBuilder.Node(rig, "DrawTarget", new Vector3(0f, 1.9f, 0f));
            var roar = DaoDunDogBuilder.Node(rig, "RoarTarget", new Vector3(0f, 2.5f, 0f));
            var shots = new Dictionary<string, CinemachineCamera>();
            void Shot(string name, Vector3 local, Transform lookAt, float fov) =>
                shots[name] = IntroCutsceneBuilder.Shot(rig, name, rig.TransformPoint(local), lookAt, fov, lens);
            // 1. 遠景（狗的後上方）：狗走進來，貓趴在場中央的刀上 → 2. 頭的特寫（耳朵轉動）→ 3. 側面低角度全身（伸懶腰、打哈欠，看清體型與刀長）
            // → 4. 拔刀扛肩的中景 → 5. 仰拍咆哮，最後混回戰鬥視角
            Shot(ShotIntroWide, new Vector3(2.5f, 4.5f, 14.2f), sleeping, 42f); // 在隱形牆（約 16.2 m）內，不被樹擋住
            Shot(ShotIntroEar, new Vector3(1.0f, 0.45f, 4.3f), head, 32f); // 貼著地面拍：趴著時臉朝下，從上面只看得到頭頂
            Shot(ShotIntroStretch, new Vector3(-7f, 0.7f, 3.8f), body, 50f);
            Shot(ShotIntroDraw, new Vector3(3.8f, 1.7f, 5.6f), high, 45f);
            Shot(ShotIntroRoar, new Vector3(-1.8f, 0.5f, 5.2f), roar, 54f);

            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(IntroTimelinePath);
            if (timeline == null)
            {
                Vector3 from = spawner.transform.position;
                Vector3 toBoss = boss.transform.position - from;
                toBoss.y = 0f;
                Vector3 to = from + (toBoss.sqrMagnitude > 1e-4f ? toBoss.normalized : Vector3.forward) * IntroWalkDistance;
                timeline = CreateIntroTimeline(from, to);
            }
            director.playableAsset = timeline;
            var preview = PlayerSpawnerBuilder.Preview();
            foreach (var track in timeline.GetOutputTracks())
            {
                switch (track)
                {
                    case CinemachineTrack cams:
                        director.SetGenericBinding(track, brain);
                        foreach (var clip in cams.GetClips())
                        {
                            var shot = (CinemachineShot)clip.asset;
                            if (!shots.TryGetValue(clip.displayName, out var cam))
                            {
                                Debug.LogWarning($"[BerserkerCat] 登場鏡頭片段「{clip.displayName}」找不到同名的鏡頭，請在 Timeline 手動指定。");
                                continue;
                            }
                            if (PropertyName.IsNullOrEmpty(shot.VirtualCamera.exposedName))
                            {
                                shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase> { exposedName = new PropertyName(GUID.Generate().ToString()) };
                                EditorUtility.SetDirty(shot);
                            }
                            director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
                        }
                        break;
                    case ActorWalkTrack _:
                        director.SetGenericBinding(track, preview != null ? preview.Controller : null); // 進 Play 時 CutsceneDirector.BindPlayer 改綁生成的角色
                        break;
                    case MusicCueTrack _:
                        director.SetGenericBinding(track, audio);
                        break;
                }
            }

            IntroCutsceneBuilder.BuildUI(cutscene, settings, IntroUiName); // 字卡「BOSS FIGHT／狂戰貓」與跳過提示
            return cutscene;
        }

        // 企劃書「登場」：趴在刀上睡覺 → 玩家靠近時耳朵轉動 → 伸懶腰、打哈欠 → 單手拔起重刃刀扛上肩 → 咆哮 → 戰鬥開始（無架式），10.5 秒
        static TimelineAsset CreateIntroTimeline(Vector3 walkFrom, Vector3 walkTo)
        {
            DaoDunDogBuilder.EnsureFolder(IntroTimelinePath.Substring(0, IntroTimelinePath.LastIndexOf('/')));
            var tl = ScriptableObject.CreateInstance<TimelineAsset>();
            tl.name = "Intro";
            AssetDatabase.CreateAsset(tl, IntroTimelinePath);
            tl.durationMode = TimelineAsset.DurationMode.FixedLength;
            tl.fixedDuration = IntroDuration;

            var cams = tl.CreateTrack<CinemachineTrack>(null, "Cameras");
            IntroCutsceneBuilder.ShotClip(cams, ShotIntroWide, 0.0, 2.6);
            IntroCutsceneBuilder.ShotClip(cams, ShotIntroEar, 2.5, 1.2);
            IntroCutsceneBuilder.ShotClip(cams, ShotIntroStretch, 3.6, 3.1);
            IntroCutsceneBuilder.ShotClip(cams, ShotIntroDraw, 6.6, 1.7);
            IntroCutsceneBuilder.ShotClip(cams, ShotIntroRoar, 8.2, 2.3).easeOutDuration = 0.7;

            // 刀盾狗從出生點往狂戰貓走幾步停下（跳過時 Hold 在終點）
            var walk = IntroCutsceneBuilder.Clip<ActorWalkClip>(tl.CreateTrack<ActorWalkTrack>(null, "Dog Walk"), "Walk In", 0.0, 2.5);
            var wb = ((ActorWalkClip)walk.asset).template;
            wb.from = walkFrom;
            wb.to = walkTo;
            IntroCutsceneBuilder.Hold(walk);

            // 咆哮時開始戰鬥音樂（場景的 AudioManager 沒有指定 battleMusic 時沒有聲音）
            IntroCutsceneBuilder.Clip<MusicCueClip>(tl.CreateTrack<MusicCueTrack>(null, "Music"), "Battle Music", 8.6, 1.9);

            tl.CreateMarkerTrack();
            void Cue(double at, CutsceneCue kind) => tl.markerTrack.CreateMarker<CutsceneCueMarker>(at).kind = kind;
            Cue(2.8, CutsceneCue.BerserkerIntroEar);
            Cue(3.9, CutsceneCue.BerserkerIntroStretch);
            Cue(5.3, CutsceneCue.BerserkerIntroYawn);
            Cue(6.8, CutsceneCue.BerserkerIntroDraw);
            Cue(7.3, CutsceneCue.BerserkerIntroShoulder);
            Cue(8.6, CutsceneCue.BerserkerIntroRoar);
            Cue(9.9, CutsceneCue.BerserkerIntroReady);
            var title = tl.markerTrack.CreateMarker<CutsceneEventMarker>(8.7);
            title.kind = CutsceneEvent.TitleCard;
            title.duration = 1.6f;

            EditorUtility.SetDirty(tl);
            AssetDatabase.SaveAssets();
            return tl;
        }

        // 字卡與長按秒數（只在不存在時建立；長按秒數照 OIIA 的開場）
        static IntroCutsceneSettings GetIntroSettings() => GetOrCreate<IntroCutsceneSettings>(IntroSettingsPath, s =>
        {
            var shared = AssetDatabase.LoadAssetAtPath<IntroCutsceneSettings>(CutsceneSettingsPath);
            if (shared != null) s.skipHoldTime = shared.skipHoldTime;
            s.title = GameTextEditor.Ensure("cutscene.title", "BOSS FIGHT");
            s.bossName = GameTextEditor.Ensure("cutscene.berserker_cat_intro_settings.boss_name", "狂戰貓");
        });

        // ---------- 鏡頭重點 ----------

        static void BuildCameraCues(BossController boss)
        {
            var old = GameObject.Find(CameraCuesName);
            if (old != null) Object.DestroyImmediate(old);
            var cameraController = Object.FindAnyObjectByType<CameraController>();
            if (cameraController == null)
            {
                Debug.LogError("[BerserkerCat] 場景裡沒有 CameraController，鏡頭重點沒有建立。");
                return;
            }
            var data = GetOrCreate<BerserkerCatCameraData>(CameraDataPath, _ => { });
            var cues = new GameObject(CameraCuesName).AddComponent<BerserkerCatCameraCues>();
            DaoDunDogBuilder.SetReference(cues, "data", data);
            DaoDunDogBuilder.SetReference(cues, "cameraController", cameraController);
            DaoDunDogBuilder.SetReference(cues, "boss", boss);
            DaoDunDogBuilder.SetReference(cues, "stagger", boss.GetComponent<BossStagger>());
            DaoDunDogBuilder.SetReference(cues, "finisher", boss.GetComponent<BerserkerCatFinisher>());
        }

        // 跳斬落地的震動長度（企劃書「鏡頭重點」：強烈震動 0.3 秒）；只在還沒設過時寫入，之後在資產調
        static void UpgradeFeedbackT45()
        {
            var data = AssetDatabase.LoadAssetAtPath<CombatFeedbackData>(FeedbackPath);
            if (data == null || data.berserkerJumpLand.shakeDuration > 0f) return;
            data.berserkerJumpLand.shakeDuration = 0.3f;
            EditorUtility.SetDirty(data);
        }
    }
}
