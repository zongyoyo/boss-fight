namespace BossFight.Core
{
    /// <summary>
    /// 會被壓制的受擊對象（玩家的 PlayerHealth），和 IDamageable 實作在同一個元件上，攻擊方從 Hurtbox.Pinnable 拿。
    /// 壓制由攻擊方驅動：反應是 HitReaction.Pin 的攻擊直接命中就壓住，之後的 Pin 攻擊不吃受擊後無敵、會延長壓制；
    /// 換成別的等級的攻擊（例如踢開的 Heavy）就照那個等級放開。攻擊方被打斷時呼叫 ReleasePin，被壓住的一方自己起身。
    /// </summary>
    public interface IPinnable
    {
        /// <summary>正被壓在地上。</summary>
        bool IsPinned { get; }

        /// <summary>攻擊方放手（招式被打斷等）：不推開，直接起身。沒被壓住時不做事。</summary>
        void ReleasePin();
    }
}
