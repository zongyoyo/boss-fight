using BossFight.Boss.Moves;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的低沉呼嚕（T45，`docs/boss-berserker-cat.md`「音效提示規範」：閒置、踱步、理毛）：Boss 根物件上。
    /// 這些時候每 BerserkerCatData.purrInterval 秒送一次 BossImpactKind.BerserkerPurr（BossImpactFeedback 照 CombatFeedbackData 播 2D 音效，不震）：
    /// 選招器在踱步、喘息、理毛嘲諷（Boss 不在出招也沒暈眩）；登場睡覺（BerserkerCatIntro 呼叫 SetExternal）；墜月的月巡（企劃書「心跳＋低沉呼嚕」）。
    /// 一進入呼嚕的狀態就先響一次。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class BerserkerCatPurr : MonoBehaviour
    {
        [Tooltip("呼嚕的間隔")]
        [SerializeField] BerserkerCatData data;
        [Tooltip("狂戰貓的架式選招（踱步、理毛）")]
        [SerializeField] BerserkerCatMoveSelector selector;
        [Tooltip("呼嚕的位置（頭）；留空用 Boss 根物件上方")]
        [SerializeField] Transform source;

        BossController boss;
        float timer;
        bool external, wasPurring;

        /// <summary>這一幀在呼嚕（Debug 與驗收讀）。</summary>
        public bool Purring { get; private set; }
        /// <summary>這次執行呼嚕了幾次（驗收讀）。</summary>
        public int Count { get; private set; }

        void Awake() => boss = GetComponent<BossController>();

        /// <summary>流程外的呼嚕（登場睡覺）：開著時不看選招器。</summary>
        public void SetExternal(bool on) => external = on;

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || data == null) return;
            Purring = external || WantsPurr();
            if (!Purring)
            {
                wasPurring = false;
                return;
            }
            if (!wasPurring) timer = 0f;
            wasPurring = true;
            timer -= dt;
            if (timer > 0f) return;
            timer = data.purrInterval;
            Count++;
            boss.NotifyImpact(BossImpactKind.BerserkerPurr, source != null ? source.position : transform.position + Vector3.up * 2.5f);
        }

        bool WantsPurr()
        {
            if (!boss.HasStarted || boss.State == BossState.Defeated || boss.State == BossState.Stunned) return false;
            if (boss.CurrentMove is BerserkerCatMoonfallMove moon && boss.State != BossState.Idle && boss.State != BossState.ChooseMove)
                return moon.CurrentStage == BerserkerCatMoonfallMove.Stage.Patrol;
            if (selector == null || (boss.State != BossState.Idle && boss.State != BossState.ChooseMove)) return false;
            var a = selector.CurrentActivity;
            return a == BerserkerCatMoveSelector.Activity.Pacing || a == BerserkerCatMoveSelector.Activity.Breather ||
                   a == BerserkerCatMoveSelector.Activity.Taunting;
        }
    }
}
