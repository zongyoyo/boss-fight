using System;
using System.Collections.Generic;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Player;
using BossFight.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossFight.Battle
{
    /// <summary>戰鬥流程的狀態：Intro → Phase1 → Transition → Phase2 → Ultimate → Berserk，最後是 Victory 或 Defeat。</summary>
    public enum BattleState
    {
        /// <summary>還沒開始（Start 之前）。</summary>
        None,
        /// <summary>開場動畫：玩家輸入鎖定，Boss 還沒行動。</summary>
        Intro,
        /// <summary>第一階段：BossController 從開場序列開始出招。</summary>
        Phase1,
        /// <summary>轉階段演出：Boss 無敵、場上 Hazard 已清掉、玩家輸入鎖定。</summary>
        Transition,
        /// <summary>第二階段。</summary>
        Phase2,
        /// <summary>終極技：Boss 血量首次降到狂暴門檻，放 OIIA 大迴旋（浮空倒數、安全區、落地頭暈）；頭暈結束後進入 Berserk。</summary>
        Ultimate,
        /// <summary>狂暴（HP ≤ 400）：出招間隔 0.3 秒、冷卻 ×0.75、音樂 1.3 倍速，招式池不變。</summary>
        Berserk,
        /// <summary>勝利：Boss 血量歸零（Boss 自己停止選招、清掉 Hazard、倒地）。</summary>
        Victory,
        /// <summary>失敗：玩家血量歸零。Boss 不停手、音樂照播，繼續在倒下的玩家旁邊出招（嘲諷）。</summary>
        Defeat,
    }

    /// <summary>一場戰鬥的結算，OnBattleResult 送出，勝敗畫面顯示。</summary>
    public readonly struct BattleResult
    {
        /// <summary>true = 勝利，false = 失敗。</summary>
        public readonly bool victory;
        /// <summary>從第一階段開打到分出勝負的秒數（遊戲時間，不含開場）。</summary>
        public readonly float battleTime;
        /// <summary>這次執行的第幾次挑戰（1 起算）。</summary>
        public readonly int attempt;
        /// <summary>分出勝負時 Boss 剩餘血量比例 0..1。</summary>
        public readonly float bossHealthRatio;
        /// <summary>這一場的難度。</summary>
        public readonly Difficulty difficulty;
        /// <summary>這次拿到的首次擊敗獎勵（T24）；不是首通或失敗時是空的。</summary>
        public readonly IReadOnlyList<RewardData> firstClearRewards;
        /// <summary>被終結技即死（T44 狂戰貓的墜月）：戰敗畫面換成「月落」，重試從第二階段開始。</summary>
        public readonly bool moonfall;

        public BattleResult(bool victory, float battleTime, int attempt, float bossHealthRatio, Difficulty difficulty, IReadOnlyList<RewardData> firstClearRewards,
                            bool moonfall = false)
        {
            this.moonfall = moonfall;
            this.firstClearRewards = firstClearRewards ?? Array.Empty<RewardData>();
            this.victory = victory;
            this.battleTime = battleTime;
            this.attempt = attempt;
            this.bossHealthRatio = bossHealthRatio;
            this.difficulty = difficulty;
        }
    }

    /// <summary>
    /// 戰鬥流程狀態機：Intro → Phase1 → Transition → Phase2 → Ultimate → Berserk → Victory／Defeat。Start 時記一次挑戰（依 BattleSettings.boss 的 id，OIIA 貓與狂戰貓分開算），
    /// 播開場動畫；第二次挑戰起開場可以長按跳過。OIIA 貓（BossArena）與狂戰貓（BerserkerCatArena，T36 起；T43 轉階段、T45 登場演出）共用。「看過開場」T45 起依 BattleSettings.boss 的 id。
    /// 開場開始播時就記下「看過開場」（中途重試或返回休息區，下次也能跳過）；開場結束（播完或跳過）時切到第一階段並呼叫 BossController.StartBattle，Boss 從固定開場序列開打。
    /// Boss 血量降到第二階段門檻時 BossController 自己進入 Transition（無敵、打斷招式、清 Hazard）；這裡收到後播轉階段演出，
    /// 演出結束時呼叫 BossController.CompleteTransition 套用第二階段，切到 Phase2。有接轉階段演出時會關掉 Boss 的 AutoCompleteTransition。
    /// 轉階段演出跟開場一樣，這次執行開始播過一次（BattleSession.IsTransitionSeen，T43 起依 BattleSettings.boss 的 id）之後可以長按跳過。
    /// 血量首次降到狂暴門檻時 BossController 自己出狂暴的進場招式 OIIA 大迴旋（OnMoveChosen 的 MoveChoiceSource.PhaseEntry），這裡切到 Ultimate；
    /// 大迴旋與落地頭暈結束、Boss 套用狂暴（OnPhaseChanged）時切到 Berserk，音樂改成狂暴的速度。沒有設定進場招式時從 Phase2 直接切到 Berserk。
    /// 勝敗：Boss 血量歸零 → Victory（Boss 自己停手、清場、倒地；最後一擊放慢動作）；玩家血量歸零 → Defeat（Boss 不停手、音樂照播，當作嘲諷）。
    /// 先發生的算數，之後另一邊倒下不理。勝利時音樂淡出；兩者都等 BattleSettings 的秒數後鎖住玩家與鏡頭的輸入、放開游標，送 OnBattleResult（勝敗畫面）。
    /// 重試（Retry，勝敗畫面的按鈕與 Debug F5）重新載入場景；「看過開場」「看過轉階段」存在 BattleSession，重試後可以長按跳過。
    /// 返回休息區（ReturnToHub，勝敗畫面與 ESC 選單）交給 SceneFlow，回到休息區的傳送門前；之後再從傳送門進來算新的一次挑戰，開場一樣可以跳過。
    /// 存檔：Boss 一倒下就交給 ProgressRecorder 記錄擊敗 BattleSettings.boss（不等勝利畫面；F6 也算），第一次擊敗就發首通獎勵並存檔（T24），
    /// 發了哪些放進 BattleResult.firstClearRewards（勝利畫面的「首次擊敗獎勵」）。失敗沒有獎勵。
    /// 音樂速度：換階段時照 BossPhaseData.musicSpeed 設定；轉階段演出開始時先排好下一階段的速度，演出中重播音樂時才套用。
    /// 沒有接 CutsceneDirector 時直接開打／直接換階段。
    /// 難度：Awake 時讀 GameOptions.Difficulty（存檔的值），把 DifficultyData 的修正交給玩家（PlayerController）與 Boss（BossController），整場不變；
    /// ESC 選單改難度後要重新挑戰才套用。
    /// ESC 選單的秘技（UnlockDeveloperOptions）記在 BattleSession，重試後 Start 時再送一次 OnDeveloperOptionsUnlocked，選單繼續顯示開發者模式開關。
    /// 暫停（ESC 選單，GamePause）：暫停時鎖住玩家與鏡頭的輸入、放開游標；解除時還原（演出中交給演出解鎖、勝敗畫面維持鎖定）。
    /// OIIA 大迴旋（grandSpin 有接時）：停住時音樂切掉，升空從頭放、每一拍更快，砸下來之前全停，頭暈結束才照狂暴的速度重新播放。
    /// 終結技（T44，狂戰貓的墜月，finisher 有接時）：BerserkerCatFinisher 觸發時切到 Ultimate、力竭時切回 Phase2；升月時音樂淡出、力竭時重新播放；
    /// 月球縮成亮點時放慢動作（BattleSettings.finisherSlowMotion*）。在即死的判定開著時倒下 = 「月落」：玩家灰飛煙滅，定格 moonfallFreezeTime、再等 moonfallResultDelay 秒後顯示戰敗畫面（BattleResult.moonfall），
    /// 並記下重試從第二階段開始（BattleSession.SetRetryPhase）：之後每次重試（Retry）都直接從那個階段開打（Boss 血量 = 那個階段的門檻、不播開場與轉階段），
    /// 直到勝利或不是經由重試進場（從休息區、標題畫面進來）。
    /// UI 與演出訂閱 OnBattleStateChanged、OnBattleResult。
    /// 玩家（PlayerController、PlayerHealth）由 PlayerSpawner 生成後交給 BindPlayer（T18）。
    /// 放在 Battle（最上層）：它要指揮 Boss、玩家與演出，Core 才能維持在最底層、不引用其他系統。
    /// </summary>
    [DisallowMultipleComponent]
    public class BattleManager : MonoBehaviour, IPlayerBinding, IBattleDebugTarget
    {
        [Tooltip("勝敗結算的節奏")]
        [SerializeField] BattleSettings settings;
        [Tooltip("開場動畫；留空時直接開打")]
        [SerializeField] CutsceneDirector intro;
        [Tooltip("轉階段演出；留空時 Boss 照 BossPhaseData.transitionTime 計時自動轉階段")]
        [SerializeField] CutsceneDirector transition;
        [SerializeField] BossController boss;
        [Tooltip("Boss 血量歸零 → 勝利；也用來記結算時的剩餘血量")]
        [SerializeField] BossHealth bossHealth;
        [Tooltip("結算時鎖住視角、放開游標給勝敗畫面的按鈕")]
        [SerializeField] CameraController cameraController;
        [Tooltip("換階段時改音樂速度、勝敗時淡出；留空時不管音樂")]
        [SerializeField] AudioManager audioManager;
        [Tooltip("ESC 選單的暫停：暫停時鎖住玩家與鏡頭的輸入、放開游標；留空時不管")]
        [SerializeField] GamePause pause;
        [Tooltip("存檔的難度；留空時一律困難")]
        [SerializeField] GameOptions options;
        [Tooltip("各難度的修正值；留空時不修正")]
        [SerializeField] DifficultyData difficultyData;
        [Tooltip("返回休息區；留空時不能返回")]
        [SerializeField] SceneFlow sceneFlow;
        [Tooltip("終結技（T44 狂戰貓的墜月）；留空 = 沒有（OIIA 貓）")]
        [SerializeField] BerserkerCatFinisher finisher;
        [Tooltip("OIIA 大迴旋：音樂跟著停住、加快；留空 = 沒有（其他 Boss）")]
        [SerializeField] GrandSpinMove grandSpin;

        /// <summary>流程狀態改變；參數是新的狀態。</summary>
        public event Action<BattleState> OnBattleStateChanged;
        /// <summary>分出勝負、等完 BattleSettings 的秒數後送一次：顯示勝敗畫面。</summary>
        public event Action<BattleResult> OnBattleResult;
        /// <summary>這次執行在 ESC 選單輸入了秘技（重試後 Start 時也會送）：選單顯示開發者模式開關。</summary>
        public event Action OnDeveloperOptionsUnlocked;

        public BattleState State { get; private set; }
        public bool IsOver => State == BattleState.Victory || State == BattleState.Defeat;
        /// <summary>這一場的難度（Awake 時從 GameOptions 讀到的值）。</summary>
        public Difficulty Difficulty { get; private set; }

        float battleStartTime, bossHealthRatio = 1f;
        int attempt; // 這隻 Boss 在這次執行的第幾次挑戰（BattleSession 依 BattleSettings.boss 的 id 記）
        BattleResult pendingResult;
        IReadOnlyList<RewardData> firstClearRewards;
        float resultAt = -1f;      // 真實時間；< 0 = 沒有待送的結算
        float slowMotionUntil = -1f, slowMotionScale = 1f, freezeUntil = -1f;
        bool resultShown, pauseLocked, musicHeld; // musicHeld：大迴旋砸下來到頭暈結束，音樂停著
        float speedBeforeSpin = 1f;
        int startPhase; // 0 = 從頭開始；> 0 = 墜月即死後重試，從這個階段開打（T44）
        PlayerRig rig;
        // 玩家由 PlayerSpawner 交給 BindPlayer：血量歸零 → 失敗；結算、暫停時鎖住輸入、解除鎖定
        PlayerController player;
        PlayerHealth playerHealth;
        DifficultyModifiers modifiers;
        bool subscribed;

        /// <summary>PlayerSpawner 生成（或換）角色時呼叫；已經訂閱就先退訂舊角色。</summary>
        public void BindPlayer(PlayerRig rig)
        {
            if (subscribed && playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
            if (subscribed && player != null) player.OnActionChanged -= HandlePlayerActionChanged;
            this.rig = rig;
            player = rig != null ? rig.Controller : null;
            playerHealth = rig != null ? rig.Health : null;
            if (subscribed && playerHealth != null) playerHealth.OnDied += HandlePlayerDied;
            if (subscribed && player != null) player.OnActionChanged += HandlePlayerActionChanged;
            if (boss != null) boss.TargetHealing = false;
            if (modifiers != null && player != null) player.SetDifficulty(modifiers); // Awake 之後才換人時補套難度
        }

        void Awake()
        {
            Difficulty = options != null ? options.Difficulty : Difficulty.Hard;
            modifiers = difficultyData != null ? difficultyData.Get(Difficulty) : DifficultyModifiers.None;
            if (player != null) player.SetDifficulty(modifiers);
            if (boss != null) boss.SetDifficulty(modifiers);
        }

        void OnEnable()
        {
            if (intro != null) intro.OnCutsceneFinished += HandleIntroFinished;
            if (transition != null) transition.OnCutsceneFinished += HandleTransitionFinished;
            if (boss != null)
            {
                boss.OnStateChanged += HandleBossStateChanged;
                boss.OnPhaseChanged += HandlePhaseChanged;
                boss.OnMoveChosen += HandleMoveChosen;
            }
            if (bossHealth != null)
            {
                bossHealth.OnBossHealthChanged += HandleBossHealthChanged;
                bossHealth.OnDefeated += HandleBossDefeated;
            }
            if (playerHealth != null) playerHealth.OnDied += HandlePlayerDied;
            if (player != null) player.OnActionChanged += HandlePlayerActionChanged;
            if (finisher != null) finisher.OnCue += HandleFinisherCue;
            if (grandSpin != null) grandSpin.OnCue += HandleGrandSpinCue;
            subscribed = true;
        }

        void OnDisable()
        {
            if (intro != null) intro.OnCutsceneFinished -= HandleIntroFinished;
            if (transition != null) transition.OnCutsceneFinished -= HandleTransitionFinished;
            if (boss != null)
            {
                boss.OnStateChanged -= HandleBossStateChanged;
                boss.OnPhaseChanged -= HandlePhaseChanged;
                boss.OnMoveChosen -= HandleMoveChosen;
            }
            if (bossHealth != null)
            {
                bossHealth.OnBossHealthChanged -= HandleBossHealthChanged;
                bossHealth.OnDefeated -= HandleBossDefeated;
            }
            if (playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
            if (player != null) player.OnActionChanged -= HandlePlayerActionChanged;
            if (finisher != null) finisher.OnCue -= HandleFinisherCue;
            if (grandSpin != null) grandSpin.OnCue -= HandleGrandSpinCue;
            subscribed = false;
        }

        // 玩家在啃骨頭：轉給 Boss（Boss 不引用玩家；狂戰貓的「補血時斜砍 +20」，T39）
        void HandlePlayerActionChanged(PlayerAction action)
        {
            if (boss != null) boss.TargetHealing = action == PlayerAction.Heal;
        }

        void Start()
        {
            if (boss != null) boss.AutoCompleteTransition = transition == null;
            attempt = BattleSession.BeginChallengeAttempt(BossId);
            startPhase = BattleSession.TakeRetryPhase(BossId);
            if (BattleSession.DeveloperOptionsUnlocked) OnDeveloperOptionsUnlocked?.Invoke();
            if (startPhase > 0 && boss != null)
            {
                StartAtPhase(startPhase); // 墜月即死後重試：跳過開場與轉階段
                return;
            }
            if (intro == null)
            {
                StartPhase1();
                return;
            }
            SetState(BattleState.Intro);
            intro.Play(BattleSession.IsIntroSeen(BossId));
            BattleSession.MarkIntroSeen(BossId); // 開始播就算看過：演出中途重試或返回休息區時不會收到 OnCutsceneFinished
        }

        /// <summary>這隻 Boss 的開場在這次執行播過（之後可以長按跳過；T45 起依 Boss id）。Debug 的 F5 訊息讀。</summary>
        public bool IntroSeen => BattleSession.IsIntroSeen(BossId);

        string BossId => settings != null && settings.boss != null ? settings.boss.id : string.Empty;

        void Update()
        {
            if (boss != null && rig != null && rig.Stats != null) boss.TargetRunSpeed = rig.Stats.moveSpeed; // 墜月的「跑得到影子」（T44）；F12 換數值後也跟著
            UpdateSlowMotion();
            if (resultAt >= 0f && Time.unscaledTime >= resultAt)
            {
                resultAt = -1f;
                ShowResult();
            }
        }

        // 暫停（ESC 選單）的輸入鎖定。放在 LateUpdate：選單在 Update 開關、F12 面板被關掉時還原的鎖定都處理完了才鎖或解鎖；
        // 解除那一幀玩家的 Update 已經跑完，關選單用的鍵（手把 B＝翻滾、A＝跳躍）不會被當成動作
        void LateUpdate()
        {
            bool paused = pause != null && pause.IsPaused;
            if (paused == pauseLocked) return;
            pauseLocked = paused;
            if (paused)
            {
                if (player != null) player.SetInputLocked(true);
                if (cameraController != null)
                {
                    cameraController.SetInputLocked(true);
                    cameraController.SetCursorReleased(true);
                }
                return;
            }
            if (resultShown) return; // 勝敗畫面：維持 ShowResult 的鎖定與游標
            bool cutscene = (intro != null && intro.IsPlaying) || (transition != null && transition.IsPlaying); // 演出結束時 CutsceneDirector 自己解鎖
            if (!cutscene && player != null) player.SetInputLocked(false);
            if (cameraController != null)
            {
                if (!cutscene) cameraController.SetInputLocked(false);
                cameraController.SetCursorReleased(false);
            }
        }

        /// <summary>重新挑戰：重新載入場景。「看過開場」留在 BattleSession，開場可以長按跳過。</summary>
        public void Retry()
        {
            Time.timeScale = 1f; // 慢動作或畫面停頓中按下時不要把 timeScale 帶到新場景
            BattleSession.MarkRetrying(BossId); // 墜月即死過：重試從第二階段開始（T44）
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>返回休息區（勝敗畫面、ESC 選單）：黑幕淡出後換場景，出生在傳送門前。</summary>
        public void ReturnToHub()
        {
            if (sceneFlow != null) sceneFlow.ReturnFromBattle();
        }

        // ---------- 開發者工具（IBattleDebugTarget，只給 Debug 的 F 鍵與平衡面板） ----------

        string IBattleDebugTarget.DebugBossName => settings != null && settings.boss != null ? settings.boss.displayName : GameText.Get("debug.battle_manager.boss_name.0");
        BattleState IBattleDebugTarget.DebugState => State;
        event Action<BattleState> IBattleDebugTarget.OnDebugStateChanged
        {
            add => OnBattleStateChanged += value;
            remove => OnBattleStateChanged -= value;
        }
        bool IBattleDebugTarget.DebugUltimateBeforeTransition => false;
        string IBattleDebugTarget.DebugUltimateName => finisher != null ? GameText.Get("debug.battle_manager.ultimate_name.0") : GameText.Get("debug.battle_manager.ultimate_name.1");
        bool IBattleDebugTarget.DebugHasBerserk => finisher == null;
        string IBattleDebugTarget.DebugTargetTime => settings != null ? settings.balanceTargetTime : null;
        Difficulty IBattleDebugTarget.DebugDifficulty => Difficulty;
        int IBattleDebugTarget.DebugAttempt => attempt;
        bool IBattleDebugTarget.DebugIsOver => IsOver;
        BossMove IBattleDebugTarget.DebugPendingMove => null;
        /// <summary>這次是從第幾個階段開打的（0 起算；墜月即死後重試是 1）。</summary>
        public int StartPhaseIndex => startPhase;
        string IBattleDebugTarget.DebugNextPhaseHint => GameText.Get("debug.battle_manager.next_phase_hint.0");

        // F1：血量設為「下一個階段的門檻 + 1」（第一階段時是 1001，再打一下就轉階段）
        string IBattleDebugTarget.DebugNextPhase()
        {
            if (boss == null || bossHealth == null) return GameText.Get("debug.battle_manager.next_phase.0");
            var next = boss.NextPhase;
            if (next == null && finisher != null && finisher.Current == BerserkerCatFinisher.Step.Armed)
            {
                float lockHealth = finisher.LockHealth + 1f;
                bossHealth.DebugSetHealth(lockHealth);
                return GameText.Format("debug.battle_manager.next_phase.1", lockHealth);
            }
            if (next == null) return GameText.Get("debug.battle_manager.next_phase.2");
            float value = next.healthThreshold + 1f;
            bossHealth.DebugSetHealth(value);
            return GameText.Format("debug.battle_manager.next_phase.3", value, next.displayName, next.healthThreshold);
        }

        string IBattleDebugTarget.DebugDefeatBoss()
        {
            if (bossHealth == null || bossHealth.IsDefeated) return null;
            if (finisher != null) finisher.DebugDisarm(); // 墜月的鎖血也解除
            bossHealth.DebugSetHealth(0f);
            return GameText.Get("debug.battle_manager.defeat_boss.0");
        }

        void IBattleDebugTarget.DebugRetry() => Retry();
        // F3 指定墜月的一段：改成觸發整個墜月（不管血量）
        bool IBattleDebugTarget.DebugForceMove(BossMove move)
        {
            if (finisher == null || !finisher.Owns(move)) return false;
            finisher.DebugTrigger();
            return true;
        }
        string IBattleDebugTarget.DebugPanelLines() => string.Empty;

        /// <summary>ESC 選單輸入了秘技：這次執行（含重試）都顯示開發者模式開關。</summary>
        public void UnlockDeveloperOptions()
        {
            if (BattleSession.DeveloperOptionsUnlocked) return;
            BattleSession.MarkDeveloperOptionsUnlocked();
            OnDeveloperOptionsUnlocked?.Invoke();
        }

        void HandleIntroFinished(bool skipped)
        {
            if (State != BattleState.Intro) return;
            StartPhase1();
        }

        void StartPhase1()
        {
            battleStartTime = Time.time;
            SetState(BattleState.Phase1);
            if (boss != null) boss.StartBattle();
        }

        // 墜月即死後重試（T44）：Boss 直接套用那個階段（血量 = 門檻），不播開場與轉階段
        void StartAtPhase(int phaseIndex)
        {
            battleStartTime = Time.time;
            if (bossHealth != null) bossHealth.SetStartHealth(boss.PhaseStartHealth(phaseIndex));
            boss.StartBattleAtPhase(phaseIndex);
            SetState(BattleState.Phase2);
        }

        // ---------- 終結技（T44 墜月） ----------

        void HandleFinisherCue(BerserkerCatFinisherCue cue, float seconds)
        {
            if (IsOver) return;
            switch (cue)
            {
                case BerserkerCatFinisherCue.Triggered:
                    SetState(BattleState.Ultimate);
                    break;
                case BerserkerCatFinisherCue.MoonRise:
                    if (audioManager != null) audioManager.FadeOutMusic(seconds); // 企劃書：BGM 完全靜音，只剩鈴鐺聲
                    break;
                case BerserkerCatFinisherCue.Judged:
                    if (settings != null && settings.finisherSlowMotionTime > 0f && settings.finisherSlowMotionScale < 1f)
                    {
                        slowMotionScale = settings.finisherSlowMotionScale;
                        slowMotionUntil = Time.unscaledTime + settings.finisherSlowMotionTime;
                    }
                    break;
                case BerserkerCatFinisherCue.Strike:
                    if (slowMotionUntil >= 0f) slowMotionUntil = 0f; // 爆炸那一刻恢復全速：衝擊波要快
                    break;
                case BerserkerCatFinisherCue.Exhausted:
                case BerserkerCatFinisherCue.Aborted:
                    if (audioManager != null) audioManager.RestartBattleMusic(); // BGM 重新進入
                    if (State == BattleState.Ultimate) SetState(BattleState.Phase2);
                    break;
            }
        }

        // ---------- OIIA 大迴旋：音樂 ----------

        // 停住時音樂切掉，升空時從頭放、每一拍更快，砸下來之前全停；頭暈結束（套用狂暴）才照狂暴的速度重新播放
        void HandleGrandSpinCue(GrandSpinCue cue, int index, float seconds)
        {
            if (audioManager == null || State == BattleState.Victory) return;
            switch (cue)
            {
                case GrandSpinCue.Stare:
                    speedBeforeSpin = audioManager.MusicSpeed;
                    audioManager.StopMusic();
                    break;
                case GrandSpinCue.Rise:
                    audioManager.RestartBattleMusic();
                    break;
                case GrandSpinCue.Beat:
                    if (settings != null) audioManager.SetMusicSpeed(speedBeforeSpin + settings.grandSpinMusicStep * (index + 1));
                    break;
                case GrandSpinCue.Silence:
                    audioManager.StopMusic();
                    audioManager.SetMusicSpeed(speedBeforeSpin, false);
                    musicHeld = true;
                    break;
            }
        }

        // 頭暈結束：下一個階段的速度已經排好（HandlePhaseChanged 先到），從頭播
        void ReleaseMusic()
        {
            if (!musicHeld) return;
            musicHeld = false;
            if (audioManager != null && State != BattleState.Victory) audioManager.RestartBattleMusic(); // 玩家倒下時音樂照播（嘲諷）
        }

        void HandleBossStateChanged(BossState next)
        {
            if (musicHeld && next == BossState.Idle) ReleaseMusic();
            if (next != BossState.Transition || State == BattleState.Transition || IsOver) return;
            SetState(BattleState.Transition);
            if (transition == null) return; // Boss 自己計時結束，HandlePhaseChanged 再切到第二階段

            var phase = boss.PendingPhase;
            if (audioManager != null && phase != null) audioManager.SetMusicSpeed(phase.musicSpeed, false);
            string bossId = settings != null && settings.boss != null ? settings.boss.id : string.Empty;
            transition.Play(BattleSession.IsTransitionSeen(bossId));
            BattleSession.MarkTransitionSeen(bossId); // 同開場：開始播就算看過
        }

        void HandleTransitionFinished(bool skipped)
        {
            if (State == BattleState.Transition) boss.CompleteTransition(); // → OnPhaseChanged → Phase2
        }

        // 進場招式（OIIA 大迴旋）開始
        void HandleMoveChosen(BossMoveChoice choice)
        {
            if (choice.source == MoveChoiceSource.PhaseEntry && State == BattleState.Phase2) SetState(BattleState.Ultimate);
        }

        void HandlePhaseChanged(BossPhaseData phase)
        {
            if (IsOver) return;
            if (audioManager != null) audioManager.SetMusicSpeed(phase.musicSpeed);
            ReleaseMusic();
            switch (State)
            {
                case BattleState.Transition:
                    SetState(BattleState.Phase2);
                    break;
                case BattleState.Phase2:
                case BattleState.Ultimate:
                    // 從第二階段重試時 BossController.Start 會再送一次目前的階段：不是新的階段就不算狂暴（T44）
                    if (boss != null && boss.PhaseIndex <= startPhase) break;
                    SetState(BattleState.Berserk);
                    break;
            }
        }

        // ---------- 勝敗 ----------

        void HandleBossHealthChanged(float current, float max) => bossHealthRatio = max > 0f ? current / max : 0f;

        void HandleBossDefeated()
        {
            if (IsOver) return;
            firstClearRewards = settings != null ? ProgressRecorder.RecordBossDefeat(settings.boss) : null;
            BattleSession.ClearRetryPhase(BossId); // 打贏了：下次重試從頭開始
            EndBattle(true);
            if (settings != null && settings.victorySlowMotionTime > 0f && settings.victorySlowMotionScale < 1f)
            {
                slowMotionScale = settings.victorySlowMotionScale;
                slowMotionUntil = Time.unscaledTime + settings.victorySlowMotionTime;
            }
        }

        void HandlePlayerDied()
        {
            if (IsOver) return;
            bool moonfall = finisher != null && finisher.LethalWindow;
            if (moonfall)
            {
                // 月落：記下重試的階段，畫面定格後轉黑
                BattleSession.SetRetryPhase(BossId, finisher.RetryPhaseIndex);
                slowMotionUntil = -1f;
                if (settings != null && settings.moonfallFreezeTime > 0f) freezeUntil = Time.unscaledTime + settings.moonfallFreezeTime;
            }
            EndBattle(false, moonfall); // Boss 不停手：繼續對倒下的玩家出招，當作嘲諷
        }

        void EndBattle(bool victory, bool moonfall = false)
        {
            float time = State == BattleState.None || State == BattleState.Intro ? 0f : Time.time - battleStartTime;
            pendingResult = new BattleResult(victory, time, attempt, bossHealthRatio, Difficulty, victory ? firstClearRewards : null, moonfall);
            if (victory && audioManager != null) audioManager.FadeOutMusic(settings != null ? settings.resultMusicFadeTime : 0f); // 失敗時照播（嘲諷）
            float delay = settings == null ? 0f : victory ? settings.victoryResultDelay
                        : moonfall ? settings.moonfallFreezeTime + settings.moonfallResultDelay : settings.defeatResultDelay;
            resultAt = Time.unscaledTime + delay;
            SetState(victory ? BattleState.Victory : BattleState.Defeat);
        }

        void ShowResult()
        {
            resultShown = true;
            if (player != null)
            {
                player.ClearLockTarget();
                player.SetInputLocked(true);
            }
            if (cameraController != null)
            {
                cameraController.SetInputLocked(true);
                cameraController.SetCursorReleased(true);
            }
            OnBattleResult?.Invoke(pendingResult);
        }

        // 最後一擊的慢動作；畫面停頓（HitStop 把 timeScale 設 0）期間不搶，等它還原後再放慢
        // 月落的定格：timeScale 0 到時間（真實時間）為止
        void UpdateSlowMotion()
        {
            bool paused = pause != null && pause.IsPaused;
            if (freezeUntil >= 0f)
            {
                if (Time.unscaledTime < freezeUntil)
                {
                    if (!paused) Time.timeScale = 0f;
                    return;
                }
                freezeUntil = -1f;
                if (!paused) Time.timeScale = 1f;
            }
            if (slowMotionUntil < 0f || Time.timeScale <= 0f) return;
            if (Time.unscaledTime < slowMotionUntil)
            {
                Time.timeScale = slowMotionScale;
                return;
            }
            Time.timeScale = 1f;
            slowMotionUntil = -1f;
        }

        void SetState(BattleState next)
        {
            State = next;
            OnBattleStateChanged?.Invoke(next);
        }
    }
}
