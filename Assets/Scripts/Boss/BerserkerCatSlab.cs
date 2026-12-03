using System.Collections.Generic;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月三裂掀起的岩板（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：Boss prefab 的子物件，Awake 時脫離 Boss（三塊一組，BerserkerCatFinisher 輪流用）。
    /// 外觀（visual）是不規則的岩石網格（試玩回饋 2：取代原本的方塊；腳底在 y = 0、頂在 y = 1、水平收在 ±0.5 的單位網格），
    /// 實心碰撞（body，Default 層：擋玩家、擋鏡頭）是同一個網格的 MeshCollider；兩者都照 Raise 給的寬、高、厚縮放。本地 +Z 是厚度方向（朝場地中心），X 是寬度。
    /// 影子判定：刀月中心到玩家胸口的線段被 body 擋住就安全（Blocks，用 Collider.Raycast，只看這塊的碰撞）。
    /// 畫面上的影子由另一個只投影子的同一個網格（shadowProxy，ShadowsOnly，渲染層只有刀月的燈會投它）投出：每一點的高度 y 換成 H(y − c)/(H − c)
    /// （H 刀月高、c 胸口高；SetShadowMapping 的倍率與位移），任何形狀的地上影子都剛好是「胸口被擋住」的範圍；岩板外觀本身不投影子。
    /// 影子邊緣的冷藍描邊（outline）：CollectChestShadowPoints 給出胸口高度以上的部分投到胸口平面的點，招式取凸包後交給 SetOutline。
    /// 升起：raiseDelay 後 riseTime 秒從地下長出來（碰撞在長好時才開），帶碎石煙塵；崩解：crumbleTime 秒沉回地下、碰撞立刻關掉。
    /// 這裡的數字（煙塵大小、顏色、描邊寬）是純視覺參數；尺寸與時間由 BerserkerCatFinisher 從招式資料傳進來。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatSlab : MonoBehaviour
    {
        [Tooltip("外觀（不規則岩石的單位網格，腳底在 y = 0）")]
        [SerializeField] MeshFilter visual;
        [Tooltip("實心碰撞（同一個網格的 MeshCollider，同時是影子判定）")]
        [SerializeField] Collider body;
        [Tooltip("只投影子的同一個網格（ShadowsOnly）")]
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
        /// <summary>實心碰撞（升好才開）。</summary>
        public Collider Body => body;

        float timer, delay, riseTime, crumbleTime;
        float shadowScale = 1f, shadowOffset;
        Vector3[] localPoints = new Vector3[0];
        int[] edges = new int[0];

        void Awake()
        {
            transform.SetParent(null, true);
            CacheOutlineGeometry();
            HideImmediate();
        }

        // 描邊用：網格的頂點（同位置合併）與邊
        void CacheOutlineGeometry()
        {
            var mesh = visual != null ? visual.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return;
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var index = new Dictionary<Vector3Int, int>();
            var points = new List<Vector3>();
            var remap = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 10000f);
                if (!index.TryGetValue(key, out int id))
                {
                    id = points.Count;
                    points.Add(verts[i]);
                    index.Add(key, id);
                }
                remap[i] = id;
            }
            var edgeSet = new HashSet<long>();
            var edgeList = new List<int>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                for (int e = 0; e < 3; e++)
                {
                    int a = remap[tris[t + e]], b = remap[tris[t + (e + 1) % 3]];
                    if (a == b) continue;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!edgeSet.Add(key)) continue;
                    edgeList.Add(a);
                    edgeList.Add(b);
                }
            }
            localPoints = points.ToArray();
            edges = edgeList.ToArray();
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
            if (body != null)
            {
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                body.transform.localScale = new Vector3(width, height, thickness);
                body.enabled = false;
            }
            ApplyRise(0f);
            SetVisible(false);
            Current = State.Waiting;
        }

        /// <summary>挪到 ground（還沒升好時用：避開站在原地的玩家）。</summary>
        public void MoveTo(Vector3 ground) => transform.position = ground;

        /// <summary>影子網格的高度換算（刀月高度決定，見類別說明）：世界高度 y → scale × y + offset。</summary>
        public void SetShadowMapping(float scale, float offset)
        {
            shadowScale = Mathf.Max(0.01f, scale);
            shadowOffset = offset;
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

        /// <summary>
        /// 胸口安全範圍的輪廓點（世界座標，地面高度）加進 output：岩石在胸口高度 chest 以上的頂點從刀月 moon 投到胸口平面、
        /// 加上跨過胸口高度的邊與胸口平面的交點，再放回地面。取凸包就是描邊（升好的才有）。
        /// </summary>
        public void CollectChestShadowPoints(Vector3 moon, float chest, List<Vector3> output)
        {
            if (!Standing || visual == null) return;
            var tr = visual.transform;
            float ground = transform.position.y;
            float moonH = moon.y - ground;
            if (moonH <= chest + 0.01f) return;
            for (int i = 0; i < localPoints.Length; i++)
            {
                Vector3 w = tr.TransformPoint(localPoints[i]);
                float y = w.y - ground;
                if (y < chest || moonH - y <= 0.01f) continue;
                float k = (moonH - chest) / (moonH - y);
                output.Add(new Vector3(moon.x + (w.x - moon.x) * k, ground, moon.z + (w.z - moon.z) * k));
            }
            for (int e = 0; e + 1 < edges.Length; e += 2)
            {
                Vector3 a = tr.TransformPoint(localPoints[edges[e]]);
                Vector3 b = tr.TransformPoint(localPoints[edges[e + 1]]);
                float ya = a.y - ground - chest, yb = b.y - ground - chest;
                if (ya * yb >= 0f) continue;
                Vector3 p = Vector3.Lerp(a, b, ya / (ya - yb));
                output.Add(new Vector3(p.x, ground, p.z));
            }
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

        // 從地下長出來：外觀與影子網格整塊往上推（高度不變，底部藏在地下）；升好時影子網格剛好是外觀的高度換算
        void ApplyRise(float t)
        {
            float s = t * t * (3f - 2f * t);
            if (visual != null)
            {
                visual.transform.localScale = new Vector3(Width, Height, Thickness);
                visual.transform.localPosition = new Vector3(0f, Height * (s - 1f), 0f);
            }
            if (shadowProxy != null)
            {
                float h = Height * shadowScale;
                shadowProxy.localScale = new Vector3(Width, h, Thickness);
                shadowProxy.localPosition = new Vector3(0f, shadowOffset + h * (s - 1f), 0f);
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
