namespace BossFight.Core
{
    /// <summary>
    /// 被打方的受擊反應等級，由攻擊指定（DamageInfo.reaction，T38 狂戰貓起）。往後加，不要插在中間（資產存數字）。
    /// Default 照被打方原本的被打退規則（玩家：PlayerStats「被打退」），OIIA 貓、大樹守衛、小樹精、菊花都用它。
    /// 其他等級的距離與時間在被打方的數值（玩家：PlayerStats「受擊反應」）；攻擊只決定等級，格擋推開距離可以另外用 DamageInfo.blockPushDistance 覆寫。
    /// </summary>
    public enum HitReaction
    {
        /// <summary>沒指定：照被打方原本的被打退規則。</summary>
        Default,
        /// <summary>小：推開一點、短硬直（只是不能移動），可立即出動作。</summary>
        Light,
        /// <summary>中：推開、硬直（不能移動也不能出動作）。</summary>
        Medium,
        /// <summary>大：推開並倒地，之後起身。</summary>
        Heavy,
        /// <summary>極大（上斬）：被擋下時後滑一大段；沒擋下時擊飛很高，落地倒地。</summary>
        Extreme,
        /// <summary>地面擊飛（拔刃斬）：擊飛，落地倒地。</summary>
        Launch,
        /// <summary>壓制（飛撲壓制）：命中後壓在地上不能操作，由攻擊方接著打（連抓）；換成別的等級的攻擊（踢開）或 IPinnable.ReleasePin 才放開。</summary>
        Pin,
        /// <summary>擊落（Dec 11，狂戰貓上斬命中擊飛後的跳劈追擊）：在空中時不再往上、以被打方的擊落速度砸回地面，落地倒地；在地上照大。</summary>
        Slam,
    }
}
