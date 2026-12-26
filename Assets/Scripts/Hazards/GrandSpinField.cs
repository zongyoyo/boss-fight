using System.Collections.Generic;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// OIIA 大迴旋的場地：相隔一樣角度的安全圈（SafeZone）繞著場地中心轉，魔法陣跟著同一個角度轉、圈裡的符文熄滅。
    /// 每一拍（BeginBeat → Break → EndBeat）：圈外的地面由中央往外填滿紅色（填滿 = 判定那一刻）；被選中的那一圈盾牌抖兩下就碎掉、變成紅色的地面，其他圈的光牆同時亮一下，EndBeat 對圈外的人判定一次。
    /// 場上只有兩種意思：藍色 = 安全，紅色 = 會打到。不要替快消失的圈另外上色或閃爍，會被看成要站進去的地方（使用者試玩回饋）。
    /// 最後（Slam）：衝擊波是一道往外擴散的環，判定跟看得到的那一道同寬、同半徑，掃到時站在圈裡的人不算打到；圈上罩著護罩，波牆在圈的位置斷開。
    /// 「站在圈裡」看 Hurtbox 的中心（Hitbox.Filter）。數值由出招方從 ScriptableObject 傳入，這裡只放純視覺的參數；被收掉時把符文恢復。
    /// </summary>
    [DisallowMultipleComponent]
    public class GrandSpinField : Hazard
    {
        [Tooltip("安全圈（執行時每個生成一份，放在這個物件底下）")]
        [SerializeField] SafeZone zonePrefab;
        [Tooltip("圈外的地面提示（子物件，不可擋的紅色）")]
        [SerializeField] GroundTelegraph floor;
        [Tooltip("圈外紅色的濃淡：一拍開始、結束")]
        [SerializeField] Vector2 floorStrength = new Vector2(0.3f, 0.85f);
        [Tooltip("符文熄滅、恢復的時間（秒）")]
        [Min(0.01f)] [SerializeField] float darkenTime = 0.35f;
        [Tooltip("轉速跟上目標的時間（秒）")]
        [Min(0.01f)] [SerializeField] float spinUpTime = 0.35f;

        [Header("衝擊波")]
        [Tooltip("波牆：半徑 1、高 1 的環（材質 BossFight/Spin Wave）")]
        [SerializeField] Renderer wave;
        [Tooltip("波牆的高度 (m)：剛落地、掃到場邊")]
        [SerializeField] Vector2 waveHeight = new Vector2(3.4f, 1.5f);
        [Tooltip("波牆掃到場邊後淡掉（往下沉）的時間（秒）")]
        [Min(0.01f)] [SerializeField] float waveFade = 0.25f;
        [Tooltip("波經過時翹起來的石板碎塊")]
        [SerializeField] ParticleSystem slabs;
        [Tooltip("波經過時濺起來的積水")]
        [SerializeField] ParticleSystem splash;
        [Tooltip("每公尺弧長翹起幾塊石板、濺起幾片水")]
        [SerializeField] Vector2 debrisPerMeter = new Vector2(0.5f, 1.4f);

        static readonly int GuardId = Shader.PropertyToID("_Guard"), HeatId = Shader.PropertyToID("_Heat");

        enum Phase { Open, Beat, Frozen, Wave, Closing }

        readonly List<SafeZone> zones = new List<SafeZone>();   // 還亮著的；碎掉的自己收完
        readonly List<SafeZone> leaving = new List<SafeZone>();
        readonly List<float> offsets = new List<float>();       // 每個圈在法陣上的角度
        readonly List<Vector3> centers = new List<Vector3>();
        Vector3[] holes = System.Array.Empty<Vector3>();
        MagicCircle magicCircle;
        MaterialPropertyBlock block;
        Phase phase;
        SafeZone dying;
        float fieldSize, height, orbit, zoneRadius, angle, speed, speedTarget;
        float timer, beatLength, hitTimer = -1f, dark;
        float waveTime, waveWidth, waveRadius, debrisDebt, splashDebt;

        /// <summary>還亮著幾個圈。</summary>
        public int Alive => zones.Count;
        /// <summary>還亮著的圈心（地面高度；驗收讀）。</summary>
        public IReadOnlyList<Vector3> SafeCenters => centers;
        /// <summary>衝擊波現在的半徑 (m)；沒有波時是 0。</summary>
        public float WaveRadius => phase == Phase.Wave ? waveRadius : 0f;
        /// <summary>這一拍被選中、還沒碎掉的圈心；沒有是 null。</summary>
        public Vector3? Dying => dying != null ? dying.Center : (Vector3?)null;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (wave != null) wave.enabled = false;
        }

        // ---------- 出招方呼叫 ----------

        /// <summary>在場上放 count 個半徑 radius 的圈（圈心離中央 orbitRadius、相隔一樣的角度，第一個在 startAngle 度），之後用 SetSpeed 讓它們轉起來；player 只給圈的光柱用。</summary>
        public void Open(float fieldRadius, float hitHeight, int count, float orbitRadius, float radius, float startAngle, MagicCircle circle, Transform player)
        {
            fieldSize = fieldRadius;
            height = hitHeight;
            orbit = orbitRadius;
            zoneRadius = radius;
            angle = 0f;
            magicCircle = circle;
            phase = Phase.Open;
            for (int i = 0; i < count; i++)
            {
                offsets.Add(startAngle + i * 360f / count);
                var zone = Instantiate(zonePrefab, transform);
                zone.Show(CenterAt(offsets[i], 0f), radius, player);
                zones.Add(zone);
            }
            hitbox.Filter = col => !InSafeZone(col.bounds.center);
            Place();
        }

        /// <summary>整個法陣每秒轉幾度（從上面看順時針）。</summary>
        public void SetSpeed(float degreesPerSecond) => speedTarget = degreesPerSecond;

        /// <summary>隨機一個還亮著的圈。</summary>
        public int RandomAlive() => Random.Range(0, zones.Count);

        /// <summary>離 point 最近的圈。</summary>
        public int Nearest(Vector3 point)
        {
            int best = 0;
            for (int i = 1; i < zones.Count; i++)
                if (FlatDistance(zones[i].Center, point) < FlatDistance(zones[best].Center, point)) best = i;
            return best;
        }

        /// <summary>
        /// 從 from 用 runSpeed 一直朝著最近的圈跑（追著它現在的位置，不是抄捷徑到它會去的地方），幾秒能踏進留下來的圈 inset 公尺深（dying 那一個不算）；
        /// 圈照實際的加速過程移動，前 wait 秒玩家還沒反應過來、站著不動。玩家平常就是這樣追的，算抄捷徑的時間會差一步。
        /// </summary>
        public float RunTime(Vector3 from, float runSpeed, int dyingIndex, float wait, float inset)
        {
            if (runSpeed <= 0f) return wait;
            const float Step = 0.03f, Limit = 10f;
            float enough = Mathf.Max(0f, zoneRadius - inset), a = angle, v = speed;
            Vector3 p = from;
            for (float t = 0f; t < Limit; t += Step)
            {
                Vector3 to = Vector3.positiveInfinity;
                for (int i = 0; i < zones.Count; i++)
                {
                    if (i == dyingIndex) continue;
                    Vector3 d = CenterAt(offsets[i], a) - p;
                    d.y = 0f;
                    if (d.sqrMagnitude < to.sqrMagnitude) to = d;
                }
                if (to.magnitude <= enough) return t;
                if (t >= wait) p += to.normalized * (runSpeed * Step);
                v = SpeedUp(v, Step);
                a += v * Step;
            }
            return Limit;
        }

        // 轉速慢慢拉到目標
        float SpeedUp(float current, float dt) => Mathf.MoveTowards(current, speedTarget, Mathf.Max(Mathf.Abs(speedTarget), 1f) * dt / spinUpTime);

        /// <summary>一拍開始：dyingIndex 那一圈的盾牌抖 breakAfter 秒，之後由 Break 碎掉（−1 = 這一拍不碎）；seconds 秒後由 EndBeat 結束。</summary>
        public void BeginBeat(int dyingIndex, float seconds, float breakAfter)
        {
            phase = Phase.Beat;
            timer = 0f;
            beatLength = Mathf.Max(0.01f, seconds);
            dying = dyingIndex >= 0 && dyingIndex < zones.Count ? zones[dyingIndex] : null;
            if (dying != null) dying.Tremble(breakAfter);
            floor.ShowField(transform.position, fieldSize, transform.position, floor.UnblockableColor);
            floor.SetStrength(floorStrength.x);
            Cover();
        }

        /// <summary>被選中的圈碎掉：從這一刻起不安全，留下來的圈亮一下叫玩家過去。沒有要碎的回傳 false；at 是它的圈心。</summary>
        public bool Break(out Vector3 at)
        {
            at = transform.position;
            if (dying == null) return false;
            at = dying.Center;
            int i = zones.IndexOf(dying);
            dying.Shatter();
            leaving.Add(dying);
            zones.RemoveAt(i);
            offsets.RemoveAt(i);
            dying = null;
            foreach (var zone in zones) zone.Call();
            Place();
            Cover();
            return true;
        }

        /// <summary>拍子裡的一下滴答：圈跟著跳一下。</summary>
        public void Tick()
        {
            foreach (var zone in zones) zone.Tick();
        }

        /// <summary>一拍結束：圈外的人在 window 秒內判定一次。</summary>
        public void EndBeat(in DamageInfo info, float window)
        {
            Break(out _); // 平常早就碎了
            Place();
            Cover();
            floor.SetFill(1f);
            floor.SetStrength(1f);
            floor.Strike();
            floor.Hide();
            if (magicCircle != null) magicCircle.Burst();
            hitbox.SetCylinder(new Vector3(0f, height * 0.5f, 0f), fieldSize, height);
            hitbox.Activate(info);
            hitTimer = window;
        }

        /// <summary>音樂停住：圈不動了，剩下的圈撐起護罩。</summary>
        public void Freeze()
        {
            phase = Phase.Frozen;
            speed = speedTarget = 0f;
            foreach (var zone in zones) zone.Guard();
        }

        /// <summary>落地：衝擊波 seconds 秒從中央掃到場邊，環的厚度 width。</summary>
        public void Slam(in DamageInfo info, float seconds, float width)
        {
            phase = Phase.Wave;
            waveTime = Mathf.Max(0.01f, seconds);
            waveWidth = width;
            waveRadius = 0f;
            timer = 0f;
            debrisDebt = splashDebt = 0f;
            floor.ShowCircle(transform.position, waveWidth, false);
            floor.SetFill(1f);
            Cover();
            if (magicCircle != null) magicCircle.Burst();
            foreach (var zone in zones) zone.Brace(transform.position);
            hitTimer = -1f;
            hitbox.SetCylinder(new Vector3(0f, height * 0.5f, 0f), waveWidth, height);
            hitbox.Activate(info);
            if (wave != null) wave.enabled = true;
            DrawWave(1f);
        }

        /// <summary>point（只看水平）在任何一個還亮著的圈裡。</summary>
        public bool InSafeZone(Vector3 point)
        {
            foreach (var zone in zones)
            {
                if (zone.Contains(point)) return true;
            }
            return false;
        }

        // ---------- 每幀 ----------

        void Update()
        {
            float dt = Time.deltaTime;
            Turn(dt);
            if (hitTimer >= 0f)
            {
                hitTimer -= dt;
                if (hitTimer < 0f) hitbox.Deactivate();
            }
            float goal = phase == Phase.Closing ? 0f : 1f;
            dark = Mathf.MoveTowards(dark, goal, dt / darkenTime);
            if (magicCircle != null) magicCircle.SetDarkZoneStrength(dark);

            timer += dt;
            switch (phase)
            {
                case Phase.Beat:
                {
                    float u = Mathf.Clamp01(timer / beatLength);
                    floor.SetFill(u);
                    floor.SetStrength(Mathf.Lerp(floorStrength.x, floorStrength.y, u));
                    Cover();
                    break;
                }
                case Phase.Wave:
                    TickWave();
                    break;
                case Phase.Closing:
                    TickClosing();
                    break;
            }
        }

        void Turn(float dt)
        {
            speed = SpeedUp(speed, dt);
            float step = speed * dt;
            angle += step;
            if (magicCircle != null) magicCircle.SpinBy(step);
            Place();
        }

        void Place()
        {
            centers.Clear();
            for (int i = 0; i < zones.Count; i++)
            {
                zones[i].Move(CenterAt(offsets[i], angle));
                centers.Add(zones[i].Center);
            }
            if (magicCircle != null) magicCircle.SetDarkZones(centers, zoneRadius);
        }

        // 紅色不蓋住安全的圈
        void Cover()
        {
            if (holes.Length != zones.Count) holes = new Vector3[zones.Count];
            for (int i = 0; i < holes.Length; i++) holes[i] = zones[i].Center;
            floor.SetHoles(holes, zoneRadius);
        }

        void TickWave()
        {
            float before = waveRadius, u = Mathf.Clamp01(timer / waveTime);
            waveRadius = fieldSize * u;
            // 判定涵蓋「上一幀的內緣到這一幀的外緣」，再快也不會跳過目標
            hitbox.SetCylinder(new Vector3(0f, height * 0.5f, 0f), Mathf.Max(waveRadius, waveWidth), height, Mathf.Max(0f, before - waveWidth));
            floor.MoveCircle(transform.position, Mathf.Max(waveRadius, waveWidth), Mathf.Max(0f, waveRadius - waveWidth)); // 地上的亮帶 = 判定
            Debris(before, waveRadius);
            DrawWave(1f);
            if (u < 1f) return;
            hitbox.Deactivate();
            floor.Hide();
            phase = Phase.Closing;
            timer = 0f;
            foreach (var zone in zones) zone.Strike();
        }

        void TickClosing()
        {
            float k = 1f - Mathf.Clamp01(timer / waveFade);
            if (k > 0f) DrawWave(k);
            else if (wave != null) wave.enabled = false;
            if (k > 0f || dark > 0f || floor.IsVisible || slabs != null && slabs.IsAlive() || splash != null && splash.IsAlive()) return;
            foreach (var zone in zones) if (zone.IsVisible) return;
            foreach (var zone in leaving) if (zone.IsVisible) return;
            Finish();
        }

        void DrawWave(float level)
        {
            if (wave == null) return;
            float u = Mathf.Clamp01(waveRadius / fieldSize), rise = Mathf.Clamp01(timer / 0.06f);
            float tall = Mathf.Min(Mathf.Lerp(waveHeight.x, waveHeight.y, u), 0.7f + waveRadius * 0.55f) * (phase == Phase.Wave ? rise : level), size = Mathf.Max(0.3f, waveRadius);
            wave.transform.localScale = new Vector3(size, Mathf.Max(0.01f, tall), size);
            wave.transform.localRotation = Quaternion.Euler(0f, angle + waveRadius * 14f, 0f);
            Vector3 guard = zones.Count > 0 ? zones[0].Center : Vector3.one * 1e4f;
            block.SetVector(GuardId, new Vector4(guard.x, guard.y, guard.z, zoneRadius));
            block.SetFloat(HeatId, level * (1f - 0.55f * u));
            wave.SetPropertyBlock(block);
        }

        // 波經過的地方：石板碎塊翹起來、積水往外濺（圈裡不會）
        void Debris(float from, float to)
        {
            float length = Mathf.PI * (from + to) * (to - from); // 掃過的面積 / 1 m
            Throw(slabs, ref debrisDebt, length * debrisPerMeter.x, from, to, false);
            Throw(splash, ref splashDebt, length * debrisPerMeter.y, from, to, true);
        }

        void Throw(ParticleSystem ps, ref float debt, float count, float from, float to, bool water)
        {
            if (ps == null) return;
            debt += count;
            for (; debt >= 1f; debt -= 1f)
            {
                Vector3 dir = ArenaData.Dir(Random.Range(0f, 360f)), at = transform.position + dir * Mathf.Lerp(from, to, Random.value) + Vector3.up * 0.06f;
                if (InSafeZone(at)) continue;
                var e = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = water ? dir * Random.Range(2f, 6f) + Vector3.up * Random.Range(3f, 7.5f) : dir * Random.Range(0.6f, 2.2f) + Vector3.up * Random.Range(2.6f, 5.4f),
                    rotation3D = Random.insideUnitSphere * 180f,
                };
                ps.Emit(e, 1);
            }
        }

        Vector3 CenterAt(float offset, float turned) => transform.position + ArenaData.Dir(offset + turned) * orbit;

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        void OnDestroy()
        {
            if (magicCircle != null) magicCircle.ClearDarkZones();
        }
    }
}
