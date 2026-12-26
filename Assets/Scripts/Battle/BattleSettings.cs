using BossFight.Core;
using BossFight.Progression;
using UnityEngine;

namespace BossFight.Battle
{
    /// <summary>戰鬥流程的數值：勝敗結算的節奏（慢動作、結算畫面出現前的等待、勝利時音樂淡出）與這場的 Boss（擊敗紀錄、首通獎勵）。BattleManager 讀。</summary>
    [CreateAssetMenu(menuName = "BossFight/Battle Settings", fileName = "BattleSettings")]
    public class BattleSettings : ScriptableObject
    {
        [Header("存檔")]
        [Tooltip("這場的 Boss（T24）：勝利時 ProgressRecorder 用它的 id 記進存檔的擊敗紀錄，第一次擊敗就發首通獎勵；留空時不記錄")]
        public BossDefinition boss;

        [Header("勝利")]
        [Tooltip("Boss 倒下後幾秒（真實時間）出現勝利畫面；這段期間玩家還能動，看 Boss 倒地")]
        [Min(0f)] public float victoryResultDelay = 2.5f;
        [Tooltip("最後一擊的慢動作倍率（Time.timeScale）；1 = 不放慢")]
        [Range(0.05f, 1f)] public float victorySlowMotionScale = 0.3f;
        [Tooltip("慢動作持續秒數（真實時間）")]
        [Min(0f)] public float victorySlowMotionTime = 0.8f;

        [Header("失敗")]
        [Tooltip("玩家倒下後幾秒（真實時間）出現失敗畫面")]
        [Min(0f)] public float defeatResultDelay = 2f;

        [Header("音樂")]
        [Tooltip("勝利時戰鬥音樂淡出的秒數（真實時間）；失敗時音樂照播（嘲諷）")]
        [Min(0f)] public float resultMusicFadeTime = 2f;
        [Tooltip("OIIA 大迴旋：每一拍音樂速度加多少（倍率）；其他 Boss 不用")]
        [Min(0f)] public float grandSpinMusicStep = 0.15f;

        [Header("終結技（T44 狂戰貓的墜月；OIIA 貓不用）")]
        [Tooltip("月球縮成亮點、大爆炸那一刻的慢動作倍率（Time.timeScale）")]
        [Range(0.05f, 1f)] public float finisherSlowMotionScale = 0.3f;
        [Tooltip("慢動作持續秒數（真實時間，企劃書 0.5 秒）")]
        [Min(0f)] public float finisherSlowMotionTime = 0.5f;
        [Tooltip("被墜月打死時畫面定格幾秒（真實時間；Dec 4 起玩家灰飛煙滅，預設 0 不定格）")]
        [Min(0f)] public float moonfallFreezeTime;
        [Tooltip("被墜月打死後（定格之後）再等幾秒顯示「月落」（真實時間，讓灰燼飄完）")]
        [Min(0f)] public float moonfallResultDelay = 2f;

        [Header("平衡面板（Debug）")]
        [Tooltip("F12「計時」頁顯示的通關時間目標（只是文字）。OIIA 貓 4:00–5:00；狂戰貓 T46 使用者定 5:00–6:00")]
        public LocText balanceTargetTime = new LocText("debug.battle.battle_settings.balance_target_time");
    }
}
