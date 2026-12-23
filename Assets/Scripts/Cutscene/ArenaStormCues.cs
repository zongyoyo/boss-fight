using BossFight.Boss;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>Boss 出這些招式（落雷、大迴旋）時不打遠雷：背景的閃電不能跟招式的落雷預兆同時出現，避免玩家誤判。</summary>
    public class ArenaStormCues : MonoBehaviour
    {
        [SerializeField] BossController boss;
        [SerializeField] StormLightning lightning;
        [Tooltip("出這些招式的期間不打遠雷")]
        [SerializeField] BossMoveData[] quietMoves = new BossMoveData[0];

        void OnEnable()
        {
            if (boss == null) return;
            boss.OnMoveChosen += HandleMoveChosen;
            boss.OnStateChanged += HandleStateChanged;
        }

        void OnDisable()
        {
            if (boss != null)
            {
                boss.OnMoveChosen -= HandleMoveChosen;
                boss.OnStateChanged -= HandleStateChanged;
            }
            if (lightning != null) lightning.SetHeld(this, false);
        }

        void HandleMoveChosen(BossMoveChoice choice)
        {
            // 比資產名稱：F12 平衡面板會把招式資料換成複本
            string id = choice.move != null && choice.move.Data != null ? choice.move.Data.name : null;
            bool quiet = false;
            foreach (var move in quietMoves) quiet |= move != null && id != null && id.StartsWith(move.name);
            if (lightning != null) lightning.SetHeld(this, quiet);
        }

        // 招式結束（回到 Idle）或被打斷（頭暈、轉階段、倒下）就放開
        void HandleStateChanged(BossState state)
        {
            if (state == BossState.Telegraph || state == BossState.Active || state == BossState.Recovery || state == BossState.ChooseMove) return;
            if (lightning != null) lightning.SetHeld(this, false);
        }
    }
}
