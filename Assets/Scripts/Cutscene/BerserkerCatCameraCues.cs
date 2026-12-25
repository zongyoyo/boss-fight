using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Player;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 狂戰貓戰鬥中的鏡頭重點（T45，`docs/boss-berserker-cat.md`「鏡頭重點」與墜月的「視覺與音效」）：場景物件（BerserkerCatBuilder 建）。
    /// 只訂閱 Boss 與墜月的事件，照 BerserkerCatCameraData 對 CameraController 登記構圖偏移（SetFraming／ClearFraming），Boss 不引用鏡頭：
    /// 上斬被格擋 → 略拉遠一段時間；上斬命中擊飛（直接命中或破防）→ 拉遠、看的點跟著玩家離地的高度往上，落地後還原；
    /// 跳斬（含墜月三裂）選定 → 上仰，落地時還原；狂嵐旋斬選定 → 拉遠，招式結束還原；暈眩 → 輕微拉近，暈眩結束還原；
    /// 墜月（Dec 25 改版）：觸發 → 拉遠到全場；三裂 → 拉遠看三塊石碑（不用平常跳斬的上仰）；擲刀 → 仰拍，並請 CameraController 看向場地中央（SetFocus，到力竭為止：
    /// Boss 隱身後鎖定會消失，沒有這個的話月亮、斬月、爆炸常常在畫面外）；第三聲鐘 → 拉近月亮前的剪影，斬下後還原；縮成亮點 → 視野往裡吸，爆炸時彈開。
    /// 轉階段、Boss 倒下時全部收掉。
    /// 跳斬落地的 0.3 秒強烈震動在 CombatFeedbackData.berserkerJumpLand（FeedbackCue.shakeDuration），轉階段的臉部特寫是 T43 的演出。
    /// 玩家由 PlayerSpawner 交給 BindPlayer（擊飛時讀高度與動作）。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatCameraCues : MonoBehaviour, IPlayerBinding
    {
        [Tooltip("各時機的構圖偏移與淡入淡出")]
        [SerializeField] BerserkerCatCameraData data;
        [SerializeField] CameraController cameraController;
        [SerializeField] BossController boss;
        [Tooltip("暈眩的拉近")]
        [SerializeField] BossStagger stagger;
        [Tooltip("墜月（歸位拉遠、升月仰拍）；留空 = 沒有")]
        [SerializeField] BerserkerCatFinisher finisher;

        public const string UpswingBlockKey = "berserker.upswingBlock";
        public const string LaunchKey = "berserker.launch";
        public const string JumpKey = "berserker.jump";
        public const string WhirlwindKey = "berserker.whirlwind";
        public const string StunKey = "berserker.stun";
        public const string ReturnKey = "berserker.return";
        public const string MoonRiseKey = "berserker.moonRise";
        public const string LeapKey = "berserker.moonLeap";
        public const string FinisherKey = "berserker.finisher";
        public const string CrackKey = "berserker.crack";
        public const string ImplodeKey = "berserker.implode";
        public const string FallKey = "berserker.moonFall";
        static readonly string[] AllKeys = { UpswingBlockKey, LaunchKey, JumpKey, WhirlwindKey, StunKey, ReturnKey, MoonRiseKey, LeapKey, FinisherKey, CrackKey, ImplodeKey, FallKey };

        PlayerController player;
        float blockTimer = -1f;
        bool launching;
        float launchTime, landedTime = -1f;

        /// <summary>最近一次觸發的時機（Debug 與驗收讀）。</summary>
        public string LastCue { get; private set; } = string.Empty;

        public void BindPlayer(PlayerRig rig) => player = rig != null ? rig.Controller : null;

        void OnEnable()
        {
            if (boss != null)
            {
                boss.OnMoveChosen += HandleMoveChosen;
                boss.OnMoveHit += HandleMoveHit;
                boss.OnMoveImpact += HandleMoveImpact;
                boss.OnMoveFinished += HandleMoveFinished;
                boss.OnStateChanged += HandleStateChanged;
            }
            if (stagger != null)
            {
                stagger.OnStunned += HandleStunned;
                stagger.OnStunEnded += HandleStunEnded;
            }
            if (finisher != null) finisher.OnCue += HandleFinisherCue;
        }

        void OnDisable()
        {
            if (boss != null)
            {
                boss.OnMoveChosen -= HandleMoveChosen;
                boss.OnMoveHit -= HandleMoveHit;
                boss.OnMoveImpact -= HandleMoveImpact;
                boss.OnMoveFinished -= HandleMoveFinished;
                boss.OnStateChanged -= HandleStateChanged;
            }
            if (stagger != null)
            {
                stagger.OnStunned -= HandleStunned;
                stagger.OnStunEnded -= HandleStunEnded;
            }
            if (finisher != null) finisher.OnCue -= HandleFinisherCue;
        }

        void Update()
        {
            if (data == null || cameraController == null || Time.timeScale <= 0f) return;
            float dt = Time.unscaledDeltaTime; // 上斬的慢動作中照真實時間算
            if (blockTimer >= 0f)
            {
                blockTimer -= dt;
                if (blockTimer < 0f) cameraController.ClearFraming(UpswingBlockKey, data.upswingBlockOut);
            }
            if (launching) TickLaunch(dt);
        }

        // 擊飛：看的點跟著玩家離地的高度往上；落地（不在擊飛、站在地上）後還原
        void TickLaunch(float dt)
        {
            launchTime += dt;
            float height = player != null && boss != null ? Mathf.Max(0f, player.transform.position.y - boss.ArenaCenter.y) : 0f;
            cameraController.SetFraming(LaunchKey, new CameraFraming(data.launchDistance, 0f, height * data.launchFollowShare), data.launchIn);
            bool landed = player == null || (launchTime > 0.1f && player.Action != PlayerAction.Launched && player.IsGrounded);
            if (landed && landedTime < 0f) landedTime = launchTime;
            if ((landedTime >= 0f && launchTime - landedTime >= data.launchLandHold) || launchTime >= data.launchMaxTime)
            {
                launching = false;
                cameraController.ClearFraming(LaunchKey, data.launchOut);
            }
        }

        void Set(string key, CameraFraming framing, float blendIn, string cue)
        {
            if (data == null || cameraController == null) return;
            LastCue = cue;
            cameraController.SetFraming(key, framing, blendIn);
        }

        void Clear(string key, float blendOut)
        {
            if (cameraController != null) cameraController.ClearFraming(key, blendOut);
        }

        void ClearAll(float blendOut)
        {
            launching = false;
            blockTimer = -1f;
            foreach (var key in AllKeys) Clear(key, blendOut);
            if (cameraController != null) cameraController.ClearFocus();
        }

        // ---------- 事件 ----------

        void HandleMoveChosen(BossMoveChoice choice)
        {
            if (data == null) return;
            if (choice.move is BerserkerCatJumpSlashMove && choice.source != MoveChoiceSource.Finisher) Set(JumpKey, data.Jump, data.jumpIn, GameText.Get("debug.berserker_cat_camera.handle_move_chosen.0"));
            else if (choice.move is BerserkerCatWhirlwindMove) Set(WhirlwindKey, data.Whirlwind, data.whirlwindIn, GameText.Get("debug.berserker_cat_camera.handle_move_chosen.1"));
        }

        void HandleMoveHit(BossMove move, HitReport report)
        {
            if (data == null || !(move is BerserkerCatUpswingMove)) return;
            switch (report.result)
            {
                case DamageResult.Blocked:
                    Set(UpswingBlockKey, data.UpswingBlock, data.upswingBlockIn, GameText.Get("debug.berserker_cat_camera.handle_move_hit.0"));
                    blockTimer = data.upswingBlockHold;
                    break;
                case DamageResult.Hit:
                case DamageResult.GuardBroken:
                    LastCue = GameText.Get("debug.berserker_cat_camera.handle_move_hit.1");
                    launching = true;
                    launchTime = 0f;
                    landedTime = -1f;
                    break;
            }
        }

        void HandleMoveImpact(BossImpact impact)
        {
            if (data != null && impact.kind == BossImpactKind.BerserkerJumpLand) Clear(JumpKey, data.jumpOut);
        }

        void HandleMoveFinished(BossMove move)
        {
            if (data == null) return;
            if (move is BerserkerCatJumpSlashMove) Clear(JumpKey, data.jumpOut);
            else if (move is BerserkerCatWhirlwindMove) Clear(WhirlwindKey, data.whirlwindOut);
        }

        void HandleStateChanged(BossState state)
        {
            if (data == null) return;
            if (state == BossState.Transition || state == BossState.Defeated) ClearAll(data.clearAllOut);
            else if (state == BossState.Stunned)
            {
                Clear(JumpKey, data.jumpOut);
                Clear(WhirlwindKey, data.whirlwindOut);
            }
        }

        void HandleStunned(float duration)
        {
            if (data != null) Set(StunKey, data.Stun, data.stunIn, GameText.Get("debug.berserker_cat_camera.handle_stunned.0"));
        }

        void HandleStunEnded(StunEndReason reason)
        {
            if (data != null) Clear(StunKey, data.stunOut);
        }

        // 看向場地中央（月亮、斬月、爆炸都在那裡）
        void Focus(float smooth)
        {
            if (cameraController != null && boss != null) cameraController.SetFocus(boss.ArenaCenter, smooth, data.focusIdleDelay, data.focusNear);
        }

        void HandleFinisherCue(BerserkerCatFinisherCue cue, float seconds)
        {
            if (data == null) return;
            switch (cue)
            {
                case BerserkerCatFinisherCue.Triggered:
                    Set(ReturnKey, data.Return, data.returnIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.0"));
                    break;
                case BerserkerCatFinisherCue.Crack:
                    Clear(ReturnKey, data.returnOut);
                    Set(CrackKey, data.Crack, data.crackIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.4"));
                    break;
                case BerserkerCatFinisherCue.Throw:
                    Clear(CrackKey, data.crackOut);
                    Focus(data.focusRiseSmooth);
                    Set(MoonRiseKey, data.MoonRise, data.moonRiseIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.1"));
                    Set(FinisherKey, data.Finisher, data.finisherIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.2"));
                    break;
                case BerserkerCatFinisherCue.Patrol:
                    Focus(data.focusGrowSmooth);
                    Clear(MoonRiseKey, data.moonRiseOut);
                    break;
                case BerserkerCatFinisherCue.Leap:
                    Focus(data.focusLeapSmooth);
                    Set(LeapKey, data.Leap, data.leapIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.3"));
                    break;
                case BerserkerCatFinisherCue.Cut:
                    Clear(LeapKey, data.leapOut);
                    break;
                case BerserkerCatFinisherCue.Judged:
                    Set(ImplodeKey, data.Implode, data.implodeIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.5"));
                    break;
                case BerserkerCatFinisherCue.Strike:
                    Clear(ImplodeKey, data.implodeOut);
                    break;
                case BerserkerCatFinisherCue.Fall:
                    Clear(FinisherKey, data.finisherOut); // 靠近一點看牠摔下來
                    Set(FallKey, data.Fall, data.fallIn, GameText.Get("debug.berserker_cat_camera.handle_finisher_cue.6"));
                    break;
                case BerserkerCatFinisherCue.Exhausted:
                case BerserkerCatFinisherCue.Aborted:
                    Clear(ReturnKey, data.returnOut);
                    Clear(CrackKey, data.crackOut);
                    Clear(MoonRiseKey, data.moonRiseOut);
                    Clear(LeapKey, data.leapOut);
                    Clear(ImplodeKey, data.implodeOut);
                    Clear(FallKey, data.fallOut);
                    Clear(FinisherKey, data.finisherOut);
                    if (cameraController != null) cameraController.ClearFocus();
                    break;
            }
        }
    }
}
