#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BossFight.Battle;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Cutscene;
using BossFight.Player;
using BossFight.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BossFight.DebugTools
{
    /// <summary>
    /// 平衡面板（F12，T10）：即時調整 Boss 血量、各招傷害／冷卻／預兆／破綻／權重、各階段節奏、失衡值、玩家耐力，並量這場的通關時間。
    /// 任何 Boss 戰都能用：流程狀態與難度讀這場戰鬥的 IBattleDebugTarget（OIIA 貓的 BattleManager、序章的 PrologueCutsceneFlow）；
    /// 序章另外調大樹守衛的流程（GuardianBattleData）、守衛招式的段數／間隔／預兆，以及「教學」頁的小樹精（TrainingSaplingData）與菊花（DaisyMentorData）。
    /// <para>
    /// 不寫入 SO 資產：Awake 時把 Boss、鏡頭底下所有元件引用的 BossStats／BossPhaseData／BossMoveData
    /// 換成記憶體裡的複本（Instantiate；BossStats.phases、階段的 entryMove 與開場序列也改指向複本，招式比對才不會錯），面板只改複本。
    /// 玩家（T19）：角色身上的 PlayerStats 是 PlayerSpawner 的數值管線（PlayerLoadout）每次重新建出的複本，所以面板不換它，
    /// 而是把管線的基礎值（CharacterDefinition.baseStats）換成面板的複本（PlayerLoadout.BaseStatsSource）：面板調基礎值，
    /// 裝備、技能與「測試修正」開關疊在上面（跟難度修正一樣），改了就 ReapplyStats（不補滿血量）。有修正時「實際」欄顯示套用後的值，
    /// 「存回 .asset」只寫基礎值。
    /// 遊戲程式每次都從 SO 讀數值，所以改了立刻生效；冷卻在下一次招式結束時才用新值計算。
    /// 「存回 .asset」（只在 Editor，要按兩次確認）才把面板上的欄位寫回原本的資產並存檔。
    /// </para>
    /// <para>
    /// 調整值與歷次計時在重試（重新載入場景）後保留：複本與紀錄放在這個檔案的 static 欄位，進 Play 模式時清空、離開時銷毀複本。
    /// 這是 CLAUDE.md「唯一的 static 例外」之外的 Debug 例外，沒有 Debug 程式的 build（見 CLAUDE.md 的 BOSSFIGHT_DEV_TOOLS）不會有。
    /// </para>
    /// <para>
    /// 玩家由 PlayerSpawner 交給 BindPlayer（T18）；spawner 比這裡早跑，Awake 時已經有玩家。Awake 之後才換角色時，對新角色再換一次複本。
    /// </para>
    /// <para>
    /// 面板開著時（預設）暫停遊戲（timeScale 0）、鎖住玩家與鏡頭的輸入、放開游標；關掉時還原（開場、轉階段演出中或勝敗畫面時維持鎖定，交給原本的流程解除）。
    /// 計時用遊戲時間（暫停不算）：第一階段＝開場結束到轉階段開始、轉階段、第二階段＝轉階段結束到勝負（另列大迴旋與狂暴），
    /// 總時間＝開場結束到分出勝負（和勝利畫面的通關時間相同）。每場結束時在 Console 寫一行結算。
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-999)] // PlayerSpawner（-1000）生成玩家之後、其他元件之前換成複本
    [DisallowMultipleComponent]
    public class BalanceDebugPanel : MonoBehaviour, IPlayerBinding
    {
        [Tooltip("這場戰鬥的流程（實作 IBattleDebugTarget：BattleManager 或序章的 PrologueCutsceneFlow）")]
        [SerializeField] MonoBehaviour battle;
        [SerializeField] BossController boss;
        [SerializeField] BossHealth bossHealth;
        [SerializeField] BossStagger stagger;
        [Tooltip("面板開著時鎖住視角、放開游標")]
        [SerializeField] CameraController cameraController;
        [Tooltip("序章：輸入鎖與游標經 InputLockArbiter（留空時直接鎖玩家與鏡頭，BossArena）")]
        [SerializeField] InputLockArbiter inputLock;
        [Tooltip("Boss、玩家、鏡頭以外，引用可調資料的物件（序章：守衛流程、小樹精、菊花）")]
        [SerializeField] GameObject[] extraRoots = new GameObject[0];
        [Tooltip("玩家的數值管線：基礎值換成面板的複本、登記測試修正")]
        [SerializeField] PlayerSpawner spawner;
        [Tooltip("「玩家」頁開關套用的測試修正（T19）")]
        [SerializeField] TestModifierData testModifiers;
        [Tooltip("一開始就打開面板（F12 切換）")]
        [SerializeField] bool panelVisible;
        [Tooltip("面板開著時暫停遊戲（面板裡也可以切換）")]
        [SerializeField] bool pauseWhileOpen = true;
        [Tooltip("面板關著時在右下角顯示計時")]
        [SerializeField] bool showTimer = true;
        [Tooltip("面板寬度（像素）")]
        [Min(400f)] [SerializeField] float panelWidth = 640f;

        // ---------- 跨重試保留（只在 Debug） ----------

        static readonly Dictionary<ScriptableObject, ScriptableObject> cloneOf = new Dictionary<ScriptableObject, ScriptableObject>();
        static readonly Dictionary<ScriptableObject, ScriptableObject> originalOf = new Dictionary<ScriptableObject, ScriptableObject>();
        static readonly List<RunRecord> runs = new List<RunRecord>();
        static bool testModifiersOn; // 「測試修正」開關（重試後保留）
        const string TestSourceKey = "debug.testModifiers";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DestroyClones();
            runs.Clear();
            testModifiersOn = false;
            Application.quitting -= DestroyClones;
            Application.quitting += DestroyClones;
        }

        static void DestroyClones()
        {
            foreach (var clone in originalOf.Keys)
            {
                if (clone != null) Destroy(clone);
            }
            cloneOf.Clear();
            originalOf.Clear();
        }

        static bool IsTunable(Type t) =>
            typeof(BossStats).IsAssignableFrom(t) || typeof(BossPhaseData).IsAssignableFrom(t) ||
            typeof(BossMoveData).IsAssignableFrom(t) || typeof(GuardianBattleData).IsAssignableFrom(t) ||
            typeof(TrainingSaplingData).IsAssignableFrom(t) || typeof(DaisyMentorData).IsAssignableFrom(t) ||
            typeof(BerserkerCatStanceData).IsAssignableFrom(t) || typeof(OiiaCatComboData).IsAssignableFrom(t) || typeof(BerserkerCatData).IsAssignableFrom(t);

        IBattleDebugTarget Target => battle as IBattleDebugTarget;

        // ---------- 一個可調的欄位 ----------

        sealed class Knob
        {
            public string label;
            public ScriptableObject original, clone;
            public FieldInfo field;
            public float min, max, step;
            /// <summary>只顯示、不能直接調（例如跟著血量上限縮放的門檻）；存回 .asset 時一樣會寫。</summary>
            public bool readOnly;
            public Action<float, float> onChanged; // (舊值, 新值)
            /// <summary>套用修正後的實際值（玩家數值）；null = 沒有修正的概念。</summary>
            public Func<float> actual;

            /// <summary>欄位是 int（連段上限這類）、enum（受擊反應等級，用數字調）或 bool（T42 的懲罰窗口開關，0／1）：顯示與寫入時四捨五入。</summary>
            public bool IsInt => field.FieldType == typeof(int) || field.FieldType.IsEnum || IsBool;
            public bool IsBool => field.FieldType == typeof(bool);
            public float Value => Read(clone);
            public float Original => Read(original);
            public bool Changed => !Mathf.Approximately(Value, Original);

            float Read(ScriptableObject so) => IsBool ? ((bool)field.GetValue(so) ? 1f : 0f)
                                             : IsInt ? Convert.ToInt32(field.GetValue(so)) : (float)field.GetValue(so);

            public void Set(float value)
            {
                if (IsInt) value = Mathf.Round(value);
                float old = Value;
                if (Mathf.Approximately(old, value)) return;
                if (IsBool) field.SetValue(clone, value >= 0.5f);
                else if (field.FieldType.IsEnum) field.SetValue(clone, Enum.ToObject(field.FieldType, (int)value));
                else if (IsInt) field.SetValue(clone, (int)value);
                else field.SetValue(clone, value);
                onChanged?.Invoke(old, value);
            }
        }

        sealed class Section
        {
            public string title;
            public bool foldable, expanded;
            public readonly List<Knob> knobs = new List<Knob>();
        }

        // ---------- 一場的紀錄 ----------

        sealed class RunRecord
        {
            public int attempt;
            public Difficulty difficulty;
            public string result = GameText.Get("debug.balance_panel.run_record.0");
            public bool finished;
            public float phase1, transition, phase2, ultimate, berserk;
            // 序章：終極技（萬根齊發）在轉階段之前，活過才算進入轉階段
            public bool ultimateBeforeTransition, survivedUltimate;
            public string ultimateName;
            // OIIA 貓的第二階段有狂暴；狂戰貓沒有（T46）。從第二階段重試（狂戰貓墜月即死後）的那場沒有第一階段
            public bool hasBerserk = true, startedAtPhase2;
            public string targetTime;
            public float damagePhase1, damagePhase2, damageTaken;
            public int parries, stuns, executions, hitsTaken, bonesUsed, bonesEarned;
            public int tunedCount;

            public float Phase2Total => ultimateBeforeTransition ? phase2 + berserk : phase2 + ultimate + berserk;
            public float Total => phase1 + transition + Phase2Total + (ultimateBeforeTransition ? ultimate : 0f);
        }

        static string[] Tabs => new[] { GameText.Get("debug.balance_panel.tabs.0"), "Boss", GameText.Get("debug.balance_panel.tabs.1"), GameText.Get("debug.balance_panel.tabs.2"), GameText.Get("debug.balance_panel.tabs.3") };
        static string[] TabsWithTutorial => new[] { GameText.Get("debug.balance_panel.tabs.0"), "Boss", GameText.Get("debug.balance_panel.tabs.1"), GameText.Get("debug.balance_panel.tabs.2"), GameText.Get("debug.balance_panel.tabs.3"), GameText.Get("debug.balance_panel.tabs_with_tutorial.0") };

        readonly List<Section>[] sections = { null, new List<Section>(), new List<Section>(), new List<Section>(), new List<Section>(), new List<Section>() };
        readonly List<Knob> allKnobs = new List<Knob>();
        Knob maxHealthKnob;
        readonly List<Knob> thresholdKnobs = new List<Knob>();

        int tab;
        Vector2 scroll;
        float pendingHealth = -1f;
        bool opened, paused;
#if UNITY_EDITOR
        bool confirmSave; // 「存回 .asset」要按兩次；只有 Editor 有這個按鈕
