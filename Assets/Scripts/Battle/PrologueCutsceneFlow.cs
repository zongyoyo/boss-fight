using System;
using BossFight.Boss;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BossFight.Battle
{
    /// <summary>
    /// 序章的上層演出協調（T30）：開場（玩家起身、帶過空地）→ 教學；教學結尾鑽回 → 守衛登場 → 開戰；活過萬根齊發 → 轉階段演出 → 二階段；擊倒、勝利演出 → 單次提交結局。
    /// Timeline 只送 CutsceneCue，這裡接對白、角色與戰鬥；台詞與說話者讀 GuardianBattleData／TutorialData／PrologueCutsceneData。
    /// 也是序章這場戰鬥給開發者工具的入口（IBattleDebugTarget）。
    /// T34 重複挑戰（PrologueOutcome.IsChallenge）：不播序章開場與教學（中止教學），一開始就播守衛登場，播完照常開戰；
    /// 這次執行看過一次登場（BattleSession，依 Boss id）之後可以長按跳過，跳過時套上登場結尾的天色與守衛外觀再開戰。
    /// </summary>
    public class PrologueCutsceneFlow : MonoBehaviour, IBattleDebugTarget
    {
        [SerializeField] TutorialDirector tutorial;
        [SerializeField] GuardianPhaseController guardian;
        [SerializeField] GuardianPhaseTwo phaseTwo;
        [SerializeField] PrologueOutcome outcome;
        [SerializeField] InputLockArbiter session;
        [SerializeField] DialogueSession dialogue;
        [SerializeField] DaisyMentor mentor;
        [SerializeField] GuardianFullPowerVisual fullPower;
        [SerializeField] AudioManager audioManager;
        [SerializeField] CameraController cameraController;
        [SerializeField] SceneFlow sceneFlow;
        [SerializeField] GamePause pause;
        [SerializeField] PrologueCutsceneData data;
        [SerializeField] PrologueCinematicStage stage;
        [SerializeField] CutsceneDirector entrance, transition, knockdown, victory;
        [Tooltip("序章開場；留空時教學直接開始")]
        [SerializeField] CutsceneDirector opening;

        enum Kind { None, Entrance, Transition, Knockdown, Victory, Opening }

        Kind kind;
        CutsceneDirector current;
        int victoryToken, dialogueId;
        bool entered, powered, retryCommit, committing;
        InputAction submit;
        BattleState debugState;
        int selfCostCount;
        float selfCostTotal, selfCostLast;

        GuardianBattleData Battle => guardian.Data;

        void Awake()
        {
            submit = InputSystem.actions?.FindAction("UI/Submit", false);
        }

        void OnEnable()
        {
            tutorial.OnEndingBurrowStarted += Enter;
            phaseTwo.OnTransitionPresentationRequested += Transition;
            phaseTwo.OnSelfCost += HandleSelfCost;
            guardian.OnStageChanged += HandleStage;
            outcome.OnVictoryPresentationRequested += Victory;
            outcome.OnKnockdownRequested += Knockdown;
            sceneFlow.OnLoadingChanged += Loading;
            dialogue.OnFinished += DialogueFinished;
            foreach (var seq in Sequences())
            {
                seq.OnCutsceneFinished += Finished;
                seq.OnCutsceneCancelled += Cancelled;
                seq.OnCue += Cue;
            }
        }

        void Start()
        {
            if (guardian.Stage != GuardianStage.Dormant || sceneFlow.IsLoading) return;
            if (outcome.IsChallenge)
            {
                StartChallenge();
                return;
            }
            // 開場與教學只在序章一開始跑一次；沒接開場演出就直接開始教學
            if (opening != null) Begin(Kind.Opening, opening);
            else tutorial.StartApproach();
            audioManager.PlayMusic(data.tutorialMusic);
        }

        void OnDisable()
        {
            tutorial.OnEndingBurrowStarted -= Enter;
            phaseTwo.OnTransitionPresentationRequested -= Transition;
            phaseTwo.OnSelfCost -= HandleSelfCost;
            guardian.OnStageChanged -= HandleStage;
            outcome.OnVictoryPresentationRequested -= Victory;
            outcome.OnKnockdownRequested -= Knockdown;
            sceneFlow.OnLoadingChanged -= Loading;
            dialogue.OnFinished -= DialogueFinished;
            Cancelled();
            foreach (var seq in Sequences())
            {
                seq.OnCutsceneFinished -= Finished;
                seq.OnCutsceneCancelled -= Cancelled;
                seq.OnCue -= Cue;
            }
            session.SetInputLocked(this, false);
            session.SetCursorReleased(this, false);
        }

        CutsceneDirector[] Sequences() => opening != null ? new[] { entrance, transition, knockdown, victory, opening } : new[] { entrance, transition, knockdown, victory };

        void Enter()
        {
            if (entered || guardian.Stage != GuardianStage.Dormant) return;
            entered = true;
            Begin(Kind.Entrance, entrance);
            tutorial.ReleaseCompletionLock();
            SetDebugState(BattleState.Intro);
        }

        // 重複挑戰：教學整段略過，直接播登場（看過一次之後可以長按跳過）
        void StartChallenge()
        {
            entered = true;
            tutorial.Abort();
            string id = outcome.Definition.id;
            bool canSkip = BattleSession.IsChallengeEntranceSeen(id);
            BattleSession.MarkChallengeEntranceSeen(id); // 開始播就算看過，中途離開下次也能跳過
            Begin(Kind.Entrance, entrance, canSkip);
            SetDebugState(BattleState.Intro);
        }

        void Transition()
        {
            powered = false;
            Begin(Kind.Transition, transition);
        }

        void Knockdown() => Begin(Kind.Knockdown, knockdown);

        void Victory(int token)
        {
            victoryToken = token;
            Begin(Kind.Victory, victory);
        }

        void Begin(Kind next, CutsceneDirector seq, bool canSkip = false)
        {
            if (current != null && current.IsPlaying) current.Cancel();
            session.SetInputLocked(this, true);
            stage.ResetTransient();
            kind = next;
            current = seq;
            retryCommit = false;
            stage.AlignToPlayer();
            dialogue.Hide();
            if (next != Kind.Transition) audioManager.StopMusic();
            seq.Play(canSkip);
        }

        void Cue(CutsceneCue cue)
        {
            if (kind == Kind.None || sceneFlow.IsLoading) return;
            switch (cue)
            {
                case CutsceneCue.TransitionLine:
                    dialogueId = dialogue.Begin(Battle.guardianName, new string[] { Battle.phase2Line }, false);
                    break;
                case CutsceneCue.Power:
                    if (powered) return;
                    powered = true;
                    dialogue.Hide();
                    fullPower.SetFullPower();
                    audioManager.PlayMusic(data.phase2Music);
                    break;
                case CutsceneCue.Farewell:
                    dialogue.Begin(Battle.guardianName, new string[] { data.farewellLine }, false, false);
                    break;
                case CutsceneCue.FlowerEmerge:
                    mentor.Emerge();
                    break;
                case CutsceneCue.Surprise:
                    dialogue.Begin(tutorial.Data.speaker, new string[] { data.surpriseLine }, false, false);
                    mentor.Talk();
                    break;
                case CutsceneCue.FlowerBurrow:
                    dialogue.Hide();
                    mentor.Burrow();
                    break;
                case CutsceneCue.MoundPeek:
                    mentor.Peek();
                    break;
            }
        }

        void DialogueFinished(int id, bool completed)
        {
            if (kind == Kind.Transition && !powered && completed && id == dialogueId) transition.JumpToCue(CutsceneCue.Power);
        }

        void Finished(bool skipped)
        {
            if (kind == Kind.None || sceneFlow.IsLoading) return;
            if (skipped && kind != Kind.Entrance)
            {
                Cancelled();
                return;
            }
            dialogue.Hide();
            if (kind == Kind.Opening)
            {
                stage.ResetTransient();
                cameraController.ResetBehind(mentor.transform.position);
                tutorial.StartApproach();
            }
            else if (kind == Kind.Entrance)
            {
                // 跳過（T34 重複挑戰）時 Timeline 停在結尾前，自訂軌道的值不一定留著：照登場結尾補上
                if (skipped) ApplyEntranceEnd();
                stage.ResetTransient();
                StartGuardianBattle();
            }
            else if (kind == Kind.Transition)
            {
                stage.ResetTransient();
                phaseTwo.CompleteTransition();
            }
            else
            {
                // 演出已正常結束才嘗試提交；存檔失敗保留相同 token，確認鍵可重試
                retryCommit = true;
                TryCommit();
                return;
            }
            kind = Kind.None;
            current = null;
            session.SetInputLocked(this, false);
        }

        void StartGuardianBattle()
        {
            guardian.StartBattle();
            audioManager.PlayMusic(data.phase1Music);
            cameraController.ResetBehind(guardian.Boss.transform.position);
        }

        void TryCommit()
        {
            bool keepBlack = kind == Kind.Knockdown;
            committing = true;
            bool saved = kind == Kind.Victory ? outcome.CompleteVictoryPresentation(victoryToken) : outcome.CompleteKnockdownPresentation();
            committing = false;
            if (!saved)
            {
                stage.ShowSaveFailure(true);
                session.SetCursorReleased(this, true);
                return;
            }
            retryCommit = false;
            stage.ShowSaveFailure(false);
            stage.ResetTransient();
            if (keepBlack) stage.Apply(CinematicValue.Black, 1f);
            kind = Kind.None;
            current = null;
            session.SetInputLocked(this, false);
            session.SetCursorReleased(this, false);
        }

        void Update()
        {
            if (retryCommit && !(pause != null && pause.IsPaused) && submit != null && submit.WasPressedThisFrame()) TryCommit();
        }

        void Loading(bool loading)
        {
            if (loading && !committing && kind != Kind.None) Cancelled();
        }

        void Cancelled()
        {
            var old = kind;
            kind = Kind.None;
            retryCommit = false;
            var seq = current;
            current = null;
            if (seq != null && seq.IsPlaying) seq.Cancel();
            if (old == Kind.Victory && outcome != null) outcome.CancelVictoryPresentation(victoryToken);
            if (old == Kind.Knockdown && outcome != null) outcome.CancelKnockdownPresentation();
            if (old == Kind.Transition && phaseTwo != null) phaseTwo.CancelTransition();
            // 開場被中止（開發者跳步或略過登場）時教學照樣能開始；已經開始就不動
            if (old == Kind.Opening && tutorial != null && tutorial.isActiveAndEnabled && gameObject.scene.isLoaded) tutorial.StartApproach();
            if (stage != null)
            {
                stage.ResetTransient();
                stage.ShowSaveFailure(false);
            }
            if (dialogue != null) dialogue.Hide();
            if (session != null)
            {
                session.SetInputLocked(this, false);
                session.SetCursorReleased(this, false);
            }
        }

        // ---------- 開發者工具（IBattleDebugTarget 與序章面板，只給 Debug 呼叫） ----------

        /// <summary>開發者略過登場直接開戰：中止教學，套上登場演出結尾的天色與守衛外觀，照登場結束的流程開戰。</summary>
        public bool DebugSkipEntrance()
        {
            if (guardian.Stage != GuardianStage.Dormant) return false;
            if (kind == Kind.Entrance || kind == Kind.Opening) Cancelled();
            entered = true;
            tutorial.Abort();
            ApplyEntranceEnd();
            stage.ResetTransient();
            StartGuardianBattle();
            return guardian.Stage == GuardianStage.Phase1;
        }

        // 登場演出結尾的狀態：守衛升起、地裂、天色變暗
        void ApplyEntranceEnd()
        {
            stage.Apply(CinematicValue.Rise, 1f);
            stage.Apply(CinematicValue.GroundCrack, 1f);
            stage.Apply(CinematicValue.Darkness, 1f);
        }

        void HandleStage(GuardianStage value)
        {
            switch (value)
            {
                case GuardianStage.Phase1: SetDebugState(BattleState.Phase1); break;
                case GuardianStage.RootBarrage: SetDebugState(BattleState.Ultimate); break;
                case GuardianStage.AwaitingPhase2: SetDebugState(BattleState.Transition); break;
                case GuardianStage.Phase2: SetDebugState(BattleState.Phase2); break;
                case GuardianStage.Stopped: SetDebugState(outcome.IsKnockdownPending || outcome.IsChallengeDefeat ? BattleState.Defeat : BattleState.Victory); break;
            }
        }

        void HandleSelfCost(float amount)
        {
            selfCostCount++;
            selfCostTotal += amount;
            selfCostLast = amount;
        }

        void SetDebugState(BattleState value)
        {
            if (debugState == value) return;
            debugState = value;
            OnDebugStateChanged?.Invoke(value);
        }

        public event Action<BattleState> OnDebugStateChanged;
        string IBattleDebugTarget.DebugBossName => Battle.guardianName;
        BattleState IBattleDebugTarget.DebugState => debugState;
        bool IBattleDebugTarget.DebugUltimateBeforeTransition => true;
        string IBattleDebugTarget.DebugUltimateName => guardian.Barrage != null ? guardian.Barrage.DisplayName : GameText.Get("debug.prologue_flow.ultimate_name.0");
        bool IBattleDebugTarget.DebugHasBerserk => false;
        string IBattleDebugTarget.DebugTargetTime => null;
        Difficulty IBattleDebugTarget.DebugDifficulty => Difficulty.Hard;
        int IBattleDebugTarget.DebugAttempt => outcome.IsChallenge ? outcome.Attempt : 1;
        bool IBattleDebugTarget.DebugIsOver => outcome.HasOutcome;
        BossMove IBattleDebugTarget.DebugPendingMove => guardian.RootBarrageRequested ? guardian.Barrage : null;
        string IBattleDebugTarget.DebugNextPhaseHint => GameText.Get("debug.prologue_flow.next_phase_hint.0");

        // F1：還沒開戰 → 略過登場開戰；一階段 → 萬根齊發；萬根中 → 直接進轉階段演出
        string IBattleDebugTarget.DebugNextPhase()
        {
            switch (guardian.Stage)
            {
                case GuardianStage.Dormant:
                    return DebugSkipEntrance() ? GameText.Get("debug.prologue_flow.next_phase.0") : GameText.Get("debug.prologue_flow.next_phase.1");
                case GuardianStage.Phase1:
                    guardian.RequestRootBarrage();
                    return GameText.Format("debug.prologue_flow.next_phase.2", guardian.Barrage.DisplayName, Battle.guidanceRadius);
                case GuardianStage.RootBarrage:
                    return phaseTwo.DebugEnterPhase2() ? GameText.Get("debug.prologue_flow.next_phase.3") : GameText.Get("debug.prologue_flow.next_phase.4");
                default:
                    return GameText.Get("debug.prologue_flow.next_phase.5");
            }
        }

        // F6：越過一階段的血量鎖，直接觸發勝利演出
        string IBattleDebugTarget.DebugDefeatBoss()
        {
            var health = guardian.Health;
            if (guardian.Stage == GuardianStage.Dormant) return GameText.Get("debug.prologue_flow.defeat_boss.0");
            if (health.IsDefeated || outcome.HasOutcome) return null;
            health.HealthFloor = 0f;
            health.DebugSetHealth(0f);
            return GameText.Get("debug.prologue_flow.defeat_boss.1");
        }

        // F5：重新載入序章（從教學開頭）；重複挑戰（T34）時照挑戰的重試，經 SceneFlow 重新進挑戰
        void IBattleDebugTarget.DebugRetry()
        {
            if (outcome.IsChallenge)
            {
                outcome.Retry();
                return;
            }
            Time.timeScale = 1f; // 慢動作或畫面停頓中按下時不要把 timeScale 帶到新場景
            SceneManager.LoadScene(gameObject.scene.name);
        }

        // F3 選到萬根齊發：走一階段的萬根流程（無敵、計時、轉階段），不當成一般招式
        bool IBattleDebugTarget.DebugForceMove(BossMove move)
        {
            if (move == null || move != guardian.Barrage) return false;
            guardian.RequestRootBarrage();
            return true;
        }

        string IBattleDebugTarget.DebugPanelLines()
        {
            var health = guardian.Health;
            string stageName = StageName(guardian.Stage);
            string limit = guardian.Stage == GuardianStage.Phase1 ? GameText.Format("debug.prologue_flow.panel_lines.0", Battle.phaseDuration, Battle.guidanceAt) : " s";
            string floor = health.HealthFloor > 0f ? GameText.Format("debug.prologue_flow.panel_lines.1", health.HealthFloor, Battle.healthFloorRatio) : GameText.Get("debug.prologue_flow.panel_lines.2");
            string request = guardian.RootBarrageRequested ? GameText.Format("debug.prologue_flow.panel_lines.3", guardian.Barrage.DisplayName) : "";
            string cost = GameText.Format("debug.prologue_flow.panel_lines.4", Battle.selfCostRatio, selfCostCount, selfCostTotal, selfCostLast);
            return GameText.Format("debug.prologue_flow.panel_lines.5", stageName, guardian.Elapsed, limit, floor, request, cost);
        }

        static string StageName(GuardianStage s)
        {
            switch (s)
            {
                case GuardianStage.Dormant: return GameText.Get("debug.prologue_flow.stage_name.0");
                case GuardianStage.Phase1: return GameText.Get("debug.prologue_flow.stage_name.1");
                case GuardianStage.RootBarrage: return GameText.Get("debug.prologue_flow.ultimate_name.0");
                case GuardianStage.AwaitingPhase2: return GameText.Get("debug.prologue_flow.stage_name.2");
                case GuardianStage.Phase2: return GameText.Get("debug.prologue_flow.stage_name.3");
                case GuardianStage.Stopped: return GameText.Get("debug.prologue_flow.stage_name.4");
                default: return s.ToString();
            }
        }
    }
}
