#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using BossFight.Core;
using BossFight.Battle;
using BossFight.Boss;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.DebugTools
{
    /// <summary>
    /// 序章專屬的 Debug 工具（F1–F7 與 F12 跟 OIIA 共用 BossDebugTools／BalanceDebugPanel）：
    /// F8 切換小樹精模式（待機 → 白色攻擊 → 紅色攻擊 → 標靶）、F9 菊花抽打玩家、F10 菊花甩小樹精巴掌、F11 小樹精無敵。
    /// F4（跟 Boss 面板同一顆）打開左邊玩家狀態下面的序章面板：跳到教學第 N 步、直接完成教學（接登場演出）、略過登場直接開戰、從守衛戰開始重來。
    /// 「從守衛戰開始重來」重新載入序章後自動略過教學與登場；這個要求放在 static 欄位（Debug 例外，進 Play 模式時清空）。
    /// 按鍵直接讀 Keyboard.current，不放進 Input Actions。
    /// </summary>
    [DisallowMultipleComponent]
    public class PrologueDebugTools : MonoBehaviour, IDebugCheats
    {
        [SerializeField] PrologueCutsceneFlow flow;
        [SerializeField] TutorialDirector tutorial;
        [SerializeField] PrologueActorBinding binding;
        [SerializeField] DaisyMentor mentor;
        [SerializeField] TrainingSapling sapling;
        [Tooltip("一開始就打開序章面板（F4 切換）")]
        [SerializeField] bool panelVisible;
        [Tooltip("按鍵提示停留時間（秒，真實時間）")]
        [Min(0.1f)] [SerializeField] float toastTime = 2f;

        // 跨重新載入：重新載入後自動開戰（只在 Debug）
        static bool restartAtBattle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => restartAtBattle = false;

        bool invulnerableOverridden, invulnerableBefore;
        bool started;
        string toast;
        float toastUntil;
        GUIStyle style, toastStyle;
        const float PanelTop = 350f; // 左上 PlayerDebugOverlay（10–340）的下面
        const float PanelWidth = 620f;

        void Update()
        {
            if (!started)
            {
                // 第一幀（所有 Start 跑完之後）才接「從守衛戰開始重來」
                started = true;
                if (restartAtBattle)
                {
                    restartAtBattle = false;
                    SkipToBattle();
                }
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f4Key.wasPressedThisFrame) panelVisible = !panelVisible;
            if (Time.deltaTime <= 0f) return; // 暫停（F12 面板）時不動角色
            if (kb.f8Key.wasPressedThisFrame) CycleSaplingMode();
            if (kb.f9Key.wasPressedThisFrame) Notify(binding.WhipPlayer() ? GameText.Get("debug.prologue_tools.update.0") : GameText.Get("debug.prologue_tools.update.1"));
            if (kb.f10Key.wasPressedThisFrame) Notify(mentor.Slap(sapling) ? GameText.Get("debug.prologue_tools.update.2") : GameText.Get("debug.prologue_tools.update.3"));
            if (kb.f11Key.wasPressedThisFrame) ToggleSaplingInvulnerable();
        }

        /// <summary>還原 F11 改過的小樹精無敵（關掉開發者模式時由 DeveloperMode 呼叫）。</summary>
        public void ClearCheats()
        {
            if (!invulnerableOverridden) return;
            invulnerableOverridden = false;
            if (sapling != null) sapling.SetInvulnerable(invulnerableBefore);
        }

        void CycleSaplingMode()
        {
            if (!sapling.IsAlive) sapling.Appear();
            var next = sapling.Mode == SaplingMode.Idle ? SaplingMode.Attack :
                       sapling.Mode == SaplingMode.Attack ? SaplingMode.DodgeAttack :
                       sapling.Mode == SaplingMode.DodgeAttack ? SaplingMode.Target : SaplingMode.Idle;
            sapling.SetMode(next);
            sapling.SetInvulnerable(next != SaplingMode.Target);
            sapling.SetStaggerAccumulation(false);
            Notify(GameText.Format("debug.prologue_tools.cycle_sapling_mode.2", ModeLabel(next), (sapling.Invulnerable ? GameText.Get("debug.prologue_tools.cycle_sapling_mode.0") : GameText.Get("debug.prologue_tools.cycle_sapling_mode.1"))));
        }

        void ToggleSaplingInvulnerable()
        {
            if (!invulnerableOverridden)
            {
                invulnerableOverridden = true;
                invulnerableBefore = sapling.Invulnerable;
            }
            sapling.SetInvulnerable(!sapling.Invulnerable);
            Notify(GameText.Format("debug.prologue_tools.toggle_sapling_invulnerable.0", (sapling.Invulnerable ? GameText.Get("debug.prologue_tools.cycle_sapling_mode.0") : GameText.Get("debug.prologue_tools.cycle_sapling_mode.1"))));
        }

        void JumpToStep(int index)
        {
            var step = tutorial.Data.steps[index];
            Notify(tutorial.DebugJumpToStep(index) ? GameText.Format("debug.prologue_tools.jump_to_step.0", index + 1, step.id) : GameText.Get("debug.prologue_tools.jump_to_step.1"));
        }

        void CompleteTutorial()
        {
            Notify(tutorial.DebugComplete() ? GameText.Get("debug.prologue_tools.complete_tutorial.0") : GameText.Get("debug.prologue_tools.complete_tutorial.1"));
        }

        void SkipToBattle()
        {
            Notify(flow.DebugSkipEntrance() ? GameText.Get("debug.prologue_tools.skip_to_battle.0") : GameText.Get("debug.prologue_tools.skip_to_battle.1"));
        }

        void RestartAtBattle()
        {
            restartAtBattle = true;
            Notify(GameText.Get("debug.prologue_tools.restart_at_battle.0"));
            ((IBattleDebugTarget)flow).DebugRetry();
        }

        void Notify(string text)
        {
            Debug.Log($"[PrologueDebug] {text}");
            toast = text;
            toastUntil = Time.realtimeSinceStartup + toastTime;
        }

        static string ModeLabel(SaplingMode value) =>
            value == SaplingMode.Attack ? GameText.Get("debug.prologue_tools.mode_label.0") :
            value == SaplingMode.DodgeAttack ? GameText.Get("debug.prologue_tools.mode_label.1") :
            value == SaplingMode.Target ? GameText.Get("debug.prologue_tools.mode_label.2") : GameText.Get("debug.prologue_tools.mode_label.3");

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
                toastStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, richText = true, alignment = TextAnchor.MiddleCenter };
                toastStyle.normal.textColor = Color.white;
            }

            // 跟 Boss 面板的提示錯開，放在畫面上方中央偏下
            if (toast != null && Time.realtimeSinceStartup < toastUntil)
            {
                var size = toastStyle.CalcSize(new GUIContent(toast));
                GUI.Box(new Rect((Screen.width - size.x) * 0.5f - 12f, 56f, size.x + 24f, size.y + 10f), toast, toastStyle);
            }

            string status = sapling != null
                ? GameText.Format("debug.prologue_tools.on_gui.1", ModeLabel(sapling.Mode), sapling.Health, sapling.Stagger, (sapling.Invulnerable ? GameText.Get("debug.prologue_tools.cycle_sapling_mode.0") : GameText.Get("debug.prologue_tools.cycle_sapling_mode.1")), (sapling.IsAlive ? "" : GameText.Get("debug.prologue_tools.on_gui.0")))
                : "";
            if (!panelVisible)
            {
                GUI.Label(new Rect(10f, PanelTop, PanelWidth, 44f), GameText.Format("debug.prologue_tools.on_gui.2", status), style);
                return;
            }

            GUILayout.BeginArea(new Rect(10f, PanelTop, PanelWidth, Mathf.Min(320f, Screen.height - PanelTop - 10f)), GUI.skin.box);
            GUILayout.Label(GameText.Get("debug.prologue_tools.on_gui.3"), style);
            GUILayout.Label(status, style);
            int steps = tutorial.StepCount;
            string stepText = !tutorial.IsRunning ? GameText.Get("debug.prologue_tools.on_gui.4") : tutorial.StepIndex < 0 ? GameText.Get("debug.prologue_tools.on_gui.5") :
                tutorial.StepIndex >= steps ? GameText.Get("debug.prologue_tools.on_gui.6") : GameText.Format("debug.prologue_tools.on_gui.7", tutorial.StepIndex + 1, steps);
            GUILayout.Label(GameText.Format("debug.prologue_tools.on_gui.8", stepText), style);

            GUI.enabled = tutorial.IsRunning;
            GUILayout.BeginHorizontal();
            GUILayout.Label(GameText.Get("debug.prologue_tools.on_gui.9"), style, GUILayout.Width(36f));
            for (int i = 0; i < steps; i++)
            {
                var step = tutorial.Data.steps[i];
                if (GUILayout.Button($"{i + 1} {StepName(step)}")) JumpToStep(i);
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(GameText.Get("debug.prologue_tools.on_gui.10"))) CompleteTutorial();
            GUI.enabled = true;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(GameText.Get("debug.prologue_tools.on_gui.11"))) SkipToBattle();
            if (GUILayout.Button(GameText.Get("debug.prologue_tools.on_gui.12"))) RestartAtBattle();
            if (GUILayout.Button(GameText.Get("debug.prologue_tools.on_gui.13"))) ((IBattleDebugTarget)flow).DebugRetry();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static string StepName(TutorialStepData step)
        {
            switch (step.condition)
            {
                case TutorialCondition.Move: return GameText.Get("debug.prologue_tools.step_name.0");
                case TutorialCondition.Heal: return GameText.Get("debug.prologue_tools.step_name.1");
                case TutorialCondition.Dodge: return GameText.Get("debug.prologue_tools.step_name.2");
                case TutorialCondition.Block: return GameText.Get("debug.prologue_tools.step_name.3");
                case TutorialCondition.Hit: return GameText.Get("debug.prologue_tools.step_name.4");
                case TutorialCondition.Execute: return GameText.Get("debug.prologue_tools.step_name.5");
                default: return step.id;
            }
        }
    }
}
#endif
