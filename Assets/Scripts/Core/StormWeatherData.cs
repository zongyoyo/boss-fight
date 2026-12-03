using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 雷雨天氣的數值（狂戰貓場景：熔岩山頂，`docs/boss-berserker-cat.md`「場地」）：遠處閃電的間隔、位置、閃光與雷聲。
    /// StormLightning 讀；資產在 ScriptableObjects/Boss/BerserkerCat/Weather.asset。執行期只讀不寫。
    /// 雨的粒子密度與外觀是 Builder 寫進場景的純視覺參數。
    /// </summary>
    [CreateAssetMenu(fileName = "StormWeather", menuName = "BossFight/Arena/Storm Weather")]
    public class StormWeatherData : ScriptableObject
    {
        [Header("間隔")]
        [Tooltip("開場後第一道閃電的時間（秒）")]
        [Min(0f)] public float firstDelay = 3f;
        [Tooltip("兩道閃電之間最短（秒）")]
        [Min(0.1f)] public float intervalMin = 6f;
        [Tooltip("兩道閃電之間最長（秒）")]
        [Min(0.1f)] public float intervalMax = 15f;

        [Header("閃電柱（遠處天空）")]
        [Tooltip("離場地中心最近 (m)")]
        [Min(0f)] public float distanceMin = 70f;
        [Tooltip("離場地中心最遠 (m)")]
        [Min(0f)] public float distanceMax = 110f;
        [Tooltip("閃電柱頂端的高度 (m)")]
        public float boltTop = 60f;
        [Tooltip("閃電柱底端的高度 (m，山頂下面的雲海)")]
        public float boltBottom = -18f;
        [Tooltip("閃電柱的折數")]
        [Range(3, 24)] public int boltSegments = 11;
        [Tooltip("每一折左右偏移的最大距離 (m)")]
        [Min(0f)] public float boltJitter = 5f;
        [Tooltip("分岔的數量（最多）")]
        [Range(0, 4)] public int maxBranches = 2;
        [Tooltip("閃電柱的寬 (m)")]
        [Min(0.01f)] public float boltWidth = 1.4f;
        [Tooltip("閃電柱的顏色（HDR，讓 Bloom 發光）")]
        [ColorUsage(false, true)] public Color boltColor = new Color(2.6f, 2.4f, 4f);
        [Tooltip("閃電柱亮著的時間（秒，期間會閃爍）")]
        [Min(0.01f)] public float boltTime = 0.28f;

        [Header("閃光（照亮場地）")]
        [Tooltip("閃光的燈（方向光，不投影子）強度")]
        [Min(0f)] public float flashIntensity = 1.6f;
        [Tooltip("閃光的顏色")]
        public Color flashColor = new Color(0.78f, 0.82f, 1f);
        [Tooltip("一次閃光的長度（秒，0.1–0.2）")]
        [Min(0.01f)] public float flashTime = 0.16f;
        [Tooltip("緊接著第二次閃光的機率")]
        [Range(0f, 1f)] public float doubleFlashChance = 0.5f;
        [Tooltip("第二次閃光在第一次開始後幾秒")]
        [Min(0f)] public float doubleFlashDelay = 0.12f;
        [Tooltip("墜月期間（升月到力竭）閃光與閃電柱的亮度倍率（使用者決定：照常打、暗一點）")]
        [Range(0f, 1f)] public float finisherScale = 0.4f;

        [Header("雷聲")]
        [Tooltip("閃電之後最短幾秒才打雷（越遠越晚）")]
        [Min(0f)] public float thunderDelayMin = 0.9f;
        [Tooltip("閃電之後最長幾秒才打雷")]
        [Min(0f)] public float thunderDelayMax = 2.2f;
        [Tooltip("雷聲（隨機挑一個）")]
        public AudioClip[] thunderClips = new AudioClip[0];
        [Tooltip("雷聲音量")]
        [Range(0f, 1f)] public float thunderVolume = 0.85f;
    }
}
