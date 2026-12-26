using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>炸毛後跳：沒有傷害、不閃預兆光，弓背哈氣後跳開，落地面向玩家。後面沒有空間時不會被選到。數值讀 BackHopData。</summary>
    [DisallowMultipleComponent]
    public class BackHopMove : OiiaCatMove
    {
        [Tooltip("起跳、落地的塵土（可留空）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.32f, 0.29f, 0.30f, 0.6f);

        BackHopData hop;
        Vector3 start, land;

        public override bool SendsTelegraph => false;
        public override bool CanChoose => hop != null && PickLanding(out _);

        protected override void Awake()
        {
            base.Awake();
            hop = Data as BackHopData;
            if (hop == null) Debug.LogError($"[Boss] {name} 的資料不是 BackHopData。", this);
        }

        // 遠離玩家的方向，不夠遠就往兩側偏
        bool PickLanding(out Vector3 best)
        {
            best = Here;
            float room = 0f;
            Vector3 away = -ToTarget;
            for (int i = 0; i < 3; i++)
            {
                float angle = i == 0 ? 0f : i == 1 ? hop.sideAngle : -hop.sideAngle;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * away;
                float r = RoomInArena(Here, dir, hop.hopDistance);
                if (r <= room + 0.1f) continue;
                room = r;
                best = Here + dir * r;
            }
            return room >= hop.minRoom;
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            poser.SetAct(OiiaCatAct.Bristle);
            Impact(BossImpactKind.OiiaHiss, Here);
        }

        public override void BeginActive()
        {
            timer = 0f;
            start = Here;
            PickLanding(out land);
            poser.SetAct(OiiaCatAct.HopBack);
            TimedFx.Spawn(dustPrefab, start, Quaternion.identity, dustColor, 1.1f);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            float t = Mathf.Clamp01(timer / hop.hopTime);
            Boss.FaceTarget(dt);
            Boss.transform.position = Vector3.Lerp(start, land, t) + Vector3.up * (4f * hop.hopHeight * t * (1f - t));
            return t >= 1f;
        }

        public override void BeginRecovery()
        {
            Boss.transform.position = land;
            poser.SetAct(OiiaCatAct.None);
            TimedFx.Spawn(dustPrefab, land, Quaternion.identity, dustColor, 0.9f);
        }

        public override void End()
        {
            base.End();
            Boss.transform.position = Here; // 在空中被打斷：直接落地
        }
    }
}
