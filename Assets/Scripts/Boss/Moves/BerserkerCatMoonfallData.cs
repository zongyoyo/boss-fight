using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 終結技「墜月」的數值（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」、已確認事項）。觸發、流程與岩板由 BerserkerCatFinisher 讀，
    /// 升月、月巡、墜月、落回中央由 BerserkerCatMoonfallMove 讀。BossMoveData.telegraphTime 是升月（刀擲上天、場地轉暗），recoveryTime 0。
    /// 傷害倍率（damageMultiplier）是月巡撲擊（企劃書 0.8）；墜月本身是 lethalDamage（即死，無視格擋與無敵）。
    /// 單位換算照企劃書：1 身位 = 0.9 m。企劃書沒寫的值（岩板厚度、刀月高度、潛伏距離、撲擊距離、各段的間隔）是 T44 計畫確認過的預設。
    /// 執行期只讀不寫；資產在 ScriptableObjects/Boss/BerserkerCat/Moves/Finisher/Moonfall.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCatMoonfall", menuName = "BossFight/Boss/Berserker Cat/Moonfall")]
    public class BerserkerCatMoonfallData : BerserkerCatMoveData
    {
        [Header("觸發（BerserkerCatFinisher）")]
        [Tooltip("血量降到上限的這個比例時觸發，觸發前鎖在這裡（企劃書：第二階段過半 = 25%）")]
        [Range(0.01f, 0.99f)] public float triggerHealthRatio = 0.25f;
        [Tooltip("從第幾個階段起才觸發（1 起算；企劃書：第二階段）")]
        [Min(1)] public int triggerPhase = 2;
        [Tooltip("墜月即死後重試從第幾個階段開始（1 起算；已確認事項：第二階段）")]
        [Min(1)] public int retryFromPhase = 2;
        [Tooltip("三裂：連續幾次跳斬（每次掀起一塊岩板）")]
        [Range(1, 3)] public int crackCount = 3;
        [Tooltip("歸位之後、每兩次跳斬之間的停頓（秒）")]
        [Min(0f)] public float crackGap = 0.4f;
        [Tooltip("最後一次跳斬之後到升月的停頓（秒）")]
        [Min(0f)] public float moonGap = 0.4f;
        [Tooltip("力竭：失衡值填滿，暈眩幾秒（企劃書 5 秒）")]
        [Min(0f)] public float exhaustStunTime = 5f;

        [Header("岩板")]
        [Tooltip("岩板高 (m)（企劃書：1.5 個 Boss 身高 ≈ 4.65 m；試玩回饋 2 曾改成 × 0.75，Dec 3 使用者改回 4.65 m；外觀是不規則的岩石）")]
        [Min(0.1f)] public float slabHeight = 4.65f;
        [Tooltip("岩板寬 (m)（企劃書 3 身位 = 2.7 m）")]
        [Min(0.1f)] public float slabWidth = 2.7f;
        [Tooltip("岩板厚 (m)（企劃書沒寫，預設 1 身位）")]
        [Min(0.1f)] public float slabThickness = 0.9f;
        [Tooltip("落點離場地邊緣至少 (m)（企劃書 4 身位 = 3.6 m）")]
        [Min(0f)] public float slabEdgeMargin = 3.6f;
        [Tooltip("岩板兩兩至少相距 (m)（企劃書 6 身位 = 5.4 m）")]
        [Min(0f)] public float slabSeparation = 5.4f;
        [Tooltip("落地後幾秒開始破土")]
        [Min(0f)] public float slabRiseDelay = 0.3f;
        [Tooltip("破土長到全高的時間（秒）")]
        [Min(0.01f)] public float slabRiseTime = 0.5f;
        [Tooltip("Boss 倒下中止墜月時岩板沉回地下的時間（秒）；墜月劈下時岩板是炸碎（BerserkerCatSlab.Explode）")]
        [Min(0.01f)] public float slabCrumbleTime = 0.8f;

        [Header("刀月")]
        [Tooltip("刀月的高度 (m，從地面起算；岩板在場地中心時胸口的安全區約 3.6 m 長)")]
        [Min(1f)] public float moonHeight = 21f;
        [Tooltip("刀月繞的半徑 (m)；0 = 場地半徑（企劃書：停在場地邊緣）")]
        [Min(0f)] public float moonRimRadius;
        [Tooltip("月巡：刀月沿場地上空繞的時間（秒，企劃書 8 秒；試玩回饋 2 改成 × 0.65 = 5.2 秒）")]
        [Min(0.1f)] public float patrolTime = 5.2f;
        [Tooltip("月巡開頭從場地中央上空移到邊緣的時間（秒，算在月巡裡）")]
        [Min(0.01f)] public float patrolEnterTime = 1f;
        [Tooltip("月巡繞的角度（度，企劃書：半圈）")]
        [Range(0f, 360f)] public float patrolSweep = 180f;
        [Tooltip("月巡結束後刀月移到離玩家最遠的場地邊緣的時間（秒）")]
        [Min(0.01f)] public float settleTime = 1f;

        [Header("影子判定")]
        [Tooltip("判定點：玩家腳底往上幾公尺（胸口；玩家身高 1.4 m）")]
        [Min(0f)] public float chestHeight = 1f;
        [Tooltip("墜月倒數（秒，企劃書 3 秒）；跑不到影子時自動拉長")]
        [Min(0.1f)] public float countdownTime = 3f;
        [Tooltip("扣掉的反應時間（秒）：最遠的點跑到影子的時間 + 這個 > 倒數時拉長倒數")]
        [Min(0f)] public float reactionTime = 0.5f;
        [Tooltip("檢查「跑得到」的取樣間距 (m)")]
        [Min(0.1f)] public float reachGridStep = 0.5f;
        [Tooltip("倒數最多拉長到幾秒")]
        [Min(0.1f)] public float maxCountdownTime = 6f;
        [Tooltip("第三聲鈴之後到劈下（秒，遊戲時間；BattleManager 這時放慢動作）")]
        [Min(0f)] public float strikeDelay = 0.15f;
        [Tooltip("劈下的判定開著幾秒")]
        [Min(0.01f)] public float strikeHitTime = 0.1f;
        [Tooltip("血紅月牙掃過全場的時間（秒，視覺；之後 Boss 落回中央）")]
        [Min(0f)] public float strikeSweepTime = 0.8f;
        [Tooltip("即死的傷害（無視格擋、翻滾無敵與 F2 無敵）")]
        [Min(0f)] public float lethalDamage = 9999f;
        [Tooltip("從刀月落回場地中央的時間（秒）")]
        [Min(0.01f)] public float fallTime = 0.6f;

        [Header("月巡撲擊（飛撲壓制的輕量版）")]
        [Tooltip("被月光照到連續幾秒，Boss 從黑暗中撲出（企劃書 1.5 秒）")]
        [Min(0f)] public float exposureTime = 1.5f;
        [Tooltip("Boss 在黑暗裡繞著玩家潛伏的距離 (m)")]
        [Min(0f)] public float lurkRadius = 7f;
        [Tooltip("潛伏時繞的速度 (m/s)")]
        [Min(0f)] public float lurkSpeed = 3f;
        [Tooltip("撲前伏低搖臀（秒，方向跟著玩家）")]
        [Min(0f)] public float pounceWiggleTime = 0.45f;
        [Tooltip("撲前停頓（秒，方向鎖定、哈氣聲）")]
        [Min(0f)] public float pouncePauseTime = 0.25f;
        [Tooltip("飛撲（秒）")]
        [Min(0.01f)] public float pounceLeapTime = 0.2f;
        [Tooltip("撲擊最遠 (m)")]
        [Min(0f)] public float pounceDistance = 8f;
        [Tooltip("撲擊路線寬 (m)")]
        [Min(0.1f)] public float pouncePathWidth = 1.4f;
        [Tooltip("撲擊判定高 (m)")]
        [Min(0.1f)] public float pounceHitHeight = 1.6f;
        [Tooltip("撲擊的受擊反應（企劃書：中、不壓制）")]
        public HitReaction pounceReaction = HitReaction.Medium;
        [Tooltip("撲上岩板「哚」一聲愣住幾秒（企劃書 0.8 秒）")]
        [Min(0f)] public float bonkDazeTime = 0.8f;
        [Tooltip("撲完（沒撞岩板）回到黑暗前的後搖（秒）")]
        [Min(0f)] public float pounceRecovery = 0.4f;
        [Tooltip("回到黑暗後至少幾秒才會再撲")]
        [Min(0f)] public float pounceCooldown = 1f;
        [Tooltip("心跳聲的間隔（秒）")]
        [Min(0.1f)] public float heartbeatInterval = 0.85f;
    }
}
