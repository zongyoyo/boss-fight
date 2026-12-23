using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 狂戰貓場景「熔岩山頂」的佈景與天色（使用者決定：黑紅色山頂、熔岩裂痕、四周是懸崖沒有空氣牆、雷雨）。
    /// BerserkerCatSceneryBuilder（Tools > Berserker Cat > Build Scenery）照這份建場景；全部是視覺參數，玩法尺寸照舊讀 ArenaData（半徑 16.2 m）。
    /// 資產在 ScriptableObjects/Boss/BerserkerCat/Scenery.asset；改了要重跑 Build Scenery。執行期不讀。
    /// </summary>
    [CreateAssetMenu(fileName = "Scenery", menuName = "BossFight/Arena/Lava Summit")]
    public class LavaSummitData : ScriptableObject
    {
        [Tooltip("隨機種子（裂痕、岩石、遠山、邊緣起伏）")]
        public int seed = 4127;

        [Header("山頂（y = 0 的平地，走得到的範圍）")]
        [Tooltip("懸崖邊緣的平均半徑 (m)：要比 ArenaData 的半徑大，Boss 與墜月的場地才都在地上")]
        [Min(1f)] public float edgeRadius = 17.4f;
        [Tooltip("邊緣半徑的起伏 (m，±)")]
        [Min(0f)] public float edgeNoise = 0.6f;
        [Tooltip("邊緣的分段數（越多越圓）")]
        [Range(16, 256)] public int edgeSegments = 96;
        [Tooltip("地面網格一圈的寬度 (m)")]
        [Min(0.5f)] public float ringStep = 1.7f;

        [Header("南側岩台（入口）")]
        [Tooltip("岩台的方向（度，0 = 北、順時針；玩家從南側 180° 進場）")]
        public float ledgeAngle = 180f;
        [Tooltip("岩台的半張角（度）")]
        [Range(1f, 60f)] public float ledgeHalfAngle = 15f;
        [Tooltip("岩台尖端離中心 (m)")]
        [Min(1f)] public float ledgeReach = 21f;

        [Header("懸崖")]
        [Tooltip("懸崖每一圈的高度 (m，0 = 山頂邊緣，往下)")]
        public float[] cliffDepths = { 0f, -1.1f, -4.5f, -11f, -21f, -34f, -52f };
        [Tooltip("每一圈往內縮 (m)：上寬下窄，掉下去的人看得到底下是空的")]
        public float[] cliffInsets = { 0f, 0.3f, 1.1f, 2.6f, 5f, 8.5f, 13f };
        [Tooltip("懸崖每一圈的隨機起伏 (m)")]
        [Min(0f)] public float cliffJitter = 0.9f;

        [Header("熔岩裂痕（純視覺，沒有傷害）")]
        [Tooltip("山頂上的主裂痕條數")]
        [Range(0, 60)] public int crackCount = 11;
        [Tooltip("每條裂痕的折數")]
        public Vector2Int crackSteps = new Vector2Int(5, 11);
        [Tooltip("每一折的長度 (m)")]
        public Vector2 crackStepLength = new Vector2(0.9f, 1.8f);
        [Tooltip("裂痕寬度 (m)")]
        public Vector2 crackWidth = new Vector2(0.08f, 0.2f);
        [Tooltip("每一折長出分岔的機率")]
        [Range(0f, 1f)] public float crackBranchChance = 0.22f;
        [Tooltip("外圍暗紅光暈是裂痕寬的幾倍")]
        [Min(1f)] public float haloWidthScale = 2.8f;
        [Tooltip("裂痕中心離場地中心最近 (m)：中央留一塊乾淨的地")]
        [Min(0f)] public float crackInnerRadius = 3f;
        [Tooltip("從懸崖邊往下流的熔岩瀑布條數")]
        [Range(0, 40)] public int lavaFalls = 9;
        [Tooltip("裂痕核心的顏色（HDR，讓 Bloom 發光）")]
        [ColorUsage(false, true)] public Color lavaCore = new Color(3.2f, 0.62f, 0.1f);
        [Tooltip("裂痕光暈的顏色（HDR）")]
        [ColorUsage(false, true)] public Color lavaHalo = new Color(0.7f, 0.07f, 0.02f);
        [Tooltip("熔岩脈動的速度（每秒幾下）")]
        [Min(0f)] public float lavaPulseRate = 0.35f;
        [Tooltip("熔岩脈動的幅度（亮度 ±比例）")]
        [Range(0f, 1f)] public float lavaPulseAmount = 0.3f;
        [Tooltip("火星粒子每秒幾顆")]
        [Min(0f)] public float emberRate = 7f;

        [Tooltip("岩石（地面、懸崖、岩柱、岩刺、遠山）的色票材質上再乘的顏色：把色票的深灰壓成黑紅")]
        public Color rockTint = new Color(1f, 0.74f, 0.68f);

        [Header("懸崖外的岩石（正式模型，沒有碰撞，站不上去）")]
        [Tooltip("玄武岩柱叢的數量（SM_Basalt_A..C）")]
        [Range(0, 40)] public int basaltCount = 15;
        [Tooltip("岩柱叢的縮放")]
        public Vector2 basaltScale = new Vector2(0.85f, 1.2f);
        [Tooltip("岩柱叢上下錯開 (m)")]
        public Vector2 basaltHeight = new Vector2(-1.6f, 0.4f);
        [Tooltip("岩石的表面離懸崖邊緣至少 (m)：掉下去的玩家從這個空隙落下，目送的鏡頭才不會被岩石擋住")]
        [Min(0f)] public float rockEdgeGap = 1.8f;
        [Tooltip("岩柱叢除了空隙以外再往外多少 (m)")]
        public Vector2 basaltOffset = new Vector2(0f, 6f);
        [Tooltip("岩柱叢的表面離懸崖邊緣不到這個距離 (m) 時，頂端壓到 nearRockTop 以下：玩家背對懸崖時鏡頭會退到那裡")]
        [Min(0f)] public float cameraClearance = 5.5f;
        [Tooltip("靠近懸崖的岩柱叢最高到哪裡 (m，0 = 山頂地面)")]
        public float nearRockTop = 0.5f;
        [Tooltip("岩石上裂縫的顏色（HDR）：比地上的裂痕暗一點，細線才不會被 Bloom 洗成黃色")]
        [ColorUsage(false, true)] public Color rockLava = new Color(1.7f, 0.3f, 0.05f);
        [Tooltip("外圈大岩刺的數量（SM_LavaSpire_A..C，尖端彎向場地）")]
        [Range(0, 30)] public int spireCount = 9;
        [Tooltip("岩刺的縮放")]
        public Vector2 spireScale = new Vector2(1f, 1.5f);
        [Tooltip("岩刺（中心）離懸崖邊緣 (m)：比戰鬥鏡頭拉遠的距離大，才不會擋在鏡頭與玩家中間")]
        public Vector2 spireOffset = new Vector2(21f, 28f);
        [Tooltip("岩石不放在岩台方向的這個角度內（度），入口的視野才乾淨")]
        [Range(0f, 90f)] public float rockLedgeClearance = 24f;

        [Header("破碎神殿（沒有碰撞；墜月時鏡頭會退到離中心約 29 m，高的東西都要在那之外）")]
        [Tooltip("斷柱殘段（SM_TempleColonnade，石台中心）離場地中心 (m)")]
        [Min(30f)] public float templeRadius = 33.5f;
        [Tooltip("斷柱殘段的方位：從巨貓石像往兩側各幾度；越後面的越殘破")]
        public float[] templeAngles = { 27f, 49f, 71f, 94f, 118f };
        [Tooltip("巨貓石像離場地中心 (m)，在入口的正對面")]
        [Min(30f)] public float statueRadius = 42f;
        [Tooltip("巨貓石像的縮放")]
        [Min(0.1f)] public float statueScale = 1.2f;
        [Tooltip("岩刺不放在石像方向的這個角度內（度）")]
        [Range(0f, 60f)] public float statueClearance = 17f;
        [Tooltip("懸崖邊每幾個岩柱叢換成一個神殿碎塊（SM_TempleRuin）；0 = 不放")]
        [Range(0, 10)] public int ruinEvery = 3;
        [Tooltip("神殿石頭的色票材質上再乘的顏色：比岩石亮一點，才跟黑色山體分得開")]
        public Color templeTint = new Color(1.5f, 1.2f, 1.08f);

        [Header("遠山")]
        [Tooltip("遠山數量")]
        [Range(0, 60)] public int peakCount = 14;
        [Tooltip("離中心的距離 (m)")]
        public Vector2 peakDistance = new Vector2(115f, 190f);
        [Tooltip("山頂高度 (m)")]
        public Vector2 peakHeight = new Vector2(-6f, 26f);
        [Tooltip("山腳半徑 (m)")]
        public Vector2 peakRadius = new Vector2(34f, 58f);
        [Tooltip("有熔岩的火山數量（其他是死火山）")]
        [Range(0, 20)] public int glowingPeaks = 4;

        [Header("雲海（山頂下面）")]
        [Tooltip("雲海的高度 (m)")]
        public float cloudHeight = -24f;
        [Tooltip("雲海半徑 (m)")]
        [Min(10f)] public float cloudRadius = 450f;
        [Tooltip("遠處雲海的顏色")]
        public Color cloudColor = new Color(0.1f, 0.07f, 0.08f);
        [Tooltip("山腳下被熔岩映紅的雲")]
        public Color cloudGlowColor = new Color(0.45f, 0.08f, 0.03f);
        [Tooltip("映紅的範圍半徑 (m)")]
        [Min(1f)] public float cloudGlowRadius = 60f;

        [Header("天色")]
        public Color sunColor = new Color(0.78f, 0.6f, 0.58f);
        [Min(0f)] public float sunIntensity = 1.1f;
        [Tooltip("主光的仰角與方位（度）")]
        public Vector2 sunAngles = new Vector2(52f, 205f);
        public Color skyTopColor = new Color(0.035f, 0.035f, 0.045f);
        [Tooltip("地平線＝霧的顏色")]
        public Color fogColor = new Color(0.3f, 0.13f, 0.11f);
        public Color skyBottomColor = new Color(0.2f, 0.05f, 0.03f);
        [Min(0f)] public float fogDensity = 0.008f;
        public Color ambientSky = new Color(0.3f, 0.23f, 0.27f);
        public Color ambientEquator = new Color(0.36f, 0.19f, 0.15f);
        public Color ambientGround = new Color(0.5f, 0.17f, 0.08f);
        [Header("狂戰貓的補光（渲染層分開，只照狂戰貓，不照地面與玩家）")]
        [Tooltip("正面主光")] public Color bossKeyColor = new Color(1f, 0.82f, 0.72f);
        [Min(0f)] public float bossKeyIntensity = 1.6f;
        [Tooltip("主光的仰角與方位（度）")] public Vector2 bossKeyAngles = new Vector2(38f, 20f);
        [Tooltip("背後的輪廓光（像被熔岩映紅）")] public Color bossRimColor = new Color(1f, 0.38f, 0.16f);
        [Min(0f)] public float bossRimIntensity = 2.2f;
        [Tooltip("輪廓光的仰角與方位（度）")] public Vector2 bossRimAngles = new Vector2(18f, 215f);
        [Header("曝光與 Bloom")]
        [Tooltip("整體曝光補償（後處理 StormVolume 的 Post Exposure，EV；0 = 不補）")]
        [Range(-2f, 2f)] public float postExposure = 0.5f;
        [Tooltip("後處理的 Bloom（熔岩發光）")]
        [Min(0f)] public float bloomIntensity = 0.85f;
        [Min(0f)] public float bloomThreshold = 0.95f;

        [Header("雨（跟著主鏡頭）")]
        [Tooltip("每秒幾滴")]
        [Min(0f)] public float rainRate = 1100f;
        [Tooltip("落下速度 (m/s)")]
        [Min(0.1f)] public float rainSpeed = 24f;
        [Tooltip("雨區的寬 (m)")]
        [Min(1f)] public float rainArea = 34f;
        [Tooltip("雨絲的長度 (m)")]
        [Min(0.05f)] public float rainLength = 0.65f;
        [Tooltip("雨被風吹的水平速度 (m/s，往東為正)")]
        public float rainWind = 2.5f;
        public Color rainColor = new Color(0.72f, 0.76f, 0.88f, 0.32f);
    }
}
