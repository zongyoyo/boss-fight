#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using System.Collections.Generic;
using System.Text;
using BossFight.Battle;
using BossFight.Boss;
using BossFight.Core;
using BossFight.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BossFight.DebugTools
{
    /// <summary>
    /// Boss 戰的 Debug 快捷鍵與右上角的 Boss 面板，任何 Boss 戰都能用：流程相關的按鍵交給這場戰鬥的 IBattleDebugTarget
    /// （OIIA 貓是 BattleManager、大樹守衛是 PrologueCutsceneFlow），同一張按鍵表在每個場景意義相同。
    /// 按鍵直接讀 Keyboard.current，不放進 Input Actions，沒有 Debug 程式的 build（見 CLAUDE.md 的 BOSSFIGHT_DEV_TOOLS）不會帶到。
    /// F1：下一階段（OIIA：Boss 血量設為「下一個階段的門檻 + 1」；守衛：開戰 → 萬根齊發 → 二階段演出）。
    /// F2：切換玩家無敵。
    /// F3：依序切換下一招指定（不指定 → 各招 → 不指定），下一次選招直接出，不看距離、冷卻、不連出與開場序列（守衛的萬根齊發走自己的流程）。
    /// F4：開關 Boss 面板：狀態、階段、血量、失衡值（衰減倒數、頭暈的受傷倍率、可否處決）、上次受傷的實際扣血、距離、
    /// 各招的招式池／距離／冷卻、開場序列進度、最近幾次選招與上次命中。
    /// F5：重新挑戰（OIIA：BattleManager.Retry；序章：重新載入序章）。
    /// F6：Boss 血量歸零（測勝利；守衛會越過一階段的血量鎖）。F7：玩家血量歸零（測失敗；序章接擊倒演出）。
    /// 選招、換階段、失衡值增加、頭暈、處決與按鍵都會在 Console 寫一行。狀態每幀讀 BossController／BossHealth／BossStagger，選招、命中、受傷、頭暈訂閱事件。
    /// </summary>
    [DisallowMultipleComponent]
    public class BossDebugTools : MonoBehaviour, IPlayerBinding, IDebugCheats
    {
        [SerializeField] BossController boss;
        [SerializeField] BossHealth bossHealth;
        [SerializeField] BossStagger stagger;
        [Tooltip("這場戰鬥的流程（實作 IBattleDebugTarget：BattleManager 或序章的 PrologueCutsceneFlow）；留空時 F5 直接重新載入場景")]
        [SerializeField] MonoBehaviour battle;
        [Tooltip("一開始就顯示 Boss 面板（F4 切換）")]
        [SerializeField] bool panelVisible;
        [Tooltip("每次選招都在 Console 寫一行")]
        [SerializeField] bool logMoveChoices = true;
        [Tooltip("失衡值增加、頭暈、處決都在 Console 寫一行")]
        [SerializeField] bool logStagger = true;
        [Tooltip("面板保留最近幾次選招")]
        [Range(1, 20)] [SerializeField] int historySize = 8;
        [Tooltip("按鍵提示停留時間（秒，真實時間）")]
        [Min(0.1f)] [SerializeField] float toastTime = 2f;
        [Tooltip("面板寬度（像素）")]
        [Min(200f)] [SerializeField] float panelWidth = 470f;

        readonly List<string> history = new List<string>();
        int choiceCount;
        string lastHitText = "—", lastDamageText = "—";
        float lastStagger;
        string toast;
        float toastUntil;
        GUIStyle style, toastStyle;
        readonly StringBuilder sb = new StringBuilder();
        PlayerHealth playerHealth; // F2 無敵、F7 倒下；PlayerSpawner 交給 BindPlayer

        IBattleDebugTarget Target => battle as IBattleDebugTarget;

        /// <summary>PlayerSpawner 生成（或換）角色時呼叫（只讀寫狀態、不訂閱事件）。</summary>
        public void BindPlayer(PlayerRig rig) => playerHealth = rig != null ? rig.Health : null;

        void OnEnable()
        {
            if (boss != null)
            {
                boss.OnMoveChosen += HandleMoveChosen;
                boss.OnMoveHit += HandleMoveHit;
                boss.OnPhaseChanged += HandlePhaseChanged;
            }
            if (bossHealth != null) bossHealth.OnDamaged += HandleBossDamaged;
            if (stagger != null)
            {
                stagger.OnStaggerChanged += HandleStaggerChanged;
                stagger.OnStunned += HandleStunned;
                stagger.OnStunEnded += HandleStunEnded;
                stagger.OnExecuted += HandleExecuted;
            }
        }

        void OnDisable()
        {
            if (boss != null)
            {
                boss.OnMoveChosen -= HandleMoveChosen;
                boss.OnMoveHit -= HandleMoveHit;
                boss.OnPhaseChanged -= HandlePhaseChanged;
            }
            if (bossHealth != null) bossHealth.OnDamaged -= HandleBossDamaged;
            if (stagger != null)
            {
                stagger.OnStaggerChanged -= HandleStaggerChanged;
                stagger.OnStunned -= HandleStunned;
                stagger.OnStunEnded -= HandleStunEnded;
                stagger.OnExecuted -= HandleExecuted;
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) NextPhase();
            if (kb.f2Key.wasPressedThisFrame) TogglePlayerInvulnerable();
            if (kb.f3Key.wasPressedThisFrame) CycleForcedMove();
            if (kb.f4Key.wasPressedThisFrame) panelVisible = !panelVisible;
            if (kb.f5Key.wasPressedThisFrame) Retry();
            if (kb.f6Key.wasPressedThisFrame) DefeatBoss();
            if (kb.f7Key.wasPressedThisFrame) KillPlayer();
        }

        /// <summary>清掉 F2 玩家無敵與 F3 指定的下一招（關掉開發者模式時由 DeveloperMode 呼叫）。</summary>
        public void ClearCheats()
        {
            if (playerHealth != null) playerHealth.ForcedInvulnerable = false;
            if (boss != null && boss.ForcedNextMove != null) boss.ForceNextMove(null);
        }

        // ---------- 快捷鍵 ----------

        void NextPhase()
        {
            if (Target == null) return;
            string message = Target.DebugNextPhase();
            if (!string.IsNullOrEmpty(message)) Notify(message);
        }

        void TogglePlayerInvulnerable()
        {
            if (playerHealth == null) return;
            playerHealth.ForcedInvulnerable = !playerHealth.ForcedInvulnerable;
            Notify(GameText.Format("debug.boss_tools.toggle_player_invulnerable.2", (playerHealth.ForcedInvulnerable ? GameText.Get("debug.boss_tools.toggle_player_invulnerable.0") : GameText.Get("debug.boss_tools.toggle_player_invulnerable.1"))));
        }

        void CycleForcedMove()
        {
            if (boss == null || boss.Moves.Count == 0) return;
            var moves = boss.Moves;
            var forced = boss.ForcedNextMove != null ? boss.ForcedNextMove : Target?.DebugPendingMove;
            int index = -1;
            for (int i = 0; i < moves.Count; i++)
            {
                if (moves[i] == forced) index = i;
            }
            index++;
            var move = index < moves.Count ? moves[index] : null;
            if (Target == null || !Target.DebugForceMove(move)) boss.ForceNextMove(move);
            else boss.ForceNextMove(null); // 這場自己處理（萬根齊發），清掉一般的指定
            Notify(move != null ? GameText.Format("debug.boss_tools.cycle_forced_move.0", move.DisplayName) : GameText.Get("debug.boss_tools.cycle_forced_move.1"));
        }

        void Retry()
        {
            if (Target == null || Target is BattleManager)
                Debug.Log($"[BossDebug] F5：重新挑戰（第 {(Target != null ? Target.DebugAttempt : 0) + 1} 次，開場{(Target is BattleManager bm && bm.IntroSeen ? "可以長按跳過" : "還沒看過，不能跳過")}）");
            else Debug.Log($"[BossDebug] F5：重新挑戰（重新載入 {gameObject.scene.name}）");
            if (Target != null)
            {
                Target.DebugRetry();
                return;
            }
            Time.timeScale = 1f; // 畫面停頓中按下時不要把 timeScale 0 帶到新場景
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void DefeatBoss()
        {
            string message;
            if (Target != null) message = Target.DebugDefeatBoss();
            else
            {
                if (bossHealth == null || bossHealth.IsDefeated) return;
                bossHealth.DebugSetHealth(0f);
                message = GameText.Get("debug.boss_tools.defeat_boss.0");
            }
            if (!string.IsNullOrEmpty(message)) Notify(message);
        }

        void KillPlayer()
        {
            if (playerHealth == null || playerHealth.IsDead) return;
            playerHealth.ForcedInvulnerable = false;
            playerHealth.DebugSetHealth(0f);
            Notify(GameText.Get("debug.boss_tools.kill_player.0"));
        }

        void Notify(string text)
        {
            Debug.Log($"[BossDebug] {text}");
            toast = text;
            toastUntil = Time.realtimeSinceStartup + toastTime;
        }

        // ---------- 事件 ----------

        void HandleMoveChosen(BossMoveChoice choice)
        {
            choiceCount++;
            string source;
            switch (choice.source)
            {
                case MoveChoiceSource.Forced:
                    source = GameText.Get("debug.boss_tools.handle_move_chosen.0");
                    break;
                case MoveChoiceSource.Opening:
                    source = GameText.Format("debug.boss_tools.handle_move_chosen.1", boss.OpeningIndex, boss.Phase.openingSequence.Length);
                    break;
                case MoveChoiceSource.Timeout:
                    source = GameText.Get("debug.boss_tools.handle_move_chosen.2");
                    break;
                case MoveChoiceSource.Stance:
                    source = GameText.Format("debug.boss_tools.handle_move_chosen.3", choice.candidateCount);
                    break;
                case MoveChoiceSource.Finisher:
                    source = GameText.Get("debug.boss_tools.handle_move_chosen.4");
                    break;
                case MoveChoiceSource.PhaseEntry:
                    source = GameText.Format("debug.boss_tools.handle_move_chosen.6", (boss.PendingPhase != null ? boss.PendingPhase.displayName : GameText.Get("debug.boss_tools.handle_move_chosen.5")));
                    break;
                default:
                    source = GameText.Format("debug.boss_tools.handle_move_chosen.7", choice.candidateCount);
                    break;
            }
            string line = GameText.Format("debug.boss_tools.handle_move_chosen.8", choiceCount, choice.move.DisplayName, source, choice.distance);
            history.Insert(0, line);
            if (history.Count > historySize) history.RemoveRange(historySize, history.Count - historySize);
            if (logMoveChoices) Debug.Log($"[Boss] 選招 {line}");
        }

        void HandleMoveHit(BossMove move, HitReport report)
        {
            string result;
            switch (report.result)
            {
                case DamageResult.Hit:
                    result = GameText.Get("debug.boss_tools.handle_move_hit.0");
                    break;
                case DamageResult.Blocked:
                    result = GameText.Get("debug.boss_tools.handle_move_hit.1");
                    break;
                case DamageResult.GuardBroken:
                    result = GameText.Get("debug.boss_tools.handle_move_hit.2");
                    break;
                case DamageResult.Parried:
                    result = GameText.Get("debug.boss_tools.handle_move_hit.3");
                    break;
                case DamageResult.Evaded:
                    result = GameText.Get("debug.boss_tools.handle_move_hit.4");
                    break;
                default:
                    result = report.result.ToString();
                    break;
            }
            lastHitText = $"{move.DisplayName} {report.info.damage:0} → {result}";
        }

        void HandlePhaseChanged(BossPhaseData phase)
        {
            Debug.Log($"[Boss] 進入{phase.displayName}（招式池 {phase.movePool}，失衡上限 {phase.imbalanceMax:0}）");
        }

        void HandleBossDamaged(BossDamageReport r)
        {
            if (r.result == DamageResult.Evaded)
            {
                lastDamageText = GameText.Format("debug.boss_tools.handle_boss_damaged.0", r.info.damage);
                return;
            }
            string kind = r.info.isExecution ? GameText.Get("debug.boss_tools.handle_boss_damaged.1") : "";
            string mul = r.multiplier != 1f ? GameText.Format("debug.boss_tools.handle_boss_damaged.2", r.info.damage, r.multiplier) : "";
            lastDamageText = GameText.Format("debug.boss_tools.handle_boss_damaged.3", kind, r.healthLost, mul, r.info.imbalance);
        }

        // 只記增加（衰減每幀都會送，不寫 Console）
        void HandleStaggerChanged(float current, float max)
        {
            if (logStagger && current > lastStagger + 1e-3f)
                Debug.Log($"[Boss] 失衡 +{current - lastStagger:0.#} → {current:0.#} / {max:0}");
            lastStagger = current;
        }

        void HandleStunned(float duration)
        {
            if (logStagger) Debug.Log($"[Boss] 頭暈 {duration:0.0} s（受傷 ×{StunMultiplier:0.##}，可以按 F 處決）");
        }

        void HandleStunEnded(StunEndReason reason)
        {
            if (!logStagger) return;
            string why = reason == StunEndReason.Executed ? GameText.Get("debug.boss_tools.handle_stun_ended.0") : reason == StunEndReason.Timeout ? GameText.Get("debug.boss_tools.handle_stun_ended.1") : GameText.Get("debug.boss_tools.handle_stun_ended.2");
            Debug.Log($"[Boss] 頭暈結束（{why}），失衡值歸零");
        }

        void HandleExecuted(float healthLost)
        {
            if (logStagger) Debug.Log($"[Boss] 處決 −{healthLost:0.#} HP");
        }

        float StunMultiplier => bossHealth != null && stagger != null && stagger.IsStunned ? bossHealth.DamageMultiplier : 1f;

        // ---------- 面板 ----------

        static string StateName(BossState s)
        {
            switch (s)
            {
                case BossState.Idle: return GameText.Get("debug.boss_tools.state_name.0");
                case BossState.ChooseMove: return GameText.Get("debug.boss_tools.state_name.1");
                case BossState.Telegraph: return GameText.Get("debug.boss_tools.state_name.2");
                case BossState.Active: return GameText.Get("debug.boss_tools.state_name.3");
                case BossState.Recovery: return GameText.Get("debug.boss_tools.state_name.4");
                case BossState.Stunned: return GameText.Get("debug.boss_tools.state_name.5");
                case BossState.Transition: return GameText.Get("debug.boss_tools.state_name.6");
                case BossState.Defeated: return GameText.Get("debug.boss_tools.state_name.7");
                case BossState.Flinched: return GameText.Get("debug.boss_tools.state_name.8");
                default: return s.ToString();
            }
        }

        static string RangeText(BossMoveData d) =>
            float.IsPositiveInfinity(d.maxDistance) ? GameText.Format("debug.boss_tools.range_text.0", d.minDistance) : $"{d.minDistance:0.#}–{d.maxDistance:0.#} m";

        string StateLine()
        {
            string s = GameText.Format("debug.boss_tools.state_line.0", StateName(boss.State), boss.StateTime);
            switch (boss.State)
            {
                case BossState.Idle:
                    s += $" / {boss.IdleDuration:0.0} s";
                    break;
                case BossState.Telegraph:
                    s += GameText.Format("debug.boss_tools.state_line.1", boss.CurrentMove.TelegraphTime, boss.CurrentMove.DisplayName);
                    break;
                case BossState.Active:
                    s += GameText.Format("debug.boss_tools.state_line.2", boss.CurrentMove.DisplayName);
                    break;
                case BossState.Recovery:
                    s += GameText.Format("debug.boss_tools.state_line.1", boss.CurrentMove.RecoveryTime, boss.CurrentMove.DisplayName);
                    break;
                case BossState.Stunned:
                case BossState.Transition:
                case BossState.Flinched:
                    s += $" / {boss.TimedStateDuration:0.0} s";
                    break;
                case BossState.ChooseMove:
                    s += " s";
                    if (boss.RepositionGoal != null)
                        s += GameText.Format("debug.boss_tools.state_line.3", boss.RepositionGoal.DisplayName, RangeText(boss.RepositionGoal.Data), boss.RepositionTime, boss.Phase.repositionTimeout);
                    else
                        s += GameText.Get("debug.boss_tools.state_line.4");
                    break;
                default:
                    s += " s";
                    break;
            }
            return s;
        }

        string StaggerLine()
        {
            if (stagger == null) return GameText.Get("debug.boss_tools.stagger_line.0");
            string s = GameText.Format("debug.boss_tools.stagger_line.1", stagger.Current, stagger.Max);
            if (stagger.IsStunned)
            {
                s += GameText.Format("debug.boss_tools.stagger_line.2", bossHealth.DamageMultiplier);
                s += boss.HoldStun ? GameText.Get("debug.boss_tools.stagger_line.3") : GameText.Get("debug.boss_tools.stagger_line.4");
            }
            else if (stagger.IsDecaying) s += GameText.Get("debug.boss_tools.stagger_line.5");
            else if (stagger.Current > 0f) s += GameText.Format("debug.boss_tools.stagger_line.6", stagger.DecayDelayRemaining);
            return s;
        }

        string BuildPanelText()
        {
            sb.Clear();
            var phase = boss.Phase;
            float distance = boss.DistanceToTarget;

            sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.0", (Target != null ? Target.DebugBossName : boss.name), StateLine()));
            sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.1", phase.displayName, phase.movePool, phase.moveIntervalMin, phase.moveIntervalMax, phase.cooldownMultiplier));
            string invul = bossHealth.Invulnerable ? GameText.Get("debug.boss_tools.build_panel_text.2") : "";
            sb.AppendLine($"HP  {bossHealth.Current:0} / {bossHealth.Max:0}{invul}");
            sb.AppendLine(StaggerLine());
            string extra = Target != null ? Target.DebugPanelLines() : string.Empty;
            if (!string.IsNullOrEmpty(extra)) sb.AppendLine(extra);
            sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.3", lastDamageText));
            sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.4", distance, (boss.LastMove != null ? boss.LastMove.DisplayName : "—")));

            var opening = phase.openingSequence;
            if (opening != null && opening.Length > 0)
            {
                sb.Append(GameText.Get("debug.boss_tools.build_panel_text.5"));
                for (int i = 0; i < opening.Length; i++)
                {
                    if (i > 0) sb.Append(" → ");
                    string n = opening[i] != null ? opening[i].displayName : "?";
                    if (i < boss.OpeningIndex) sb.Append($"<color=#888888>{n} ✓</color>");
                    else if (i == boss.OpeningIndex) sb.Append($"<b>{n}</b>");
                    else sb.Append(n);
                }
                sb.AppendLine();
            }

            sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.7", (boss.ForcedNextMove != null ? boss.ForcedNextMove.DisplayName : GameText.Get("debug.boss_tools.build_panel_text.6"))) +
                          GameText.Format("debug.boss_tools.build_panel_text.8", (playerHealth != null && playerHealth.ForcedInvulnerable ? GameText.Get("debug.boss_tools.toggle_player_invulnerable.0") : GameText.Get("debug.boss_tools.toggle_player_invulnerable.1"))));

            bool selector = boss.MoveSelector != null;
            sb.AppendLine(selector ? GameText.Get("debug.boss_tools.build_panel_text.9") : GameText.Get("debug.boss_tools.build_panel_text.10"));
            foreach (var move in boss.Moves)
            {
                var d = move.Data;
                bool inPool = selector ? d.phase <= phase.movePool : d.phase == phase.movePool;
                bool inRange = d.InRange(distance);
                float cd = boss.CooldownRemaining(move);
                bool candidate = !selector && inPool && inRange && cd <= 0f && move != boss.LastMove && d.weight > 0f;
                string color = candidate ? "#7dff7d" : inPool ? "#ffffff" : "#777777";
                string cdText = cd > 0f ? GameText.Format("debug.boss_tools.build_panel_text.11", cd) : GameText.Get("debug.boss_tools.build_panel_text.12");
                string rangeMark = inRange ? GameText.Get("debug.boss_tools.build_panel_text.13") : GameText.Get("debug.boss_tools.build_panel_text.14");
                string last = move == boss.LastMove ? GameText.Get("debug.boss_tools.build_panel_text.15") : "";
                sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.16", color, d.displayName, d.phase, RangeText(d), rangeMark, cdText, d.weight, last));
            }

            sb.AppendLine(GameText.Get("debug.boss_tools.build_panel_text.17"));
            if (history.Count == 0) sb.AppendLine(GameText.Get("debug.boss_tools.build_panel_text.18"));
            foreach (var line in history) sb.AppendLine(GameText.Format("debug.boss_tools.build_panel_text.19", line));
            sb.Append(GameText.Format("debug.boss_tools.build_panel_text.20", lastHitText));
            return sb.ToString();
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
                toastStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, richText = true, alignment = TextAnchor.MiddleCenter };
                toastStyle.normal.textColor = Color.white;
            }

            if (toast != null && Time.realtimeSinceStartup < toastUntil)
            {
                var size = toastStyle.CalcSize(new GUIContent(toast));
                GUI.Box(new Rect((Screen.width - size.x) * 0.5f - 12f, 12f, size.x + 24f, size.y + 10f), toast, toastStyle);
            }

            if (boss == null || bossHealth == null) return;
            if (!panelVisible)
            {
                string hint = GameText.Format("debug.boss_tools.on_gui.0", (Target != null ? Target.DebugNextPhaseHint : "—"));
                var size = style.CalcSize(new GUIContent(hint));
                GUI.Label(new Rect(Screen.width - size.x - 12f, 10f, size.x + 4f, size.y), hint, style);
                return;
            }

            string text = BuildPanelText();
            float inner = panelWidth - 16f;
            float height = style.CalcHeight(new GUIContent(text), inner) + 16f;
            var rect = new Rect(Screen.width - panelWidth - 10f, 10f, panelWidth, height);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 8f, rect.y + 8f, inner, height - 16f), text, style);
        }
    }
}
#endif
