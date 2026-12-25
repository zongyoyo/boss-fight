using BossFight.Core;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的架式（`docs/boss-berserker-cat.md`「架式系統」）：刀在哪裡，就決定下一招能出什麼。
    /// T36 只有姿勢（BerserkerCatPoser）；T37 起的架式選招也用這個 enum。往後加、不要插在中間（資產存數字）。
    /// </summary>
    public enum BerserkerCatStance
    {
        /// <summary>無：刀垂身側，刀尖拖地（開場、水平斬、怒吼、收刀後）。</summary>
        None,
        /// <summary>左上：刀扛在左肩上方（架刀、反手斬）。</summary>
        LeftShoulder,
        /// <summary>右後：刀在右後方，刀尖朝後下（斜砍、落地結束、瞬刃劍氣、接住回旋擲刃）。</summary>
        RightBack,
        /// <summary>上：刀舉在面前，刀尖朝上（上斬、拔刃斬、狂嵐旋斬）。</summary>
        Overhead,
        /// <summary>丟出：空手，前傾半四足（擲刃）。</summary>
        Thrown,
        /// <summary>落地：蹲姿，刀砍入地面（跳斬）。</summary>
        Landed,
        /// <summary>回整：甩頭起身（暈眩結束）。</summary>
        Recover,
    }

    /// <summary>狂戰貓蓋在架式上的動作（BerserkerCatPoser.SetAction）。</summary>
    public enum BerserkerCatAction
    {
        /// <summary>照架式站著。</summary>
        None,
        /// <summary>踱步、逼近：走路的上半身（位移由 AI 負責，腳照實際的移動踩）。</summary>
        Pace,
        /// <summary>理毛：坐下舔左爪，刀插在右邊（上斬或拔刃斬命中擊飛後的嘲諷）。</summary>
        Groom,
        /// <summary>暈眩：單膝跪地、刀插地支撐、尾巴垂地。</summary>
        Stunned,
        /// <summary>睡覺（T45 登場）：趴在橫放地上的刀上，身體隨呼吸起伏。</summary>
        Sleep,
        /// <summary>四足衝刺：收身、伸展交替（跟著實際移動的距離）。</summary>
        Dash,
        /// <summary>墊步：小跳一步，身體往那一邊倒（BerserkerCatPoser.Sidestep）。</summary>
        Sidestep,
        /// <summary>招式被打斷：踉蹌後仰。</summary>
        Hurt,
        /// <summary>在架式裡繞著玩家走（收刀前、慢接下一招之前）：刀留在架式的位置，身體換重心（Dec 25）。</summary>
        Prowl,
        /// <summary>壓低身體、拖著刀逼近（Dec 25）。</summary>
        Stalk,
    }

    /// <summary>狂戰貓招式的揮刀姿勢（BerserkerCatPoser.movePoses，T39）。往後加、不要插在中間。</summary>
    public enum BerserkerCatMovePose
    {
        SlashRaise,
        SlashFollow,
        BackhandWindup,
        BackhandFollow,
        UpswingWindup,
        UpswingThrough,
        UpswingFollow,
        SpinWindup,
        SpinStrike,
        Stumble,
        /// <summary>擲刃後仰蓄力：刀舉到右肩後上方（T40）。</summary>
        ThrowWindup,
        /// <summary>擲刃出手：右手往前甩出、手上沒有刀。</summary>
        ThrowRelease,
        /// <summary>跳斬空中：雙手把刀舉到頭後方。</summary>
        JumpAir,
        /// <summary>跳斬劈下：蹲低、刀砍進面前的地面（跟落地架式一樣）。</summary>
        JumpChop,
        /// <summary>拔刃斬握柄：蹲低、雙手握住插在面前地上的刀。</summary>
        DrawGrip,
        /// <summary>瞬刃劍氣握柄：右手握住插在右前方地上的刀、瞄準。</summary>
        WaveGrip,
        /// <summary>瞬刃劍氣揮完：刀從右往左橫揮到左前方。</summary>
        WaveFollow,
        /// <summary>貓爪連擊左爪蓄力：左爪舉到左上方（T41，空手）。</summary>
        ClawLeftWindup,
        /// <summary>左爪揮完：左爪從左上抓到右前下方。</summary>
        ClawLeftStrike,
        /// <summary>右爪蓄力：右爪舉到右上方。</summary>
        ClawRightWindup,
        /// <summary>右爪揮完：右爪從右上抓到左前下方。</summary>
        ClawRightStrike,
        /// <summary>撲抓前身體壓低：雙爪貼地。</summary>
        ClawCrouch,
        /// <summary>撲抓：雙爪往前撲出去。</summary>
        ClawPounce,
        /// <summary>飛撲壓制伏低：整個身體壓到地上（搖臀另外由 SetHipWiggle 疊上）。</summary>
        PounceCrouch,
        /// <summary>飛撲：身體拉長、雙爪往前伸。</summary>
        PounceLeap,
        /// <summary>壓制連抓（左爪抓下去）。</summary>
        PinRakeLeft,
        /// <summary>壓制連抓（右爪抓下去）。</summary>
        PinRakeRight,
        /// <summary>踢開：上身往後、右腳往前踢。</summary>
        PinKick,
        /// <summary>撲空落地滑行：四足撐地往前滑。</summary>
        PounceSlide,
        /// <summary>怒吼起身（T42）：拄著刀甩頭、半蹲站起來。</summary>
        RoarRise,
        /// <summary>怒吼前的停頓：站直、吸氣、頭低下、刀垂在右邊。</summary>
        RoarInhale,
        /// <summary>咆哮：仰天、挺胸、雙臂往外張開。</summary>
        Roar,
        /// <summary>登場（T45）：伸懶腰，前腳往前伸、屁股翹高，右手還按著地上的刀。</summary>
        IntroStretch,
        /// <summary>登場（T45）：坐起來打哈欠，頭往後仰、張大嘴。</summary>
        IntroYawn,
        /// <summary>登場（T45）：單手把刀從地上拔起、舉到右上方（接著扛上肩 = 左上架式）。</summary>
        IntroDraw,
        /// <summary>斜砍經過：刀掃到正前方，左腳跨出去。</summary>
        SlashThrough,
        /// <summary>反手斬經過：刀在右前方，右腳正要踩下去。</summary>
        BackhandThrough,
        /// <summary>起跳：左手往上甩、刀拖在身後。</summary>
        JumpRise,
        /// <summary>劈下經過：刀越過頭頂，腿還收著。</summary>
        ChopThrough,
        /// <summary>擲刃經過：刀剛離手，手臂甩過肩膀。</summary>
        ThrowThrough,
        /// <summary>擲刃收勢：手臂甩過身體前面，身體壓在前腳上。</summary>
        ThrowSettle,
        /// <summary>左爪經過：爪子伸到正前方，左腳還在空中。</summary>
        ClawLeftThrough,
        /// <summary>右爪經過：爪子伸到正前方，右腳還在空中。</summary>
        ClawRightThrough,
        /// <summary>撲抓收勢：雙爪拍在太前面的地上，屁股還翹著。</summary>
        ClawSettle,
        /// <summary>飛撲前的停頓：整個身體往後縮、壓在後腿上。</summary>
        PounceGather,
        /// <summary>踢開前收腿：膝蓋抬到胸前。</summary>
        KickChamber,
        /// <summary>踢完踩下去：身體往前壓在那隻腳上。</summary>
        KickSettle,
        /// <summary>劍氣橫揮經過：刀在正前方偏右。</summary>
        WaveThrough,
        /// <summary>劍氣收勢：刀落下來，從身前拖回右後（直接回右後會掃過腰）。</summary>
        WaveSettle,
        /// <summary>扛肩經過：刀從臉前繞到左肩（直接扛會穿過頭）。</summary>
        ShoulderVia,
        /// <summary>升月：把刀往正上方拋出去，雙手高舉。</summary>
        MoonThrow,
        /// <summary>接回旋的刀：右手往前上方伸出去等。</summary>
        Catch,
        /// <summary>轉階段：跪著慢慢抬頭瞪過來（眼睛變紅的特寫）。</summary>
        KneelGlare,
        /// <summary>升月（墜月）：蹲低、雙手把刀拖在身後蓄力，眼睛往上瞪著玩家。</summary>
        MoonGather,
        /// <summary>擲刀上天經過：刀從後面甩到前上方，在這裡離手。</summary>
        MoonHeave,
        /// <summary>擲完：雙臂慢慢放下、挺胸仰望天空。</summary>
        MoonGaze,
        /// <summary>歸位：往後躍回場地中央。</summary>
        LeapReturn,
        /// <summary>躍到月亮前面舉刀（從下往上看的剪影）。</summary>
        MoonHang,
        /// <summary>斬月經過：刀越過頭頂。</summary>
        MoonCleaveThrough,
        /// <summary>斬月收刀：畫面上從左上砍到右下。</summary>
        MoonCleave,
        /// <summary>從天上摔下來：背朝下、手腳與刀被風往上拖。</summary>
        MoonFall,
        /// <summary>摔到地上：單膝跪地、左手與刀插進地面（接著就是頭暈的跪姿）。</summary>
        MoonSlam,
        /// <summary>拖刀衝斬（Dec 25）：起跑前壓低、刀甩到身後。</summary>
        DragGather,
        /// <summary>拖刀衝斬：到玩家面前煞住。</summary>
        DragBrake,
        /// <summary>拖刀衝斬：刀從地面掃過正前方。</summary>
        DragThrough,
        /// <summary>拖刀衝斬：斜著撩到左上。</summary>
        DragFollow,
        /// <summary>拖刀衝斬：撩完收回來。</summary>
        DragSettle,
        /// <summary>突刺：刀平拉到右腰、刀尖對著玩家。</summary>
        ThrustWindup,
        /// <summary>突刺：弓步刺到底。</summary>
        ThrustStrike,
        /// <summary>突刺：抽刀。</summary>
        ThrustSettle,
        /// <summary>肩撞：左肩甲轉到前面。</summary>
        BashWindup,
        /// <summary>肩撞：撞出去。</summary>
        BashStrike,
        /// <summary>肩撞：身體打開，刀已經拉到右後。</summary>
        BashSettle,
        /// <summary>躍肩劈：把刀從左肩頂起來。</summary>
        HopLift,
        /// <summary>躍肩劈：踮著腳往後拉滿。</summary>
        HopHang,
        /// <summary>躍肩劈：劈到一半。</summary>
        HopThrough,
        /// <summary>躍肩劈：劈進地面。</summary>
        HopLand,
        /// <summary>十字月牙：刀拉到右上。</summary>
        CrossWindup,
        /// <summary>十字月牙：第一刀中途（右上往左下）。</summary>
        CrossThroughA,
        /// <summary>十字月牙：第一刀。</summary>
        CrossFollowA,
        /// <summary>十字月牙：從左邊繞回左上。</summary>
        CrossTurn,
        /// <summary>十字月牙：第二刀中途（左上往右下）。</summary>
        CrossThroughB,
        /// <summary>十字月牙：第二刀。</summary>
        CrossFollowB,
        /// <summary>瞬身背斬：在玩家背後現身，刀平拉在右後。</summary>
        BlinkWindup,
        /// <summary>瞬身背斬：橫掃中途。</summary>
        BlinkThrough,
        /// <summary>瞬身背斬：橫掃到左邊。</summary>
        BlinkFollow,
        /// <summary>瞬身背斬：轉身收刀。</summary>
        BlinkSettle,
        /// <summary>斜砍的第一段蓄力：先往左腰拉。</summary>
        SlashGather,
        /// <summary>拔刀：第一次使勁，拔不動。</summary>
        PullStrainA,
        /// <summary>拔刀：第二次使勁。</summary>
        PullStrainB,
        /// <summary>拔刀：拔出來、刀甩到右上。</summary>
        PullFree,
        /// <summary>走路換姿勢：刀從右邊甩上去。</summary>
        FlourishUp,
        /// <summary>走路換姿勢：刀往前甩下來。</summary>
        FlourishDown,
    }

    /// <summary>尾巴的狀態（企劃書「肢體語言提示」）。</summary>
    public enum BerserkerCatTail
    {
        /// <summary>低垂慢擺：閒置、踱步。</summary>
        Low,
        /// <summary>豎直炸毛：即將出重招（上斬、水平斬、狂嵐旋斬）。</summary>
        Bristle,
    }
}

