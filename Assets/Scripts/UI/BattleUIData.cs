using BossFight.Core;
using UnityEngine;

namespace BossFight.UI
{
    /// <summary>戰鬥 UI 的數值與文字：Boss 血條刻度、血條動畫、出現與淡出的時間、顏色、勝敗畫面的文字。BattleUI 底下的元件都讀這一份。</summary>
    [CreateAssetMenu(menuName = "BossFight/Battle UI Data", fileName = "BattleUIData")]
    public class BattleUIData : ScriptableObject
    {
        [Header("Boss 血條")]
        [Tooltip("Boss 血條上的刻度（血量比例 0..1）：企劃書標出 50%（第二階段）與 20%（狂暴）")]
        public float[] bossHealthTicks = { 0.5f, 0.2f };
        [Tooltip("沒有開場字卡時顯示的 Boss 名稱；有字卡時用字卡上的名稱")]
        public LocText fallbackBossName = new LocText("ui_battle.fallback_boss_name");

        [Header("血條動畫（秒，真實時間）")]
        [Tooltip("扣血後淺色的「延遲扣血」停住多久才開始縮")]
        [Min(0f)] public float trailDelay = 0.5f;
        [Tooltip("延遲扣血每秒縮掉的比例（1 = 整條）")]
        [Min(0.01f)] public float trailSpeed = 0.8f;
        [Tooltip("數值改變時主條追上去的速度（每秒比例）；越大越即時")]
        [Min(0.01f)] public float fillSpeed = 6f;
        [Tooltip("耐力歸零時耐力條閃爍的秒數")]
        [Min(0f)] public float emptyFlashTime = 0.6f;
        [Tooltip("閃爍每秒幾下（耐力歸零）")]
        [Min(0.1f)] public float flashRate = 6f;

        [Header("出現與淡出（秒，真實時間）")]
        [Tooltip("HUD 淡入淡出的時間")]
        [Min(0.01f)] public float hudFadeTime = 0.35f;
        [Tooltip("Boss 血條從下方滑入的時間")]
        [Min(0.01f)] public float bossBarSlideTime = 0.6f;
        [Tooltip("Boss 血條滑入的距離（Canvas 單位，參考解析度 1920×1080）")]
        [Min(0f)] public float bossBarSlideDistance = 160f;
        [Tooltip("勝敗畫面淡入的時間")]
        [Min(0.01f)] public float resultFadeTime = 0.8f;

        [Header("鎖定標記")]
        [Tooltip("鎖定時從幾倍大縮回 1")]
        [Min(1f)] public float lockMarkerPopScale = 1.8f;
        [Tooltip("縮回 1 的時間（秒）")]
        [Min(0.01f)] public float lockMarkerPopTime = 0.15f;
        [Tooltip("呼吸縮放的幅度（0.1 = ±10%）")]
        [Range(0f, 0.5f)] public float lockMarkerPulse = 0.1f;
        [Tooltip("呼吸每秒幾下")]
        [Min(0f)] public float lockMarkerPulseRate = 1.5f;

        [Header("處決標記（Boss 頭暈中）")]
        [Tooltip("紅色圓環與中心點的顏色")]
        public Color executionMarkerColor = new Color(1f, 0.15f, 0.12f, 0.95f);
        [Tooltip("出現時從幾倍大縮回 1")]
        [Min(1f)] public float executionMarkerPopScale = 2.2f;
        [Tooltip("縮回 1 的時間（秒）")]
        [Min(0.01f)] public float executionMarkerPopTime = 0.2f;
        [Tooltip("脈動縮放的幅度（0.15 = ±15%）")]
        [Range(0f, 0.5f)] public float executionMarkerPulse = 0.15f;
        [Tooltip("脈動每秒幾下")]
        [Min(0f)] public float executionMarkerPulseRate = 2.5f;

        [Header("顏色")]
        public Color playerHealthColor = new Color(0.86f, 0.2f, 0.2f);
        public Color staminaColor = new Color(0.35f, 0.85f, 0.4f);
        [Tooltip("耐力歸零閃爍的顏色")]
        public Color staminaEmptyColor = new Color(1f, 0.85f, 0.3f);
        [Tooltip("舉盾加速回復中的耐力條")]
        public Color staminaBoostColor = new Color(0.55f, 1f, 0.95f);
        public Color bossHealthColor = new Color(0.72f, 0.18f, 0.85f);
        [Tooltip("延遲扣血（淺色）")]
        public Color trailColor = new Color(1f, 0.9f, 0.65f);
        [Tooltip("Boss 自損（大樹守衛二階段每次出招）扣掉的那一截，停留後消失")]
        public Color selfCostColor = Color.white;
        [Tooltip("玩家內傷：蓋在血條右端、下次受傷會一起扣掉的那一截（深紅色半透明）")]
        public Color internalInjuryColor = new Color(0.22f, 0f, 0.02f, 0.65f);
        public Color staggerColor = new Color(1f, 0.78f, 0.2f);
        [Tooltip("頭暈中失衡條（倒數）的顏色")]
        public Color stunnedColor = new Color(1f, 1f, 0.75f);
        [Tooltip("剩下的骨頭")]
        public Color boneColor = new Color(0.98f, 0.93f, 0.82f);
        [Tooltip("用掉的骨頭")]
        public Color boneUsedColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
        [Tooltip("骨頭下方的累積進度條（下一根骨頭）")]
        public Color boneProgressColor = new Color(0.98f, 0.8f, 0.45f);

