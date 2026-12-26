using System;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 競技場天色的兩組外觀：開場前的「暴風雨前」與開場第 3 鏡之後一直維持的「暴風雨」。ArenaAtmosphere 依進度在兩組之間插值。
    /// 兩組的 Skybox 要用同一個 shader（Skybox/Procedural），才能逐格插值。全是視覺數值；資產在 Assets/ScriptableObjects/Arena/Atmosphere.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "Atmosphere", menuName = "BossFight/Arena/Atmosphere Data")]
    public class AtmosphereData : ScriptableObject
    {
        [Serializable]
        public struct Look
        {
            [Tooltip("天空盒（BossFight/Sky Gradient；兩組要用同一個 shader 才能漸變）")]
            public Material skybox;
            [Tooltip("主光源顏色")]
            public Color sunColor;
            [Tooltip("主光源強度")]
            [Min(0f)] public float sunIntensity;
            [Tooltip("環境光（Trilight）：天空、地平線、地面")]
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            [Tooltip("霧色（指數平方霧）；取天空地平線附近的顏色，遠林才會融進天空")]
            public Color fogColor;
            [Tooltip("霧的濃度（指數平方）：0.042 時 15 m 外約剩 67%、20 m 約 50%、30 m 約 20%；0 = 不開霧")]
            [Min(0f)] public float fogDensity;
            [Tooltip("雨量（1 = 下面的 rainRate）")]
            [Range(0f, 1f)] public float rain;
            [Tooltip("空地月光的亮度比例（1 = 下面的 poolIntensity）")]
            [Range(0f, 1f)] public float pool;
        }

        [Tooltip("開場前：暴風雨前的黃昏")]
        public Look calm;
        [Tooltip("暴風雨：開場第 3 鏡之後與戰鬥中")]
        public Look storm;

        [Header("雷雲")]
        [Tooltip("還沒聚集時，雷雲離場地中心的距離是聚集後的幾倍")]
        [Min(1f)] public float cloudScatter = 3f;
        [Tooltip("還沒聚集時的大小比例")]
        [Range(0f, 1f)] public float cloudStartScale = 0.35f;
        [Tooltip("雲繞著場地慢慢飄的速度（度/秒）")]
        public float cloudDrift = 0.8f;
        [Tooltip("雲的數量")]
        [Range(0, 60)] public int cloudCount = 34;
        [Tooltip("聚集後離場地中心的距離範圍 (m)")]
        public Vector2 cloudRing = new Vector2(14f, 72f);
        [Tooltip("雲底的高度範圍 (m)；越外圈越低，才會從樹冠上方露出來")]
        public Vector2 cloudHeight = new Vector2(36f, 25f);
        [Tooltip("雲的大小範圍")]
        public Vector2 cloudScale = new Vector2(1.15f, 1.75f);
        public Color cloudUnder = new Color(0.045f, 0.055f, 0.085f);
        public Color cloudSide = new Color(0.11f, 0.14f, 0.2f);
        public Color cloudTop = new Color(0.3f, 0.37f, 0.5f);
        [ColorUsage(false, true)] public Color cloudFlash = new Color(0.5f, 0.58f, 0.85f);

        [Header("雨與風")]
        [Tooltip("暴風雨時每秒的雨絲數")]
        [Min(0f)] public float rainRate = 1500f;
        [Min(1f)] public float rainSpeed = 21f;
        [Tooltip("雨區的邊長 (m)，跟著主鏡頭")]
        [Min(1f)] public float rainArea = 28f;
        [Tooltip("風把雨吹斜的速度 (m/s)")]
        public float rainWind = 4.5f;
        [Min(0.05f)] public float rainLength = 0.85f;
        public Color rainColor = new Color(0.68f, 0.78f, 1f, 0.3f);
        [Tooltip("雨滴打在場地上的小水環，每秒幾個")]
        [Min(0f)] public float splashRate = 260f;
        public Color splashColor = new Color(0.7f, 0.82f, 1f, 0.35f);
        [Tooltip("被風吹過場地的落葉，每秒幾片")]
        [Min(0f)] public float leafRate = 9f;
        public Color leafColor = new Color(0.16f, 0.2f, 0.12f);

        [Header("場地邊緣的地面霧")]
        [Tooltip("霧團數；只在撞牆圈附近，不進場地中央")]
        [Range(0, 80)] public int mistCount = 34;
        public Vector2 mistRing = new Vector2(12.5f, 19f);
        public Vector2 mistSize = new Vector2(5f, 9f);
        public Color mistColor = new Color(0.4f, 0.48f, 0.62f, 0.1f);

        [Header("遠雷閃的時候")]
        [Tooltip("天空加上的顏色")]
        [ColorUsage(false, true)] public Color flashSky = new Color(0.3f, 0.36f, 0.52f);
        [Tooltip("霧加上的顏色：樹林會變成亮背景前的剪影")]
        [ColorUsage(false, true)] public Color flashFog = new Color(0.2f, 0.24f, 0.34f);

        [Header("空地的月光（從正上方打下來的聚光燈，讓場地中央全場最亮）")]
        public Color poolColor = new Color(0.66f, 0.77f, 1f);
        [Min(0f)] public float poolIntensity = 130f;
        [Min(1f)] public float poolHeight = 18f;
        [Range(1f, 179f)] public float poolAngle = 88f;

        [Header("漩渦（OIIA 大迴旋；ArenaAtmosphere.SetWhirl）")]
        [Tooltip("雲繞著場地中心轉的速度（度/秒）：最內圈、最外圈")]
        public Vector2 whirlCloudSpeed = new Vector2(46f, 16f);
        [Tooltip("雲往中間收多少（0.3 = 離中心近三成）")]
        [Range(0f, 0.9f)] public float whirlPull = 0.22f;
        [Tooltip("雲縮小多少（1 = 全部被捲走，只剩大迴旋的雲渦）")]
        [Range(0f, 1f)] public float whirlShrink = 1f;
        [Tooltip("雨被捲著橫飛的速度 (m/s)")]
        [Min(0f)] public float whirlRain = 19f;
        [Tooltip("雲的底面、側面、上面變成的顏色")]
        public Color whirlCloudUnder = new Color(0.05f, 0.012f, 0.02f);
        public Color whirlCloudSide = new Color(0.2f, 0.03f, 0.04f);
        public Color whirlCloudTop = new Color(0.42f, 0.09f, 0.1f);
        [Tooltip("天空、地平線與霧變成的顏色")]
        public Color whirlSkyTop = new Color(0.05f, 0.008f, 0.018f);
        public Color whirlSkyHorizon = new Color(0.24f, 0.05f, 0.06f);
        public Color whirlFog = new Color(0.15f, 0.045f, 0.06f);
        [Tooltip("空地月光變成的顏色")]
        public Color whirlPool = new Color(1f, 0.42f, 0.36f);

        [Header("只照 Boss 的補光（渲染層 ArtTools.BossLightLayer）")]
        public Color bossKeyColor = new Color(0.8f, 0.88f, 1f);
        [Min(0f)] public float bossKeyIntensity = 0.7f;
        [Tooltip("俯角與方位（度）")]
        public Vector2 bossKeyAngles = new Vector2(38f, 20f);
        public Color bossRimColor = new Color(0.7f, 0.6f, 1f);
        [Min(0f)] public float bossRimIntensity = 0.55f;
        public Vector2 bossRimAngles = new Vector2(25f, 200f);

        [Header("後處理（StormVolume，疊在基礎後處理上）")]
        public float postExposure = 0.15f;
        [Range(-100f, 100f)] public float contrast = 10f;
        [Range(-100f, 100f)] public float saturation = -6f;
        [Min(0f)] public float bloomIntensity = 0.55f;
        [Min(0f)] public float bloomThreshold = 1f;
        [Range(0f, 1f)] public float vignette = 0.26f;
    }
}
