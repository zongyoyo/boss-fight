using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 狂戰貓招式的基底（T37）：接好同一隻貓的 BerserkerCatPoser（姿勢、肢體提示）與 BerserkerCatMoveSelector（刀插點），
    /// 資料是 BerserkerCatMoveData（啟動與結束架式）。招式正常結束後由選擇器把架式換成 endStance；
    /// 招式自己在出手的那一刻換姿勢（Poser.SetStance）。T37 的假招式與 T39 起的真招式都繼承這個類別。
    /// </summary>
    public abstract class BerserkerCatMove : BossMove
    {
        [Tooltip("狂戰貓的程序化姿勢")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("架式選招（擲刃記下刀插點、取刀技讀它）")]
        [SerializeField] BerserkerCatMoveSelector selector;

        protected BerserkerCatPoser Poser => poser;
        protected BerserkerCatMoveSelector Selector => selector;
        protected BerserkerCatMoveData CatData => Data as BerserkerCatMoveData;
    }
}
