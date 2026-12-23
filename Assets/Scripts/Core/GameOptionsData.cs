using UnityEngine;

namespace BossFight.Core
{
    /// <summary>玩家設定（ESC 選單的「設定」）的預設值：第一次啟動、沒有存檔，或存檔被清掉時用。存檔後以 PlayerPrefs 為準。</summary>
    [CreateAssetMenu(menuName = "BossFight/Game Options Data", fileName = "GameOptionsData")]
    public class GameOptionsData : ScriptableObject
    {
        [Header("音量預設值（0..1）")]
        [Tooltip("主音量（AudioListener.volume）")]
        [Range(0f, 1f)] public float defaultMasterVolume = 1f;
        [Tooltip("音樂：乘在 AudioManager 的 musicVolume 上")]
        [Range(0f, 1f)] public float defaultMusicVolume = 1f;
        [Tooltip("音效：戰鬥音效、演出的 Timeline 音軌、選單試聽")]
        [Range(0f, 1f)] public float defaultSfxVolume = 1f;

        [Header("開發者模式")]
        [Tooltip("沒有存檔時開發者模式（F1–F7、F12、Debug 面板）是否開啟；關著時選單裡的開關也藏起來，要在選單輸入秘技才出現。沒有 Debug 程式的 build（見 BOSSFIGHT_DEV_TOOLS）這個值沒有作用")]
        public bool defaultDeveloperMode;
        [Tooltip("開發者模式開啟時略過序章；不會寫入序章完成紀錄。Dec 11 起開關開發者模式時一律清成關，這個值只在沒有 PlayerPrefs 時、而且開發者模式預設開著時有作用")]
        public bool defaultSkipPrologue;
        [Tooltip("開發者模式開啟時播狂戰貓的刀柄鈴聲（測試，試玩回饋 1：預設關）；沒有 Debug 程式的 build 一律不響")]
        public bool defaultBerserkerBellSound;

        [Header("視角與鏡頭")]
        [Tooltip("視角靈敏度倍率（乘在 PlayerStats、PhotoModeData 的滑鼠與搖桿靈敏度上）")]
        [Min(0f)] public float defaultLookSensitivity = 1f;
        [Min(0.01f)] public float minLookSensitivity = 0.2f;
        [Min(0.01f)] public float maxLookSensitivity = 3f;
        [Tooltip("視角上下反轉")]
        public bool defaultInvertLookY;
        [Tooltip("鏡頭震動強度（0 = 不震，1 = 打擊回饋資料原本的強度）")]
        [Range(0f, 1f)] public float defaultCameraShake = 1f;

        [Header("難度")]
        [Tooltip("沒有存檔時的難度")]
        public Difficulty defaultDifficulty = Difficulty.Hard;
    }
}
