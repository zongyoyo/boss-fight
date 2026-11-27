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
        /// <summary>踱步：原地的步伐與身體起伏（繞著玩家走的位移由 AI 負責）。</summary>
        Pace,
        /// <summary>理毛：坐下舔左爪，刀插在右邊（上斬或拔刃斬命中擊飛後的嘲諷）。</summary>
        Groom,
        /// <summary>暈眩：單膝跪地、刀插地支撐、尾巴垂地。</summary>
        Stunned,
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
        static readonly string[] StanceNames = { "無", "左上", "右後", "上", "丟出", "落地", "回整" };
        static readonly string[] RangeNames = { "近", "中", "遠" };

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
                case BerserkerCatTimeout.PullOut: return "拔刀";
                case BerserkerCatTimeout.Retrieve: return "取刀";
                default: return "收刀";
            }
        }
    }
}
