using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 回旋擲刃（T43，`docs/boss-berserker-cat.md`「13. 回旋擲刃」）：第二階段，上或右後啟動 → 右後，白光可擋，去程與回程各一次判定、各要格擋。
    /// 預兆 telegraphTime = 後仰 leanTime ＋ 停頓；擲出後刀沿弧線在一半時穿過玩家的位置、飛到玩家後方 overshoot 再往旁邊偏 sideOffset 的折返點（outTime 秒），
    /// 再往另一側彎著飛回 Boss 手上（returnTime 秒，共約 1.5 秒）；回程折返前 returnWarning 秒再閃一次白光與叮聲。刀飛行時 Boss 緩步逼近玩家。
    /// 傷害每段 = 基準 12 × damageMultiplier（1.0），失衡每段 blockImbalance（10）。數值本來就是第二階段的，不套階段倍率（phaseScaling 關掉）。執行期只讀不寫。
    /// 試玩回饋 1：飛行中被普通格擋 → 刀落地、Boss 進入丟出；被盾反 → 刀飛回打中 Boss（reflectDamage）並硬直 reflectStagger 秒。
    /// </summary>
    [CreateAssetMenu(fileName = "BoomerangThrow", menuName = "BossFight/Boss/Berserker Cat/Boomerang Throw")]
    public class BerserkerCatBoomerangData : BerserkerCatMoveData
    {
        [Header("預兆")]
        [Tooltip("後仰的時間（秒）；預兆剩下的是停頓")]
        [Min(0f)] public float leanTime = 0.25f;

        [Header("飛行")]
        [Tooltip("去程（擲出到折返點）的時間（秒）")]
        [Min(0.05f)] public float outTime = 0.75f;
        [Tooltip("回程（折返點到手上）的時間（秒）")]
        [Min(0.05f)] public float returnTime = 0.75f;
        [Tooltip("去程穿過玩家的位置，最遠到 Boss 前方多遠 (m)")]
        [Min(0f)] public float maxRange = 9f;
        [Tooltip("折返點在玩家位置後方多遠 (m)")]
        [Min(0f)] public float overshoot = 2.7f;
        [Tooltip("折返點往旁邊偏多遠 (m)：去程往這一側彎，回程從另一側彎回來（左右隨機）")]
        [Min(0f)] public float sideOffset = 1.8f;
        [Tooltip("回程的曲線往另一側彎多少（二次曲線控制點的偏移，m）：越大越像從玩家側面、背後飛回來")]
        [Min(0f)] public float returnCurve = 2f;
        [Tooltip("飛行高度 (m)，從地面量")]
        [Min(0f)] public float flightHeight = 1.3f;
        [Tooltip("折返點離場地邊緣至少多遠 (m)")]
        [Min(0f)] public float wallMargin = 0.8f;
        [Tooltip("回程折返前幾秒再閃一次白光、叮一聲（招式中途的預兆）")]
        [Min(0f)] public float returnWarning = 0.3f;

        [Header("判定")]
        [Tooltip("判定半徑 (m)：沿路線掃過寬 2 × 這個值的方塊；地上跟著刀的白圈也是這個半徑")]
        [Min(0.1f)] public float hitRadius = 0.9f;
        [Tooltip("判定高度 (m)，從地面往上")]
        [Min(0.1f)] public float hitHeight = 2.4f;
        [Tooltip("去程、回程打中玩家的反應等級（企劃書：中）")]
        public HitReaction reaction = HitReaction.Medium;

        [Header("刀飛行時")]
        [Tooltip("Boss 緩步逼近玩家的速度 (m/s)")]
        [Min(0f)] public float approachSpeed = 1.2f;
        [Tooltip("逼近到離玩家身體多遠就停 (m)")]
        [Min(0f)] public float approachStopGap = 1f;

        [Header("被格擋（試玩回饋 1）")]
        [Tooltip("刀飛行中被普通格擋（藍）：刀落地插在格擋的位置，Boss 進入「丟出」，之後照丟出的規則接空手招或取刀技。落點離場地邊緣至少幾公尺")]
        [Min(0f)] public float dropWallMargin = 0.8f;
        [Tooltip("被完美格擋（盾反，金）：刀直立旋轉、沿小拋物線飛回 Boss 身上的時間（秒）")]
        [Min(0.05f)] public float reflectTime = 0.5f;
        [Tooltip("飛回 Boss 的拋物線最高比直線高幾公尺")]
        [Min(0f)] public float reflectArcHeight = 1.5f;
        [Tooltip("飛回的刀打中 Boss 的傷害（玩家造成的，不乘狂戰貓的基準傷害）")]
        [Min(0f)] public float reflectDamage = 24f;
        [Tooltip("飛回的刀打中 Boss 後的硬直（秒，頭暈搖晃，算懲罰窗口）；硬直結束回到無")]
        [Min(0f)] public float reflectStagger = 1f;
        [Tooltip("飛回的刀打中 Boss 胸口的高度 (m，從 Boss 腳底算)")]
        [Min(0f)] public float reflectAimHeight = 1.7f;
    }
}
