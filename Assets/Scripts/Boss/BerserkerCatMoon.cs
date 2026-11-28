using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月的「刀月」（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：Boss prefab 的子物件，Awake 時脫離 Boss、藏起來。
    /// 刀的複本（sword，旋轉）、血紅的月（orb，往外長大）、光暈（halo），以及月光：在月亮中心的聚光燈（moonLight，即時陰影，
    /// 只投渲染層 shadowLayer 的物件 = 岩板的影子方塊，見 BerserkerCatSlab），照向場地中心、張角剛好蓋住整個場地。
    /// 判定（墜月劈下）的 Hitbox 也在這裡（strikeHitbox，攻擊方是 Boss 根物件），由招式開關。
    /// 招式（BerserkerCatMoonfallMove）每幀擺位置、設大小與亮度；這裡只管外觀。數字（轉速、光暈倍率、燈的亮度曲線）是純視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoon : MonoBehaviour
    {
        [Tooltip("刀的複本（旋轉的軸心）")]
        [SerializeField] Transform sword;
        [Tooltip("血紅的月（單位球）")]
        [SerializeField] Transform orb;
        [Tooltip("月的光暈（單位球）")]
        [SerializeField] Transform halo;
        [Tooltip("月光：聚光燈、即時陰影")]
        [SerializeField] Light moonLight;
        [Tooltip("墜月劈下的判定（蓋住整個場地）")]
        [SerializeField] Hitbox strikeHitbox;

        [Header("外觀（視覺）")]
        [Tooltip("刀的轉速（度/秒）")]
        [SerializeField] float spinSpeed = 900f;
        [Tooltip("月長到最大時的直徑 (m)")]
        [Min(0f)] [SerializeField] float orbSize = 3.2f;
        [Tooltip("光暈是月的幾倍大")]
        [Min(1f)] [SerializeField] float haloScale = 1.8f;
        [Tooltip("月光的亮度：0 = 剛升起、1 = 月巡（每響一聲鈴再往上加 bellBoost）")]
        [Min(0f)] [SerializeField] float lightIntensity = 900f;
        [Min(0f)] [SerializeField] float bellBoost = 0.35f;
        [Tooltip("劈下那一刻月光閃一下的倍率")]
        [Min(1f)] [SerializeField] float strikeFlash = 3f;
        [Tooltip("張角外多留的角度（度）")]
        [Min(0f)] [SerializeField] float coneMargin = 8f;

        public Hitbox StrikeHitbox => strikeHitbox;
        public bool Visible { get; private set; }
        public Vector3 Position => transform.position;

        float size, brightness, flash;
        Vector3 aimPoint;
        float coverRadius;

        void Awake()
        {
            transform.SetParent(null, true);
            Hide();
        }

        /// <summary>出現在 position（刀剛擲出），月還沒長大、月光關著。</summary>
        public void Show(Vector3 position)
        {
            Visible = true;
            transform.position = position;
            size = brightness = flash = 0f;
            SetActive(true);
            Apply();
        }

        public void Hide()
        {
            Visible = false;
            SetActive(false);
            if (strikeHitbox != null && strikeHitbox.IsActive) strikeHitbox.Deactivate();
        }

        /// <summary>擺到 position；月光照向 groundCenter、張角蓋住半徑 radius 的場地。</summary>
        public void Place(Vector3 position, Vector3 groundCenter, float radius)
        {
            transform.position = position;
            aimPoint = groundCenter;
            coverRadius = radius;
            Apply();
        }

        /// <summary>月長大的進度 0..1（0 = 只看得到刀）。</summary>
        public void SetSize(float t)
        {
            size = Mathf.Clamp01(t);
            Apply();
        }

        /// <summary>月光的亮度：0 = 關、1 = 月巡，之後每一聲鈴 +1。</summary>
        public void SetBrightness(float level)
        {
            brightness = Mathf.Max(0f, level);
            Apply();
        }

        /// <summary>劈下：月光閃一下（每幀衰減）。</summary>
        public void Flash() => flash = 1f;

        /// <summary>只藏刀（Boss 躍上刀月握刀，手上的刀出現）。</summary>
        public void SetSwordVisible(bool on)
        {
            if (sword != null) sword.gameObject.SetActive(on && Visible);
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

        void Apply()
        {
            if (orb != null) orb.localScale = Vector3.one * (orbSize * size);
            if (halo != null) halo.localScale = Vector3.one * (orbSize * haloScale * size);
            if (moonLight == null) return;
            float level = brightness <= 1f ? brightness : 1f + (brightness - 1f) * bellBoost;
            moonLight.intensity = lightIntensity * level * (1f + (strikeFlash - 1f) * flash);
            moonLight.enabled = Visible && moonLight.intensity > 0f;
            Vector3 toAim = aimPoint - transform.position;
            if (toAim.sqrMagnitude < 1e-4f) return;
            moonLight.transform.rotation = Quaternion.LookRotation(toAim);
            // 張角：照到半徑 coverRadius 的整個場地（取場地邊緣上 8 個點離燈軸最大的角度）
            float max = 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 rim = aimPoint + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * coverRadius;
                max = Mathf.Max(max, Vector3.Angle(toAim, rim - transform.position));
            }
            moonLight.spotAngle = Mathf.Clamp((max + coneMargin) * 2f, 1f, 179f);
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
