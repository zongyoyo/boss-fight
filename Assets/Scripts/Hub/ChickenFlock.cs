using BossFight.Player;
using BossFight.Progression;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 後院的雞（純視覺，沒有碰撞）：在家附近散步、停下來啄地，玩家靠近就跑開。
    /// 由 HubSceneryBuilder 建立與接線，走路與逃跑的數值在 HubAtmosphereData 的「雞」；玩家由 PlayerSpawner 交給 BindPlayer。
    /// </summary>
    [DisallowMultipleComponent]
    public class ChickenFlock : MonoBehaviour, IPlayerBinding
    {
        [SerializeField] HubAtmosphereData data;
        [Tooltip("活動範圍的半徑 (m)，圓心是這個物件")]
        [SerializeField, Min(0.5f)] float roamRadius = 2.6f;
        [SerializeField] Transform[] chickens;
        [Tooltip("對應的頭（軸心在脖子），啄地時往下轉")]
        [SerializeField] Transform[] heads;

        const float TurnSharpness = 9f;
        const float HopHeight = 0.05f;

        struct Bird
        {
            public Vector3 target;
            public float wait;
            public bool fleeing;
            public float phase;
            public Quaternion headRest; // 頭相對身體的原始朝向（模型匯入的軸向）
        }

        Bird[] birds;
        Transform player;

        public void BindPlayer(PlayerRig rig) => player = rig != null ? rig.transform : null;

        void Start()
        {
            birds = new Bird[chickens.Length];
            for (int i = 0; i < birds.Length; i++)
            {
                birds[i].target = chickens[i].position;
                birds[i].wait = Random.Range(0f, data.chickenPause.y);
                birds[i].phase = Random.value * 10f;
                birds[i].headRest = Quaternion.Inverse(chickens[i].rotation) * heads[i].rotation;
            }
        }

        void Update()
        {
            for (int i = 0; i < birds.Length; i++) Step(ref birds[i], chickens[i], heads[i]);
        }

        void Step(ref Bird bird, Transform body, Transform head)
        {
            var position = body.position;
            if (player != null && Flat(position - player.position).sqrMagnitude < data.chickenFleeDistance * data.chickenFleeDistance)
            {
                bird.fleeing = true;
                bird.wait = 0f;
                bird.target = FleeTarget(position);
            }
            else if (bird.wait > 0f)
            {
                bird.wait -= Time.deltaTime;
                if (bird.wait <= 0f) bird.target = transform.position + RandomPoint();
            }

            float speed = bird.fleeing ? data.chickenFleeSpeed : data.chickenWalkSpeed;
            var to = Flat(bird.target - position);
            bool moving = bird.wait <= 0f && to.magnitude > 0.08f;
            if (moving)
            {
                bird.phase += Time.deltaTime * speed * 9f;
                position += to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude);
                body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-TurnSharpness * Time.deltaTime));
            }
            else if (bird.wait <= 0f)
            {
                bird.fleeing = false;
                bird.wait = Random.Range(data.chickenPause.x, data.chickenPause.y);
            }
            else bird.phase += Time.deltaTime;
            position.y = transform.position.y + (moving ? Mathf.Abs(Mathf.Sin(bird.phase)) * HopHeight * (bird.fleeing ? 2f : 0.5f) : 0f);
            body.position = position;

            // 走路時頭前後點；停下來時每隔一陣子連啄幾下
            float peck = moving ? Mathf.Sin(bird.phase * 2f) * 0.12f : Mathf.Max(0f, Mathf.Sin(bird.phase * 7f)) * (Mathf.Sin(bird.phase * 0.9f) > 0f ? 1f : 0f);
            head.rotation = body.rotation * Quaternion.Euler(peck * data.chickenPeckAngle, 0f, 0f) * bird.headRest;
        }

        // 遠離玩家；已經在範圍邊上時改成繞著邊跑，不會卡在邊緣發抖
        Vector3 FleeTarget(Vector3 position)
        {
            var home = transform.position;
            var away = Flat(position - player.position).normalized;
            var target = position + away * roamRadius * 0.6f;
            if (Flat(target - home).magnitude <= roamRadius) return target;
            var side = Vector3.Cross(Vector3.up, Flat(position - home).normalized);
            if (Vector3.Dot(side, away) < 0f) side = -side;
            return home + (Flat(position - home).normalized * 0.75f + side * 0.65f).normalized * roamRadius;
        }

        Vector3 RandomPoint()
        {
            var p = Random.insideUnitCircle * roamRadius;
            return new Vector3(p.x, 0f, p.y);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