namespace BossFight.Boss
{
    /// <summary>狂戰貓的架式與選招動作的中文名稱（Console 與 Debug 面板用）。</summary>
    public static class BerserkerCatText
    {
        static string[] StanceNames => new[] { GameText.Get("debug.berserker_cat_text.stance_names.0"), GameText.Get("debug.berserker_cat_text.stance_names.1"), GameText.Get("debug.berserker_cat_text.stance_names.2"), GameText.Get("debug.berserker_cat_text.stance_names.3"), GameText.Get("debug.berserker_cat_text.stance_names.4"), GameText.Get("debug.berserker_cat_text.stance_names.5"), GameText.Get("debug.berserker_cat_text.stance_names.6") };
        static string[] RangeNames => new[] { GameText.Get("debug.berserker_cat_text.range_names.0"), GameText.Get("debug.berserker_cat_text.range_names.1"), GameText.Get("debug.berserker_cat_text.range_names.2") };

        public static string Stance(BerserkerCatStance stance)
        {
            int i = (int)stance;
            return i >= 0 && i < StanceNames.Length ? StanceNames[i] : stance.ToString();
        }

        public static string Range(BerserkerCatRange range)
        {
            int i = (int)range;
            return i >= 0 && i < RangeNames.Length ? RangeNames[i] : range.ToString();
        }

        /// <summary>「收刀／不派生」依架式的超時處理顯示成收刀、拔刀或取刀。</summary>
        public static string Timeout(BerserkerCatTimeout timeout)
        {
            switch (timeout)
            {
                case BerserkerCatTimeout.PullOut: return GameText.Get("debug.berserker_cat_text.timeout.0");
                case BerserkerCatTimeout.Retrieve: return GameText.Get("debug.berserker_cat_text.timeout.1");
                default: return GameText.Get("debug.berserker_cat_text.timeout.2");
            }
        }
    }
}
