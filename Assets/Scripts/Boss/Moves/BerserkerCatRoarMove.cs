using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 怒吼（T42，`docs/boss-berserker-cat.md`「12. 怒吼」）：回整 → 無。數值讀 BerserkerCatRoarData。
    /// 預兆：甩頭起身（RoarRise）riseTime 秒 → 停頓吸氣（RoarInhale）；不可格擋，所以 BossController 在預兆一開始送紅光與紅色預兆聲（T26 的紅白規則），
    /// 地上以 Boss 為圓心的紅圈整段由中心往外填滿，填滿的那一刻開始咆哮。沒有飛機耳、紅眼閃、哈氣聲（那是會傷人的不可格擋招的確認提示）。
    /// 咆哮（Roar 姿勢）：開頭 pushHitTime 秒開推開的判定（圓柱，360 度，傷害 0、反應大），放環狀衝擊波、地上的衝擊圈、一圈塵土並送 BerserkerRoar（音效、輕震）。
    /// 後搖時刀放回身側（無的姿勢）。End／Interrupt 收掉判定、範圍與招式姿勢。這裡的數字（特效大小、顏色、塵土數）是純視覺參數。
    /// T44 墜月的歸位用另一份資料（leapToCenter）：預兆前先面向玩家後躍到場地中央（leapTime 秒的弧線，空中關掉本體碰撞），紅圈一開始就畫在中央。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatRoarMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("推開的判定，attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("特效（視覺）")]
        [Tooltip("往外擴散的環狀衝擊波（立起來的圓環，大小 = 推開半徑）")]
        [SerializeField] TimedFx wavePrefab;
        [SerializeField] [ColorUsage(true, true)] Color waveColor = new Color(2.4f, 2.1f, 1.8f, 1f);
        [Tooltip("地上的衝擊圈")]
        [SerializeField] TimedFx ringPrefab;
        [SerializeField] [ColorUsage(true, true)] Color ringColor = new Color(2f, 1.8f, 1.5f, 1f);
        [Tooltip("往外散的塵土")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.3f, 0.26f, 0.28f, 0.8f);
        [Min(0)] [SerializeField] int dustCount = 10;
        [Min(0f)] [SerializeField] float dustSize = 1.2f;
        [Tooltip("塵土放在推開半徑的幾成處")]
        [Range(0f, 1f)] [SerializeField] float dustRadiusShare = 0.7f;

        BerserkerCatRoarData Roar => Data as BerserkerCatRoarData;
        public override float TelegraphTime => SplitTelegraph(Roar.riseTime) + LeapTime;

        float LeapTime => Roar.leapToCenter ? Roar.leapTime : 0f;

        GroundTelegraph area;
        float timer;
        bool hitOpen, inhaled, leaping, risen;
        Vector3 leapFrom;

        void Awake()
        {
            if (Roar == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatRoarData。", this);
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
            }
        }

        void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.OnHit += ReportHit;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= ReportHit;
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            inhaled = false;
            hitOpen = false;
            leaping = Roar.leapToCenter;
            risen = !leaping;
            leapFrom = OnGround(Boss.transform.position);
            if (leaping)
            {
                Boss.SetBodyCollision(false);
                Poser.Swing(BerserkerCatMovePose.JumpAir, LeapTime * 0.7f, BerserkerCatMovePose.JumpRise, 0.4f);
            }
            else Poser.SetMovePose(BerserkerCatMovePose.RoarRise, Windup(Roar.riseTime) * 0.6f);
            if (area != null) area.ShowCircle(Center, Roar.pushRadius, Data.canBlock);
        }

        public override void TickTelegraph(float dt)
        {
            base.TickTelegraph(dt);
            timer += dt;
            if (leaping)
            {
                // 後躍到中央：面向玩家（base 已轉向），水平沿直線、高度一個弧
                float u = Mathf.Clamp01(timer / Mathf.Max(0.01f, LeapTime));
                Vector3 flat = Vector3.Lerp(leapFrom, LeapTarget, u * (2f - u));
                Boss.transform.position = flat + Vector3.up * (4f * Roar.leapHeight * u * (1f - u));
                if (u >= 1f) Land();
            }
            if (!risen && !leaping)
            {
                risen = true;
                Poser.SetMovePose(BerserkerCatMovePose.RoarRise, Windup(Roar.riseTime) * 0.6f);
            }
            if (!inhaled && timer >= LeapTime + Windup(Roar.riseTime))
            {
                inhaled = true;
                Poser.SetMovePose(BerserkerCatMovePose.RoarInhale, Mathf.Max(0.12f, (TelegraphTime - timer) * 0.8f));
            }
            if (area != null)
            {
                area.MoveCircle(Center, Roar.pushRadius);
                area.SetFill(TelegraphTime > 0f ? timer / TelegraphTime : 1f);
            }
        }

        public override void BeginActive()
        {
            if (leaping) Land();
            timer = 0f;
            var r = Roar;
            Poser.SetMovePose(BerserkerCatMovePose.Roar, 0.13f, 0.7f);
            if (hitbox != null)
            {
                hitbox.SetSector(new Vector3(0f, r.hitHeight * 0.5f, 0f), r.pushRadius, r.hitHeight, 360f);
                hitbox.Activate(new DamageInfo(0f, Data.canBlock, Data.canParry, 0f, reaction: r.reaction));
                hitOpen = true;
            }
            if (area != null) area.Strike();

            Vector3 c = Center;
            var up = Quaternion.LookRotation(Flat(Boss.transform.forward).sqrMagnitude > 1e-6f ? Flat(Boss.transform.forward) : Vector3.forward);
            TimedFx.Spawn(wavePrefab, c, up, waveColor, r.pushRadius);
            TimedFx.Spawn(ringPrefab, c, up, ringColor, r.pushRadius);
            for (int i = 0; i < dustCount; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / Mathf.Max(1, dustCount);
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                TimedFx.Spawn(dustPrefab, c + dir * (r.pushRadius * dustRadiusShare) + Vector3.up * 0.2f,
                              Quaternion.LookRotation(dir), dustColor, dustSize);
            }
            Impact(BossImpactKind.BerserkerRoar, c + Vector3.up * 2.4f);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            if (hitOpen && timer >= Roar.pushHitTime) CloseHit();
            return timer >= Roar.roarTime;
        }

        public override void BeginRecovery()
        {
            CloseHit();
            Poser.ClearMovePose();
            Poser.SetStance(Roar.endStance); // 咆哮完把刀放回身側
        }

        public override void End()
        {
            CloseHit();
            if (leaping) Land();
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen && area != null) area.Hide();
            hitOpen = false;
        }

        Vector3 Center => Roar.leapToCenter && leaping ? LeapTarget : OnGround(Boss.transform.position);

        Vector3 LeapTarget => OnGround(Boss.ArenaCenter);

        void Land()
        {
            leaping = false;
            Boss.transform.position = LeapTarget;
            Boss.SetBodyCollision(true);
        }
    }
}
