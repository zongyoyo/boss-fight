using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月三裂掀起的岩板（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：Boss prefab 的子物件，Awake 時脫離 Boss（三塊一組，BerserkerCatFinisher 輪流用）。
    /// 外觀（visual，單位方塊）與實心碰撞（body，Default 層：擋玩家、擋鏡頭）照 Raise 給的寬、高、厚；本地 +Z 是厚度方向（朝場地中心），X 是寬度。
    /// 影子判定：刀月中心到玩家胸口的線段被 body 擋住就安全（Blocks，用 Collider.Raycast，只看這塊的碰撞）。
    /// 畫面上的影子由另一個只投影子的方塊（shadowProxy，ShadowsOnly，渲染層只有刀月的燈會投它）投出：高度 = H(h − c)/(H − c)（H 刀月高、h 岩板高、c 胸口高），
    /// 這樣地上的影子剛好是「胸口被擋住」的範圍；岩板外觀本身不投影子。影子邊緣的冷藍描邊（outline）由招式算好點交給 SetOutline。
    /// 升起：raiseDelay 後 riseTime 秒從地下長出來（碰撞在長好時才開），帶碎石煙塵；崩解：crumbleTime 秒沉回地下、碰撞立刻關掉。
    /// 這裡的數字（煙塵大小、顏色、描邊寬）是純視覺參數；尺寸與時間由 BerserkerCatFinisher 從招式資料傳進來。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatSlab : MonoBehaviour
    {
        [Tooltip("外觀（單位方塊，腳底在 y = 0 的父物件底下）")]
        [SerializeField] Transform visual;
        [Tooltip("實心碰撞（同時是影子判定）")]
        [SerializeField] BoxCollider body;
        [Tooltip("只投影子的方塊（單位方塊，ShadowsOnly）")]
        [SerializeField] Transform shadowProxy;
        [Tooltip("影子邊緣的冷藍描邊")]
        [SerializeField] LineRenderer outline;
        [Tooltip("破土與崩解的煙塵")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.42f, 0.36f, 0.32f, 0.85f);
        [Min(0f)] [SerializeField] float dustSize = 2.6f;
        [Tooltip("破土時地裂的紅光")]
        [SerializeField] TimedFx glowPrefab;
        [SerializeField] [ColorUsage(true, true)] Color glowColor = new Color(3f, 0.35f, 0.25f, 1f);
        [Min(0f)] [SerializeField] float glowSize = 2.2f;

        public enum State { Hidden, Waiting, Rising, Up, Crumbling }

        public State Current { get; private set; } = State.Hidden;
        /// <summary>升好（或正在升）的岩板；崩解中與藏起來時為 false。</summary>
        public bool InUse => Current == State.Waiting || Current == State.Rising || Current == State.Up;
        /// <summary>完全升起、擋得住月光。</summary>
        public bool Standing => Current == State.Up;
        public float Width { get; private set; }
        public float Height { get; private set; }
        public float Thickness { get; private set; }
        /// <summary>地面高度的中心。</summary>
        public Vector3 Center => transform.position;

        float timer, delay, riseTime, crumbleTime, proxyHeight;

        void Awake()
        {
            transform.SetParent(null, true);
            HideImmediate();
        }

        /// <summary>在 ground（地面高度）掀起一塊岩板：寬 width、高 height、厚 thickness，delay 秒後 rise 秒長好。</summary>
        public void Raise(Vector3 ground, Quaternion rotation, float width, float height, float thickness, float delay, float rise)
        {
            transform.SetPositionAndRotation(ground, rotation);
            Width = width;
            Height = height;
            Thickness = thickness;
            this.delay = delay;
            riseTime = Mathf.Max(0.01f, rise);
            timer = 0f;
            if (proxyHeight <= 0f) proxyHeight = height;
            if (body != null)
            {
                body.center = new Vector3(0f, height * 0.5f, 0f);
                body.size = new Vector3(width, height, thickness);
                body.enabled = false;
            }
            ApplyRise(0f);
            SetVisible(false);
            Current = State.Waiting;
        }

        /// <summary>挪到 ground（還沒升好時用：避開站在原地的玩家）。</summary>
        public void MoveTo(Vector3 ground) => transform.position = ground;

        /// <summary>投影子的方塊高度（刀月高度決定，見類別說明）。</summary>
        public void SetShadowHeight(float value)
        {
            proxyHeight = Mathf.Max(0.01f, value);
            ApplyRise(RiseProgress);
        }

        /// <summary>沉回地下（墜月判定之後）。</summary>
        public void Crumble(float time)
        {
            if (!InUse) return;
            if (Current == State.Waiting)
            {
                HideImmediate();
                return;
            }
            crumbleTime = Mathf.Max(0.01f, time);
            timer = 0f;
            Current = State.Crumbling;
            if (body != null) body.enabled = false;
            HideOutline();
            SpawnDust();
        }

        public void HideImmediate()
        {
            Current = State.Hidden;
            if (body != null) body.enabled = false;
            SetVisible(false);
            HideOutline();
        }

        /// <summary>from → to 的線段被這塊岩板擋住（升好的才算）。</summary>
        public bool Blocks(Vector3 from, Vector3 to)
        {
            if (!Standing || body == null) return false;
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-4f) return false;
            return body.Raycast(new Ray(from, d / length), out _, length);
        }

        /// <summary>水平方向上點 p 在不在岩板的腳底範圍裡（外擴 margin）。</summary>
        public bool FootprintContains(Vector3 p, float margin)
        {
            Vector3 local = transform.InverseTransformPoint(p);
            return Mathf.Abs(local.x) <= Width * 0.5f + margin && Mathf.Abs(local.z) <= Thickness * 0.5f + margin;
        }

        /// <summary>腳底的四個角（世界座標，地面高度）寫進 corners[0..3]。</summary>
        public void FootprintCorners(Vector3[] corners)
        {
            float x = Width * 0.5f, z = Thickness * 0.5f;
            corners[0] = transform.TransformPoint(-x, 0f, -z);
            corners[1] = transform.TransformPoint(x, 0f, -z);
            corners[2] = transform.TransformPoint(x, 0f, z);
            corners[3] = transform.TransformPoint(-x, 0f, z);
        }

        /// <summary>影子邊緣的描邊（世界座標，已經是封閉的凸多邊形）。</summary>
        public void SetOutline(Vector3[] points, int count)
        {
            if (outline == null) return;
            outline.enabled = count >= 3;
            outline.positionCount = count;
            for (int i = 0; i < count; i++) outline.SetPosition(i, points[i]);
        }

        public void HideOutline()
        {
            if (outline != null) outline.enabled = false;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (Current)
            {
                case State.Waiting:
                    timer += dt;
                    if (timer < delay) return;
                    timer = 0f;
                    Current = State.Rising;
                    SetVisible(true);
                    SpawnDust();
                    if (glowPrefab != null) TimedFx.Spawn(glowPrefab, transform.position + Vector3.up * 0.04f, transform.rotation, glowColor, glowSize);
                    break;
                case State.Rising:
                    timer += dt;
                    ApplyRise(Mathf.Clamp01(timer / riseTime));
                    if (timer < riseTime) return;
                    Current = State.Up;
                    if (body != null) body.enabled = true;
                    break;
                case State.Crumbling:
                    timer += dt;
                    float t = Mathf.Clamp01(timer / crumbleTime);
                    ApplyRise(1f - t);
                    if (t >= 1f) HideImmediate();
                    break;
            }
        }

        float RiseProgress => Current == State.Up ? 1f : Current == State.Rising ? Mathf.Clamp01(timer / riseTime) : 0f;

        // 從地下長出來：外觀與影子方塊整塊往上推（高度不變，底部藏在地下）
        void ApplyRise(float t)
        {
            float s = t * t * (3f - 2f * t);
            if (visual != null)
            {
                visual.localScale = new Vector3(Width, Height, Thickness);
                visual.localPosition = new Vector3(0f, Height * (s - 0.5f), 0f);
            }
            if (shadowProxy != null)
            {
                shadowProxy.localScale = new Vector3(Width, proxyHeight, Thickness);
                shadowProxy.localPosition = new Vector3(0f, proxyHeight * (s - 0.5f), 0f);
            }
        }

        void SetVisible(bool on)
        {
            if (visual != null) visual.gameObject.SetActive(on);
            if (shadowProxy != null) shadowProxy.gameObject.SetActive(on);
        }

        void SpawnDust()
        {
            if (dustPrefab == null) return;
            Vector3 right = transform.right * (Width * 0.35f);
            TimedFx.Spawn(dustPrefab, transform.position + right + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
            TimedFx.Spawn(dustPrefab, transform.position - right + Vector3.up * 0.3f, Quaternion.identity, dustColor, dustSize);
        }
    }
}
