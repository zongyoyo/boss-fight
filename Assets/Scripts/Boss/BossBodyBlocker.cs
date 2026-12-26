using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 讓看得到的身體擋得住人：每幀在骨頭擺好之後，把陷進身體的玩家沿水平方向推出來。身體是幾段跟著骨頭走的直立柱（俯視是膠囊形），所以轉頭、伏低、轉身都貼著外觀。
    /// 用玩家自己的 CharacterController.Move 推：牆擋得住，不會像實心碰撞那樣把人擠進牆裡。推不動（背後是牆）時留下 Overlap，由外觀那邊讓開。
    /// 根物件的膠囊照舊負責 BodyRadius；招式關掉本體碰撞（衝撞、龍捲風、大迴旋）或跳離地面時這裡也不擋。
    /// </summary>
    [DefaultExecutionOrder(-40)] // 在 OiiaCatPoser（-50）擺好骨頭之後、Cinemachine 算鏡頭之前
    [DisallowMultipleComponent]
    public class BossBodyBlocker : MonoBehaviour
    {
        [Serializable]
        public class Part
        {
            [Tooltip("這一段身體的兩端：骨頭與它的區域座標位移（m）；兩端同一根骨頭就是一個圓")]
            public Transform from, to;
            public Vector3 fromOffset, toOffset;
            [Tooltip("俯視的半徑（m）")]
            [Min(0f)] public float radius = 0.5f;
        }

        [SerializeField] BossController boss;
        [SerializeField] Part[] parts = Array.Empty<Part>();
        [Tooltip("推開的最快速度（m/s）；要比玩家跑步、翻滾快，才走不進身體")]
        [Min(0f)] [SerializeField] float pushSpeed = 9f;
        [Tooltip("本體離地超過多少就不擋（m）：飛撲時從頭上過去")]
        [Min(0f)] [SerializeField] float maxHeight = 0.3f;

        const float Ground = 0.03f; // 推的時候順便往下壓一點：CharacterController 只記得最後一次 Move 有沒有踩到地

        Transform known;
        CharacterController who;

        /// <summary>推完之後還陷在身體裡多深（m）；大於 0 = 玩家被牆卡住。</summary>
        public float Overlap { get; private set; }

        void LateUpdate()
        {
            Overlap = 0f;
            float dt = Time.deltaTime;
            if (dt <= 0f || boss == null || !boss.HasBodyCollision || transform.position.y - boss.ArenaCenter.y > maxHeight) return;
            if (boss.Target != known)
            {
                known = boss.Target;
                who = known != null ? known.GetComponent<CharacterController>() : null;
            }
            if (who == null || !who.enabled) return;

            float budget = pushSpeed * dt;
            for (int i = 0; i < 3 && budget > 0f; i++) // 夾在頭和身體中間時，推開一段可能又碰到另一段
            {
                float depth = Deepest(out Vector3 away);
                if (depth <= 0f) return;
                float step = Mathf.Min(depth, budget);
                budget -= step;
                who.Move(away * step + (who.isGrounded ? Vector3.down * Ground : Vector3.zero));
            }
            Overlap = Mathf.Max(0f, Deepest(out _));
        }

        float Deepest(out Vector3 away)
        {
            Vector3 p = who.transform.TransformPoint(who.center);
            p.y = 0f;
            float reach = who.radius + who.skinWidth, deepest = 0f;
            away = Vector3.zero;
            foreach (var part in parts)
            {
                if (part.from == null || part.to == null) continue;
                Vector3 a = part.from.TransformPoint(part.fromOffset), b = part.to.TransformPoint(part.toOffset);
                a.y = b.y = 0f;
                Vector3 line = b - a;
                float t = line.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, line) / line.sqrMagnitude) : 0f;
                Vector3 off = p - (a + line * t);
                float distance = off.magnitude, depth = part.radius + reach - distance;
                if (depth <= deepest) continue;
                deepest = depth;
                away = distance > 1e-3f ? off / distance : transform.forward;
            }
            return deepest;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            foreach (var part in parts)
            {
                if (part.from == null || part.to == null) continue;
                Gizmos.DrawWireSphere(part.from.TransformPoint(part.fromOffset), part.radius);
                Gizmos.DrawWireSphere(part.to.TransformPoint(part.toOffset), part.radius);
            }
        }
    }
}
