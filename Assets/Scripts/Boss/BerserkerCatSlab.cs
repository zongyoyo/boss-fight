using System.Collections.Generic;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 墜月三裂掀起的岩板（T44，`docs/boss-berserker-cat.md`「終結技「墜月」」）：Boss prefab 的子物件，Awake 時脫離 Boss（三塊一組，BerserkerCatFinisher 輪流用）。
    /// 外觀（visual，Dec 25 起是刻著碑文的神殿石碑，底下可以有發光的碑文）與實心碰撞（body：擋玩家；簡化過的外殼網格 hull）都是單位網格
    /// （腳底在 y = 0、頂在 y = 1、水平收在 ±0.5），照 Raise 給的寬、高、厚縮放。本地 +Z 是厚度方向（朝場地中心），X 是寬度。
    /// 碑文（glyphs）與背後的一盞冷藍小燈（beaconLight，照亮躲在後面的人）從長出來時就亮著，亮度由 SetBeacon 給：站在這塊的影子裡時更亮（「躲這裡」的提示，跟影子邊緣的描邊同色）。
    /// 碰撞放在 Ignore Raycast 層：擋人，不擋鏡頭（鏡頭在高處看得過去；擋鏡頭的話站在石碑前面時會被擠到貼臉）。
    /// 影子判定：爆炸點（Dec 4 起在場地中央、約玩家跳起的高度）到玩家胸口的線段被 body 擋住就安全（Blocks，用 Collider.Raycast，只看這塊的碰撞）。
    /// 畫面上的影子由另一個只投影子的 hull 網格（shadowProxy，ShadowsOnly，渲染層只有刀月的燈會投它）投出：執行時複製一份網格，
    /// 每一點的高度 y 換成 scale × y + offset、最高 maxHeight（SetShadowMapping，由招式的 ShadowMapping 算），刀月的燈從上面照下來時
    /// 任何形狀的地上影子都剛好是「爆炸點 → 胸口被擋住」的範圍（岩板高過爆炸點，影子一路拉到場地邊緣）；岩板外觀本身不投影子。
    /// 影子邊緣的冷藍描邊（outline）：CollectChestShadowPoints 給出胸口高度以上的部分從爆炸點投到胸口平面的點，招式取凸包、壓回場地邊緣後交給 SetOutline。
    /// 升起：raiseDelay 後 riseTime 秒從地下長出來（碰撞在長好時才開），帶碎石煙塵；崩解（Boss 倒下中止墜月）：crumbleTime 秒沉回地下、碰撞立刻關掉。
    /// 炸碎（墜月的衝擊波碰到時，Dec 3 使用者決定取代崩解）：岩板一瞬間消失、碰撞關掉，原地一團火光（blastPrefab，帶點光源）、火花（sparks）、煙塵，
    /// 碎石（debris：建好的子物件，平常關著）往外往上飛、受重力落下，在地上彈一下（往下打射線找地面，懸崖外就一直掉），最後縮小消失。碎石沒有碰撞與判定。
    /// 這裡的數字（煙塵大小、顏色、描邊寬）是純視覺參數；尺寸與時間由 BerserkerCatFinisher 從招式資料傳進來。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatSlab : MonoBehaviour
    {
        [Tooltip("外觀（單位網格，腳底在 y = 0；底下的 Renderer 一起開關）")]
        [SerializeField] Transform visual;
        [Tooltip("發光的碑文（底下的 Renderer；可以是空的）")]
        [SerializeField] Renderer[] glyphs = new Renderer[0];
        [Tooltip("碑文的顏色（亮度 1 時）")]
        [SerializeField] [ColorUsage(false, true)] Color glyphColor = new Color(0.6f, 2.2f, 3.8f, 1f);
        [Tooltip("石碑背後的冷藍小燈（不投影子）；留空 = 沒有")]
        [SerializeField] Light beaconLight;
        [Tooltip("小燈全亮時的強度")]
        [Min(0f)] [SerializeField] float beaconIntensity = 8f;
        [Tooltip("碑文亮度改變的速度（每秒）")]
        [Min(0.1f)] [SerializeField] float beaconSpeed = 4f;
        [Tooltip("實心碰撞（hull 的 MeshCollider，同時是影子判定）")]
        [SerializeField] Collider body;
        [Tooltip("只投影子的 hull 網格（ShadowsOnly）")]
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

        [Header("炸碎（墜月的衝擊波，視覺）")]
        [Tooltip("碎石（子物件，平常關著；網格是 1 m 左右的小岩塊）")]
        [SerializeField] Transform[] debris = new Transform[0];
        [Tooltip("火光（加算的球，帶點光源）")]
        [SerializeField] TimedFx blastPrefab;
        [SerializeField] [ColorUsage(true, true)] Color blastColor = new Color(2.2f, 0.55f, 0.12f, 1f);
        [Tooltip("火光大小（× 岩板高）")]
        [Min(0f)] [SerializeField] float blastSize = 0.55f;
        [Tooltip("炸開的黑煙顏色（破土與崩解的煙塵用 dustColor）")]
        [SerializeField] Color blastSmokeColor = new Color(0.1f, 0.07f, 0.06f, 0.75f);
        [Tooltip("火花（子物件的粒子，炸的時候噴一次）")]
        [SerializeField] ParticleSystem sparks;
        [Tooltip("碎石水平速度 (m/s)")]
        [SerializeField] Vector2 debrisSpeed = new Vector2(4f, 11f);
        [Tooltip("碎石往上的速度 (m/s)")]
        [SerializeField] Vector2 debrisLift = new Vector2(3f, 9f);
        [Tooltip("碎石大小 (m)")]
        [SerializeField] Vector2 debrisSize = new Vector2(0.3f, 0.85f);
        [Tooltip("碎石轉速（度/秒）")]
        [Min(0f)] [SerializeField] float debrisSpin = 540f;
        [Tooltip("碎石存在的時間（秒）")]
        [SerializeField] Vector2 debrisLife = new Vector2(1.6f, 2.4f);
        [Tooltip("最後幾秒縮小消失")]
        [Min(0.01f)] [SerializeField] float debrisShrinkTime = 0.5f;
        [Min(0f)] [SerializeField] float debrisGravity = 20f;
        [Tooltip("落地反彈（速度保留比例）")]
        [Range(0f, 1f)] [SerializeField] float debrisBounce = 0.3f;
        [Tooltip("碎石找地面的圖層")]
        [SerializeField] LayerMask debrisGround = 1;

        public enum State { Hidden, Waiting, Rising, Up, Crumbling, Exploding }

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

        float timer, delay, riseTime, crumbleTime, beacon, beaconTarget;
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        float shadowScale = 1f, shadowOffset, shadowMax = float.MaxValue;
        Mesh proxyMesh;
        Vector3[] proxyUnit = new Vector3[0], proxyVerts = new Vector3[0];
        Vector3[] localPoints = new Vector3[0];
        int[] edges = new int[0];

        struct Chunk
        {
            public Vector3 velocity, spinAxis;
            public float spin, size, life, age;
            public bool alive;
        }
        Chunk[] chunks = new Chunk[0];

        void Awake()
        {
            transform.SetParent(null, true);
            chunks = new Chunk[debris.Length];
            block = new MaterialPropertyBlock();
            CacheOutlineGeometry();
            CacheShadowProxy();
            HideImmediate();
        }

        // 影子網格：複製一份可以改頂點的網格（高度換算有上限，不能只靠縮放）
        void CacheShadowProxy()
        {
            var filter = shadowProxy != null ? shadowProxy.GetComponent<MeshFilter>() : null;
            var source = filter != null ? filter.sharedMesh : null;
            if (source == null || !source.isReadable) return;
            proxyMesh = Instantiate(source);
            proxyMesh.name = $"{source.name}_Shadow";
            proxyMesh.MarkDynamic();
            proxyUnit = source.vertices;
            proxyVerts = new Vector3[proxyUnit.Length];
            filter.sharedMesh = proxyMesh;
        }

        void OnDestroy()
        {
            if (proxyMesh != null) Destroy(proxyMesh);
        }

        // 描邊用：網格的頂點（同位置合併）與邊
        void CacheOutlineGeometry()
        {
            var hull = body as MeshCollider; // 跟判定用同一個網格
            var mesh = hull != null ? hull.sharedMesh : null;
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
            HideDebris();
            beacon = 0f;
            beaconTarget = 0.3f;
            Current = State.Waiting;
        }

        /// <summary>挪到 ground（還沒升好時用：避開站在原地的玩家）。</summary>
        public void MoveTo(Vector3 ground) => transform.position = ground;

        /// <summary>影子網格的高度換算（見類別說明）：離地高度 y → min(scale × y + offset, maxHeight)。</summary>
        public void SetShadowMapping(float scale, float offset, float maxHeight)
        {
            shadowScale = Mathf.Max(0.01f, scale);
            shadowOffset = offset;
            shadowMax = maxHeight;
            ApplyRise(RiseProgress);
        }

        /// <summary>碑文要多亮（0..1，慢慢變）：平常淡淡亮著，玩家躲進這塊的影子時全亮。</summary>
        public void SetBeacon(float level) => beaconTarget = level;

        void UpdateBeacon(float dt)
        {
            beacon = Mathf.MoveTowards(beacon, beaconTarget, beaconSpeed * dt);
            if (beaconLight != null) beaconLight.intensity = beaconIntensity * beacon * RiseProgress;
            Color c = glyphColor * Mathf.Lerp(0.12f, 1f, beacon);
            c.a = 1f;
            foreach (var g in glyphs)
            {
                if (g == null) continue;
                g.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                g.SetPropertyBlock(block);
            }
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

        /// <summary>炸碎（墜月的衝擊波碰到）：岩板一瞬間消失，火光、火花、煙塵，碎石往外飛。</summary>
        public void Explode()
        {
            if (!InUse) return;
            if (Current == State.Waiting)
            {
                HideImmediate();
                return;
            }
            float rise = RiseProgress;
            float shown = Height * rise * rise * (3f - 2f * rise); // 還在長的話只有露出地面的部分
            Current = State.Exploding;
            timer = 0f;
            if (body != null) body.enabled = false;
            SetVisible(false);
            HideOutline();

            Vector3 ground = transform.position;
            Vector3 core = ground + Vector3.up * (shown * 0.4f);
            for (int i = 0; i < debris.Length; i++)
            {
                var d = debris[i];
                if (d == null) continue;
                // 從岩石裡隨機一點飛出去：越高的越往外、越往上
                float h = Random.Range(0.05f, 0.95f);
                float taper = Mathf.Lerp(1f, 0.45f, h);
                Vector3 local = new Vector3(Random.Range(-0.45f, 0.45f) * Width * taper, h * shown, Random.Range(-0.45f, 0.45f) * Thickness * taper);
                Vector3 p = ground + transform.rotation * local;
                Vector3 outward = p - core;
                outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) outward = Random.insideUnitSphere;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
                float size = Random.Range(debrisSize.x, debrisSize.y);
                chunks[i] = new Chunk
                {
                    velocity = outward * Random.Range(debrisSpeed.x, debrisSpeed.y) + Vector3.up * Mathf.Lerp(debrisLift.x, debrisLift.y, Random.value * 0.5f + h * 0.5f),
                    spinAxis = Random.onUnitSphere,
                    spin = Random.Range(0.4f, 1f) * debrisSpin,
                    size = size,
                    life = Random.Range(debrisLife.x, debrisLife.y),
                    age = 0f,
                    alive = true,
                };
                d.SetPositionAndRotation(p, Random.rotationUniform);
                d.localScale = Vector3.one * size;
                d.gameObject.SetActive(true);
            }
            if (blastPrefab != null) TimedFx.Spawn(blastPrefab, core + Vector3.up * (shown * 0.1f), Quaternion.identity, blastColor, Mathf.Max(1f, shown) * blastSize);
            if (glowPrefab != null) TimedFx.Spawn(glowPrefab, ground + Vector3.up * 0.04f, transform.rotation, glowColor, glowSize * 1.4f);
            if (sparks != null)
            {
                sparks.transform.position = core;
                sparks.Play(true);
            }
            if (dustPrefab != null)
            {
                Vector3 right = transform.right * (Width * 0.35f);
                TimedFx.Spawn(dustPrefab, ground + right + Vector3.up * 0.3f, Quaternion.identity, blastSmokeColor, dustSize);
                TimedFx.Spawn(dustPrefab, ground - right + Vector3.up * 0.3f, Quaternion.identity, blastSmokeColor, dustSize);
                TimedFx.Spawn(dustPrefab, core + Vector3.up * (shown * 0.3f), Quaternion.identity, blastSmokeColor, dustSize * 1.2f);
            }
        }

        public void HideImmediate()
        {
            Current = State.Hidden;
            if (body != null) body.enabled = false;
            SetVisible(false);
            HideOutline();
            HideDebris();
        }

        void HideDebris()
        {
            for (int i = 0; i < debris.Length; i++)
            {
                if (debris[i] != null) debris[i].gameObject.SetActive(false);
                if (i < chunks.Length) chunks[i].alive = false;
            }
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
        /// 胸口安全範圍的輪廓點（世界座標，地面高度）加進 output：岩石在胸口高度 chest 以上的頂點從光源 moon（爆炸點）投到胸口平面、
        /// 加上跨過胸口高度的邊與胸口平面的交點，再放回地面。取凸包就是描邊（升好的才有）。
        /// </summary>
        public void CollectChestShadowPoints(Vector3 moon, float chest, List<Vector3> output)
        {
            if (!Standing || body == null) return;
            var tr = body.transform;
            float ground = transform.position.y;
            float moonH = moon.y - ground;
            if (moonH <= chest + 0.01f) return;
            for (int i = 0; i < localPoints.Length; i++)
            {
                Vector3 w = tr.TransformPoint(localPoints[i]);
                float y = w.y - ground;
                if (y < chest) continue;
                y = Mathf.Min(y, moonH - 0.01f); // 高過光源的部分：影子投到很遠（招式再壓回場地邊緣）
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
            if (Current == State.Rising || Current == State.Up) UpdateBeacon(dt);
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
                case State.Exploding:
                    bool any = false;
                    for (int i = 0; i < debris.Length; i++)
                    {
                        if (!chunks[i].alive || debris[i] == null) continue;
                        StepChunk(i, dt);
                        any |= chunks[i].alive;
                    }
                    if (!any) HideImmediate();
                    break;
            }
        }

        // 一塊碎石：重力、落地彈一下（底下沒有地面就一直掉）、轉、最後縮小
        void StepChunk(int i, float dt)
        {
            ref var c = ref chunks[i];
            var d = debris[i];
            c.age += dt;
            if (c.age >= c.life)
            {
                c.alive = false;
                d.gameObject.SetActive(false);
                return;
            }
            c.velocity.y -= debrisGravity * dt;
            Vector3 p = d.position + c.velocity * dt;
            float radius = c.size * 0.4f;
            if (c.velocity.y < 0f && p.y < transform.position.y + radius + 0.5f
                && Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 0.5f + radius, debrisGround, QueryTriggerInteraction.Ignore))
            {
                p.y = hit.point.y + radius;
                c.velocity = new Vector3(c.velocity.x * 0.6f, -c.velocity.y * debrisBounce, c.velocity.z * 0.6f);
                c.spin *= 0.6f;
            }
            d.position = p;
            d.rotation = Quaternion.AngleAxis(c.spin * dt, c.spinAxis) * d.rotation;
            float left = c.life - c.age;
            d.localScale = Vector3.one * (c.size * Mathf.Clamp01(left / debrisShrinkTime));
        }

        float RiseProgress => Current == State.Up ? 1f : Current == State.Rising ? Mathf.Clamp01(timer / riseTime) : 0f;

        // 從地下長出來：外觀與影子網格整塊往上推（高度不變，底部藏在地下）；升好時影子網格剛好是外觀的高度換算
        void ApplyRise(float t)
        {
            float s = t * t * (3f - 2f * t);
            if (visual != null)
            {
                visual.localScale = new Vector3(Width, Height, Thickness);
                visual.localPosition = new Vector3(0f, Height * (s - 1f), 0f);
            }
            if (shadowProxy != null && proxyMesh != null)
            {
                // 跟外觀一樣往上推，再把每一點的離地高度換算（有上限）
                shadowProxy.localScale = new Vector3(Width, 1f, Thickness);
                shadowProxy.localPosition = Vector3.zero;
                for (int i = 0; i < proxyUnit.Length; i++)
                {
                    Vector3 u = proxyUnit[i];
                    float h = Height * (u.y + s - 1f);
                    proxyVerts[i] = new Vector3(u.x, Mathf.Min(shadowScale * h + shadowOffset, shadowMax), u.z);
                }
                proxyMesh.vertices = proxyVerts;
                proxyMesh.RecalculateBounds();
            }
        }

        void SetVisible(bool on)
        {
            if (visual != null) visual.gameObject.SetActive(on);
            if (shadowProxy != null) shadowProxy.gameObject.SetActive(on);
            if (beaconLight != null) beaconLight.enabled = on;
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
