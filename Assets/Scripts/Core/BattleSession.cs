using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 這次執行（開遊戲到關遊戲）的挑戰紀錄：每隻 Boss 第幾次挑戰（依 Boss id，T36 起 OIIA 貓與狂戰貓分開算）、看過開場沒有、看過轉階段沒有（T43 起依 Boss id），
    /// 以及 ESC 選單的秘技解鎖了開發者模式開關沒有。
    /// 重新載入場景（重試）時保留，關掉遊戲就歸零。
    /// 只有 BattleManager 讀寫；其他系統要知道就訂閱 BattleManager 的事件，或由它用參數傳過去（例如 CutsceneDirector.Play 的 canSkip）。
    /// 挑戰次數依 Boss id 記（BeginChallengeAttempt）：BattleManager 用這場的 BattleSettings.boss，傳送門重複挑戰（大樹守衛，T34）由序章的 PrologueOutcome 記；
    /// 重複挑戰的「看過登場演出」也依 Boss id，只有 PrologueOutcome／PrologueCutsceneFlow 讀寫。
    /// 這是 CLAUDE.md「不用 static」規則的例外：場景重新載入後元件都是新的，跨場景的資料總要放在某個活得比場景久的地方；
    /// 這裡只放這些值（數字、布林、Boss id），不放任何元件引用。進 Play 模式時（包含關掉 Domain Reload 的情況）會清空。
    /// </summary>
    public static class BattleSession
    {
        /// <summary>開場動畫已經開始播過一次（中途重試或返回休息區也算）；之後的挑戰可以長按跳過。</summary>
        public static bool IntroSeen { get; private set; }

        /// <summary>ESC 選單輸入了秘技：這次執行的選單都顯示開發者模式開關（不存檔）。</summary>
        public static bool DeveloperOptionsUnlocked { get; private set; }

        public static void MarkIntroSeen() => IntroSeen = true;

        public static void MarkDeveloperOptionsUnlocked() => DeveloperOptionsUnlocked = true;

        // ---------- 依 Boss id：挑戰次數（BattleManager、傳送門重複挑戰）與重複挑戰的登場演出（T34） ----------

        static readonly Dictionary<string, int> challengeAttempts = new Dictionary<string, int>();
        static readonly HashSet<string> challengeEntranceSeen = new HashSet<string>();
        static readonly HashSet<string> transitionSeen = new HashSet<string>();

        /// <summary>這隻 Boss 的轉階段演出已經開始播過一次（中途重試或返回休息區也算）；之後再轉階段可以長按跳過。T43 起依 Boss id（OIIA 貓與狂戰貓分開記）。</summary>
        public static bool IsTransitionSeen(string bossId) => transitionSeen.Contains(bossId ?? string.Empty);

        public static void MarkTransitionSeen(string bossId) => transitionSeen.Add(bossId ?? string.Empty);

        /// <summary>開始這隻 Boss 的一次挑戰，回傳這次執行的第幾次（1 起算）。</summary>
        public static int BeginChallengeAttempt(string bossId)
        {
            challengeAttempts.TryGetValue(bossId ?? string.Empty, out int count);
            challengeAttempts[bossId ?? string.Empty] = ++count;
            return count;
        }

        /// <summary>這次執行這隻 Boss 的第幾次挑戰；還沒開始過是 0。</summary>
        public static int ChallengeAttempt(string bossId) => challengeAttempts.TryGetValue(bossId ?? string.Empty, out int count) ? count : 0;

        /// <summary>這隻 Boss 的登場演出已經在重複挑戰裡開始播過（之後可以長按跳過）。</summary>
        public static bool IsChallengeEntranceSeen(string bossId) => challengeEntranceSeen.Contains(bossId ?? string.Empty);

        public static void MarkChallengeEntranceSeen(string bossId) => challengeEntranceSeen.Add(bossId ?? string.Empty);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLaunch()
        {
            IntroSeen = false;
            transitionSeen.Clear();
            DeveloperOptionsUnlocked = false;
            challengeAttempts.Clear();
            challengeEntranceSeen.Clear();
        }
    }
}
