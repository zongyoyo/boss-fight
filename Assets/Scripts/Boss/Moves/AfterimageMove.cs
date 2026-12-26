using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 殘影爪：地上一條直線穿過玩家，出手時沿著它衝過去（穿過玩家，不推人）；衝完從貓身上分出一隻幻影（跟幻影分身同一種）往回撲到玩家面前，
    /// 地上換成它面前的扇形，echoDelay 秒後它抓一下。殘影跟貓在玩家的同一側：鎖定著貓的人不用轉身就擋得到第二下。
    /// 殘影抓完才進入破綻。數值讀 AfterimageData；兩下都可擋、可盾反（白光）。
    /// </summary>
    [DisallowMultipleComponent]
    public class AfterimageMove : OiiaCatMove
    {
        [SerializeField] BossPhantom phantomPrefab;
        [Tooltip("每一下的爪痕")]
        [SerializeField] TimedFx slashPrefab;
        [SerializeField] [ColorUsage(true, true)] Color slashColor = new Color(3f, 2.8f, 2.8f, 1f);
        [SerializeField] [ColorUsage(true, true)] Color echoColor = new Color(1.5f, 1.1f, 3.4f, 1f);
        [SerializeField] float slashHeight = 1.5f;
        [Tooltip("起衝的塵土（可留空）")]
        [SerializeField] TimedFx dustPrefab;
        [SerializeField] Color dustColor = new Color(0.34f, 0.27f, 0.28f, 0.6f);

        enum Step { Dash, Echo, Strike, Done }

        const float SkidTime = 0.28f; // 衝完撐著腳煞車多久（純視覺）

        AfterimageData echo;
        BossPhantom phantom;
        Step step;
        Vector3 start, end, dir, stand, aim, split;
        bool slashed;

        protected override void Awake()
        {
            base.Awake();
            echo = Data as AfterimageData;
            if (echo == null) Debug.LogError($"[Boss] {name} 的資料不是 AfterimageData。", this);
            phantom = Instantiate(phantomPrefab);
            phantom.name = $"{name}_Phantom";
        }

        void Start() => phantom.Hitbox.Filter = col => !col.transform.IsChildOf(Boss.transform) && col.GetComponentInParent<BossPhantom>() == null;

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (phantom != null) Destroy(phantom.gameObject);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            phantom.Hitbox.OnHit += ReportHit;
            phantom.OnShattered += HandleShattered;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (phantom == null) return;
            phantom.Hitbox.OnHit -= ReportHit;
            phantom.OnShattered -= HandleShattered;
        }

        float DashLength(Vector3 d) => RoomInArena(Here, d, Mathf.Min(echo.maxDash, Boss.DistanceToTarget + echo.passDistance));

        public override void BeginTelegraph()
        {
            timer = 0f;
            length = DashLength(Facing);
            poser.SetAct(OiiaCatAct.DashReady);
            area.ShowRect(Here, Facing, length + echo.hitLength * 0.5f, echo.hitWidth, Data.canBlock);
        }

        float length;

        public override void TickTelegraph(float dt)
        {
            Tick(dt);
            if (Locked(echo.lockTime)) return;
            Boss.FaceTarget(dt);
            length = DashLength(Facing);
            area.MoveRect(Here, Facing, length + echo.hitLength * 0.5f, echo.hitWidth);
        }

        public override void BeginActive()
        {
            timer = 0f;
            step = Step.Dash;
            slashed = false;
            dir = Facing;
            start = Here;
            end = start + dir * length;
            aim = Boss.Target != null ? OnGround(Boss.Target.position) : end;
            poser.SetAct(OiiaCatAct.Dash);
            Boss.SetBodyCollision(false);
            hitbox.SetBox(new Vector3(0f, echo.hitHeight * 0.5f, 0f), new Vector3(echo.hitWidth, echo.hitHeight, echo.hitLength));
            hitbox.Activate(CreateDamage());
            area.Strike();
            area.Hide();
            TimedFx.Spawn(dustPrefab, start, Quaternion.LookRotation(-dir), dustColor, 1.5f);
            Impact(BossImpactKind.OiiaDash, start);
        }

        public override bool TickActive(float dt)
        {
            timer += dt;
            switch (step)
            {
                case Step.Dash:
                    float t = Mathf.Clamp01(timer / echo.dashTime);
                    Boss.transform.position = Vector3.Lerp(start, end, t);
                    if (!slashed && Vector3.Dot(Here - aim, dir) > -0.6f)
                    {
                        slashed = true;
                        Slash(aim, dir, slashColor, -34f);
                    }
                    if (t >= 1f) BeginEcho();
                    return false;
                case Step.Echo:
                    Boss.FaceTarget(dt);
                    if (timer > SkidTime) poser.SetAct(OiiaCatAct.Prowl);
                    float leap = Mathf.Clamp01(timer / echo.echoLeap);
                    phantom.transform.position = Vector3.Lerp(split, stand, 1f - (1f - leap) * (1f - leap));
                    phantom.Poser.SetAct(leap < 1f ? OiiaCatAct.Dash : OiiaCatAct.None);
                    phantom.Poser.SetPaw(true, leap < 1f ? PawPose.Rest : PawPose.Raised);
                    area.SetFill(timer / echo.echoDelay);
                    if (timer >= echo.echoDelay) StrikeEcho();
                    return false;
                case Step.Strike:
                    if (timer < echo.echoWindow) return false;
                    phantom.Hitbox.Deactivate();
                    step = Step.Done;
                    return true;
                default:
                    return true;
            }
        }

        void Slash(Vector3 at, Vector3 d, Color color, float tilt)
        {
            TimedFx.Spawn(slashPrefab, at + Vector3.up * slashHeight, Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, tilt), color);
            Impact(BossImpactKind.PawSwipe, at);
        }

        void BeginEcho()
        {
            hitbox.Deactivate();
            Boss.SetBodyCollision(true);
            timer = 0f;
            step = Step.Echo;
            poser.SetAct(OiiaCatAct.Skid);
            split = Here;
            Vector3 d = Boss.Target != null ? Flat(Boss.Target.position - split) : -dir;
            aim = d.sqrMagnitude > 1e-3f ? d.normalized : -dir;
            stand = split + aim * Mathf.Max(0f, d.magnitude - echo.echoShort);
            phantom.Appear(split, Quaternion.LookRotation(aim));
            phantom.Telegraph(echo.echoDelay);
            Telegraph(Data.canBlock, echo.echoDelay);
            area.ShowSector(stand, aim, echo.echoReach, echo.echoAngle, area.ColorFor(Data.canBlock));
        }

        void StrikeEcho()
        {
            timer = 0f;
            step = Step.Strike;
            phantom.Poser.SetPaw(true, PawPose.Strike);
            phantom.Hitbox.SetSector(new Vector3(0f, echo.hitHeight * 0.5f, 0f), echo.echoReach, echo.hitHeight, echo.echoAngle);
            phantom.Hitbox.Activate(new DamageInfo(echo.echoDamage, Data.canBlock, Data.canParry, 0f));
            area.Strike();
            area.Hide();
            Slash(stand + aim * (echo.echoReach * 0.5f), aim, echoColor, 30f);
        }

        // 殘影被打碎：第二下取消
        void HandleShattered(BossPhantom p)
        {
            if (step != Step.Echo && step != Step.Strike) return;
            step = Step.Done;
            area.Hide();
        }

        public override void BeginRecovery()
        {
            phantom.Vanish();
            poser.SetAct(NextInCombo != null ? OiiaCatAct.None : OiiaCatAct.Lick);
        }

        public override void End()
        {
            step = Step.Done;
            phantom.Vanish();
            base.End();
        }
    }
}
