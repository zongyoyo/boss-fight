using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 怒吼的數值（T42，`docs/boss-berserker-cat.md`「12. 怒吼」）：暈眩結束後的回整架式必定出這招，結束架式無，不計入連段。
    /// 預兆（BossMoveData.telegraphTime）= 甩頭起身 riseTime ＋ 停頓（其餘）；地上以 Boss 為圓心、半徑 pushRadius 的紅圈整段由中心往外填滿。
    /// 咆哮 roarTime 秒（出招）：開頭的 pushHitTime 秒內，圈裡的玩家被推開（reaction，大 = 倒地），傷害 0、不可格擋、不可盾反（翻滾無敵照樣閃得過）。
    /// 後搖 recoveryTime。不累積失衡（blockImbalance 0）。執行期只讀不寫；資產在 ScriptableObjects/Boss/BerserkerCat/Moves/Phase1/Roar.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCatRoar", menuName = "BossFight/Boss/Berserker Cat/Roar")]
    public class BerserkerCatRoarData : BerserkerCatMoveData
    {
        [Header("時間")]
        [Tooltip("預兆前段：甩頭起身（秒）；預兆剩下的是停頓")]
        [Min(0f)] public float riseTime = 0.45f;
        [Tooltip("咆哮持續（秒）＝出招時間")]
        [Min(0.01f)] public float roarTime = 1f;
        [Tooltip("推開的判定開著幾秒（從咆哮開始）")]
        [Min(0.01f)] public float pushHitTime = 0.1f;

        [Header("先後躍到場地中央（T44 墜月的歸位）")]
        [Tooltip("預兆開始前先後躍到場地中央再咆哮（墜月的歸位用；一般的怒吼關著）")]
        public bool leapToCenter;
        [Tooltip("後躍到中央的時間（秒），加在預兆前面")]
        [Min(0.01f)] public float leapTime = 0.5f;
        [Tooltip("後躍的弧高 (m)")]
        [Min(0f)] public float leapHeight = 1.5f;

        [Header("推開")]
        [Tooltip("以 Boss 中心為圓心的推開半徑 (m)（企劃書 4 身位 = 3.6 m）")]
        [Min(0f)] public float pushRadius = 3.6f;
        [Tooltip("判定的高度 (m)，從腳底往上")]
        [Min(0.1f)] public float hitHeight = 3f;
        [Tooltip("推開的受擊反應等級（企劃書：大 = 倒地）")]
        public HitReaction reaction = HitReaction.Heavy;
    }
}
