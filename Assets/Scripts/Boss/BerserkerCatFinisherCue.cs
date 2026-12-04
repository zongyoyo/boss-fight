namespace BossFight.Boss
{
    /// <summary>
    /// 墜月（T44）的演出提示點：BerserkerCatFinisher.OnCue 送出（第二個參數是那一段的秒數，沒有時是 0）。
    /// BattleManager 管流程狀態、音樂與慢動作，Cutscene 層的 BerserkerCatFinisherStage 管場地轉暗與閃光，BerserkerCatCameraCues 管鏡頭。往後加，不要插在中間。
    /// </summary>
    public enum BerserkerCatFinisherCue
    {
        /// <summary>觸發（目前的招打完）：開始歸位。</summary>
        Triggered,
        /// <summary>三裂的第幾次跳斬開始（秒數 = 0）。</summary>
        Crack,
        /// <summary>升月：刀擲上天，場地在這段秒數內轉暗，音樂淡出。</summary>
        MoonRise,
        /// <summary>月亮開始膨脹（Dec 4 起取代月巡；秒數 = 膨脹時間）。</summary>
        Patrol,
        /// <summary>跟 Patrol 同時送（秒數 = 膨脹時間，跑不到影子時拉長；Dec 4 起膨脹就是倒數）。</summary>
        Countdown,
        /// <summary>鈴響一聲（膨脹中，前兩聲；第三聲在膨脹結束、狂戰貓躍起時）。</summary>
        Bell,
        /// <summary>月亮墜到爆炸高度、縮成亮點（秒數 = 到爆炸的時間，BattleManager 放慢動作）。</summary>
        Judged,
        /// <summary>大爆炸：白色衝擊波從中央擴散（秒數 = 衝擊波跑到場地邊緣的時間）。</summary>
        Strike,
        /// <summary>墜月結束、Boss 落回中央力竭（秒數 = 暈眩時間）：場地恢復、音樂重新進入。</summary>
        Exhausted,
        /// <summary>被打斷（倒下、F6）：場地恢復，流程回到一般狀態。</summary>
        Aborted,
        /// <summary>膨脹結束、狂戰貓跳向月亮（Dec 4；秒數 = 跳躍＋停頓＋墜落的時間）。</summary>
        Leap,
    }
}