#endif
        bool savedPlayerLock, savedCameraLock, savedCursorReleased;
        string toast;
        float toastUntil;
        GUIStyle label, row, small, header, box;
        const float RowHeight = 24f;
        static readonly Color PanelBackground = new Color(0.07f, 0.08f, 0.1f, 1f);
        readonly StringBuilder sb = new StringBuilder();

        RunRecord run;
        // 上一次收到的剩餘骨頭；-1 = 還沒收到（開場的初始值不算用掉或得到）
        int lastBonesLeft = -1;
        BattleState segmentState = BattleState.None;
        float segmentStart;
        bool lastAttackHeavy;
        int stunParries, stunLights, stunHeavies;
        float stunCountStart;

        // 玩家（PlayerSpawner 交給 BindPlayer）；PlayerAttack 分辨輕攻擊、重攻擊（頭暈前的失衡來源統計）
        PlayerController player;
        PlayerHealth playerHealth;
        PlayerAttack playerAttack;
        bool subscribed, awoken;

        /// <summary>PlayerSpawner 生成（或換）角色時呼叫；已經訂閱就先退訂舊角色，Awake 之後才換人時把新角色的 SO 引用也換成複本。</summary>
        public void BindPlayer(PlayerRig rig)
        {
            if (subscribed) UnsubscribePlayer();
            player = rig != null ? rig.Controller : null;
            playerHealth = rig != null ? rig.Health : null;
            playerAttack = rig != null ? rig.Attack : null;
            if (awoken && player != null)
            {
                foreach (var component in player.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component != null) Remap(component);
                }
            }
            if (subscribed) SubscribePlayer();
        }

        // ---------- 複本 ----------

        void Awake()
        {
            awoken = true;
            int swapped = 0;
            foreach (var root in Roots())
            {
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component != null && component != this) swapped += Remap(component);
                }
            }
            if (spawner != null)
            {
                // spawner（-1000）已經用資產生成並套用過；換成面板的基礎值複本、加上測試修正後重新套用（還在開場前，補滿血量沒關係）
                spawner.Loadout.BaseStatsSource = PlayerBaseStats;
                ApplyTestModifiers(false);
                spawner.ReapplyStats(true);
            }
            BuildKnobs();
            Debug.Log($"[Balance] 已把 {swapped} 個 SO 引用換成執行期複本（{originalOf.Count} 份），F12 調整數值不會改到 .asset；" +
                      GameText.Format("debug.balance_panel.awake.0", CountChanged()));
        }

        IEnumerable<GameObject> Roots()
        {
            if (boss != null) yield return boss.gameObject;
            if (player != null) yield return player.gameObject;
            if (cameraController != null) yield return cameraController.gameObject;
            foreach (var root in extraRoots)
            {
                if (root != null) yield return root;
            }
        }

        static ScriptableObject CloneOf(ScriptableObject original)
        {
            if (originalOf.ContainsKey(original)) return original; // 已經是複本
            if (cloneOf.TryGetValue(original, out var clone) && clone != null) return clone;

            clone = Instantiate(original);
            clone.name = original.name;
            clone.hideFlags = HideFlags.HideAndDontSave; // 不存檔、換場景時不被卸載
            cloneOf[original] = clone;
            originalOf[clone] = original;
            Remap(clone); // 階段、開場序列、進場招式也指向複本
            return clone;
        }

        /// <summary>
        /// 把 target 上引用可調 SO 的欄位（含陣列、List、父類別的私有欄位）換成複本；回傳換了幾個。
        /// [Serializable] 類別的欄位、陣列、List 也往下找（狂戰貓架式表的候選指向招式資料，T37），最多 NestedDepth 層。
        /// </summary>
        static int Remap(object target) => Remap(target, 0);

        const int NestedDepth = 3;

        static bool IsNested(Type t) =>
            t != null && t.IsClass && !t.IsArray && !t.IsGenericType && t != typeof(string) && !typeof(UnityEngine.Object).IsAssignableFrom(t) &&
            t.IsSerializable; // [Serializable] 是 pseudo-attribute，IsDefined 讀不到

        static int Remap(object target, int depth)
        {
            int count = 0;
            for (var type = target.GetType(); type != null && type != typeof(MonoBehaviour) && type != typeof(ScriptableObject); type = type.BaseType)
            {
                foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var ft = f.FieldType;
                    if (typeof(ScriptableObject).IsAssignableFrom(ft))
                    {
                        if (f.GetValue(target) is ScriptableObject so && so != null && IsTunable(so.GetType()))
                        {
                            var clone = CloneOf(so);
                            if (clone != so)
                            {
                                f.SetValue(target, clone);
                                count++;
                            }
                        }
                    }
                    else if (ft.IsArray && typeof(ScriptableObject).IsAssignableFrom(ft.GetElementType()))
                    {
                        if (!(f.GetValue(target) is Array array)) continue;
                        var copy = (Array)array.Clone();
                        int changed = 0;
                        for (int i = 0; i < copy.Length; i++)
                        {
                            if (!(copy.GetValue(i) is ScriptableObject so) || so == null || !IsTunable(so.GetType())) continue;
                            var clone = CloneOf(so);
                            if (clone == so) continue;
                            copy.SetValue(clone, i);
                            changed++;
                        }
                        if (changed > 0) f.SetValue(target, copy);
                        count += changed;
                    }
                    else if (ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>) &&
                             typeof(ScriptableObject).IsAssignableFrom(ft.GetGenericArguments()[0]))
                    {
                        if (!(f.GetValue(target) is System.Collections.IList list)) continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (!(list[i] is ScriptableObject so) || so == null || !IsTunable(so.GetType())) continue;
                            var clone = CloneOf(so);
                            if (clone == so) continue;
                            list[i] = clone;
                            count++;
                        }
                    }
                    else if (depth < NestedDepth)
                    {
                        if (IsNested(ft))
                        {
                            var value = f.GetValue(target);
                            if (value != null) count += Remap(value, depth + 1);
                        }
                        else if (ft.IsArray && IsNested(ft.GetElementType()))
                        {
                            if (!(f.GetValue(target) is Array array)) continue;
                            foreach (var item in array)
                            {
                                if (item != null) count += Remap(item, depth + 1);
                            }
                        }
                        else if (ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(List<>) && IsNested(ft.GetGenericArguments()[0]))
                        {
                            if (!(f.GetValue(target) is System.Collections.IList list)) continue;
                            foreach (var item in list)
                            {
                                if (item != null) count += Remap(item, depth + 1);
                            }
                        }
                    }
                }
            }
            return count;
        }

        static PlayerStats PlayerBaseStats(PlayerStats original) => CloneOf(original) as PlayerStats;

        // 把測試修正登記進（或拿出）數值管線；reapply 時立刻重新套用（補滿血量與耐力，驗證上限用）
        void ApplyTestModifiers(bool reapply)
        {
            if (spawner == null) return;
            if (testModifiersOn && testModifiers != null) spawner.Loadout.SetSource(TestSourceKey, testModifiers.modifiers, testModifiers.effects);
            else spawner.Loadout.ClearSource(TestSourceKey);
            if (reapply) spawner.ReapplyStats(true);
        }

        // 角色身上目前套用的值（含修正）
        float ActualPlayerValue(FieldInfo field)
        {
            var applied = spawner != null ? spawner.Loadout.Applied : null;
            return applied != null ? (float)field.GetValue(applied) : float.NaN;
        }

        static T FindClone<T>() where T : ScriptableObject
        {
            foreach (var clone in originalOf.Keys)
            {
                if (clone is T t) return t;
            }
            return null;
        }

        // ---------- 欄位清單 ----------

        // 狂戰貓的鏡頭重點（T45）：距離 (m)、俯仰（度）、看的點高度 (m) 與淡入淡出（秒）
        void BuildBerserkerCameraKnobs(BerserkerCatCameraData cam)
        {
            var s = new Section { title = GameText.Get("debug.balance_panel.build_berserker_camera_knobs.0"), foldable = true };
            sections[2].Add(s);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.1"), cam, nameof(BerserkerCatCameraData.upswingBlockDistance), -5f, 8f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.2"), cam, nameof(BerserkerCatCameraData.upswingBlockIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.3"), cam, nameof(BerserkerCatCameraData.upswingBlockHold), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.4"), cam, nameof(BerserkerCatCameraData.upswingBlockOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.5"), cam, nameof(BerserkerCatCameraData.launchDistance), -5f, 8f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.6"), cam, nameof(BerserkerCatCameraData.launchFollowShare), 0f, 1.5f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.7"), cam, nameof(BerserkerCatCameraData.launchIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.8"), cam, nameof(BerserkerCatCameraData.launchLandHold), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.9"), cam, nameof(BerserkerCatCameraData.launchOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.10"), cam, nameof(BerserkerCatCameraData.jumpPitch), -40f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.11"), cam, nameof(BerserkerCatCameraData.jumpLookHeight), -3f, 8f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.12"), cam, nameof(BerserkerCatCameraData.jumpDistance), -5f, 8f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.13"), cam, nameof(BerserkerCatCameraData.jumpIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.14"), cam, nameof(BerserkerCatCameraData.jumpOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.15"), cam, nameof(BerserkerCatCameraData.whirlwindDistance), -5f, 10f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.16"), cam, nameof(BerserkerCatCameraData.whirlwindPitch), -30f, 40f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.17"), cam, nameof(BerserkerCatCameraData.whirlwindIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.18"), cam, nameof(BerserkerCatCameraData.whirlwindOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.19"), cam, nameof(BerserkerCatCameraData.stunDistance), -5f, 5f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.20"), cam, nameof(BerserkerCatCameraData.stunIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.21"), cam, nameof(BerserkerCatCameraData.stunOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.22"), cam, nameof(BerserkerCatCameraData.returnDistance), -5f, 15f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.23"), cam, nameof(BerserkerCatCameraData.returnPitch), -30f, 50f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.24"), cam, nameof(BerserkerCatCameraData.returnIn), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.25"), cam, nameof(BerserkerCatCameraData.returnOut), 0f, 2f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.26"), cam, nameof(BerserkerCatCameraData.moonRisePitch), -60f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.27"), cam, nameof(BerserkerCatCameraData.moonRiseLookHeight), -3f, 20f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.28"), cam, nameof(BerserkerCatCameraData.moonRiseDistance), -5f, 15f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.29"), cam, nameof(BerserkerCatCameraData.moonRiseIn), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.30"), cam, nameof(BerserkerCatCameraData.moonRiseOut), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.31"), cam, nameof(BerserkerCatCameraData.leapPitch), -60f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.32"), cam, nameof(BerserkerCatCameraData.leapLookHeight), -3f, 20f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.33"), cam, nameof(BerserkerCatCameraData.leapDistance), -5f, 15f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.34"), cam, nameof(BerserkerCatCameraData.leapIn), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.35"), cam, nameof(BerserkerCatCameraData.leapOut), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.36"), cam, nameof(BerserkerCatCameraData.finisherDistance), -5f, 20f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.43"), cam, nameof(BerserkerCatCameraData.crackDistance), -5f, 15f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.44"), cam, nameof(BerserkerCatCameraData.crackPitch), -30f, 50f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.45"), cam, nameof(BerserkerCatCameraData.finisherFov), -20f, 40f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.46"), cam, nameof(BerserkerCatCameraData.leapFov), -30f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.47"), cam, nameof(BerserkerCatCameraData.implodeFov), -30f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.48"), cam, nameof(BerserkerCatCameraData.focusRiseSmooth), 0.05f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.49"), cam, nameof(BerserkerCatCameraData.focusGrowSmooth), 0.05f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.50"), cam, nameof(BerserkerCatCameraData.focusLeapSmooth), 0.05f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.51"), cam, nameof(BerserkerCatCameraData.focusIdleDelay), 0f, 5f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.37"), cam, nameof(BerserkerCatCameraData.finisherRise), -2f, 15f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.38"), cam, nameof(BerserkerCatCameraData.finisherPitch), -60f, 30f, 1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.39"), cam, nameof(BerserkerCatCameraData.finisherLookHeight), -3f, 20f, 0.1f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.40"), cam, nameof(BerserkerCatCameraData.finisherIn), 0f, 3f, 0.05f);
            AddKnob(s, GameText.Get("debug.balance_panel.build_berserker_camera_knobs.41"), cam, nameof(BerserkerCatCameraData.finisherOut), 0f, 3f, 0.05f);
        }

        Knob AddKnob(Section section, string text, ScriptableObject clone, string fieldName, float min, float max, float step)
        {
            if (clone == null || !originalOf.TryGetValue(clone, out var original)) return null;
            var field = clone.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            if (field == null || (field.FieldType != typeof(float) && field.FieldType != typeof(int) && field.FieldType != typeof(bool) && !field.FieldType.IsEnum))
            {
                Debug.LogWarning($"[Balance] {clone.GetType().Name} 沒有 float、int、bool 或 enum 欄位 {fieldName}");
                return null;
            }
            var knob = new Knob { label = text, original = original, clone = clone, field = field, min = min, step = step };
            knob.max = Mathf.Max(max, knob.Original * 2f);
            section.knobs.Add(knob);
            allKnobs.Add(knob);
            return knob;
        }

        void BuildKnobs()
        {
            var bossStats = FindClone<BossStats>();
            if (bossStats != null)
            {
                var s = new Section { title = Target != null ? Target.DebugBossName : boss != null ? boss.name : "Boss" };
                sections[1].Add(s);
                maxHealthKnob = AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.0"), bossStats, nameof(BossStats.maxHealth), 200f, 5000f, 50f);
                if (maxHealthKnob != null) maxHealthKnob.onChanged = HandleMaxHealthChanged;
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.1"), bossStats, nameof(BossStats.imbalanceDecayDelay), 0f, 10f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.2"), bossStats, nameof(BossStats.imbalanceDecayRate), 0f, 40f, 0.5f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.3"), bossStats, nameof(BossStats.stunDamageMultiplier), 1f, 3f, 0.05f);

                var t = new Section { title = GameText.Get("debug.balance_panel.build_knobs.4") };
                sections[1].Add(t);
                foreach (var phase in bossStats.phases)
                {
                    if (phase == null) continue;
                    var k = AddKnob(t, phase.displayName, phase, nameof(BossPhaseData.healthThreshold), 0f, 5000f, 1f);
                    if (k == null) continue;
                    k.readOnly = true;
                    thresholdKnobs.Add(k);

                    var p = new Section { title = phase.displayName };
                    sections[2].Add(p);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.5"), phase, nameof(BossPhaseData.moveSpeed), 0f, 10f, 0.1f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.6"), phase, nameof(BossPhaseData.moveIntervalMin), 0f, 3f, 0.05f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.7"), phase, nameof(BossPhaseData.moveIntervalMax), 0f, 3f, 0.05f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.8"), phase, nameof(BossPhaseData.cooldownMultiplier), 0.25f, 2f, 0.05f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.9"), phase, nameof(BossPhaseData.imbalanceMax), 25f, 300f, 5f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.10"), phase, nameof(BossPhaseData.stunDuration), 0f, 8f, 0.1f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.11"), phase, nameof(BossPhaseData.imbalanceDecayRateOverride), 0f, 40f, 0.5f);
                    AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.12"), phase, nameof(BossPhaseData.repositionTimeout), 0f, 10f, 0.5f);
                    if (FindClone<BerserkerCatStanceData>() != null)
                    {
                        // T43：狂戰貓的階段倍率（只有狂戰貓讀）
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.13"), phase, nameof(BossPhaseData.resetImbalanceOnTransition), 0f, 1f, 1f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.14"), phase, nameof(BossPhaseData.windupScale), 0.1f, 2f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.15"), phase, nameof(BossPhaseData.windupFloor), 0f, 1f, 0.01f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.16"), phase, nameof(BossPhaseData.holdScale), 0.1f, 2f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.17"), phase, nameof(BossPhaseData.recoveryScale), 0.1f, 2f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.18"), phase, nameof(BossPhaseData.recoveryFloor), 0f, 2f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.19"), phase, nameof(BossPhaseData.holdWeightScale), 0f, 2f, 0.05f);
                    }
                    if (FindClone<OiiaCatComboData>() != null)
                    {
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.126"), phase, nameof(BossPhaseData.comboMin), 1f, 8f, 1f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.127"), phase, nameof(BossPhaseData.comboMax), 1f, 10f, 1f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.128"), phase, nameof(BossPhaseData.chainChance), 0f, 1f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.122"), phase, nameof(BossPhaseData.slowLinkChance), 0f, 1f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.123"), phase, nameof(BossPhaseData.slowLinkMin), 0f, 2f, 0.05f);
                        AddKnob(p, GameText.Get("debug.balance_panel.build_knobs.124"), phase, nameof(BossPhaseData.slowLinkMax), 0f, 2f, 0.05f);
                    }
                }
            }

            var combos = FindClone<OiiaCatComboData>();
            if (combos != null)
            {
                var c = new Section { title = GameText.Get("debug.balance_panel.build_knobs.129") };
                sections[1].Add(c);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.119"), combos, nameof(OiiaCatComboData.openerRepeatScale), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.130"), combos, nameof(OiiaCatComboData.rearChance), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.131"), combos, nameof(OiiaCatComboData.rearAngle), 0f, 180f, 5f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.132"), combos, nameof(OiiaCatComboData.dizzySpins), 1f, 6f, 1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.133"), combos, nameof(OiiaCatComboData.dizzyTime), 0f, 6f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.134"), combos, nameof(OiiaCatComboData.prowlSpeed), 0f, 2f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.135"), combos, nameof(OiiaCatComboData.prowlDistance), 0f, 10f, 0.1f);
            }

            var stances = FindClone<BerserkerCatStanceData>();
            if (stances != null)
            {
                var c = new Section { title = GameText.Get("debug.balance_panel.build_knobs.20") };
                sections[1].Add(c);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.21"), stances, nameof(BerserkerCatStanceData.holdLeftShoulder), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.22"), stances, nameof(BerserkerCatStanceData.holdRightBack), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.23"), stances, nameof(BerserkerCatStanceData.holdOverhead), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.24"), stances, nameof(BerserkerCatStanceData.holdThrown), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.25"), stances, nameof(BerserkerCatStanceData.holdLanded), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.26"), stances, nameof(BerserkerCatStanceData.sheathTime), 0f, 3f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.27"), stances, nameof(BerserkerCatStanceData.pullOutTime), 0f, 3f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.28"), stances, nameof(BerserkerCatStanceData.comboLimitPhase1), 1f, 10f, 1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.29"), stances, nameof(BerserkerCatStanceData.comboLimitPhase2), 1f, 12f, 1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.30"), stances, nameof(BerserkerCatStanceData.sameMoveMaxRepeat), 1f, 5f, 1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.31"), stances, nameof(BerserkerCatStanceData.holdBonusPerMove), 0f, 50f, 1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.32"), stances, nameof(BerserkerCatStanceData.nearDistance), 0f, 5f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.33"), stances, nameof(BerserkerCatStanceData.midDistance), 0f, 12f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.34"), stances, nameof(BerserkerCatStanceData.retrieveDistance), 0f, 10f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.35"), stances, nameof(BerserkerCatStanceData.paceSpeed), 0f, 6f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.36"), stances, nameof(BerserkerCatStanceData.approachSpeed), 0f, 10f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.37"), stances, nameof(BerserkerCatStanceData.dashSpeed), 0f, 15f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.38"), stances, nameof(BerserkerCatStanceData.sidestepGap), 0f, 3f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.39"), stances, nameof(BerserkerCatStanceData.sidestepDistance), 0f, 4f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.40"), stances, nameof(BerserkerCatStanceData.sidestepTime), 0.05f, 1f, 0.01f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.41"), stances, nameof(BerserkerCatStanceData.sidestepStandRatio), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.42"), stances, nameof(BerserkerCatStanceData.backstepChance), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.119"), stances, nameof(BerserkerCatStanceData.openerRepeatScale), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.120"), stances, nameof(BerserkerCatStanceData.chainRecovery), 0f, 1f, 0.01f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.121"), stances, nameof(BerserkerCatStanceData.quickChainChance), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.122"), stances, nameof(BerserkerCatStanceData.slowChainChance), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.123"), stances, nameof(BerserkerCatStanceData.slowChainMin), 0f, 2f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.124"), stances, nameof(BerserkerCatStanceData.slowChainMax), 0f, 2f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.125"), stances, nameof(BerserkerCatStanceData.prowlSpeed), 0f, 4f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.43"), stances, nameof(BerserkerCatStanceData.backstepDistance), 0f, 6f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.44"), stances, nameof(BerserkerCatStanceData.backstepTime), 0.05f, 1f, 0.01f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.45"), stances, nameof(BerserkerCatStanceData.tauntChance), 0f, 1f, 0.05f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.46"), stances, nameof(BerserkerCatStanceData.tauntTime), 0f, 5f, 0.1f);
                AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.47"), stances, nameof(BerserkerCatStanceData.healPunishBonus), 0f, 100f, 1f);
                var catData = FindClone<BerserkerCatData>();
                if (catData != null)
                {
                    AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.48"), catData, nameof(BerserkerCatData.baseDamage), 0f, 60f, 0.5f);
                    AddKnob(c, GameText.Get("debug.balance_panel.build_knobs.49"), catData, nameof(BerserkerCatData.telegraphScale), 0.5f, 2f, 0.05f);
                    var im = new Section { title = GameText.Get("debug.balance_panel.build_knobs.50") };
                    sections[1].Add(im);
                    AddKnob(im, GameText.Get("debug.balance_panel.build_knobs.51"), catData, nameof(BerserkerCatData.punishLightImbalance), 0f, 50f, 0.5f);
                    AddKnob(im, GameText.Get("debug.balance_panel.build_knobs.52"), catData, nameof(BerserkerCatData.punishHeavyImbalance), 0f, 80f, 0.5f);
                    AddKnob(im, GameText.Get("debug.balance_panel.build_knobs.53"), catData, nameof(BerserkerCatData.blockImbalanceMultiplier), 0f, 2f, 0.05f);
                    AddKnob(im, GameText.Get("debug.balance_panel.build_knobs.54"), catData, nameof(BerserkerCatData.parryImbalanceMultiplier), 0f, 4f, 0.05f);
                    AddKnob(im, GameText.Get("debug.balance_panel.build_knobs.55"), catData, nameof(BerserkerCatData.unarmedImbalanceMultiplier), 0f, 3f, 0.05f);
                    var tr = new Section { title = GameText.Get("debug.balance_panel.build_knobs.56") };
                    sections[2].Add(tr);
                    AddKnob(tr, GameText.Get("debug.balance_panel.build_knobs.57"), catData, nameof(BerserkerCatData.transitionPushRadius), 0f, 8f, 0.1f);
                    AddKnob(tr, GameText.Get("debug.balance_panel.build_knobs.58"), catData, nameof(BerserkerCatData.transitionPushTime), 0.01f, 1f, 0.01f);
                    AddKnob(tr, GameText.Get("debug.balance_panel.build_knobs.59"), catData, nameof(BerserkerCatData.transitionPushReaction), 0f, 6f, 1f);
                    var au = new Section { title = GameText.Get("debug.balance_panel.build_knobs.60") };
                    sections[2].Add(au);
                    AddKnob(au, GameText.Get("debug.balance_panel.build_knobs.61"), catData, nameof(BerserkerCatData.purrInterval), 0.1f, 10f, 0.1f);
                }
                var cam = FindClone<BerserkerCatCameraData>();
                if (cam != null) BuildBerserkerCameraKnobs(cam);
            }

            if (boss != null)
            {
                foreach (var move in boss.Moves)
                {
                    var d = move.Data;
                    if (d == null) continue;
                    var m = new Section { title = $"[{d.phase}] {d.displayName}", foldable = true };
                    sections[3].Add(m);
                    if (d is BerserkerCatMoveData cat) AddBerserkerCatMoveKnobs(m, cat);
                    else AddKnob(m, d is TornadoData ? GameText.Get("debug.balance_panel.build_knobs.62") : GameText.Get("debug.balance_panel.build_knobs.63"), d, nameof(BossMoveData.damage), 0f, 100f, 1f);
                    if (d is PawSwipeData paw)
                    {
                        if (paw.enhancedFinisher)
                            AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.64"), d, nameof(PawSwipeData.finisherDamage), 0f, 100f, 1f);
                        AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.65"), d, nameof(PawSwipeData.lungeDistance), 0f, 3f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.66"), d, nameof(PawSwipeData.lungeDuration), 0.01f, 0.5f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.136"), d, nameof(PawSwipeData.heldChance), 0f, 1f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.137"), d, nameof(PawSwipeData.heldInterval), 0.1f, 2f, 0.05f);
                        if (paw.enhancedFinisher)
                            AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.67"), d, nameof(PawSwipeData.finisherLungeDistance), 0f, 3f, 0.05f);
                    }
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.68"), d, nameof(BossMoveData.cooldown), 0f, 30f, 0.5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.69"), d, nameof(BossMoveData.telegraphTime), 0f, 3f, 0.05f);
                    AddKnob(m, d is ThunderCircleData ? GameText.Get("debug.balance_panel.build_knobs.70") : GameText.Get("debug.balance_panel.build_knobs.71"), d, nameof(BossMoveData.recoveryTime), 0f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.72"), d, nameof(BossMoveData.weight), 0f, 5f, 0.1f);
                    if (d is GuardianMoveData g) AddGuardianMoveKnobs(m, g);
                    AddOiiaCatMoveKnobs(m, d);
                }
            }

            BuildPrologueKnobs();

            var playerStats = FindClone<PlayerStats>();
            if (playerStats != null)
            {
                var character = spawner != null ? spawner.CurrentCharacter : null;
                var s = new Section { title = character != null && !string.IsNullOrEmpty(character.displayName) ? character.displayName : GameText.Get("debug.balance_panel.tabs.3") };
                sections[4].Add(s);
                int first = s.knobs.Count;
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.0"), playerStats, nameof(PlayerStats.maxHealth), 50f, 300f, 5f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.73"), playerStats, nameof(PlayerStats.moveSpeed), 1f, 12f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.74"), playerStats, nameof(PlayerStats.maxStamina), 50f, 200f, 5f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.75"), playerStats, nameof(PlayerStats.staminaRegen), 0f, 100f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.76"), playerStats, nameof(PlayerStats.staminaRegenBlocking), 0f, 100f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.77"), playerStats, nameof(PlayerStats.blockRegenDelay), 0f, 3f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.78"), playerStats, nameof(PlayerStats.rollStaminaCost), 0f, 60f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.79"), playerStats, nameof(PlayerStats.heavyStaminaCost), 0f, 60f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.80"), playerStats, nameof(PlayerStats.parryImbalance), 0f, 60f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.81"), playerStats, nameof(PlayerStats.boneGainPerHit), 0f, 0.5f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.82"), playerStats, nameof(PlayerStats.boneGainPerExecution), 0f, 1f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.83"), playerStats, nameof(PlayerStats.boneGainWhenHurt), 0f, 0.2f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.84"), playerStats, nameof(PlayerStats.airHitKnockback), 0f, 8f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.85"), playerStats, nameof(PlayerStats.airHitKnockbackLift), 0f, 3f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.86"), playerStats, nameof(PlayerStats.airHitKnockbackTime), 0.05f, 1.5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.87"), playerStats, nameof(PlayerStats.hitKnockback), 0f, 5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.88"), playerStats, nameof(PlayerStats.hitKnockbackTime), 0.01f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.89"), playerStats, nameof(PlayerStats.blockKnockback), 0f, 3f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.90"), playerStats, nameof(PlayerStats.blockKnockbackTime), 0.01f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.91"), playerStats, nameof(PlayerStats.parryKnockback), 0f, 2f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.92"), playerStats, nameof(PlayerStats.parryKnockbackTime), 0.01f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.93"), playerStats, nameof(PlayerStats.lightReactionDistance), 0f, 3f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.94"), playerStats, nameof(PlayerStats.lightReactionTime), 0.01f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.95"), playerStats, nameof(PlayerStats.mediumReactionDistance), 0f, 5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.96"), playerStats, nameof(PlayerStats.mediumReactionTime), 0.01f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.97"), playerStats, nameof(PlayerStats.mediumStaggerTime), 0f, 2f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.98"), playerStats, nameof(PlayerStats.heavyReactionDistance), 0f, 8f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.99"), playerStats, nameof(PlayerStats.heavyReactionTime), 0.01f, 1.5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.100"), playerStats, nameof(PlayerStats.knockdownLieTime), 0f, 2f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.101"), playerStats, nameof(PlayerStats.knockdownGetUpTime), 0.05f, 3f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.102"), playerStats, nameof(PlayerStats.extremeBlockSlide), 0f, 8f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.103"), playerStats, nameof(PlayerStats.extremeBlockSlideTime), 0.01f, 1.5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.104"), playerStats, nameof(PlayerStats.extremeLaunchHeight), 0f, 6f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.105"), playerStats, nameof(PlayerStats.extremeLaunchDistance), 0f, 8f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.106"), playerStats, nameof(PlayerStats.groundLaunchHeight), 0f, 4f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.107"), playerStats, nameof(PlayerStats.groundLaunchDistance), 0f, 8f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.108"), playerStats, nameof(PlayerStats.pinMaxTime), 0.1f, 10f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.109"), playerStats, nameof(PlayerStats.slamFallSpeed), 0f, 40f, 0.5f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.110"), playerStats, nameof(PlayerStats.slamPushDistance), 0f, 4f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.111"), playerStats, nameof(PlayerStats.parryWindow), 0f, 0.6f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.112"), playerStats, nameof(PlayerStats.parrySpamInterval), 0f, 1.5f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.113"), playerStats, nameof(PlayerStats.parrySpamFactor), 0f, 1f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.114"), playerStats, nameof(PlayerStats.lateBlockWindow), 0f, 0.5f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.115"), playerStats, nameof(PlayerStats.blockDamageReduction), 0f, 1f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.118"), playerStats, nameof(PlayerStats.parryInjuryRecovery), 0f, 1f, 0.01f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.116"), playerStats, nameof(PlayerStats.guardBreakDuration), 0f, 4f, 0.1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.117"), playerStats, nameof(PlayerStats.getUpInvulnerableTime), 0f, 2f, 0.05f);
                for (int i = first; i < s.knobs.Count; i++)
                {
                    var field = s.knobs[i].field;
                    s.knobs[i].actual = () => ActualPlayerValue(field);
                    s.knobs[i].onChanged = (_, __) => { if (spawner != null) spawner.ReapplyStats(false); };
                }
            }
        }

        // 大樹守衛招式：只列這一招有用到的欄位（資產裡是 0 的不列）
        // 狂戰貓的招式（T39）：傷害倍率、失衡值、各段時間、範圍、踏步、受擊反應等級、上斬的停頓；冷卻、預兆、破綻在後面共通的欄位
        void AddBerserkerCatMoveKnobs(Section m, BerserkerCatMoveData d)
        {
            AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.0"), d, nameof(BerserkerCatMoveData.damageMultiplier), 0f, 5f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.1"), d, nameof(BerserkerCatMoveData.blockImbalance), 0f, 60f, 1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.2"), d, nameof(BerserkerCatMoveData.recoveryIsPunishWindow), 0f, 1f, 1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.3"), d, nameof(BerserkerCatMoveData.phaseScaling), 0f, 1f, 1f);
            if (d.dizzyIfNoFollowUp > 0f)
                AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.4"), d, nameof(BerserkerCatMoveData.dizzyIfNoFollowUp), 0f, 3f, 0.05f);
            if (d.bonusMoveIfBlocked != null)
                AddKnob(m, GameText.Format("debug.balance_panel.add_berserker_cat_move_knobs.5", d.bonusMoveIfBlocked.displayName), d, nameof(BerserkerCatMoveData.bonusWeightIfBlocked), 0f, 100f, 1f);
            switch (d)
            {
                case BerserkerCatGuardData guard:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.6"), guard, nameof(BerserkerCatGuardData.holdTimeMin), 0f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.7"), guard, nameof(BerserkerCatGuardData.holdTimeMax), 0f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.8"), guard, nameof(BerserkerCatGuardData.glintLead), 0f, 1f, 0.01f);
                    break;
                case BerserkerCatSwordData sword:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.9"), sword, nameof(BerserkerCatSwordData.swingTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.10"), sword, nameof(BerserkerCatSwordData.reach), 0f, 8f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.11"), sword, nameof(BerserkerCatSwordData.arcAngle), 0f, 360f, 5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.12"), sword, nameof(BerserkerCatSwordData.lungeDistance), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.66"), sword, nameof(BerserkerCatSwordData.lungeDuration), 0.01f, 0.5f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), sword, nameof(BerserkerCatSwordData.reaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.109"), sword, nameof(BerserkerCatSwordData.lineWidth), 0f, 6f, 0.05f);
                    if (sword is BerserkerCatDragSlashData drag)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.110"), drag, nameof(BerserkerCatDragSlashData.runSpeed), 1f, 25f, 0.5f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.111"), drag, nameof(BerserkerCatDragSlashData.runTimeMax), 0f, 3f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.112"), drag, nameof(BerserkerCatDragSlashData.stopGap), 0f, 4f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.113"), drag, nameof(BerserkerCatDragSlashData.brakeTime), 0f, 1f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.114"), drag, nameof(BerserkerCatDragSlashData.brakeSlide), 0f, 3f, 0.05f);
                    }
                    if (sword is BerserkerCatThrustData thrust)
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.115"), thrust, nameof(BerserkerCatThrustData.lockTime), 0f, 1f, 0.01f);
                    if (sword is BerserkerCatHopChopData chop)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.116"), chop, nameof(BerserkerCatHopChopData.liftTime), 0f, 1f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.117"), chop, nameof(BerserkerCatHopChopData.hopHeight), 0f, 2f, 0.05f);
                    }
                    if (sword is BerserkerCatBlinkSlashData blink)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.118"), blink, nameof(BerserkerCatBlinkSlashData.vanishTime), 0f, 1f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.119"), blink, nameof(BerserkerCatBlinkSlashData.appearGap), 0f, 5f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.120"), blink, nameof(BerserkerCatBlinkSlashData.appearSpread), 0f, 90f, 5f);
                    }
                    if (sword is BerserkerCatSlashData slash)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.14"), slash, nameof(BerserkerCatSlashData.quickTelegraphTime), 0f, 1f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.15"), slash, nameof(BerserkerCatSlashData.dashDistance), 0f, 5f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.16"), slash, nameof(BerserkerCatSlashData.dashDuration), 0.01f, 0.5f, 0.01f);
                    }
                    if (sword is BerserkerCatUpswingData up)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.17"), up, nameof(BerserkerCatUpswingData.blockedHitStop), 0f, 0.5f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.18"), up, nameof(BerserkerCatUpswingData.launchHitStop), 0f, 0.5f, 0.01f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.19"), up, nameof(BerserkerCatUpswingData.slowMotionScale), 0.05f, 1f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.20"), up, nameof(BerserkerCatUpswingData.slowMotionTime), 0f, 1f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.105"), up, nameof(BerserkerCatUpswingData.launchHangTime), 0f, 2f, 0.05f);
                    }
                    if (sword is BerserkerCatHorizontalSlashData spin)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.21"), spin, nameof(BerserkerCatHorizontalSlashData.turns), 1f, 3f, 1f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.22"), spin, nameof(BerserkerCatHorizontalSlashData.extraTurnChance), 0f, 1f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.23"), spin, nameof(BerserkerCatHorizontalSlashData.extraTurns), 1f, 4f, 1f);
                    }
                    break;
                case BerserkerCatCrossWaveData cross:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.121"), cross, nameof(BerserkerCatCrossWaveData.swingTime), 0.01f, 0.5f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.122"), cross, nameof(BerserkerCatCrossWaveData.interval), 0.05f, 1.5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.123"), cross, nameof(BerserkerCatCrossWaveData.lockTime), 0f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.124"), cross, nameof(BerserkerCatCrossWaveData.startOffset), 0f, 4f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.125"), cross, nameof(BerserkerCatCrossWaveData.waveWidth), 0.1f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.126"), cross, nameof(BerserkerCatCrossWaveData.waveLength), 1f, 30f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.127"), cross, nameof(BerserkerCatCrossWaveData.waveTime), 0.05f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.128"), cross, nameof(BerserkerCatCrossWaveData.reaction), 0f, 6f, 1f);
                    break;
                // T40：跳斬、擲刃、取刀技（預兆在後面共通的「預兆」：跳斬 = 起跳＋停頓＋劈砍、拔刃斬 = 握柄停頓、瞬刃劍氣 = 消失＋停頓）
                case BerserkerCatJumpSlashData jump:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.24"), jump, nameof(BerserkerCatJumpSlashData.trackTime), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.25"), jump, nameof(BerserkerCatJumpSlashData.chainTrackTime), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.26"), jump, nameof(BerserkerCatJumpSlashData.riseTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.27"), jump, nameof(BerserkerCatJumpSlashData.chopTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.28"), jump, nameof(BerserkerCatJumpSlashData.hitTime), 0.01f, 0.5f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.29"), jump, nameof(BerserkerCatJumpSlashData.jumpHeight), 0f, 12f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.30"), jump, nameof(BerserkerCatJumpSlashData.areaRadius), 0f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.31"), jump, nameof(BerserkerCatJumpSlashData.landOffset), 0f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), jump, nameof(BerserkerCatJumpSlashData.reaction), 0f, 6f, 1f);
                    break;
                // 跳劈追擊（Dec 11）：起跳追上的時間在後面共通的「預兆」
                case BerserkerCatLaunchChaseData chase:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.106"), chase, nameof(BerserkerCatLaunchChaseData.topPause), 0f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.99"), chase, nameof(BerserkerCatLaunchChaseData.chopTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.107"), chase, nameof(BerserkerCatLaunchChaseData.chopHitDelay), 0f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.108"), chase, nameof(BerserkerCatLaunchChaseData.chopEndHeight), -3f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.100"), chase, nameof(BerserkerCatLaunchChaseData.fallTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.101"), chase, nameof(BerserkerCatLaunchChaseData.backOffset), 0f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.102"), chase, nameof(BerserkerCatLaunchChaseData.heightAbove), -2f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.103"), chase, nameof(BerserkerCatLaunchChaseData.arcHeight), 0f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.104"), chase, nameof(BerserkerCatLaunchChaseData.hitRadius), 0.1f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), chase, nameof(BerserkerCatLaunchChaseData.reaction), 0f, 7f, 1f);
                    break;
                case BerserkerCatSwordThrowData thrown:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.32"), thrown, nameof(BerserkerCatSwordThrowData.flightSpeed), 1f, 40f, 0.5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.33"), thrown, nameof(BerserkerCatSwordThrowData.maxRange), 0f, 16f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.34"), thrown, nameof(BerserkerCatSwordThrowData.deflectDistance), 0f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.35"), thrown, nameof(BerserkerCatSwordThrowData.hitRadius), 0.05f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), thrown, nameof(BerserkerCatSwordThrowData.reaction), 0f, 6f, 1f);
                    break;
                case BerserkerCatDrawSlashData draw:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.36"), draw, nameof(BerserkerCatDrawSlashData.dashSpeed), 1f, 30f, 0.5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.37"), draw, nameof(BerserkerCatDrawSlashData.swingTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.10"), draw, nameof(BerserkerCatDrawSlashData.areaRadius), 0f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.38"), draw, nameof(BerserkerCatDrawSlashData.reaction), 0f, 6f, 1f);
                    break;
                case BerserkerCatBladeWaveData wave:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.39"), wave, nameof(BerserkerCatBladeWaveData.vanishTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.40"), wave, nameof(BerserkerCatBladeWaveData.waveWidth), 0.1f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.41"), wave, nameof(BerserkerCatBladeWaveData.waveLength), 0.1f, 20f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.42"), wave, nameof(BerserkerCatBladeWaveData.waveTime), 0.01f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.43"), wave, nameof(BerserkerCatBladeWaveData.scarTime), 0f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), wave, nameof(BerserkerCatBladeWaveData.reaction), 0f, 6f, 1f);
                    break;
                // T41：空手招（共通的「預兆」= 貓爪第一下的蓄力、飛撲的伏低＋停頓）
                case BerserkerCatClawComboData claw:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.44"), claw, nameof(BerserkerCatClawComboData.swipeTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.45"), claw, nameof(BerserkerCatClawComboData.secondWindup), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.46"), claw, nameof(BerserkerCatClawComboData.pounceWindup), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.47"), claw, nameof(BerserkerCatClawComboData.pounceTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.48"), claw, nameof(BerserkerCatClawComboData.swipeReach), 0f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.49"), claw, nameof(BerserkerCatClawComboData.swipeArc), 0f, 360f, 5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.50"), claw, nameof(BerserkerCatClawComboData.pounceReach), 0f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.51"), claw, nameof(BerserkerCatClawComboData.pounceArc), 0f, 360f, 5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.52"), claw, nameof(BerserkerCatClawComboData.swipeLunge), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.53"), claw, nameof(BerserkerCatClawComboData.pounceLunge), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.66"), claw, nameof(BerserkerCatClawComboData.lungeDuration), 0.01f, 0.5f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.54"), claw, nameof(BerserkerCatClawComboData.swipeReaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.55"), claw, nameof(BerserkerCatClawComboData.pounceReaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.56"), claw, nameof(BerserkerCatClawComboData.followUpsIgnoreHitInvulnerability), 0f, 1f, 1f);
                    break;
                case BerserkerCatPounceData pounce:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.57"), pounce, nameof(BerserkerCatPounceData.wiggleTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.58"), pounce, nameof(BerserkerCatPounceData.leapTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.33"), pounce, nameof(BerserkerCatPounceData.pounceDistance), 0f, 12f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.59"), pounce, nameof(BerserkerCatPounceData.pathWidth), 0.1f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.60"), pounce, nameof(BerserkerCatPounceData.rakeCount), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.61"), pounce, nameof(BerserkerCatPounceData.rakeInterval), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.62"), pounce, nameof(BerserkerCatPounceData.rakeMultiplier), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.63"), pounce, nameof(BerserkerCatPounceData.kickDelay), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.64"), pounce, nameof(BerserkerCatPounceData.kickMultiplier), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.65"), pounce, nameof(BerserkerCatPounceData.kickReaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.66"), pounce, nameof(BerserkerCatPounceData.pinnedRecovery), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.67"), pounce, nameof(BerserkerCatPounceData.whiffSlideDistance), 0f, 5f, 0.05f);
                    break;
                // T43：第二階段新招（共通的「預兆」= 回旋擲刃的後仰＋停頓、狂嵐旋斬的蓄力＋停頓；冷卻在共通欄位）
                case BerserkerCatBoomerangData boom:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.68"), boom, nameof(BerserkerCatBoomerangData.leanTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.69"), boom, nameof(BerserkerCatBoomerangData.outTime), 0.05f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.70"), boom, nameof(BerserkerCatBoomerangData.returnTime), 0.05f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.33"), boom, nameof(BerserkerCatBoomerangData.maxRange), 0f, 16f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.71"), boom, nameof(BerserkerCatBoomerangData.reflectTime), 0.05f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.72"), boom, nameof(BerserkerCatBoomerangData.reflectArcHeight), 0f, 5f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.73"), boom, nameof(BerserkerCatBoomerangData.reflectDamage), 0f, 200f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.74"), boom, nameof(BerserkerCatBoomerangData.reflectStagger), 0f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.75"), boom, nameof(BerserkerCatBoomerangData.overshoot), 0f, 8f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.76"), boom, nameof(BerserkerCatBoomerangData.sideOffset), 0f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.77"), boom, nameof(BerserkerCatBoomerangData.returnCurve), 0f, 6f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.78"), boom, nameof(BerserkerCatBoomerangData.returnWarning), 0f, 1f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.35"), boom, nameof(BerserkerCatBoomerangData.hitRadius), 0.1f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.13"), boom, nameof(BerserkerCatBoomerangData.reaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.79"), boom, nameof(BerserkerCatBoomerangData.approachSpeed), 0f, 6f, 0.1f);
                    break;
                case BerserkerCatWhirlwindData whirl:
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.80"), whirl, nameof(BerserkerCatWhirlwindData.chargeTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.21"), whirl, nameof(BerserkerCatWhirlwindData.spinCount), 1f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.81"), whirl, nameof(BerserkerCatWhirlwindData.spinTime), 0.05f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.82"), whirl, nameof(BerserkerCatWhirlwindData.spinAdvance), 0f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.83"), whirl, nameof(BerserkerCatWhirlwindData.hitWindow), 0.01f, 0.5f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.84"), whirl, nameof(BerserkerCatWhirlwindData.spinRadius), 0f, 6f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.85"), whirl, nameof(BerserkerCatWhirlwindData.turnSpeed), 0f, 360f, 5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.86"), whirl, nameof(BerserkerCatWhirlwindData.spinReaction), 0f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.87"), whirl, nameof(BerserkerCatWhirlwindData.blockPushDistance), 0f, 4f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.88"), whirl, nameof(BerserkerCatWhirlwindData.finisherTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.89"), whirl, nameof(BerserkerCatWhirlwindData.finisherReach), 0f, 8f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.90"), whirl, nameof(BerserkerCatWhirlwindData.finisherArc), 0f, 360f, 5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.91"), whirl, nameof(BerserkerCatWhirlwindData.finisherMultiplier), 0f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.92"), whirl, nameof(BerserkerCatWhirlwindData.finisherImbalance), 0f, 60f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.93"), whirl, nameof(BerserkerCatWhirlwindData.finisherReaction), 0f, 6f, 1f);
                    break;
                case BerserkerCatMoonfallData moon:
                    AddMoonfallKnobs(m, moon);
                    break;
                case BerserkerCatRoarData roar:
                    if (roar.leapToCenter)
                    {
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.94"), roar, nameof(BerserkerCatRoarData.leapTime), 0.01f, 2f, 0.05f);
                        AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.95"), roar, nameof(BerserkerCatRoarData.leapHeight), 0f, 5f, 0.1f);
                    }
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.96"), roar, nameof(BerserkerCatRoarData.riseTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.97"), roar, nameof(BerserkerCatRoarData.roarTime), 0.01f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.58"), roar, nameof(BerserkerCatRoarData.pushHitTime), 0.01f, 1f, 0.01f);
                    AddKnob(m, GameText.Get("debug.balance_panel.add_berserker_cat_move_knobs.98"), roar, nameof(BerserkerCatRoarData.pushRadius), 0f, 8f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.59"), roar, nameof(BerserkerCatRoarData.reaction), 0f, 6f, 1f);
                    break;
            }
        }

        // 終結技墜月（T44）：觸發與流程、岩板、刀月、影子判定、月巡撲擊（升月 = 共通的「預兆」）
        void AddMoonfallKnobs(Section m, BerserkerCatMoonfallData d)
        {
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.0"), d, nameof(BerserkerCatMoonfallData.triggerHealthRatio), 0.01f, 0.99f, 0.01f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.1"), d, nameof(BerserkerCatMoonfallData.crackCount), 1f, 3f, 1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.2"), d, nameof(BerserkerCatMoonfallData.crackGap), 0f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.3"), d, nameof(BerserkerCatMoonfallData.moonGap), 0f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.4"), d, nameof(BerserkerCatMoonfallData.exhaustStunTime), 0f, 15f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.5"), d, nameof(BerserkerCatMoonfallData.slabHeight), 0.5f, 10f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.6"), d, nameof(BerserkerCatMoonfallData.slabWidth), 0.5f, 8f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.7"), d, nameof(BerserkerCatMoonfallData.slabThickness), 0.1f, 4f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.8"), d, nameof(BerserkerCatMoonfallData.slabEdgeMargin), 0f, 10f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.9"), d, nameof(BerserkerCatMoonfallData.slabSeparation), 0f, 15f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.10"), d, nameof(BerserkerCatMoonfallData.slabRiseDelay), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.11"), d, nameof(BerserkerCatMoonfallData.slabRiseTime), 0.01f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.12"), d, nameof(BerserkerCatMoonfallData.moonHeight), 6f, 40f, 0.5f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.13"), d, nameof(BerserkerCatMoonfallData.lightHeight), 6f, 40f, 0.5f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.14"), d, nameof(BerserkerCatMoonfallData.growDiameterRatio), 0.05f, 1f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.15"), d, nameof(BerserkerCatMoonfallData.growTime), 0.5f, 20f, 0.5f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.16"), d, nameof(BerserkerCatMoonfallData.maxGrowTime), 0.5f, 25f, 0.5f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.17"), d, nameof(BerserkerCatMoonfallData.reactionTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.18"), d, nameof(BerserkerCatMoonfallData.leapTime), 0.05f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.19"), d, nameof(BerserkerCatMoonfallData.poseTime), 0f, 1f, 0.01f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.20"), d, nameof(BerserkerCatMoonfallData.dropTime), 0.05f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.21"), d, nameof(BerserkerCatMoonfallData.dropDiameter), 0.1f, 5f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.22"), d, nameof(BerserkerCatMoonfallData.collapseTime), 0.01f, 1f, 0.01f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.23"), d, nameof(BerserkerCatMoonfallData.pointHoldTime), 0f, 1f, 0.01f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.24"), d, nameof(BerserkerCatMoonfallData.ringTime), 0.05f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.25"), d, nameof(BerserkerCatMoonfallData.blastHoldTime), 0f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.26"), d, nameof(BerserkerCatMoonfallData.chestHeight), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.27"), d, nameof(BerserkerCatMoonfallData.blastHeight), 0.1f, 4f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.28"), d, nameof(BerserkerCatMoonfallData.survivorEdgeMargin), 0f, 5f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.29"), d, nameof(BerserkerCatMoonfallData.survivorPushTime), 0.05f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.30"), d, nameof(BerserkerCatMoonfallData.exposureTime), 0f, 5f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.31"), d, nameof(BerserkerCatMoonfallData.lurkRadius), 0f, 15f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.32"), d, nameof(BerserkerCatMoonfallData.lurkSpeed), 0f, 10f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.33"), d, nameof(BerserkerCatMoonfallData.pounceWiggleTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.34"), d, nameof(BerserkerCatMoonfallData.pouncePauseTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.35"), d, nameof(BerserkerCatMoonfallData.pounceDistance), 0f, 15f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.36"), d, nameof(BerserkerCatMoonfallData.pounceReaction), 0f, 6f, 1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.37"), d, nameof(BerserkerCatMoonfallData.bonkDazeTime), 0f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.38"), d, nameof(BerserkerCatMoonfallData.pounceCooldown), 0f, 5f, 0.1f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.39"), d, nameof(BerserkerCatMoonfallData.gatherTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.40"), d, nameof(BerserkerCatMoonfallData.climbTime), 0.1f, 3f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.41"), d, nameof(BerserkerCatMoonfallData.silenceTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.42"), d, nameof(BerserkerCatMoonfallData.cutTime), 0f, 2f, 0.05f);
            AddKnob(m, GameText.Get("debug.balance_panel.add_moonfall_knobs.43"), d, nameof(BerserkerCatMoonfallData.slamTime), 0f, 2f, 0.05f);
        }

        // OIIA 貓連招那一批新招自己的欄位
        void AddOiiaCatMoveKnobs(Section m, BossMoveData d)
        {
            switch (d)
            {
                case TailSweepData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.138"), d, nameof(TailSweepData.reach), 1f, 8f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.139"), d, nameof(TailSweepData.angle), 30f, 360f, 5f);
                    break;
                case HeadButtData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.140"), d, nameof(HeadButtData.dashDistance), 0f, 10f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.141"), d, nameof(HeadButtData.dashTime), 0.05f, 1f, 0.01f);
                    break;
                case BackHopData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.142"), d, nameof(BackHopData.hopDistance), 0f, 10f, 0.1f);
                    break;
                case HairballData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.143"), d, nameof(HairballData.speed), 1f, 30f, 0.5f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.144"), d, nameof(HairballData.returnDamage), 0f, 100f, 1f);
                    break;
                case SpinClawData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.145"), d, nameof(SpinClawData.turnsMax), 1f, 6f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.146"), d, nameof(SpinClawData.beat), 0.2f, 2f, 0.02f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.138"), d, nameof(SpinClawData.radius), 1f, 6f, 0.1f);
                    break;
                case AfterimageData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.147"), d, nameof(AfterimageData.passDistance), 0f, 8f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.148"), d, nameof(AfterimageData.echoDelay), 0.2f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.149"), d, nameof(AfterimageData.echoDamage), 0f, 60f, 1f);
                    break;
                case GrandSpinData _:
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.150"), d, nameof(GrandSpinData.stareTime), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.151"), d, nameof(GrandSpinData.zoneRadius), 1f, 4f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.152"), d, nameof(GrandSpinData.zoneOrbit), 0f, 9f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.153"), d, nameof(GrandSpinData.zoneSpeedFirst), 0f, 5f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.154"), d, nameof(GrandSpinData.zoneSpeedLast), 0f, 5f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.155"), d, nameof(GrandSpinData.beatTime), 0.5f, 5f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.163"), d, nameof(GrandSpinData.breakTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.156"), d, nameof(GrandSpinData.reactionTime), 0f, 3f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.157"), d, nameof(GrandSpinData.maxBeatTime), 1f, 8f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.158"), d, nameof(GrandSpinData.beatDamage), 0f, 50f, 1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.159"), d, nameof(GrandSpinData.silenceTime), 0f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.160"), d, nameof(GrandSpinData.waveTime), 0.2f, 2f, 0.05f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.161"), d, nameof(GrandSpinData.waveWidth), 0.2f, 4f, 0.1f);
                    AddKnob(m, GameText.Get("debug.balance_panel.build_knobs.162"), d, nameof(GrandSpinData.landingStunTime), 0f, 10f, 0.1f);
                    break;
            }
        }

        void AddGuardianMoveKnobs(Section m, GuardianMoveData g)
        {
            void Optional(string text, string field, float value, float max, float step)
            {
                if (value > 0f) AddKnob(m, text, g, field, 0f, max, step);
            }
            AddKnob(m, GameText.Get("debug.balance_panel.add_guardian_move_knobs.0"), g, nameof(GuardianMoveData.hitWindow), 0f, 1f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.1"), nameof(GuardianMoveData.interval), g.interval, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.2"), nameof(GuardianMoveData.warning), g.warning, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.3"), nameof(GuardianMoveData.radius), g.radius, 20f, 0.1f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.4"), nameof(GuardianMoveData.innerRadius), g.innerRadius, 20f, 0.1f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.5"), nameof(GuardianMoveData.angle), g.angle, 360f, 5f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.6"), nameof(GuardianMoveData.reach), g.reach, 30f, 0.5f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.7"), nameof(GuardianMoveData.width), g.width, 10f, 0.1f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.8"), nameof(GuardianMoveData.speed), g.speed, 40f, 0.5f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.9"), nameof(GuardianMoveData.outerWarning), g.outerWarning, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.10"), nameof(GuardianMoveData.innerWarning), g.innerWarning, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.11"), nameof(GuardianMoveData.crossWarning), g.crossWarning, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.12"), nameof(GuardianMoveData.finalWarning), g.finalWarning, 3f, 0.05f);
            Optional(GameText.Get("debug.balance_panel.add_guardian_move_knobs.13"), nameof(GuardianMoveData.safeRadius), g.safeRadius, 5f, 0.1f);
        }

        // 序章：守衛流程（Boss 頁）、小樹精與菊花（教學頁）
        void BuildPrologueKnobs()
        {
            var battleData = FindClone<GuardianBattleData>();
            if (battleData != null)
            {
                var s = new Section { title = GameText.Get("debug.balance_panel.build_prologue_knobs.0") };
                sections[1].Add(s);
                AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.1"), battleData, nameof(GuardianBattleData.phaseDuration), 10f, 180f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.2"), battleData, nameof(GuardianBattleData.guidanceAt), 0f, 180f, 1f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.3"), battleData, nameof(GuardianBattleData.healthFloorRatio), 0f, 1f, 0.05f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.4"), battleData, nameof(GuardianBattleData.guidanceRadius), 0f, 20f, 0.5f);
                AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.5"), battleData, nameof(GuardianBattleData.selfCostRatio), 0f, 0.5f, 0.01f);
            }
            var clones = new List<ScriptableObject>(originalOf.Keys);
            foreach (var clone in clones)
            {
                if (clone is TrainingSaplingData sapling)
                {
                    var s = new Section { title = GameText.Format("debug.balance_panel.build_prologue_knobs.6", sapling.name), foldable = true };
                    sections[5].Add(s);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.0"), sapling, nameof(TrainingSaplingData.maxHealth), 1f, 200f, 1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.63"), sapling, nameof(TrainingSaplingData.damage), 0f, 100f, 1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.7"), sapling, nameof(TrainingSaplingData.attackPeriod), 0.2f, 10f, 0.1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_knobs.69"), sapling, nameof(TrainingSaplingData.telegraphTime), 0f, 3f, 0.05f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.8"), sapling, nameof(TrainingSaplingData.telegraphTrackTime), 0f, 3f, 0.05f);
                    AddKnob(s, GameText.Get("debug.balance_panel.add_guardian_move_knobs.0"), sapling, nameof(TrainingSaplingData.activeTime), 0f, 1f, 0.05f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.9"), sapling, nameof(TrainingSaplingData.reach), 0f, 10f, 0.1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.10"), sapling, nameof(TrainingSaplingData.width), 0f, 10f, 0.1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.11"), sapling, nameof(TrainingSaplingData.staggerMax), 1f, 300f, 5f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.12"), sapling, nameof(TrainingSaplingData.lifetime), 0f, 60f, 1f);
                }
                else if (clone is DaisyMentorData mentor)
                {
                    var s = new Section { title = GameText.Get("debug.balance_panel.build_prologue_knobs.13") };
                    sections[5].Add(s);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.14"), mentor, nameof(DaisyMentorData.whipDamage), 0f, 100f, 1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.15"), mentor, nameof(DaisyMentorData.pushDistance), 0f, 5f, 0.1f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.16"), mentor, nameof(DaisyMentorData.whipTime), 0f, 3f, 0.05f);
                    AddKnob(s, GameText.Get("debug.balance_panel.build_prologue_knobs.17"), mentor, nameof(DaisyMentorData.slapTime), 0f, 3f, 0.05f);
                }
            }
        }

        // 血量上限改了：門檻照資產的比例縮放（UI 的 50%／20% 刻度才對得上），目前血量維持同樣比例
        void HandleMaxHealthChanged(float oldMax, float newMax)
        {
            float scale = maxHealthKnob.Original > 0f ? newMax / maxHealthKnob.Original : 1f;
            foreach (var k in thresholdKnobs) k.field.SetValue(k.clone, Mathf.Round(k.Original * scale));
            if (bossHealth != null && oldMax > 0f) bossHealth.DebugSetHealth(Mathf.Round(bossHealth.Current / oldMax * newMax));
        }

        int CountChanged()
        {
            int n = 0;
            foreach (var k in allKnobs)
            {
                if (k.Changed) n++;
            }
            return n;
        }

        void ResetAll()
        {
            foreach (var k in allKnobs)
            {
                if (!k.readOnly) k.Set(k.Original); // 血量上限會帶著門檻一起還原
            }
            foreach (var k in thresholdKnobs) k.field.SetValue(k.clone, k.Original);
            Notify(GameText.Get("debug.balance_panel.reset_all.0"));
        }

        string ChangesText()
        {
            sb.Clear();
            foreach (var k in allKnobs)
            {
                if (k.Changed) sb.AppendLine(GameText.Format("debug.balance_panel.changes_text.0", k.original.name, k.field.Name, k.label, Format(k.Original, k.step), Format(k.Value, k.step)));
            }
            return sb.ToString();
        }

