using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月的「刀月」（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」；Dec 4 使用者改了演出）：Boss prefab 的子物件，Awake 時脫離 Boss、藏起來。
    /// 刀的複本（sword，旋轉）、月（orb，直徑由招式設定）、光暈（halo）、往球心吹的紅白黑三色風（wind，粒子），以及月光：
    /// 在月亮中心的聚光燈（moonLight，即時陰影，只投渲染層 shadowLayer 的物件 = 岩板的影子網格，見 BerserkerCatSlab），照向場地中心、張角剛好蓋住整個場地。
    /// 燈可以固定在另一個位置（PinLight：升月起固定在場地中央上空，月亮膨脹的位置與墜落都不影響地上的影子）。
    /// 判定（墜月爆炸的衝擊波）的 Hitbox 也在這裡（strikeHitbox，攻擊方是 Boss 根物件），由招式開關；藏起月亮（SetOrbVisible）不會關判定。
    /// 招式（BerserkerCatMoonfallMove）每幀擺位置、設直徑、顏色與亮度；這裡只管外觀。數字（轉速、顏色、光暈倍率、燈的亮度曲線、風）是純視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoon : MonoBehaviour
    {
        [Tooltip("刀的複本（旋轉的軸心）")]
        [SerializeField] Transform sword;
        [Tooltip("月（單位球）")]
        [SerializeField] Transform orb;
        [Tooltip("月的光暈（單位球）")]
        [SerializeField] Transform halo;
        [Tooltip("月光：聚光燈、即時陰影")]
        [SerializeField] Light moonLight;
        [Tooltip("往球心吹的風（粒子，Local 模擬空間、球殼發射、負的初速往內）")]
        [SerializeField] ParticleSystem wind;
        [Tooltip("墜月的判定（蓋住整個場地）")]
        [SerializeField] Hitbox strikeHitbox;

        [Header("外觀（視覺）")]
        [Tooltip("刀的轉速（度/秒）")]
        [SerializeField] float spinSpeed = 900f;
        [Tooltip("光暈是月的幾倍大")]
        [Min(1f)] [SerializeField] float haloScale = 1.35f;
        [Tooltip("剛升起時的顏色（HDR，自發光）")]
        [SerializeField] [ColorUsage(false, true)] Color paleColor = new Color(1.6f, 1.1f, 1f, 1f);
        [Tooltip("膨脹到最大時的血紅（HDR）")]
        [SerializeField] [ColorUsage(false, true)] Color bloodColor = new Color(3.2f, 0.05f, 0.04f, 1f);
        [Tooltip("被砍下墜落時的白（HDR，特別亮）")]
        [SerializeField] [ColorUsage(false, true)] Color whiteColor = new Color(14f, 13f, 12f, 1f);
        [Tooltip("光暈的透明度倍率")]
        [Range(0f, 1f)] [SerializeField] float haloAlpha = 0.35f;
        [Tooltip("月光的亮度：0 = 剛升起、1 = 膨脹時（每響一聲鈴再往上加 bellBoost；變白時再乘 whiteBoost）")]
        [Min(0f)] [SerializeField] float lightIntensity = 900f;
        [Min(0f)] [SerializeField] float bellBoost = 0.35f;
        [Min(1f)] [SerializeField] float whiteBoost = 4f;
        [Tooltip("爆炸那一刻月光閃一下的倍率")]
        [Min(1f)] [SerializeField] float strikeFlash = 3f;
        [Tooltip("張角外多留的角度（度）")]
        [Min(0f)] [SerializeField] float coneMargin = 8f;
        [Header("風（視覺）")]
        [Tooltip("風從月面外幾倍半徑的球殼吹進來")]
        [Min(1f)] [SerializeField] float windShellScale = 2.2f;
        [Tooltip("風速 (m/s)")]
        [Min(0.1f)] [SerializeField] float windSpeed = 14f;
        [Tooltip("風最大時每秒幾道")]
        [Min(0f)] [SerializeField] float windRate = 160f;

        public Hitbox StrikeHitbox => strikeHitbox;
        public bool Visible { get; private set; }
        public Vector3 Position => transform.position;
        /// <summary>月光（燈）的位置：墜落時留在原地。</summary>
        public Vector3 LightPosition => pinned ? pinnedLight : transform.position;

        float diameter, brightness, flash, red, white = 0f;
        bool orbVisible = true, pinned;
        Vector3 aimPoint, pinnedLight;
        float coverRadius;
        MaterialPropertyBlock block;
        Renderer orbRenderer, haloRenderer;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            orbRenderer = orb != null ? orb.GetComponent<Renderer>() : null;
            haloRenderer = halo != null ? halo.GetComponent<Renderer>() : null;
            transform.SetParent(null, true);
            Hide();
        }

        /// <summary>出現在 position（刀剛擲出），月還沒長大、月光關著。</summary>
        public void Show(Vector3 position)
        {
            Visible = true;
            orbVisible = true;
            pinned = false;
            transform.position = position;
            diameter = brightness = flash = red = white = 0f;
            SetActive(true);
            SetWind(0f);
            Apply();
        }

        public void Hide()
        {
            Visible = false;
            pinned = false;
            SetActive(false);
            SetWind(0f);
            if (strikeHitbox != null && strikeHitbox.IsActive) strikeHitbox.Deactivate();
        }

        /// <summary>藏起月、刀、光暈與月光（爆炸後），判定照舊。</summary>
        public void SetOrbVisible(bool on)
        {
            orbVisible = on;
            SetActive(on && Visible);
            if (!on) SetWind(0f);
            Apply();
        }

        /// <summary>擺到 position；月光照向 groundCenter、張角蓋住半徑 radius 的場地。</summary>
        public void Place(Vector3 position, Vector3 groundCenter, float radius)
        {
            transform.position = position;
            aimPoint = groundCenter;
            coverRadius = radius;
            Apply();
        }

        /// <summary>月的直徑 (m)；0 = 只看得到刀。</summary>
        public void SetDiameter(float meters)
        {
            diameter = Mathf.Max(0f, meters);
            Apply();
        }

        /// <summary>顏色：redness 0..1 從剛升起的顏色轉成血紅，whiteness 0..1 再轉成刺眼的白。</summary>
        public void SetTint(float redness, float whiteness)
        {
            red = Mathf.Clamp01(redness);
            white = Mathf.Clamp01(whiteness);
            Apply();
        }

        /// <summary>月光的亮度：0 = 關、1 = 膨脹，之後每一聲鈴 +1。</summary>
        public void SetBrightness(float level)
        {
            brightness = Mathf.Max(0f, level);
            Apply();
        }

        /// <summary>月光留在現在的位置（地上的影子不跟著月亮變）；false = 跟著月亮。</summary>
        public void PinLight(bool on) => PinLight(on, transform.position);

        /// <summary>月光固定在 position（跟月亮分開）。</summary>
        public void PinLight(bool on, Vector3 position)
        {
            pinned = on;
            pinnedLight = position;
            Apply();
        }

        /// <summary>爆炸：月光閃一下（每幀衰減）。</summary>
        public void Flash() => flash = 1f;

        /// <summary>往球心吹的風：0 = 停、1 = 最大。</summary>
        public void SetWind(float strength)
        {
            if (wind == null) return;
            float radius = diameter * 0.5f;
            var emission = wind.emission;
            emission.rateOverTime = windRate * Mathf.Clamp01(strength);
            if (strength <= 0f || radius <= 0.01f || !Visible || !orbVisible)
            {
                if (wind.isPlaying) wind.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            float shell = radius * windShellScale;
            var shape = wind.shape;
            shape.radius = shell;
            var main = wind.main;
            main.startSpeed = -windSpeed;
            main.startLifetime = Mathf.Max(0.05f, (shell - radius * 0.85f) / windSpeed);
            if (!wind.isPlaying) wind.Play(true);
        }

        /// <summary>只藏刀（Boss 躍上刀月握刀，手上的刀出現）。</summary>
        public void SetSwordVisible(bool on)
        {
            if (sword != null) sword.gameObject.SetActive(on && Visible && orbVisible);
        }

        void Update()
        {
            if (!Visible) return;
            if (sword != null) sword.Rotate(0f, 0f, spinSpeed * Time.deltaTime, Space.Self);
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - Time.deltaTime * 2f);
                Apply();
            }
        }

        Color Tint => Color.Lerp(Color.Lerp(paleColor, bloodColor, red), whiteColor, white);

        void Apply()
        {
            Color tint = Tint;
            if (orb != null)
            {
                orb.localScale = Vector3.one * diameter;
                var r = orbRenderer;
                if (r != null)
                {
                    r.GetPropertyBlock(block);
                    float max = Mathf.Max(1f, tint.maxColorComponent);
                    block.SetColor(BaseColorId, tint / max);
                    block.SetColor(EmissionId, tint);
                    r.SetPropertyBlock(block);
                }
            }
            if (halo != null)
            {
                halo.localScale = Vector3.one * (diameter * haloScale);
                var r = haloRenderer;
                if (r != null)
                {
                    r.GetPropertyBlock(block);
                    Color c = tint * haloAlpha;
                    c.a = haloAlpha;
                    block.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(block);
                }
            }
            if (moonLight == null) return;
            Vector3 lightPos = LightPosition;
            moonLight.transform.position = lightPos;
            float level = brightness <= 1f ? brightness : 1f + (brightness - 1f) * bellBoost;
            moonLight.intensity = lightIntensity * level * Mathf.Lerp(1f, whiteBoost, white) * (1f + (strikeFlash - 1f) * flash);
            float lmax = Mathf.Max(tint.maxColorComponent, 1e-3f);
            moonLight.color = tint / lmax;
            moonLight.enabled = Visible && orbVisible && moonLight.intensity > 0f;
            Vector3 toAim = aimPoint - lightPos;
            if (toAim.sqrMagnitude < 1e-4f) return;
            moonLight.transform.rotation = Quaternion.LookRotation(toAim);
            // 張角：照到半徑 coverRadius 的整個場地（取場地邊緣上 8 個點離燈軸最大的角度）
            float maxAngle = 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 rim = aimPoint + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * coverRadius;
                maxAngle = Mathf.Max(maxAngle, Vector3.Angle(toAim, rim - lightPos));
            }
            moonLight.spotAngle = Mathf.Clamp((maxAngle + coneMargin) * 2f, 1f, 179f);
            moonLight.innerSpotAngle = moonLight.spotAngle * 0.9f;
            moonLight.range = toAim.magnitude + coverRadius * 2f;
        }

        void SetActive(bool on)
        {
            if (sword != null) sword.gameObject.SetActive(on);
            if (orb != null) orb.gameObject.SetActive(on);
            if (halo != null) halo.gameObject.SetActive(on);
            if (moonLight != null) moonLight.enabled = false;
        }
    }
}
