using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的失衡規則（T42，`docs/boss-berserker-cat.md`「失衡與暈眩」、已確認事項）：掛在 Boss 根物件，BossStagger 用 GetComponent 拿到後改問這裡。
    /// 招式被格擋：加招式的 blockImbalance × blockImbalanceMultiplier（1.1.1 起 0.3）；被盾反：blockImbalance × parryImbalanceMultiplier（不乘格擋倍率）；破防、直接命中、閃過：0（不可格擋招的 blockImbalance 本來就是 0）。
    /// 玩家打中狂戰貓：試玩回饋 1 起先加玩家攻擊自帶的 DamageInfo.imbalance（跟 OIIA 貓、大樹守衛相同），懲罰窗口內再加輕攻擊 +punishLightImbalance、重擊 +punishHeavyImbalance；
    /// 盾反的 counterImbalance 不用（盾反照招式的 blockImbalance × parryImbalanceMultiplier）。
    /// 懲罰窗口：選擇器的收刀、拔刀（BerserkerCatMoveSelector.InPunishWindow），或目前招式自己宣告的後搖（BossMove.InPunishWindow）。
    /// 刀不在手上（場上的刀 OnField：擲刃的刀插地後到取刀技握柄前）時，所有累積 × unarmedImbalanceMultiplier；擲刃本身被格擋不乘。
    /// 數值在 BerserkerCatData「失衡」；衰減、上限、頭暈時間照 BossStats／BossPhaseData，頭暈的處理照 BossStagger。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatImbalanceRule : MonoBehaviour, IBossImbalanceRule
    {
        [Tooltip("狂戰貓的整體數值（失衡的加值與倍率）")]
        [SerializeField] BerserkerCatData data;
        [Tooltip("架式選招（收刀、拔刀的懲罰窗口）")]
        [SerializeField] BerserkerCatMoveSelector selector;
        [Tooltip("擲刃丟到場上的刀（刀不在手上時 × 1.2）")]
        [SerializeField] BerserkerCatFieldSword fieldSword;

        /// <summary>現在是懲罰窗口（Debug 面板）。</summary>
        public bool InPunishWindow
        {
            get
            {
                if (selector != null && selector.InPunishWindow) return true;
                var move = boss != null ? boss.CurrentMove : null;
                return move != null && move.InPunishWindow;
            }
        }

        /// <summary>刀不在手上（Debug 面板）。</summary>
        public bool Unarmed => fieldSword != null && fieldSword.AwayFromHand;

        /// <summary>上一次累積的說明（Debug 面板）：來源與加了多少（乘難度之前）。</summary>
        public string LastGain { get; private set; } = "—";

        BossController boss;

        void Awake()
        {
            boss = GetComponent<BossController>();
            if (data == null) Debug.LogError("[狂戰貓] 失衡規則沒有接 BerserkerCatData，失衡值不會累積。", this);
        }

        public float FromBossHurt(in BossDamageReport report)
        {
            if (data == null) return 0f;
            bool heavy = report.info.heavy;
            // 試玩回饋 1（使用者決定）：玩家攻擊本身的失衡值（PlayerStats 的 AttackSpec.imbalance，跟 OIIA 貓、大樹守衛一樣）隨時都加；
            // 懲罰窗口內再加企劃書的懲罰加值
            float amount = Mathf.Max(0f, report.info.imbalance);
            string kind = heavy ? GameText.Get("debug.berserker_cat_imbalance.from_boss_hurt.0") : GameText.Get("debug.berserker_cat_imbalance.from_boss_hurt.1");
            if (!InPunishWindow) return amount > 0f ? Note(kind, amount, true) : NoteZero($"{kind} +0");
            // 一下算好幾次普攻的（投擲物 strikes = 2）懲罰加值也照次數加
            amount += (heavy ? data.punishHeavyImbalance : data.punishLightImbalance) * report.info.strikes;
            return Note(GameText.Format("debug.berserker_cat_imbalance.from_boss_hurt.2", kind), amount, true);
        }

        float NoteZero(string label)
        {
            LastGain = label;
            return 0f;
        }

        public float FromMoveHit(BossMove move, in HitReport report)
        {
            if (data == null || !(move != null && move.Data is BerserkerCatMoveData d)) return 0f;
            float amount;
            string label;
            // 一招裡每一下的失衡不同時（狂嵐旋斬每圈 8、收尾 20，T43），招式在 DamageInfo.imbalance 帶這一下的值；Boss 的攻擊平常不帶（0 = 照資料）
            float perHit = report.info.imbalance > 0f ? report.info.imbalance : d.blockImbalance;
            switch (report.result)
            {
                case DamageResult.Blocked:
                    amount = perHit * data.blockImbalanceMultiplier;
                    label = GameText.Format("debug.berserker_cat_imbalance.from_move_hit.0", d.displayName);
                    break;
                case DamageResult.Parried:
                    amount = perHit * data.parryImbalanceMultiplier;
                    label = GameText.Format("debug.berserker_cat_imbalance.from_move_hit.1", d.displayName);
                    break;
                default:
                    return 0f; // 直接命中、破防、閃過不累積
            }
            if (amount <= 0f) return 0f;
            return Note(label, amount, d.swordUse != BerserkerCatSwordUse.Throw);
        }

        float Note(string label, float amount, bool unarmedApplies)
        {
            if (unarmedApplies && Unarmed)
            {
                amount *= data.unarmedImbalanceMultiplier;
                label += GameText.Get("debug.berserker_cat_imbalance.note.0");
            }
            LastGain = $"{label} +{amount:0.#}";
            return amount;
        }
    }
}
