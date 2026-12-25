using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 十字月牙（Dec 25，第二階段）：從上啟動，血月刃一個八字連劈兩刀，各放出一道斜劍氣，在玩家的位置交叉。白光可擋，結束架式右後。
    /// 每一道自己一份地面範圍、判定與月牙；判定是劍氣前緣這一幀掃過的方塊。地上兩道有先後層次：這一刀亮、壓在上面，下一刀暗、交叉處被蓋住；第一刀出手時第二道亮起來開始填，同時再閃一次白光與叮聲。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatCrossWaveMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("兩道劍氣的判定（各自的子物件），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox[] hitboxes = new Hitbox[2];
        [Tooltip("地面範圍提示（執行時生成兩份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;
        [Tooltip("還沒輪到的那一道的濃淡（1 = 跟正要出手的一樣）")]
        [Range(0f, 1f)] [SerializeField] float nextStrength = 0.4f;
        [Tooltip("交叉處第一道壓在上面：第二道在它兩側各讓開多寬 (m)")]
        [Min(0f)] [SerializeField] float layerGap = 0.2f;
        [Tooltip("第一刀出手後，第二道幾秒內亮起來、補滿交叉處")]
        [Min(0.01f)] [SerializeField] float promoteTime = 0.1f;

        [Header("特效（視覺）")]
        [Tooltip("劍氣的月牙（執行時生成兩份，招式自己移動與淡出）")]
        [SerializeField] BerserkerCatWaveFx wavePrefab;
        [SerializeField] [ColorUsage(true, true)] Color waveColor = new Color(3.2f, 2.6f, 2.7f, 1f);
        [Tooltip("月牙離地高度 (m) 與傾斜（度；第二道相反）")]
        [SerializeField] float waveHeight = 1.2f;
        [SerializeField] float waveTilt = 52f;
        [Min(0f)] [SerializeField] float waveSize = 1.25f;
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(3f, 3f, 3f, 1f);
        [Min(0f)] [SerializeField] float slashSize = 3.1f;
        [SerializeField] TimedFx emberPrefab;
        [SerializeField] [ColorUsage(true, true)] Color emberColor = new Color(3.2f, 0.17f, 0.12f, 1f);
        [Min(0f)] [SerializeField] float emberSize = 0.7f;
        [Min(0.01f)] [SerializeField] float emberInterval = 0.04f;

        const int Waves = 2;
        const float MinSweep = 0.6f;
        const float SettleDelay = 0.18f;

        struct Lane
        {
            public GroundTelegraph area;
            public BerserkerCatWaveFx fx;
            public Vector3 start, dir;
            public float front;
            public bool locked, flying, done;
        }

        BerserkerCatCrossWaveData Cross => Data as BerserkerCatCrossWaveData;
        readonly Lane[] lanes = new Lane[Waves];
        float clock, emberTimer; // 從預兆開始算
        int cuts, released;
        bool turned, announced, settled;

        float ReleaseTime(int i) => TelegraphTime + Cross.swingTime + i * Cross.interval;

        void Awake()
        {
            if (Cross == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatCrossWaveData。", this);
            for (int i = 0; i < Waves; i++)
            {
                if (telegraphPrefab != null)
                {
                    lanes[i].area = Instantiate(telegraphPrefab);
                    lanes[i].area.name = $"{name}_Telegraph{i}";
                }
                if (wavePrefab == null) continue;
                lanes[i].fx = Instantiate(wavePrefab);
                lanes[i].fx.name = $"{name}_Wave{i}";
            }
        }

        void OnDestroy()
        {
            foreach (var lane in lanes)
            {
                if (lane.area != null) Destroy(lane.area.gameObject);
                if (lane.fx != null) Destroy(lane.fx.gameObject);
            }
        }

        void OnEnable()
        {
            foreach (var hb in hitboxes)
                if (hb != null) hb.OnHit += ReportHit;
        }

        void OnDisable()
        {
            foreach (var hb in hitboxes)
                if (hb != null) hb.OnHit -= ReportHit;
        }

        public override void BeginTelegraph()
        {
            clock = 0f;
            cuts = released = 0;
            turned = announced = settled = false;
            Poser.SetMovePose(BerserkerCatMovePose.CrossWindup, TelegraphTime * 0.6f);
            for (int i = 0; i < Waves; i++)
            {
                lanes[i].locked = lanes[i].flying = lanes[i].done = false;
                lanes[i].front = 0f;
                Aim(i);
                if (lanes[i].area == null) continue;
                lanes[i].area.ShowRect(lanes[i].start, lanes[i].dir, Cross.waveLength, Cross.waveWidth, Data.canBlock);
                lanes[i].area.SetFill(0f);
            }
            Layer();
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            clock += dt;
            TickLanes();
        }

        // 起點在身體前面偏一邊，朝玩家的位置瞄準：第一道從右邊、第二道從左邊，在玩家腳下交叉
        void Aim(int i)
        {
            Vector3 forward = Flat(Boss.transform.forward).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 origin = OnGround(Boss.transform.position) + forward * Boss.BodyRadius;
            lanes[i].start = origin + right * (i == 0 ? Cross.startOffset : -Cross.startOffset);
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - lanes[i].start) : forward;
            if (Vector3.Dot(to, forward) < 1f) to = forward - right * (i == 0 ? 0.6f : -0.6f); // 貼身時不往回瞄
            lanes[i].dir = to.normalized;
        }

        // 還沒鎖的跟著玩家；各自照自己的出手時間填滿
        void TickLanes()
        {
            for (int i = 0; i < Waves; i++)
            {
                if (lanes[i].flying || lanes[i].done) continue;
                if (!lanes[i].locked)
                {
                    Aim(i);
                    lanes[i].locked = clock >= ReleaseTime(i) - Cross.lockTime;
                    if (lanes[i].area != null) lanes[i].area.MoveRect(lanes[i].start, lanes[i].dir, Cross.waveLength, Cross.waveWidth);
                }
                float from = i == 0 ? 0f : ReleaseTime(i - 1); // 前一道出手才輪到這一道開始填
                if (lanes[i].area != null) lanes[i].area.SetFill((clock - from) / (ReleaseTime(i) - from));
            }
            Layer();
        }

        // 兩道的層次：正要出手的那一道亮、壓在上面；下一道暗、交叉處被蓋住，等前一道出手才亮起來
        void Layer()
        {
            GroundTelegraph first = lanes[0].area, next = lanes[1].area;
            if (first == null || next == null) return;
            float k = Mathf.Clamp01((clock - ReleaseTime(0)) / promoteTime), half = Cross.waveWidth * 0.5f + layerGap;
            next.SetStrength(Mathf.Lerp(nextStrength, 1f, k));
            next.SetCover(lanes[0].start, lanes[0].dir, half * (1f - k));
            first.SetStrength(Mathf.Lerp(1f, nextStrength, k)); // 出手後換它退到下面，一路淡掉
            first.SetCover(lanes[1].start, lanes[1].dir, half * k);
        }

        public override void BeginActive() => Cut(0);

        void Cut(int i)
        {
            cuts = i + 1;
            var c = Cross;
            if (i == 0) Poser.Swing(BerserkerCatMovePose.CrossFollowA, c.swingTime, BerserkerCatMovePose.CrossThroughA, 0.5f);
            else Poser.Swing(BerserkerCatMovePose.CrossFollowB, c.swingTime, BerserkerCatMovePose.CrossThroughB, 0.5f);
            Vector3 f = Flat(Boss.transform.forward).normalized;
            TimedFx.Spawn(Poser.BladeFx(slashPrefab), OnGround(Boss.transform.position) + f * 1.6f + Vector3.up * 1.6f, Quaternion.LookRotation(f) * Quaternion.Euler(0f, 0f, i == 0 ? 180f + 40f : -40f), slashColor, slashSize);
        }

        public override bool TickActive(float dt)
        {
            clock += dt;
            var c = Cross;
            if (cuts < Waves)
            {
                Boss.FaceTarget(dt);
                if (!turned && clock >= ReleaseTime(0) + 0.04f)
                {
                    turned = true;
                    Poser.SetMovePose(BerserkerCatMovePose.CrossTurn, (c.interval - c.swingTime) * 0.75f, 0f);
                }
                if (!announced && clock >= ReleaseTime(0))
                {
                    announced = true;
                    Telegraph(Data.canBlock, ReleaseTime(1) - clock);
                }
                if (clock >= ReleaseTime(1) - c.swingTime) Cut(1);
            }
            TickLanes();
            while (released < Waves && clock >= ReleaseTime(released)) Release(released++);
            if (!settled && clock >= ReleaseTime(1) + SettleDelay)
            {
                settled = true;
                Poser.SetMovePose(BerserkerCatMovePose.BashSettle, 0.35f, 0f); // 劍氣還在飛，刀先收回右後
            }
            bool any = released < Waves;
            for (int i = 0; i < Waves; i++) any |= Fly(i, dt);
            return !any;
        }

        void Release(int i)
        {
            var c = Cross;
            if (lanes[i].area != null)
            {
                lanes[i].area.SetFill(1f);
                lanes[i].area.Strike();
                lanes[i].area.Hide(); // 之後看飛出去的劍氣，地上留給下一道
            }
            lanes[i].flying = true;
            lanes[i].front = 0f;
            var hb = hitboxes[i];
            if (hb != null)
            {
                Sweep(i, 0f);
                hb.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: c.reaction));
            }
            if (lanes[i].fx != null) lanes[i].fx.Show(Poser.BladeAwakened);
            Impact(BossImpactKind.BerserkerCrossWave, lanes[i].start + Vector3.up * waveHeight);
            PlaceWave(i);
        }

        // 往前推一段；還在飛就回傳 true
        bool Fly(int i, float dt)
        {
            if (!lanes[i].flying) return false;
            var c = Cross;
            float before = lanes[i].front;
            lanes[i].front = Mathf.Min(c.waveLength, before + c.waveLength / c.waveTime * dt);
            Sweep(i, before);
            PlaceWave(i);
            Ember(i, dt);
            if (lanes[i].front < c.waveLength) return true;
            Finish(i);
            return false;
        }

        void Sweep(int i, float before)
        {
            var hb = hitboxes[i];
            if (hb == null) return;
            float from = Mathf.Max(0f, Mathf.Min(before, lanes[i].front - MinSweep)), length = Mathf.Max(0.01f, lanes[i].front - from);
            hb.transform.SetPositionAndRotation(lanes[i].start + lanes[i].dir * (from + length * 0.5f), Quaternion.LookRotation(lanes[i].dir));
            hb.SetBox(new Vector3(0f, Cross.hitHeight * 0.5f, 0f), new Vector3(Cross.waveWidth, Cross.hitHeight, length));
        }

        void PlaceWave(int i)
        {
            var fx = lanes[i].fx;
            if (fx == null) return;
            float u = lanes[i].front / Cross.waveLength, alpha = u > 0.8f ? (1f - u) / 0.2f : 1f;
            Color c = waveColor * alpha;
            c.a = waveColor.a * alpha;
            fx.Place(lanes[i].start + lanes[i].dir * lanes[i].front + Vector3.up * waveHeight,
                     Quaternion.LookRotation(lanes[i].dir) * Quaternion.Euler(0f, 0f, i == 0 ? waveTilt : -waveTilt), Cross.waveWidth * waveSize, c);
        }

        void Ember(int i, float dt)
        {
            if (emberPrefab == null) return;
            emberTimer -= dt;
            if (emberTimer > 0f) return;
            emberTimer = emberInterval;
            Vector3 p = lanes[i].start + lanes[i].dir * lanes[i].front + Vector3.up * (waveHeight + Random.Range(-0.7f, 0.7f));
            TimedFx.Spawn(emberPrefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), emberColor, emberSize);
        }

        void Finish(int i)
        {
            lanes[i].flying = false;
            lanes[i].done = true;
            if (hitboxes[i] != null) hitboxes[i].Deactivate();
            if (lanes[i].fx != null) lanes[i].fx.Hide();
        }

        public override void End()
        {
            for (int i = 0; i < Waves; i++)
            {
                if (lanes[i].flying) Finish(i);
                if (lanes[i].area != null && !lanes[i].done) lanes[i].area.HideImmediate();
            }
            Poser.ClearMovePose();
            Poser.ResetPose();
        }
    }
}
