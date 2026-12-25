using BossFight.Boss;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 狂戰貓轉階段演出（T43，`docs/boss-berserker-cat.md`「轉階段演出」）的舞台：同物件的 CutsceneDirector 播 Timeline（Assets/Timelines/BerserkerCat/Transition.playable）。
    /// 開始播時先讓狂戰貓面向玩家，再把鏡頭組（shotRig，底下是演出的 CinemachineCamera）擺到狂戰貓的位置與朝向：Boss 在場上哪裡轉階段都拍得到臉。
    /// Timeline 的提示點（CutsceneCueMarker）轉成 BerserkerCatTransition 的步驟：眼睛變紅、瞳孔縮成細線 → 全身炸毛、仰天咆哮（推開玩家）→ 舉刀、鐵殼炸開露出血月刃。
    /// 第 1 步（跪地）在 Boss 進入轉階段時就由 BerserkerCatTransition 自己做；跳過演出時中間的提示點不會送，換階段時外觀一次到位。
    /// </summary>
    [RequireComponent(typeof(CutsceneDirector))]
    [DisallowMultipleComponent]
    public class BerserkerCatTransitionStage : MonoBehaviour
    {
        [Tooltip("狂戰貓的轉階段動作與第二階段外觀")]
        [SerializeField] BerserkerCatTransition actor;
        [Tooltip("演出鏡頭的父物件：開始播時擺到狂戰貓腳下、朝向跟狂戰貓一樣（+Z = 狂戰貓的正面）")]
        [SerializeField] Transform shotRig;

        CutsceneDirector director;

        void Awake() => director = GetComponent<CutsceneDirector>();

        void OnEnable()
        {
            director.OnCutsceneStarted += HandleStarted;
            director.OnCue += HandleCue;
        }

        void OnDisable()
        {
            director.OnCutsceneStarted -= HandleStarted;
            director.OnCue -= HandleCue;
        }

        void HandleStarted()
        {
            if (actor == null) return;
            actor.FacePlayerNow();
            if (shotRig != null) shotRig.SetPositionAndRotation(actor.transform.position, actor.transform.rotation);
        }

        void HandleCue(CutsceneCue cue)
        {
            if (actor == null) return;
            switch (cue)
            {
                case CutsceneCue.BerserkerPupils: actor.SlitPupils(); break;
                case CutsceneCue.BerserkerRoar: actor.Roar(); break;
                case CutsceneCue.BerserkerBladeGlow: actor.IgniteBlade(); break;
            }
        }
    }
}
