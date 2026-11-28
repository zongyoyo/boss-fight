using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的第二階段外觀與轉階段的動作（T43，`docs/boss-berserker-cat.md`「轉階段演出」「第二階段外觀」）：Boss 根物件上。
    /// 外觀：BossController.OnPhaseChanged 換到 BerserkerCatData.enragedFromPhase 以後的階段時，全身炸毛、細瞳泛金光、刀身裂紋發暗紅光（BerserkerCatPoser.SetEnraged），
    /// 場上的刀的複本也亮裂紋；Start 時照目前的階段套一次（第一階段關著）。
    /// 轉階段：Boss 進入 Transition（無敵、失衡清空）時面向玩家、單膝跪地插刀；之後的步驟由演出（Cutscene 層的 BerserkerCatTransitionStage 照 Timeline 的提示點）呼叫：
    /// SlitPupils（瞳孔縮成細線）→ Roar（全身炸毛、仰天咆哮，半徑 transitionPushRadius 內推開：走 Hitbox → Hurtbox、反應大、沒有傷害，同怒吼）→ IgniteBlade（刀身裂紋透出暗紅光）。
    /// 沒有接演出時（BossPhaseData.transitionTime 計時自動結束）只有跪地，換階段時外觀一次到位；跳過演出時也一樣。
    /// 這裡的數字（特效大小、顏色）是純視覺參數；推開的半徑、高度、反應在 BerserkerCatData。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class BerserkerCatTransition : MonoBehaviour
    {
        [Tooltip("狂戰貓的尺寸與轉階段的推開數值")]
        [SerializeField] BerserkerCatData data;
        [Tooltip("狂戰貓的程序化姿勢")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("擲刃丟到場上的刀（第二階段也亮裂紋）")]
        [SerializeField] BerserkerCatFieldSword fieldSword;
        [Tooltip("咆哮推開的判定（attacker 指向 Boss 根物件）")]
        [SerializeField] Hitbox pushHitbox;

        [Header("咆哮的特效（視覺）")]
        [Tooltip("往外擴散的環狀衝擊波")]
        [SerializeField] TimedFx wavePrefab;
        [SerializeField] [ColorUsage(true, true)] Color waveColor = new Color(2.2f, 0.6f, 0.45f, 0.85f);
        [Min(0f)] [SerializeField] float waveSize = 3.6f;
        [Tooltip("地上的衝擊圈")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(2.5f, 0.7f, 0.5f, 1f);
        [Min(0f)] [SerializeField] float ringSize = 3.6f;
        [Tooltip("一圈塵土與刀身的紅色火星")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] [ColorUsage(true, true)] Color dustColor = new Color(0.55f, 0.47f, 0.38f, 0.75f);
        [Min(0f)] [SerializeField] float dustSize = 1.6f;
        [Min(0)] [SerializeField] int dustCount = 10;
        [SerializeField] TimedFx emberPrefab;
        [SerializeField] [ColorUsage(true, true)] Color emberColor = new Color(5f, 0.9f, 0.4f, 1f);
        [Min(0f)] [SerializeField] float emberSize = 0.4f;
        [Min(0)] [SerializeField] int emberCount = 8;

        BossController boss;
        float pushTimer = -1f;

        /// <summary>現在是轉階段（跪地到演出結束）。</summary>
        public bool InTransition { get; private set; }
        /// <summary>這次轉階段已經咆哮推開過。</summary>
        public bool Roared { get; private set; }

        void Awake() => boss = GetComponent<BossController>();

        void OnEnable()
        {
            boss.OnStateChanged += HandleStateChanged;
            boss.OnPhaseChanged += HandlePhaseChanged;
        }

        void OnDisable()
        {
            boss.OnStateChanged -= HandleStateChanged;
            boss.OnPhaseChanged -= HandlePhaseChanged;
        }

        void Start() => ApplyPhaseLook(true);

        void Update()
        {
            if (pushTimer < 0f) return;
            pushTimer -= Time.deltaTime;
            if (pushTimer < 0f && pushHitbox != null) pushHitbox.Deactivate();
        }

        // ---------- 轉階段的步驟（演出呼叫） ----------

        /// <summary>馬上轉向玩家（演出擺鏡頭前呼叫，鏡頭以 Boss 的朝向為準）。</summary>
        public void FacePlayerNow()
        {
            var target = boss.Target;
            if (target == null) return;
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(to);
        }

        /// <summary>第 2 步：瞳孔縮成細線、泛金光。</summary>
        public void SlitPupils()
        {
            if (!InTransition || poser == null) return;
            poser.SetPupilsSlit(true);
        }

        /// <summary>第 3 步：全身炸毛、仰天咆哮（同怒吼）：推開半徑內的玩家，沒有傷害。</summary>
        public void Roar()
        {
            if (!InTransition || Roared) return;
            Roared = true;
            if (poser != null)
            {
                poser.SetStunned(false);
                poser.SetFurBristle(true);
                poser.SetTail(BerserkerCatTail.Bristle);
                poser.SetMovePose(BerserkerCatMovePose.Roar);
            }
            Vector3 c = new Vector3(transform.position.x, boss.ArenaCenter.y, transform.position.z);
            if (pushHitbox != null && data != null)
            {
                pushHitbox.transform.SetPositionAndRotation(c, transform.rotation);
                pushHitbox.SetCylinder(new Vector3(0f, data.transitionPushHeight * 0.5f, 0f), data.transitionPushRadius, data.transitionPushHeight);
                pushHitbox.Activate(new DamageInfo(0f, false, false, 0f, reaction: data.transitionPushReaction));
                pushTimer = data.transitionPushTime;
            }
            boss.NotifyImpact(BossImpactKind.BerserkerRoar, c + Vector3.up * 2.4f);
            TimedFx.Spawn(wavePrefab, c + Vector3.up * 0.1f, Quaternion.identity, waveColor, waveSize);
            TimedFx.Spawn(ringPrefab, c + Vector3.up * 0.1f, Quaternion.identity, ringColor, ringSize);
            float radius = data != null ? data.transitionPushRadius : 3.6f;
            for (int i = 0; i < dustCount; i++)
            {
                float a = i * Mathf.PI * 2f / Mathf.Max(1, dustCount);
                TimedFx.Spawn(dustPrefab, c + new Vector3(Mathf.Sin(a), 0.25f, Mathf.Cos(a)) * (radius * 0.6f),
                              Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), dustColor, dustSize);
            }
        }

        /// <summary>第 4 步：刀身裂紋透出暗紅光，收起咆哮的姿勢（第二階段開始由演出結束時的換階段處理）。</summary>
        public void IgniteBlade()
        {
            if (!InTransition || poser == null) return;
            poser.SetBladeCracks(true);
            poser.ClearMovePose();
            poser.SetStance(BerserkerCatStance.None);
            poser.SetTail(BerserkerCatTail.Low);
            if (fieldSword != null) fieldSword.SetCracks(true, poser.crackColor);
            Vector3 tip = poser.SwordTip;
            boss.NotifyImpact(BossImpactKind.BerserkerRage, tip);
            for (int i = 0; i < emberCount; i++)
            {
                Vector3 p = Vector3.Lerp(poser.GripPosition, tip, Random.value) + Random.insideUnitSphere * 0.25f;
                TimedFx.Spawn(emberPrefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), emberColor, emberSize);
            }
        }

        // ---------- 事件 ----------

        void HandleStateChanged(BossState state)
        {
            if (state == BossState.Transition)
            {
                InTransition = true;
                Roared = false;
                FacePlayerNow();
                if (poser != null)
                {
                    poser.ClearMovePose();
                    poser.SetAction(BerserkerCatAction.None);
                    poser.SetStunned(true); // 第 1 步：被打到單膝跪地，刀插地
                }
            }
            else if (InTransition) EndTransition();
        }

        void HandlePhaseChanged(BossPhaseData phase)
        {
            if (InTransition) EndTransition();
            ApplyPhaseLook(false);
        }

        void EndTransition()
        {
            InTransition = false;
            pushTimer = -1f;
            if (pushHitbox != null) pushHitbox.Deactivate();
            if (poser == null) return;
            poser.SetStunned(false);
            poser.ClearMovePose();
            poser.SetTail(BerserkerCatTail.Low);
        }

        // 第二階段的外觀一次到位（演出跳過、沒有演出、重試時也一樣）；第一階段關著
        void ApplyPhaseLook(bool immediate)
        {
            if (poser == null || data == null) return;
            bool on = boss.PhaseIndex + 1 >= data.enragedFromPhase;
            poser.SetEnraged(on, immediate);
            if (fieldSword != null) fieldSword.SetCracks(on, poser.crackColor);
        }
    }
}