        [Header("文字")]
        [Tooltip("頭暈中顯示在失衡條上；{0} = 處決鍵（Player/Execute 目前裝置的按鍵）")]
        public LocText stunnedLabel = new LocText("ui_battle.stunned_label");
        public LocText victoryTitle = new LocText("ui_battle.victory_title");
        [Tooltip("{0} = Boss 名稱")]
        public LocText victorySubtitle = new LocText("ui_battle.victory_subtitle");
        [Tooltip("戰敗畫面中央的大字")]
        public LocText defeatTitle = new LocText("ui_battle.defeat_title");
        [Tooltip("大字下面的中字")]
        public LocText defeatSubtitle = new LocText("ui_battle.defeat_subtitle");
        [Tooltip("戰鬥資訊下面的灰色小字；簡單模式戰敗時不顯示")]
        public LocText defeatHint = new LocText("ui_battle.defeat_hint");
        [Tooltip("戰敗的剩餘血量、戰鬥時間、挑戰次數排成一行，中間用這個隔開")]
        public LocText defeatStatsSeparator = new LocText("ui_battle.defeat_stats_separator");
        public LocText victoryButton = new LocText("ui_battle.victory_button");
        public LocText defeatButton = new LocText("ui_battle.defeat_button");
        [Tooltip("重試按鈕右邊的按鈕（勝敗共用）")]
        public LocText returnToHubButton = new LocText("ui_battle.return_to_hub_button");
        [Tooltip("只有「返回休息區」一顆按鈕時（序章）它的水平位置；0 = 置中")]
        public float singleButtonX = 0f;
        public Color victoryColor = new Color(1f, 0.85f, 0.4f);
        [Tooltip("戰敗大字剛出現的顏色")]
        public Color defeatTitleStartColor = Color.white;
        [Tooltip("戰敗大字最後變成的顏色")]
        public Color defeatColor = new Color(0.9f, 0.12f, 0.1f);
        [Tooltip("戰敗中字與戰鬥資訊的顏色")]
        public Color defeatTextColor = Color.white;
        [Tooltip("戰敗畫面最下面那行小字的顏色")]
        public Color defeatHintColor = new Color(0.6f, 0.6f, 0.6f, 1f);

        [Header("勝利畫面的首次擊敗獎勵（T24）")]
        [Tooltip("第一次擊敗時按鈕下面多一區：小標題、獎勵（一行，separator 隔開）；不是首通不顯示")]
        public LocText firstClearHeader = new LocText("ui_battle.first_clear_header");
        [Tooltip("技能點獎勵的寫法：{0} = 點數；裝備、角色用名稱")]
        public LocText firstClearSkillPointsFormat = new LocText("ui_battle.first_clear_skill_points_format");
        public LocText firstClearSeparator = new LocText("ui_battle.first_clear_separator");
        public Color firstClearHeaderColor = new Color(1f, 0.85f, 0.4f);
        public Color firstClearColor = Color.white;
        [Range(10, 120)] public int firstClearHeaderSize = 32;
        [Range(10, 120)] public int firstClearSize = 40;
        [Tooltip("小標題與獎勵那一行的高度（畫面中心 = 0；重試按鈕在 -170、高 84）")]
        public float firstClearHeaderY = -268f;
        public float firstClearY = -318f;

        [Header("戰敗畫面（真實時間）")]
        [Tooltip("畫面出現後大字維持白色多久才開始轉紅（秒）")]
        [Min(0f)] public float defeatColorDelay = 0.6f;
        [Tooltip("大字從白色轉成紅色的時間（秒）")]
        [Min(0.01f)] public float defeatColorTime = 2f;
        [Tooltip("大字的字級")]
        [Min(1)] public int defeatTitleSize = 280;
        [Tooltip("中字的字級")]
        [Min(1)] public int defeatSubtitleSize = 64;
        [Tooltip("最下面那行小字的字級")]
        [Min(1)] public int defeatHintSize = 22;
        [Tooltip("剩餘血量、戰鬥時間、挑戰次數（一行）的字級")]
        [Min(1)] public int defeatStatsSize = 22;
        [Tooltip("大字中心的高度（Canvas 單位，畫面中心 = 0、往上為正；參考解析度 1920×1080）；跟中字一起調，保持兩段間距相等")]
        public float defeatTitleY = 176f;
        [Tooltip("中字中心的高度（同上）：「菜」下緣到中字上緣、中字下緣到重試按鈕上緣（-128）兩段間距要相等")]
        public float defeatSubtitleY = -44f;
        [Tooltip("戰鬥資訊那一行的高度（同上）：重試按鈕在 -170（高 84），放在按鈕下面")]
        public float defeatStatsY = -240f;
        [Tooltip("最下面那行小字的高度（同上），接在戰鬥資訊下面")]
        public float defeatHintY = -274f;

        [Header("月落（T44：被狂戰貓的墜月即死）")]
        [Tooltip("取代戰敗大字的專屬死亡字樣（中字與簡單模式提示不顯示）")]
        public LocText moonfallTitle = new LocText("ui_battle.moonfall_title");
        [Tooltip("重試按鈕的文字（重試從第二階段開始）")]
        public LocText moonfallRetryButton = new LocText("ui_battle.moonfall_retry_button");
        public Color moonfallColor = new Color(0.78f, 0.06f, 0.08f);
        [Tooltip("月落的背景（全黑轉場）")]
        public Color moonfallBackdropColor = Color.black;
        [Min(1)] public int moonfallTitleSize = 240;
        [Tooltip("月落字樣中心的高度（同上）")]
        public float moonfallTitleY = 120f;
    }
}
