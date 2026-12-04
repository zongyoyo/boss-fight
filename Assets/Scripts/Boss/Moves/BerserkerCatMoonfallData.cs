using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 終結技「墜月」的數值（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」、已確認事項）。觸發、流程與岩板由 BerserkerCatFinisher 讀，
    /// 升月、膨脹（潛伏撲擊）、躍起劈下、墜落爆炸、落回中央由 BerserkerCatMoonfallMove 讀。BossMoveData.telegraphTime 是升月（刀擲上天、場地轉暗），recoveryTime 0。
    /// 傷害倍率（damageMultiplier）是潛伏撲擊（企劃書 0.8）；墜月本身是 lethalDamage（即死，無視格擋與無敵）。Dec 4 使用者改了演出（見 BerserkerCatMoonfallMove）。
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
        [Tooltip("岩板高 (m)（企劃書 4.65 m；Dec 4 使用者改成 2.5 m：看得到墜月的演出，爆炸點低，影子照樣拉到場地邊緣；外觀是不規則的岩石）")]
        [Min(0.1f)] public float slabHeight = 2.5f;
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

        [Header("刀月（Dec 4 改版：在場地中央上空膨脹，劈下後落到中央爆炸）")]
        [Tooltip("膨脹時月亮中心的高度 (m，從地面起算，在場地中央正上方)；只管畫面，影子由 lightHeight 的月光投出（Dec 4 試過 9.5 m，使用者覺得太低，改回 21 m、改用鏡頭拉遠：BerserkerCatCameraData 的 finisher 一組）")]
        [Min(1f)] public float moonHeight = 21f;
        [Tooltip("月光（投影子的聚光燈）的高度 (m)：升月時就固定在場地中央這個高度，不跟著月亮；影子網格的換算也用它")]
        [Min(1f)] public float lightHeight = 21f;
        [Tooltip("膨脹到最大時的直徑是場地直徑的幾倍（使用者：場地的一半）")]
        [Range(0.05f, 1f)] public float growDiameterRatio = 0.5f;
        [Tooltip("膨脹至少幾秒（月亮越長越大、越來越紅；Boss 在黑暗中潛伏、撲擊；鈴在 1/3、2/3、結尾各響一聲）；跑不到影子時自動拉長")]
        [Min(0.1f)] public float growTime = 8f;
        [Tooltip("膨脹最多拉長到幾秒")]
        [Min(0.1f)] public float maxGrowTime = 12f;
        [Tooltip("扣掉的反應時間（秒）：最遠的點跑到影子的時間 + 這個 > 膨脹時間時拉長")]
        [Min(0f)] public float reactionTime = 0.5f;
        [Tooltip("檢查「跑得到」的取樣間距 (m)")]
        [Min(0.1f)] public float reachGridStep = 0.5f;
        [Tooltip("膨脹結束後狂戰貓從地上跳到月亮頂上的時間（秒）")]
        [Min(0.01f)] public float leapTime = 0.6f;
        [Tooltip("跳到月亮頂端再往上幾公尺")]
        [Min(0f)] public float leapClearance = 1.5f;
        [Tooltip("跳到頂之後到砍下的停頓（秒）")]
        [Min(0f)] public float slashDelay = 0.15f;
        [Tooltip("月亮被砍下、墜到爆炸高度的時間（秒；期間縮小、變白、變亮）")]
        [Min(0.01f)] public float dropTime = 0.45f;
        [Tooltip("墜到爆炸高度時的直徑 (m，使用者：跟玩家差不多大)")]
        [Min(0.05f)] public float dropDiameter = 1.2f;
        [Tooltip("縮成亮點的時間（秒）")]
        [Min(0.01f)] public float collapseTime = 0.08f;
        [Tooltip("亮點停留幾秒才爆炸（BattleManager 在縮成亮點時放慢動作）")]
        [Min(0f)] public float pointHoldTime = 0.12f;
        [Tooltip("衝擊波從中央擴散到場地邊緣的時間（秒）")]
        [Min(0.05f)] public float ringTime = 0.6f;
        [Tooltip("衝擊波跑完後，狂戰貓過幾秒才落地（爆炸結束才落地）")]
        [Min(0f)] public float blastHoldTime = 0.5f;
        [Tooltip("從空中落回場地中央的時間（秒）")]
        [Min(0.01f)] public float fallTime = 0.6f;

        [Header("影子判定（爆炸點在場地中央）")]
        [Tooltip("判定點：玩家腳底往上幾公尺（胸口；玩家身高 1.4 m）")]
        [Min(0f)] public float chestHeight = 1f;
        [Tooltip("爆炸點的高度 (m，約玩家跳起的高度；要高於胸口)。爆炸點到胸口的線段被岩板擋住 = 安全，岩板比它高時影子一路拉到場地邊緣")]
        [Min(0.05f)] public float blastHeight = 1.3f;
        [Tooltip("即死的傷害（無視格擋、翻滾無敵與 F2 無敵；打死時灰飛煙滅）")]
        [Min(0f)] public float lethalDamage = 9999f;
        [Tooltip("躲在影子裡的玩家被衝擊波推到離場地邊緣幾公尺的地方（不扣血、倒地）")]
        [Min(0f)] public float survivorEdgeMargin = 0.7f;
        [Tooltip("躲在影子裡的玩家被推開的時間（秒）")]
        [Min(0.01f)] public float survivorPushTime = 0.6f;
        [Tooltip("躲在影子裡的玩家被推開的受擊反應（大 = 仰躺倒地）")]
        public HitReaction survivorReaction = HitReaction.Heavy;

        [Header("潛伏撲擊（膨脹期間；飛撲壓制的輕量版）")]
        [Tooltip("被月光照到（不在影子裡）連續幾秒，Boss 從黑暗中撲出（企劃書 1.5 秒）")]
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
