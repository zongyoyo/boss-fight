using BossFight.Core;

namespace BossFight.Boss
{
    /// <summary>
    /// 可替換的失衡規則（T42）：掛在 Boss 根物件（BossStagger 同一個物件）上時，BossStagger 每次要累積失衡值都問它加多少。
    /// 沒有掛的 Boss（OIIA 貓、大樹守衛）照原本的規則：玩家的攻擊直接命中加 DamageInfo.imbalance，盾反加 HitReport.counterImbalance。
    /// 回傳的是加上去之前的量（難度的累積倍率由 BossStagger 再乘）；回傳 0 = 不累積。招式自己呼叫的 AddImbalance 不經過這裡。
    /// </summary>
    public interface IBossImbalanceRule
    {
        /// <summary>玩家的攻擊打到 Boss（結果是 Hit，不含處決）：要加多少失衡值。</summary>
        float FromBossHurt(in BossDamageReport report);

        /// <summary>這隻 Boss 的招式打到玩家（任何結果）：要加多少失衡值。</summary>
        float FromMoveHit(BossMove move, in HitReport report);
    }
}
