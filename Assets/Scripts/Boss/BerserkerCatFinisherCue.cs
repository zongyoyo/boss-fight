namespace BossFight.Boss
{
    /// <summary>
    /// 墜月（T44）的演出提示點：BerserkerCatFinisher.OnCue 送出（第二個參數是那一段的秒數，沒有時是 0）。
    /// BattleManager 管流程狀態、音樂與慢動作，Cutscene 層的 BerserkerCatFinisherStage 管場地轉暗與紅光。往後加，不要插在中間。
    /// </summary>
    public enum BerserkerCatFinisherCue
    {
        /// <summary>觸發（目前的招打完）：開始歸位。</summary>
        Triggered,
        /// <summary>三裂的第幾次跳斬開始（秒數 = 0）。</summary>
        Crack,
        /// <summary>升月：刀擲上天，場地在這段秒數內轉暗，音樂淡出。</summary>
        MoonRise,
        /// <summary>月巡開始（秒數 = 月巡長度）。</summary>
        Patrol,
        /// <summary>墜月倒數開始（秒數 = 這次的倒數，跑不到影子時拉長）。</summary>
        Countdown,
        /// <summary>鈴響一聲（倒數中，前兩聲）。</summary>
        Bell,
        /// <summary>第三聲鈴：判定完、Boss 躍上刀月（秒數 = 到劈下的時間，BattleManager 放慢動作）。</summary>
        Judged,
        /// <summary>血紅月牙劈下（紅光掃過全場）。</summary>
        Strike,
        /// <summary>墜月結束、Boss 落回中央力竭（秒數 = 暈眩時間）：場地恢復、音樂重新進入。</summary>
        Exhausted,
        /// <summary>被打斷（倒下、F6）：場地恢復，流程回到一般狀態。</summary>
        Aborted,
    }
}
