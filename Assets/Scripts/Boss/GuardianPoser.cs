using BossFight.Boss.Moves;
using UnityEngine;
namespace BossFight.Boss
{
    /// <summary>
    /// 逐招的程序化姿勢；只動無碰撞模型，預兆與出手仍由 Boss 事件驅動。
    /// 藤蔓（兩條手臂、兩條背藤）的靜止姿勢就是 prefab 裡節點的旋轉與縮放：平時下垂，預兆抬起，出手時甩到招式的位置，再放回去。
    /// </summary>
    public class GuardianPoser : MonoBehaviour
    {
        [SerializeField] BossController boss;
        [SerializeField] BossStagger stagger;
        [Tooltip("頭（面具）：跟著樹冠點頭，樹冠的位置接在頭上")]
        [SerializeField] Transform head;
        [SerializeField] Transform crown;
        [SerializeField] Transform[] vines;
        [SerializeField] Transform stars;
        [Header("純視覺")]
        [Min(0.01f), SerializeField] float settleTime = 0.35f;
        [Min(0.01f), SerializeField] float vineModelReach = 5.5f;
        [Tooltip("掃擊用哪一條藤（右手臂）")]
        [Min(0), SerializeField] int sweepVine = 1;
        [Tooltip("頭跟著樹冠轉的比例")]
        [Range(0f, 1f), SerializeField] float headFollow = 0.6f;
        [Tooltip("靜止時手臂晃動的角度與速度")]
        [SerializeField] Vector2 armSway = new Vector2(3f, 1.2f);
        [Tooltip("背藤比手臂往後張開多少度")]
        [SerializeField] float backVineSpread = 70f;
        [Min(0.01f), SerializeField] float stunBlendTime = 0.3f;
        enum Pose { Sweep, Slam, Scatter, Storm, Thrust, Ring, Barrage, Seed, Children }
        Pose pose;
        Vector3 crownScale, headPosition, crownOffset;
        Vector3[] vineScales, vineRest;
        float stunBlend, time, warningAge, warningDuration, impactAge = 100f, strikeDuration, reach;
        int strikeIndex, strikes;
        bool stunned, warning, attacking;
        void Awake()
        {
            crownScale = crown.localScale;
            headPosition = head.localPosition;
            crownOffset = crown.localPosition - headPosition;
            vineScales = new Vector3[vines.Length];
            vineRest = new Vector3[vines.Length];
            for (int i = 0; i < vines.Length; i++)
            {
                vineScales[i] = vines[i].localScale;
                Vector3 e = vines[i].localEulerAngles;
                vineRest[i] = new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));
            }
        }
        void OnEnable()
        { boss.OnMoveChosen += Chosen; boss.OnMoveTelegraph += Warning; boss.OnMoveImpact += Impact; boss.OnStateChanged += State; }
        void OnDisable()
        { boss.OnMoveChosen -= Chosen; boss.OnMoveTelegraph -= Warning; boss.OnMoveImpact -= Impact; boss.OnStateChanged -= State; }
        void Chosen(BossMoveChoice choice)
        {
            var move = choice.move;
            pose = move is VineSweepMove ? Pose.Sweep : move is VineSlamMove ? Pose.Slam : move is LeafScatterMove ? Pose.Scatter :
                move is LeafStormMove ? Pose.Storm : move is RootThrustMove ? Pose.Thrust : move is RootRingMove ? Pose.Ring :
                move is SeedBombMove ? Pose.Seed : move is CallChildrenMove ? Pose.Children : Pose.Barrage;
            var data = move.Data as GuardianMoveData;
            strikeDuration = data != null ? data.hitWindow : settleTime;
            reach = data != null ? (pose == Pose.Sweep ? data.radius : data.reach) : vineModelReach;
            strikes = data != null ? data.count : 1;
            strikeIndex = 0; impactAge = strikeDuration + settleTime; warningAge = 0f; attacking = true;
        }
        void Warning(MoveTelegraph info) { warning = true; warningAge = 0f; warningDuration = info.duration; }
        void Impact(BossImpact _) { impactAge = 0f; strikeIndex++; warning = false; }
        void State(BossState value)
        {
            stunned = value == BossState.Stunned;
            if (value == BossState.Idle || value == BossState.Recovery || stunned)
            { warning = attacking = false; if (value == BossState.Idle || stunned) impactAge = strikeDuration + settleTime; }
        }
        void Update()
        {
            float dt = Time.deltaTime; time += dt; impactAge += dt; if (warning) warningAge += dt;
            float charge = warning ? Mathf.SmoothStep(0f, 1f, warningDuration > 0f ? warningAge / warningDuration : 1f) : 0f;
            float swing = Mathf.Clamp01(impactAge / Mathf.Max(strikeDuration, Mathf.Epsilon));
            float release = 1f - Mathf.SmoothStep(0f, 1f, (impactAge - strikeDuration) / settleTime); // 先甩到底，再放回去
            Vector3 crownAngles = new Vector3(Mathf.Sin(time * 1.5f) * 2f, 0f, 0f);
            Vector3 scale = crownScale;
            if (stunned) crownAngles.x = 25f;
            else if (pose == Pose.Scatter)
            {
                crownAngles = new Vector3(-10f * charge, Mathf.Sin(warningAge * 45f) * charge * 8f, release * 10f);
                scale = Vector3.Scale(crownScale, new Vector3(1f + charge * 0.18f + release * 0.12f, 1f - charge * 0.18f, 1f + charge * 0.18f));
            }
            else if (pose == Pose.Storm) crownAngles = new Vector3(-25f * charge + release * 12f, Mathf.Sin(time * 24f) * charge * 6f, 0f);
            else if (pose == Pose.Thrust || pose == Pose.Ring) crownAngles.x += charge * 12f - release * 8f;
            else if (pose == Pose.Barrage) scale = crownScale * (1f + charge * 0.12f);
            else if (pose == Pose.Seed) crownAngles.x = -25f * charge + 30f * release;
            else if (pose == Pose.Children) { scale = crownScale * (1f - charge * 0.15f); crownAngles.z = Mathf.Sin(time * 18f) * charge * 5f; }
            Quaternion nod = Quaternion.Euler(crownAngles * headFollow);
            head.localRotation = nod;
            crown.localPosition = headPosition + nod * crownOffset;
            crown.localRotation = Quaternion.Euler(crownAngles); crown.localScale = scale;
            stunBlend = Mathf.MoveTowards(stunBlend, stunned ? 1f : 0f, dt / stunBlendTime);
            for (int i = 0; i < vines.Length; i++) PoseVine(i, warning, charge, swing, release);
            stars.gameObject.SetActive(stunned); stars.Rotate(Vector3.up, dt * 120f, Space.Self);
        }

        void PoseVine(int i, bool raising, float charge, float swing, float release)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            Vector3 rest = vineRest[i];
            float yaw = side * (Mathf.Abs(rest.y) > 90f ? backVineSpread : 0f);
            Vector3 raised = rest, struck = rest;
            float length = vineScales[i].z;
            switch (pose)
            {
                case Pose.Sweep:
                    if (i != sweepVine) break;
                    Vector3 far = Aim(i, reach);
                    raised = new Vector3(-25f, -110f, 25f);
                    struck = new Vector3(far.x, strikeIndex % 2 == 0 ? Mathf.Lerp(180f, -180f, swing) : Mathf.Lerp(-75f, 75f, swing), 0f);
                    swing = 1f; // 掃的角度已經算在 struck 裡
                    length = far.z;
                    break;
                case Pose.Slam:
                    Vector3 hit = Aim(i, reach);
                    raised = new Vector3(-80f, side * 12f, 0f);
                    struck = new Vector3(hit.x, hit.y, 0f);
                    length = hit.z;
                    // 只舉會用到的藤；還沒輪到的維持舉著，打完的放回去
                    if (i >= strikes) { raising = false; release = 0f; }
                    else if (strikeIndex > 0 && i != (strikeIndex - 1) % vines.Length)
                    {
                        raising = attacking && strikeIndex <= i;
                        charge = 1f; release = 0f;
                    }
                    break;
                case Pose.Scatter: case Pose.Storm:
                    raised = new Vector3(-30f, side * 80f + yaw, 0f); struck = new Vector3(15f, side * 100f + yaw * 0.7f, 0f); break;
                case Pose.Thrust: case Pose.Ring:
                    raised = new Vector3(-50f, side * 25f + yaw, 0f); struck = new Vector3(60f, side * 25f + yaw, 0f); break;
                case Pose.Barrage:
                    raised = new Vector3(-70f, side * 45f + yaw, 0f); struck = new Vector3(55f, side * 45f + yaw, 0f); break;
                case Pose.Seed:
                    raised = new Vector3(-70f, side * 20f + yaw, 0f); struck = new Vector3(40f, side * 20f + yaw, 0f); break;
                case Pose.Children:
                    raised = new Vector3(45f, side * 40f + yaw, 0f); struck = new Vector3(0f, side * 80f + yaw, 0f); break;
            }
            float weight = raising ? charge : release;
            Vector3 active = raising ? raised : Vector3.Lerp(raised, struck, swing);
            Vector3 idle = rest;
            idle.x += Mathf.Sin(time * armSway.y + i * 1.7f) * armSway.x;
            Vector3 angles = Vector3.Lerp(idle, active, weight);
            if (stunBlend > 0f) angles = Vector3.Lerp(angles, new Vector3(86f, side * 25f + yaw, 0f), stunBlend);
            Vector3 vineScale = vineScales[i];
            vineScale.z = Mathf.Lerp(vineScale.z, length, weight * (1f - stunBlend));
            vines[i].localRotation = Quaternion.Euler(angles); vines[i].localScale = vineScale;
        }

        /// <summary>讓第 i 條藤的尖端落在正前方 distance 公尺的地面：x = 往下的角度、y = 朝中線的角度、z = 要拉長的倍率。</summary>
        Vector3 Aim(int i, float distance)
        {
            Vector3 from = vines[i].localPosition;
            float forward = Mathf.Max(distance - from.z, 0.01f), flat = new Vector2(from.x, forward).magnitude;
            return new Vector3(Mathf.Atan2(from.y, flat) * Mathf.Rad2Deg, Mathf.Atan2(-from.x, forward) * Mathf.Rad2Deg,
                new Vector2(flat, from.y).magnitude / vineModelReach);
        }
    }
}
