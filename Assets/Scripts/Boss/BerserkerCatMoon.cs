using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月的「刀月」（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：Boss prefab 的子物件，Awake 時脫離 Boss、藏起來。
    /// 刀的複本（sword，往上飛時旋轉），以及血月的模型 orb（單位大小、直徑由招式設定）：一片片的外殼 shell、三組裂痕 cracks、裡面的核心 core、背後的符文環 rings。
    /// 每響一聲鐘多亮一組裂痕與一段符文環（SetCracks、SetRunes）；月亮慢慢轉向玩家（FaceTowards）；墜落時外殼炸開往外飛（Shatter），只剩白熱的核心。
    /// 月光：聚光燈（moonLight，即時陰影，只投渲染層 shadowLayer 的物件 = 岩板的影子網格，見 BerserkerCatSlab），照向場地中心、張角剛好蓋住整個場地。
    /// 燈可以固定在另一個位置（PinLight：升月起固定在場地中央上空，月亮的位置與墜落都不影響地上的影子）。
    /// 判定（墜月爆炸的衝擊波）的 Hitbox 也在這裡（strikeHitbox，攻擊方是 Boss 根物件），由招式開關；藏起月亮（SetOrbVisible）不會關判定。
    /// 天空與爆炸的特效在同一個節點底下的 BerserkerCatMoonSky、BerserkerCatMoonBlast。這裡只管外觀，數字是純視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatMoon : MonoBehaviour
    {
        [Tooltip("刀的複本（旋轉的軸心）")]
        [SerializeField] Transform sword;
        [Tooltip("血月的根（單位大小，底下是外殼、裂痕、核心、符文環）")]
        [SerializeField] Transform orb;
        [Tooltip("外殼的每一片（軸心在自己的中心）")]
        [SerializeField] Renderer[] shell = new Renderer[0];
        [Tooltip("三組裂痕：每響一聲鐘多亮一組")]
        [SerializeField] Renderer[] cracks = new Renderer[0];
        [Tooltip("外殼裡面的核心；墜落時只剩它")]
        [SerializeField] Renderer core;
        [Tooltip("背後的符文環，三段：每響一聲鐘多亮一段")]
        [SerializeField] Renderer[] rings = new Renderer[0];
        [Tooltip("月光：聚光燈、即時陰影")]
        [SerializeField] Light moonLight;
        [Tooltip("天空的特效（雲渦、漣漪、拖尾）")]
        [SerializeField] BerserkerCatMoonSky sky;
        [Tooltip("斬月、吸入、爆炸的特效")]
        [SerializeField] BerserkerCatMoonBlast blast;
        [Tooltip("墜月的判定（蓋住整個場地）")]
        [SerializeField] Hitbox strikeHitbox;

        [Header("外觀（視覺）")]
        [Tooltip("刀的轉速（度/秒）")]
        [SerializeField] float spinSpeed = 1440f;
        [Tooltip("飛上去的刀放大幾倍（遠遠的才看得到）")]
        [Min(0.1f)] [SerializeField] float swordScale = 1.6f;
        [Tooltip("月亮轉向玩家的平滑時間（秒）")]
        [Min(0.01f)] [SerializeField] float faceSmoothTime = 0.6f;
        [Tooltip("剛綻開時的顏色（乘在模型的顏色上，自己發光）")]
        [SerializeField] [ColorUsage(false, true)] Color paleColor = new Color(1.5f, 1.15f, 1.05f, 1f);
        [Tooltip("最後的血紅（HDR）")]
        [SerializeField] [ColorUsage(false, true)] Color bloodColor = new Color(2.6f, 0.13f, 0.1f, 1f);
        [Tooltip("裂痕、符文環亮起來的顏色（HDR）")]
        [SerializeField] [ColorUsage(false, true)] Color glowColor = new Color(6.5f, 0.42f, 0.2f, 1f);
        [Tooltip("還沒亮的符文環")]
        [SerializeField] [ColorUsage(false, true)] Color dimColor = new Color(0.16f, 0.02f, 0.02f, 1f);
        [Tooltip("被斬開、墜落時的白（HDR，特別亮）")]
        [SerializeField] [ColorUsage(false, true)] Color whiteColor = new Color(14f, 12f, 10f, 1f);
        [Tooltip("裂痕、符文環亮起的速度（每秒）")]
        [Min(0.1f)] [SerializeField] float lightUpSpeed = 5f;

        [Header("外殼炸開（視覺）")]
        [Tooltip("碎片往外飛的速度（m/s，最慢到最快）")]
        [SerializeField] Vector2 shardSpeed = new Vector2(9f, 22f);
        [Min(0f)] [SerializeField] float shardGravity = 14f;
        [Tooltip("碎片的轉速（度/秒）")]
        [Min(0f)] [SerializeField] float shardSpin = 220f;
        [Tooltip("碎片燒完、縮小消失的時間（秒）")]
        [Min(0.05f)] [SerializeField] float shardLife = 1.1f;

        [Header("月光（視覺）")]
        [Tooltip("亮度 1 時的強度（每響一聲鐘再往上加 tollBoost；變白時再乘 whiteBoost）")]
        [Min(0f)] [SerializeField] float lightIntensity = 1500f;
        [Min(0f)] [SerializeField] float tollBoost = 0.45f;
        [Min(1f)] [SerializeField] float whiteBoost = 3f;
        [Tooltip("爆炸那一刻月光閃一下的倍率")]
        [Min(1f)] [SerializeField] float strikeFlash = 3f;
        [Tooltip("張角外多留的角度（度）")]
        [Min(0f)] [SerializeField] float coneMargin = 8f;

        public Hitbox StrikeHitbox => strikeHitbox;
        public BerserkerCatMoonSky Sky => sky;
        public BerserkerCatMoonBlast Blast => blast;
        /// <summary>月亮的模型（斬月的刀痕跟著它）。</summary>
        public Transform Orb => orb;
        /// <summary>往上飛的刀（螺旋火星跟著它）。</summary>
        public Transform Sword => sword;
        public bool Visible { get; private set; }
        public Vector3 Position => transform.position;
        /// <summary>月光（燈）的位置：墜落時留在原地。</summary>
        public Vector3 LightPosition => pinned ? pinnedLight : transform.position;

        struct Shard
        {
            public Vector3 home, homeScale, velocity, axis;
            public Quaternion homeRotation;
            public float spin;
        }

        float diameter, brightness, flash, red, white, faceVelocity, shardAge = -1f, shardScale = 1f;
        float crackTarget, runeTarget;
        float[] crackLevel = new float[0], runeLevel = new float[0];
        Shard[] shards = new Shard[0];
        Vector3 orbScale = Vector3.one;
        bool orbVisible = true, pinned;
        Vector3 aimPoint, pinnedLight;
        float coverRadius;
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            crackLevel = new float[cracks.Length];
            runeLevel = new float[rings.Length];
            shards = new Shard[shell.Length];
            for (int i = 0; i < shell.Length; i++)
            {
                if (shell[i] == null) continue;
                shards[i].home = shell[i].transform.localPosition;
                shards[i].homeRotation = shell[i].transform.localRotation;
                shards[i].homeScale = shell[i].transform.localScale;
            }
            if (orb != null) orbScale = orb.localScale;
            transform.SetParent(null, true);
            Hide();
        }

        /// <summary>出現在 position（刀剛擲出），月還沒綻開、月光關著。</summary>
        public void Show(Vector3 position)
        {
            Visible = true;
            orbVisible = true;
            pinned = false;
            transform.SetPositionAndRotation(position, Quaternion.identity);
            diameter = brightness = flash = red = white = faceVelocity = 0f;
            crackTarget = runeTarget = 0f;
            System.Array.Clear(crackLevel, 0, crackLevel.Length);
            System.Array.Clear(runeLevel, 0, runeLevel.Length);
            Reassemble();
            SetActive(true);
            Apply();
        }

        public void Hide()
        {
            Visible = false;
            pinned = false;
            Reassemble();
            SetActive(false);
            if (strikeHitbox != null && strikeHitbox.IsActive) strikeHitbox.Deactivate();
        }

        /// <summary>藏起月、刀與月光（爆炸後），判定與特效照舊；飛散中的外殼讓它們燒完。</summary>
        public void SetOrbVisible(bool on)
        {
            orbVisible = on;
            SetActive(on && Visible);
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

        /// <summary>月亮正面慢慢轉向 point（水平）；instant = 立刻。</summary>
        public void FaceTowards(Vector3 point, bool instant)
        {
            if (orb == null) return;
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.25f) return;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float yaw = instant ? want : Mathf.SmoothDampAngle(orb.eulerAngles.y, want, ref faceVelocity, faceSmoothTime);
            orb.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>月的直徑 (m)；0 = 只看得到刀。</summary>
        public void SetDiameter(float meters)
        {
            diameter = Mathf.Max(0f, meters);
            Apply();
        }

        /// <summary>顏色：redness 0..1 從剛綻開的顏色轉成血紅，whiteness 0..1 裂痕與核心再轉成刺眼的白。</summary>
        public void SetTint(float redness, float whiteness)
        {
            red = Mathf.Clamp01(redness);
            white = Mathf.Clamp01(whiteness);
            Apply();
        }

        /// <summary>亮到第幾組裂痕（0..3，慢慢亮起來）。</summary>
        public void SetCracks(float level) => crackTarget = level;

        /// <summary>亮到第幾段符文環（0..3）。</summary>
        public void SetRunes(float level) => runeTarget = level;

        /// <summary>月光的亮度：0 = 關、1 = 膨脹，之後每一聲鐘 +1。</summary>
        public void SetBrightness(float level)
        {
            brightness = Mathf.Max(0f, level);
            Apply();
        }

        /// <summary>月光固定在 position（跟月亮分開）；false = 跟著月亮。</summary>
        public void PinLight(bool on, Vector3 position)
        {
            pinned = on;
            pinnedLight = position;
            Apply();
        }

        /// <summary>爆炸：月光閃一下（每幀衰減）。</summary>
        public void Flash() => flash = 1f;

        /// <summary>只藏刀（綻開成月亮、狂戰貓拿回刀）。</summary>
        public void SetSwordVisible(bool on)
        {
            if (sword != null) sword.gameObject.SetActive(on && Visible && orbVisible);
        }

        /// <summary>外殼炸開：每一片從現在的位置往外飛、往下掉、燒完消失；裂痕與符文環立刻不見，只剩核心。</summary>
        public void Shatter()
        {
            if (orb == null || shardAge >= 0f) return;
            shardAge = 0f;
            Vector3 center = transform.position;
            for (int i = 0; i < shell.Length; i++)
            {
                if (shell[i] == null) continue;
                Vector3 outward = shell[i].transform.position - center;
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Random.onUnitSphere;
                shell[i].transform.SetParent(null, true);
                shards[i].velocity = outward * Random.Range(shardSpeed.x, shardSpeed.y) + Vector3.up * 3f;
                shards[i].axis = Random.onUnitSphere;
                shards[i].spin = Random.Range(0.4f, 1f) * shardSpin;
            }
            foreach (var c in cracks) if (c != null) c.enabled = false;
            foreach (var r in rings) if (r != null) r.enabled = false;
        }

        // 外殼裝回月亮上（下一次用、收掉時）
        void Reassemble()
        {
            shardAge = -1f;
            for (int i = 0; i < shell.Length; i++)
            {
                if (shell[i] == null || orb == null) continue;
                var t = shell[i].transform;
                t.SetParent(orb, false);
                t.localPosition = shards[i].home;
                t.localRotation = shards[i].homeRotation;
                t.localScale = shards[i].homeScale;
                shell[i].enabled = true;
            }
            foreach (var r in rings) if (r != null) r.enabled = true;
        }

        void OnDestroy()
        {
            foreach (var s in shell) if (s != null && s.transform.parent == null) Destroy(s.gameObject);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (shardAge >= 0f) StepShards(dt);
            if (!Visible) return;
            if (sword != null && sword.gameObject.activeSelf) sword.Rotate(0f, 0f, spinSpeed * dt, Space.Self);
            bool changed = StepLevels(crackLevel, crackTarget, dt);
            changed |= StepLevels(runeLevel, runeTarget, dt);
            if (flash > 0f)
            {
                flash = Mathf.Max(0f, flash - dt * 2f);
                changed = true;
            }
            if (changed) Apply();
        }

        bool StepLevels(float[] levels, float target, float dt)
        {
            bool changed = false;
            for (int i = 0; i < levels.Length; i++)
            {
                float want = Mathf.Clamp01(target - i);
                if (Mathf.Approximately(levels[i], want)) continue;
                levels[i] = Mathf.MoveTowards(levels[i], want, lightUpSpeed * dt);
                changed = true;
            }
            return changed;
        }

        void StepShards(float dt)
        {
            shardAge += dt;
            float u = Mathf.Clamp01(shardAge / shardLife);
            for (int i = 0; i < shell.Length; i++)
            {
                if (shell[i] == null) continue;
                var t = shell[i].transform;
                shards[i].velocity += Vector3.down * (shardGravity * dt);
                t.position += shards[i].velocity * dt;
                t.rotation = Quaternion.AngleAxis(shards[i].spin * dt, shards[i].axis) * t.rotation;
                t.localScale = shards[i].homeScale * (shardScale * (1f - u * u));
                Paint(shell[i], Color.Lerp(whiteColor * 0.5f, bloodColor * 0.3f, Mathf.Clamp01(u * 1.6f)));
            }
            if (u >= 1f) foreach (var s in shell) if (s != null) s.enabled = false;
        }

        void Paint(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }

        void Apply()
        {
            Color skin = Color.Lerp(paleColor, bloodColor, red);
            if (orb != null)
            {
                orb.localScale = orbScale * diameter;
                if (shardAge < 0f)
                {
                    shardScale = orbScale.x * diameter; // 炸開之後離開 orb，直接用這個當世界縮放
                    foreach (var s in shell) Paint(s, skin);
                    for (int i = 0; i < cracks.Length; i++)
                    {
                        Color lit = Color.Lerp(glowColor, whiteColor, white) * crackLevel[i];
                        lit.a = 1f;
                        if (cracks[i] != null) cracks[i].enabled = crackLevel[i] > 0.01f; // 後面的組蓋在前面的上面：沒亮就藏起來，不然會把亮的蓋黑
                        Paint(cracks[i], lit);
                    }
                    for (int i = 0; i < rings.Length; i++) Paint(rings[i], Color.Lerp(Color.Lerp(dimColor, glowColor, runeLevel[i]), whiteColor, white * runeLevel[i]));
                }
                Paint(core, Color.Lerp(skin, whiteColor, white));
            }
            if (moonLight == null) return;
            Vector3 lightPos = LightPosition;
            moonLight.transform.position = lightPos;
            float level = brightness <= 1f ? brightness : 1f + (brightness - 1f) * tollBoost;
            moonLight.intensity = lightIntensity * level * Mathf.Lerp(1f, whiteBoost, white) * (1f + (strikeFlash - 1f) * flash);
            Color tint = Color.Lerp(skin, whiteColor, white);
            moonLight.color = tint / Mathf.Max(tint.maxColorComponent, 1e-3f);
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
            if (sword != null)
            {
                sword.gameObject.SetActive(on);
                sword.localScale = Vector3.one * swordScale;
            }
            if (orb != null) orb.gameObject.SetActive(on);
            if (moonLight != null) moonLight.enabled = false;
        }
    }
}