#if UNITY_EDITOR
        void SaveToAssets()
        {
            var changes = ChangesText();
            var dirty = new HashSet<ScriptableObject>();
            foreach (var k in allKnobs)
            {
                if (!k.Changed) continue;
                var so = new SerializedObject(k.original);
                var prop = so.FindProperty(k.field.Name);
                if (prop == null) continue;
                if (k.IsBool) prop.boolValue = k.Value >= 0.5f;
                else if (k.IsInt) prop.intValue = Mathf.RoundToInt(k.Value);
                else prop.floatValue = k.Value;
                so.ApplyModifiedPropertiesWithoutUndo();
                dirty.Add(k.original);
            }
            foreach (var asset in dirty)
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            Debug.Log($"[Balance] 已存回 {dirty.Count} 個 .asset：\n{changes}");
            Notify(GameText.Format("debug.balance_panel.save_to_assets.0", dirty.Count));
        }
#endif

        // ---------- 開關、暫停 ----------

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f12Key.wasPressedThisFrame) SetOpen(!panelVisible);
        }

        // HitStop 結束時會把 timeScale 還原；放在 LateUpdate 才壓得住，下一幀的 deltaTime 才是 0
        void LateUpdate()
        {
            if (paused) Time.timeScale = 0f;
        }

        void SetOpen(bool open)
        {
            panelVisible = open;
#if UNITY_EDITOR
            confirmSave = false;
#endif
            if (open && !opened)
            {
                opened = true;
                if (inputLock != null)
                {
                    // 序章：其他流程也經同一個仲裁上鎖，這裡用自己的 owner，關掉時只放開自己的
                    inputLock.SetInputLocked(this, true);
                    inputLock.SetCursorReleased(this, true);
                    SetPaused(pauseWhileOpen);
                    return;
                }
                if (player != null)
                {
                    savedPlayerLock = player.InputLocked;
                    player.SetInputLocked(true);
                }
                if (cameraController != null)
                {
                    savedCameraLock = cameraController.InputLocked;
                    savedCursorReleased = cameraController.CursorReleased;
                    cameraController.SetInputLocked(true);
                    cameraController.SetCursorReleased(true);
                }
                SetPaused(pauseWhileOpen);
            }
            else if (!open && opened)
            {
                opened = false;
                SetPaused(false);
                if (inputLock != null)
                {
                    inputLock.SetInputLocked(this, false);
                    inputLock.SetCursorReleased(this, false);
                    return;
                }
                // 開場、轉階段演出或勝敗畫面期間維持鎖定，交給原本的流程解除
                bool fighting = Target == null || IsFighting(Target.DebugState);
                if (player != null && !savedPlayerLock && fighting) player.SetInputLocked(false);
                if (cameraController != null)
                {
                    if (!savedCameraLock && fighting) cameraController.SetInputLocked(false);
                    if (!savedCursorReleased && (Target == null || !Target.DebugIsOver)) cameraController.SetCursorReleased(false);
                }
            }
        }

        void SetPaused(bool on)
        {
            if (paused == on) return;
            paused = on;
            Time.timeScale = on ? 0f : 1f; // 勝利的慢動作由 BattleManager 下一幀自己再設
        }

        static bool IsFighting(BattleState s) =>
            s == BattleState.Phase1 || s == BattleState.Phase2 || s == BattleState.Ultimate || s == BattleState.Berserk;

        void OnDisable()
        {
            if (opened) SetOpen(false);
            Unsubscribe();
            if (run != null && !run.finished)
            {
                CloseSegment();
                run.result = GameText.Get("debug.balance_panel.on_disable.0");
                run.finished = true;
            }
        }

        void Notify(string text)
        {
            toast = text;
            toastUntil = Time.realtimeSinceStartup + 2.5f;
        }

        // ---------- 計時與統計 ----------

        void OnEnable()
        {
            if (Target != null) Target.OnDebugStateChanged += HandleBattleState;
            if (bossHealth != null) bossHealth.OnDamaged += HandleBossDamaged;
            if (stagger != null)
            {
                stagger.OnStunned += HandleStunned;
                stagger.OnStunEnded += HandleStunEnded;
            }
            SubscribePlayer();
            subscribed = true;
        }

        void SubscribePlayer()
        {
            if (playerHealth != null)
            {
                playerHealth.OnParry += HandleParry;
                playerHealth.OnDamageTaken += HandlePlayerDamaged;
                playerHealth.OnBonesChanged += HandleBonesChanged;
            }
            if (playerAttack != null) playerAttack.OnAttackStarted += HandleAttackStarted;
        }

        void UnsubscribePlayer()
        {
            if (playerHealth != null)
            {
                playerHealth.OnParry -= HandleParry;
                playerHealth.OnDamageTaken -= HandlePlayerDamaged;
                playerHealth.OnBonesChanged -= HandleBonesChanged;
            }
            if (playerAttack != null) playerAttack.OnAttackStarted -= HandleAttackStarted;
        }

        void Unsubscribe()
        {
            if (Target != null) Target.OnDebugStateChanged -= HandleBattleState;
            if (bossHealth != null) bossHealth.OnDamaged -= HandleBossDamaged;
            if (stagger != null)
            {
                stagger.OnStunned -= HandleStunned;
                stagger.OnStunEnded -= HandleStunEnded;
            }
            UnsubscribePlayer();
            subscribed = false;
        }

        void HandleBattleState(BattleState next)
        {
            if (run != null && !run.finished && segmentState == BattleState.Ultimate && (next == BattleState.Transition || next == BattleState.Phase2)) run.survivedUltimate = true;
            CloseSegment();
            segmentState = next;
            segmentStart = Time.time;

            if ((next == BattleState.Phase1 || next == BattleState.Phase2) && run == null)
            {
                run = new RunRecord
                {
                    attempt = Target != null ? Target.DebugAttempt : 0,
                    difficulty = Target != null ? Target.DebugDifficulty : Difficulty.Hard,
                    ultimateBeforeTransition = Target != null && Target.DebugUltimateBeforeTransition,
                    ultimateName = Target != null ? Target.DebugUltimateName : GameText.Get("debug.balance_panel.handle_battle_state.0"),
                    hasBerserk = Target == null || Target.DebugHasBerserk,
                    targetTime = Target != null ? Target.DebugTargetTime : null,
                    startedAtPhase2 = next == BattleState.Phase2,
                };
                runs.Add(run);
                ResetStunCount();
            }
            if ((next == BattleState.Victory || next == BattleState.Defeat) && run != null && !run.finished)
            {
                run.result = next == BattleState.Victory ? GameText.Get("debug.balance_panel.handle_battle_state.1") : GameText.Get("debug.balance_panel.handle_battle_state.2");
                run.finished = true;
                run.tunedCount = CountChanged();
                Debug.Log($"[Balance] {RunLine(run)}");
            }
        }

        // 把目前這段的時間記進這場的紀錄
        void CloseSegment()
        {
            if (run == null || run.finished) return;
            float dt = Time.time - segmentStart;
            segmentStart = Time.time;
            switch (segmentState)
            {
                case BattleState.Phase1: run.phase1 += dt; break;
                case BattleState.Transition: run.transition += dt; break;
                case BattleState.Phase2: run.phase2 += dt; break;
                case BattleState.Ultimate: run.ultimate += dt; break;
                case BattleState.Berserk: run.berserk += dt; break;
            }
        }

        void HandleBossDamaged(BossDamageReport r)
        {
            if (run == null || run.finished || r.result != DamageResult.Hit) return;
            if (segmentState == BattleState.Phase1) run.damagePhase1 += r.healthLost;
            else run.damagePhase2 += r.healthLost;
            if (r.info.isExecution) run.executions++;
            else if (lastAttackHeavy) stunHeavies++;
            else stunLights++;
        }

        void HandleAttackStarted(int comboIndex, bool heavy) => lastAttackHeavy = heavy;

        void HandleParry(DamageInfo info, float imbalance)
        {
            if (run == null || run.finished) return;
            run.parries++;
            stunParries++;
        }

        void HandlePlayerDamaged(PlayerDamageReport r)
        {
            if (run == null || run.finished) return;
            run.damageTaken += r.healthLost;
            if (r.result == DamageResult.Hit) run.hitsTaken++;
        }

        void HandleBonesChanged(int left, int max)
        {
            // 骨頭會累積增加，用前後差算：少了是啃掉，多了是湊滿
            if (lastBonesLeft >= 0 && run != null && !run.finished)
            {
                if (left < lastBonesLeft) run.bonesUsed += lastBonesLeft - left;
                else run.bonesEarned += left - lastBonesLeft;
            }
            lastBonesLeft = left;
        }

        void HandleStunned(float duration)
        {
            if (run == null || run.finished) return;
            run.stuns++;
            Debug.Log($"[Balance] 頭暈 #{run.stuns}：這次靠盾反 {stunParries} 次、輕攻擊 {stunLights} 下、重攻擊 {stunHeavies} 下，" +
                      GameText.Format("debug.balance_panel.handle_stunned.0", Time.time - stunCountStart));
        }

        void HandleStunEnded(StunEndReason reason) => ResetStunCount();

        void ResetStunCount()
        {
            stunParries = stunLights = stunHeavies = 0;
            stunCountStart = Time.time;
        }

        float LiveSegment(BattleState s) =>
            run != null && !run.finished && segmentState == s ? Time.time - segmentStart : 0f;

        static string Clock(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            return $"{m}:{seconds - m * 60f:00.0}";
        }

        static string Dps(float damage, float time) => time > 0f ? $"{damage / time:0.0}" : "—";

        static string RunLine(RunRecord r) => r.ultimateBeforeTransition ? PrologueRunLine(r) :
            GameText.Format("debug.balance_panel.run_line.3", r.attempt, (r.difficulty == Difficulty.Easy ? GameText.Get("debug.balance_panel.run_line.0") : GameText.Get("debug.balance_panel.run_line.1")), (r.startedAtPhase2 ? GameText.Get("debug.balance_panel.run_line.2") : ""), r.result, Clock(r.Total)) +
            GameText.Format("debug.balance_panel.run_line.4", Clock(r.phase1), Dps(r.damagePhase1, r.phase1)) +
            GameText.Format("debug.balance_panel.run_line.5", Clock(r.transition), Clock(r.Phase2Total), Dps(r.damagePhase2, r.Phase2Total)) +
            GameText.Format("debug.balance_panel.run_line.7", r.ultimateName, Clock(r.ultimate), (r.hasBerserk ? GameText.Format("debug.balance_panel.run_line.6", Clock(r.berserk)) : ""), r.parries, r.stuns, r.executions) +
            GameText.Format("debug.balance_panel.run_line.8", r.hitsTaken, r.damageTaken, r.bonesUsed, r.bonesEarned, r.tunedCount);

        // 序章：一階段 → 萬根齊發（活過沒有）→ 轉階段 → 二階段
        static string PrologueRunLine(RunRecord r) =>
            GameText.Format("debug.balance_panel.prologue_run_line.0", r.result, Clock(r.Total), Clock(r.phase1), Dps(r.damagePhase1, r.phase1)) +
            GameText.Format("debug.balance_panel.prologue_run_line.3", r.ultimateName, Clock(r.ultimate), (r.survivedUltimate ? GameText.Get("debug.balance_panel.prologue_run_line.1") : GameText.Get("debug.balance_panel.prologue_run_line.2")), Clock(r.transition)) +
            GameText.Format("debug.balance_panel.prologue_run_line.4", Clock(r.Phase2Total), Dps(r.damagePhase2, r.Phase2Total), r.parries, r.stuns, r.executions) +
            GameText.Format("debug.balance_panel.run_line.8", r.hitsTaken, r.damageTaken, r.bonesUsed, r.bonesEarned, r.tunedCount);

        // ---------- 畫面 ----------

        void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
                row = new GUIStyle(label) { alignment = TextAnchor.MiddleLeft, fixedHeight = RowHeight, margin = new RectOffset(4, 4, 0, 0) };
                small = new GUIStyle(label) { fontSize = 12, wordWrap = true };
                header = new GUIStyle(label) { fontSize = 15, fontStyle = FontStyle.Bold };
                box = new GUIStyle(GUI.skin.box) { fontSize = 14, richText = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4) };
                box.normal.textColor = Color.white;
            }
            GUI.depth = -100; // 蓋在其他 Debug 面板上面

            if (!panelVisible)
            {
                if (showTimer && run != null) DrawTimerStrip();
                return;
            }

            var rect = new Rect(10f, 10f, Mathf.Min(panelWidth, Screen.width - 20f), Screen.height - 20f);
            var oldColor = GUI.color;
            GUI.color = PanelBackground; // 不透明底色，蓋住後面的 Debug 面板與 HUD
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUILayout.BeginArea(new Rect(rect.x + 8f, rect.y + 6f, rect.width - 16f, rect.height - 12f));

            GUILayout.Label(GameText.Format("debug.balance_panel.on_gui.2", (paused ? GameText.Get("debug.balance_panel.on_gui.0") : GameText.Get("debug.balance_panel.on_gui.1")), CountChanged()), header);
            tab = GUILayout.Toolbar(tab, sections[5].Count > 0 ? TabsWithTutorial : Tabs);
            scroll = GUILayout.BeginScrollView(scroll);
            if (tab == 0) DrawTimerTab();
            else
            {
                if (tab == 1) DrawHealthRow();
                if (tab == 4) DrawLoadoutRow();
                foreach (var s in sections[tab]) DrawSection(s);
            }
            GUILayout.EndScrollView();
            DrawFooter();
            GUILayout.EndArea();
        }

        void DrawTimerStrip()
        {
            string current;
            if (run.ultimateBeforeTransition)
            {
                current = segmentState == BattleState.Phase1 ? GameText.Format("debug.balance_panel.draw_timer_strip.0", Clock(run.phase1 + LiveSegment(BattleState.Phase1)))
                    : segmentState == BattleState.Ultimate ? $"{run.ultimateName} {Clock(run.ultimate + LiveSegment(BattleState.Ultimate))}"
                    : GameText.Format("debug.balance_panel.draw_timer_strip.1", Clock(run.Phase2Total + LiveSegment(BattleState.Phase2)));
            }
            else current = segmentState == BattleState.Phase1 ? GameText.Format("debug.balance_panel.draw_timer_strip.2", Clock(run.phase1 + LiveSegment(BattleState.Phase1)))
                : GameText.Format("debug.balance_panel.draw_timer_strip.3", Clock(run.Phase2Total + LiveSegment(BattleState.Phase2) + LiveSegment(BattleState.Ultimate) + LiveSegment(BattleState.Berserk)));
            string text = GameText.Format("debug.balance_panel.draw_timer_strip.4", current, Clock(LiveTotal())) + (run.finished ? GameText.Format("debug.balance_panel.draw_timer_strip.5", run.result) : "");
            var size = box.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 12f, Screen.height - size.y - 12f, size.x, size.y), text, box);
        }

        float LiveTotal() =>
            run.Total + LiveSegment(BattleState.Phase1) + LiveSegment(BattleState.Transition) + LiveSegment(BattleState.Phase2) +
            LiveSegment(BattleState.Ultimate) + LiveSegment(BattleState.Berserk);

        void DrawTimerTab()
        {
            if (run == null)
            {
                GUILayout.Label(GameText.Get("debug.balance_panel.draw_timer_tab.0"), label);
            }
            else if (run.ultimateBeforeTransition)
            {
                float p1 = run.phase1 + LiveSegment(BattleState.Phase1);
                float ul = run.ultimate + LiveSegment(BattleState.Ultimate);
                float tr = run.transition + LiveSegment(BattleState.Transition);
                float p2 = run.phase2 + LiveSegment(BattleState.Phase2);
                GUILayout.Label($"<b>{run.result}</b>", header);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.1", Clock(p1), run.damagePhase1, Dps(run.damagePhase1, p1)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.2", run.ultimateName, Clock(ul), (run.survivedUltimate ? GameText.Get("debug.balance_panel.prologue_run_line.1") : segmentState == BattleState.Ultimate ? GameText.Get("debug.balance_panel.run_record.0") : GameText.Get("debug.balance_panel.prologue_run_line.2"))), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.3", Clock(tr)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.4", Clock(p2), run.damagePhase2, Dps(run.damagePhase2, p2)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.5", Clock(p1 + ul + tr + p2)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.6", run.parries, run.stuns, run.executions, run.hitsTaken, run.damageTaken, run.bonesUsed, run.bonesEarned), label);
                string max = stagger != null ? $" / {stagger.Max:0}" : "";
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.7", stunParries, stunLights, stunHeavies, (stagger != null ? stagger.Current : 0f), max), label);
            }
            else
            {
                float p1 = run.phase1 + LiveSegment(BattleState.Phase1);
                float tr = run.transition + LiveSegment(BattleState.Transition);
                float p2 = run.phase2 + LiveSegment(BattleState.Phase2);
                float ul = run.ultimate + LiveSegment(BattleState.Ultimate);
                float be = run.berserk + LiveSegment(BattleState.Berserk);
                string target = string.IsNullOrEmpty(run.targetTime) ? "" : GameText.Format("debug.balance_panel.draw_timer_tab.8", run.targetTime);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.10", run.attempt, run.result, target, (run.startedAtPhase2 ? GameText.Get("debug.balance_panel.draw_timer_tab.9") : "")), header);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.11", Clock(p1), run.damagePhase1, Dps(run.damagePhase1, p1)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.3", Clock(tr)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.12", Clock(p2 + ul + be), run.damagePhase2, Dps(run.damagePhase2, p2 + ul + be)), label);
                GUILayout.Label(run.hasBerserk ? GameText.Format("debug.balance_panel.draw_timer_tab.13", Clock(p2), run.ultimateName, Clock(ul), Clock(be)) : GameText.Format("debug.balance_panel.draw_timer_tab.14", run.ultimateName, Clock(ul)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.5", Clock(p1 + tr + p2 + ul + be)), label);
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.6", run.parries, run.stuns, run.executions, run.hitsTaken, run.damageTaken, run.bonesUsed, run.bonesEarned), label);
                string max = stagger != null ? $" / {stagger.Max:0}" : "";
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_tab.7", stunParries, stunLights, stunHeavies, (stagger != null ? stagger.Current : 0f), max), label);
            }

            GUILayout.Space(8f);
            GUILayout.Label(GameText.Get("debug.balance_panel.draw_timer_tab.15"), label);
            if (runs.Count == 0) GUILayout.Label(GameText.Get("debug.balance_panel.draw_timer_tab.16"), label);
            for (int i = runs.Count - 1; i >= 0; i--) GUILayout.Label(RunLine(runs[i]), small);
        }

        void DrawHealthRow()
        {
            if (bossHealth == null) return;
            GUILayout.Label(GameText.Format("debug.balance_panel.draw_health_row.0", bossHealth.Current, bossHealth.Max), label);
            if (pendingHealth < 0f || pendingHealth > bossHealth.Max) pendingHealth = bossHealth.Current;
            GUILayout.BeginHorizontal();
            pendingHealth = Mathf.Round(GUILayout.HorizontalSlider(pendingHealth, 0f, bossHealth.Max, GUILayout.Width(260f)) / 10f) * 10f;
            GUILayout.Label($"{pendingHealth:0}", label, GUILayout.Width(60f));
            if (GUILayout.Button(GameText.Get("debug.balance_panel.draw_health_row.1"), GUILayout.Width(60f)))
            {
                bossHealth.DebugSetHealth(pendingHealth);
                Notify(GameText.Format("debug.balance_panel.draw_health_row.2", pendingHealth));
            }
            if (GUILayout.Button(GameText.Get("debug.balance_panel.draw_health_row.3"), GUILayout.Width(70f))) pendingHealth = bossHealth.Current;
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
        }

        // 玩家頁上方：測試修正開關，以及有修正時的提醒（欄位是基礎值、「實際」是套用後的值）
        void DrawLoadoutRow()
        {
            if (spawner == null) return;
            if (testModifiers != null)
            {
                bool on = GUILayout.Toggle(testModifiersOn, GameText.Format("debug.balance_panel.draw_loadout_row.0", testModifiers.label));
                if (on != testModifiersOn)
                {
                    testModifiersOn = on;
                    ApplyTestModifiers(true);
                    Notify(on ? GameText.Get("debug.balance_panel.draw_loadout_row.1") : GameText.Get("debug.balance_panel.draw_loadout_row.2"));
                }
            }
            var loadout = spawner.Loadout;
            int modifiers = loadout.ModifierCount, effects = loadout.EffectCount;
            if (modifiers + effects > 0)
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_loadout_row.3", modifiers, effects) +
                                GameText.Get("debug.balance_panel.draw_loadout_row.4"), small);
            GUILayout.Space(4f);
        }

        void DrawSection(Section s)
        {
            if (s.foldable)
            {
                int changed = 0;
                foreach (var k in s.knobs)
                {
                    if (k.Changed) changed++;
                }
                string mark = changed > 0 ? GameText.Format("debug.balance_panel.draw_section.0", changed) : "";
                string summary = s.knobs.Count > 0 ? GameText.Format("debug.balance_panel.draw_section.1", Summary(s)) : "";
                if (GUILayout.Button($"{(s.expanded ? "▼" : "▶")} {s.title}{summary}{mark}", label)) s.expanded = !s.expanded;
                if (!s.expanded) return;
            }
            else
            {
                GUILayout.Space(4f);
                GUILayout.Label($"<b>{s.title}</b>", header);
            }
            foreach (var k in s.knobs) DrawKnob(k);
        }

        string Summary(Section s)
        {
            sb.Clear();
            foreach (var k in s.knobs)
            {
                if (k.field.Name == nameof(BossMoveData.damage) || k.field.Name == nameof(BossMoveData.cooldown))
                    sb.Append($"{k.label} {Format(k.Value, k.step)}  ");
            }
            return sb.ToString();
        }

        void DrawKnob(Knob k)
        {
            float v = k.Value;
            bool changed = k.Changed;
            string name = changed ? $"<color=#ffd84d>{k.label}</color>" : k.label;
            string original = changed ? GameText.Format("debug.balance_panel.draw_knob.0", Format(k.Original, k.step)) : "";
            if (k.actual != null)
            {
                float actual = k.actual();
                if (!float.IsNaN(actual) && !Mathf.Approximately(actual, v)) original += GameText.Format("debug.balance_panel.draw_knob.1", Format(actual, k.step));
            }

            GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
            GUILayout.Label(GameText.Format("debug.balance_panel.draw_timer_strip.5", name), row, GUILayout.Width(190f));
            if (k.readOnly)
            {
                GUILayout.Label(GameText.Format("debug.balance_panel.draw_knob.2", Format(v, k.step), original), row);
                GUILayout.EndHorizontal();
                return;
            }
            GUILayout.BeginVertical(GUILayout.Width(190f));
            GUILayout.Space(RowHeight * 0.5f - 5f); // 滑桿畫在區塊頂端，往下推到和文字同一條線
            float next = GUILayout.HorizontalSlider(v, k.min, k.max, GUILayout.Width(190f));
            GUILayout.EndVertical();
            if (GUILayout.Button("−", GUILayout.Width(24f), GUILayout.Height(RowHeight - 2f))) next = v - k.step;
            if (GUILayout.Button("+", GUILayout.Width(24f), GUILayout.Height(RowHeight - 2f))) next = v + k.step;
            GUILayout.Label(Format(v, k.step), row, GUILayout.Width(56f));
            GUILayout.Label(original, row);
            GUILayout.EndHorizontal();

            next = Mathf.Clamp(Mathf.Round(next / k.step) * k.step, k.min, k.max);
            if (!Mathf.Approximately(next, v)) k.Set(next);
        }

        static string Format(float value, float step) =>
            step >= 1f ? value.ToString("0") : step >= 0.1f ? value.ToString("0.0") : value.ToString("0.00");

        void DrawFooter()
        {
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            bool pause = GUILayout.Toggle(pauseWhileOpen, GameText.Get("debug.balance_panel.draw_footer.0"));
            if (pause != pauseWhileOpen)
            {
                pauseWhileOpen = pause;
                SetPaused(pause);
            }
            showTimer = GUILayout.Toggle(showTimer, GameText.Get("debug.balance_panel.draw_footer.1"));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(GameText.Get("debug.balance_panel.draw_footer.2"))) ResetAll();
            if (GUILayout.Button(GameText.Get("debug.balance_panel.draw_footer.3")))
            {
                var text = new StringBuilder();
                text.AppendLine(GameText.Get("debug.balance_panel.draw_footer.4"));
                text.Append(CountChanged() > 0 ? ChangesText() : GameText.Get("debug.balance_panel.draw_footer.5"));
                text.AppendLine(GameText.Get("debug.balance_panel.draw_footer.6"));
                foreach (var r in runs) text.AppendLine(RunLine(r));
                GUIUtility.systemCopyBuffer = text.ToString();
                Notify(GameText.Get("debug.balance_panel.draw_footer.7"));
            }
#if UNITY_EDITOR
            int count = CountChanged();
            GUI.enabled = count > 0;
            if (GUILayout.Button(confirmSave ? GameText.Format("debug.balance_panel.draw_footer.8", count) : GameText.Get("debug.balance_panel.draw_footer.9"), new GUIStyle(GUI.skin.button) { richText = true }))
            {
                if (confirmSave)
                {
                    SaveToAssets();
                    confirmSave = false;
                }
                else confirmSave = true;
            }
            GUI.enabled = true;
#endif
            GUILayout.EndHorizontal();

            if (toast != null && Time.realtimeSinceStartup < toastUntil) GUILayout.Label($"<color=#7dff7d>{toast}</color>", label);
        }
    }
}
#endif
