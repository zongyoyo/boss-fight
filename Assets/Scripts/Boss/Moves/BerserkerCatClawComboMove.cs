using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 貓爪連擊（T41）：丟出啟動的空手動作，左爪 → 右爪 → 停頓 → 撲抓，三下都可格擋（白）。數值讀 BerserkerCatClawComboData。
    /// 每一下：蓄力中轉向玩家，地上以 Boss 為圓心的扇形（畫在踏步後的位置）從中心往外填滿，填滿那一刻開判定（扇形柱，看到的扇形就是打得到的範圍），
    /// 同時往前踏（踏到玩家身前就停、不出場地），放白色三道爪痕並送 BerserkerClaw。
    /// 第一下的蓄力是招式的預兆（BossController 送白光與預兆音效，吃簡單模式加成）；右爪與撲抓的蓄力是招式中途的預兆（Telegraph 再閃一次白光），撲抓前身體壓低。
    /// 三下各自瞄準（邊打邊畫），反應 小、小、中。後搖（懲罰窗口）踏步走完剩下的部分。End／Interrupt 收掉判定、範圍與招式姿勢。
    /// 這裡的數字（爪痕的大小、顏色、高度）是純視覺參數；玩法數值都在資料。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatClawComboMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("攻擊判定，attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成一份，三下輪流用）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("爪痕（視覺）")]
        [SerializeField] TimedFx clawPrefab;
        [SerializeField] [ColorUsage(true, true)] Color clawColor = new Color(3f, 3f, 3f, 1f);
        [Tooltip("爪痕中心離地高度 (m)")]
        [SerializeField] float clawHeight = 1f;
        [Tooltip("爪痕大小（倍率）")]
        [Min(0f)] [SerializeField] float clawSize = 1.6f;
        [Tooltip("撲抓的爪痕大小（倍率）")]
        [Min(0f)] [SerializeField] float pounceClawSize = 2.1f;

        /// <summary>一下的設定。</summary>
        struct Strike
        {
            public BerserkerCatMovePose windup, through, follow;
            public float reach, arc, lunge, time;
            public HitReaction reaction;
            public float clawRoll, clawSize;
        }

        const int StrikeCount = 3;

        BerserkerCatClawComboData Claw => Data as BerserkerCatClawComboData;

        GroundTelegraph area;
        int index;
        float timer, windupDuration;
        bool striking, hitOpen;
        Vector3 dir;
        float lungeTotal, lungeTime, lungeTravelled;

        /// <summary>目前是第幾下（0 = 左爪、1 = 右爪、2 = 撲抓）。</summary>
        public int StrikeIndex => index;
        /// <summary>這一下正在判定。</summary>
        public bool Striking => striking;

        void Awake()
        {
            if (Claw == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatClawComboData。", this);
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

        Strike StrikeAt(int i)
        {
            var c = Claw;
            switch (i)
            {
                case 0:
                    return new Strike
                    {
                        windup = BerserkerCatMovePose.ClawLeftWindup, through = BerserkerCatMovePose.ClawLeftThrough, follow = BerserkerCatMovePose.ClawLeftStrike,
                        reach = c.swipeReach, arc = c.swipeArc, lunge = c.swipeLunge, time = c.swipeTime, reaction = c.swipeReaction,
                        clawRoll = 0f, clawSize = clawSize,
                    };
                case 1:
                    return new Strike
                    {
                        windup = BerserkerCatMovePose.ClawRightWindup, through = BerserkerCatMovePose.ClawRightThrough, follow = BerserkerCatMovePose.ClawRightStrike,
                        reach = c.swipeReach, arc = c.swipeArc, lunge = c.swipeLunge, time = c.swipeTime, reaction = c.swipeReaction,
                        clawRoll = 70f, clawSize = clawSize,
                    };
                default:
                    return new Strike
                    {
                        windup = BerserkerCatMovePose.ClawCrouch, through = BerserkerCatMovePose.ClawPounce, follow = BerserkerCatMovePose.ClawPounce,
                        reach = c.pounceReach, arc = c.pounceArc, lunge = c.pounceLunge, time = c.pounceTime, reaction = c.pounceReaction,
                        clawRoll = 45f, clawSize = pounceClawSize,
                    };
            }
        }

        // ---------- 流程 ----------

        public override void BeginTelegraph()
        {
            index = 0;
            lungeTotal = 0f;
            hitOpen = false;
            StartWindup(TelegraphTime, false);
        }

        public override void TickTelegraph(float dt) => TickWindup(dt);

        public override void BeginActive() => StartStrike();

        public override bool TickActive(float dt)
        {
            LungeStep(dt);
            if (!striking)
            {
                TickWindup(dt);
                if (timer >= windupDuration) StartStrike();
                return false;
            }
            timer += dt;
            if (timer < StrikeAt(index).time) return false;
            CloseHit();
            if (index >= StrikeCount - 1) return true;
            index++;
            StartWindup(Windup(index == 1 ? Claw.secondWindup : Claw.pounceWindup), true);
            return false;
        }

        public override void BeginRecovery()
        {
            CloseHit();
            Poser.SetMovePose(BerserkerCatMovePose.ClawSettle, 0.14f, 0f); // 撲過頭，雙爪拍在地上
        }

        public override void TickRecovery(float dt) => LungeStep(dt);

        public override void End()
        {
            lungeTotal = 0f;
            striking = false;
            CloseHit();
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.ResetPose();
        }

        // 蓄力：擺姿勢、轉向玩家，地上的扇形畫在踏步後的位置；招式中途的蓄力再閃一次白光（可擋）
        void StartWindup(float duration, bool midMove)
        {
            striking = false;
            timer = 0f;
            windupDuration = Mathf.Max(0.01f, duration);
            var s = StrikeAt(index);
            Poser.SetMovePose(s.windup, windupDuration * (index == 2 ? 0.5f : 0.7f));
            if (midMove) Telegraph(Data.canBlock, windupDuration);
            dir = Flat(Boss.transform.forward).normalized;
            if (area != null)
            {
                area.ShowSector(AreaCenter(s), dir, s.reach, s.arc, area.ColorFor(Data.canBlock));
                area.SetFill(0f);
            }
        }

        void TickWindup(float dt)
        {
            Boss.FaceTarget(dt);
            timer += dt;
            dir = Flat(Boss.transform.forward).normalized;
            var s = StrikeAt(index);
            if (area != null)
            {
                area.MoveSector(AreaCenter(s), dir, s.reach, s.arc);
                area.SetFill(timer / windupDuration);
            }
        }

        void StartStrike()
        {
            var s = StrikeAt(index);
            striking = true;
            timer = 0f;
            dir = Flat(Boss.transform.forward).normalized;
            Poser.Swing(s.follow, s.time, s.through, 0.4f);
            if (hitbox != null)
            {
                var c = Claw;
                hitbox.SetSector(new Vector3(0f, c.hitHeight * 0.5f, 0f), s.reach, c.hitHeight, s.arc);
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: s.reaction,
                                               ignoreHitInvulnerability: index > 0 && c.followUpsIgnoreHitInvulnerability));
                hitOpen = true;
            }
            if (area != null)
            {
                area.SetFill(1f);
                area.Strike();
            }
            lungeTotal = s.lunge;
            lungeTime = lungeTravelled = 0f;

            Vector3 origin = OnGround(Boss.transform.position);
            Vector3 fxPos = origin + dir * (s.reach * 0.55f) + Vector3.up * clawHeight;
            if (clawPrefab != null)
                TimedFx.Spawn(clawPrefab, fxPos, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, s.clawRoll), clawColor, s.clawSize);
            Impact(BossImpactKind.BerserkerClaw, fxPos);
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            if (hitOpen && area != null) area.Hide();
            hitOpen = false;
        }

        // 範圍畫在這一下踏完的位置（踏到玩家身前就停）
        Vector3 AreaCenter(in Strike s) => OnGround(Boss.transform.position) + dir * Mathf.Min(s.lunge, RoomToTarget(dir, Claw.lungeStopGap));

        // 依踏步曲線往前滑這一幀的量，踏到玩家身前就停；不出場地
        void LungeStep(float dt)
        {
            if (lungeTotal <= 0f) return;
            lungeTime += dt;
            float t = Mathf.Clamp01(lungeTime / Claw.lungeDuration);
            float travelled = lungeTotal * (1f - (1f - t) * (1f - t));
            float step = Mathf.Min(travelled - lungeTravelled, RoomToTarget(dir, Claw.lungeStopGap));
            lungeTravelled = travelled;
            if (t >= 1f) lungeTotal = 0f;
            if (step <= 0f) return;
            Boss.transform.position = Boss.ClampToArena(Boss.transform.position + dir * step);
        }
    }
}
