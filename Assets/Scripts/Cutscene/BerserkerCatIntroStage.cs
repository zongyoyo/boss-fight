using BossFight.Boss;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 狂戰貓登場演出（T45，`docs/boss-berserker-cat.md`「登場」）的舞台：同物件的 CutsceneDirector 播 Timeline（Assets/Timelines/BerserkerCat/Intro.playable）。
    /// 開始播時讓狂戰貓趴在刀上睡覺；Timeline 的提示點（CutsceneCueMarker）轉成 BerserkerCatIntro 的步驟：
    /// 耳朵轉動 → 伸懶腰 → 打哈欠 → 拔刀 → 扛上肩 → 咆哮 → 放下刀（「無」架式）。演出結束（播完或跳過）時再收尾一次，跳過時直接回到開打的樣子。
    /// 鏡頭是 Timeline 的 Cinemachine 片段（場景裡固定位置的演出鏡頭，狂戰貓開打前一定在場地中央）；狗走進來是 ActorWalk 軌道。
    /// </summary>
    [RequireComponent(typeof(CutsceneDirector))]
    [DisallowMultipleComponent]
    public class BerserkerCatIntroStage : MonoBehaviour
    {
        [Tooltip("狂戰貓的登場動作")]
        [SerializeField] BerserkerCatIntro actor;

        CutsceneDirector director;

        void Awake() => director = GetComponent<CutsceneDirector>();

        void OnEnable()
        {
            director.OnCutsceneStarted += HandleStarted;
            director.OnCue += HandleCue;
            director.OnCutsceneFinished += HandleFinished;
        }

        void OnDisable()
        {
            director.OnCutsceneStarted -= HandleStarted;
            director.OnCue -= HandleCue;
            director.OnCutsceneFinished -= HandleFinished;
        }

        void HandleStarted()
        {
            if (actor != null) actor.BeginSleep();
        }

        void HandleFinished(bool skipped)
        {
            if (actor != null) actor.Finish();
        }

        void HandleCue(CutsceneCue cue)
        {
            if (actor == null) return;
            switch (cue)
            {
                case CutsceneCue.BerserkerIntroEar: actor.TwitchEar(); break;
                case CutsceneCue.BerserkerIntroStretch: actor.Stretch(); break;
                case CutsceneCue.BerserkerIntroYawn: actor.Yawn(); break;
                case CutsceneCue.BerserkerIntroDraw: actor.Draw(); break;
                case CutsceneCue.BerserkerIntroShoulder: actor.Shoulder(); break;
                case CutsceneCue.BerserkerIntroRoar: actor.Roar(); break;
                case CutsceneCue.BerserkerIntroReady: actor.Finish(); break;
            }
        }
    }
}
