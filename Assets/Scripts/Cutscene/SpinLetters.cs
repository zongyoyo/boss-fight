using System;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 大迴旋的大字 O、I、I、A：浮在場地上空、貓的後面，低面數立體字排成一個字，一直面向鏡頭。
    /// 每個字拆成幾塊，出現時轉著飛進來拼上（Show），跟著拍子亮一下（Pulse），貓砸到地上時整排被炸飛（Shatter）；中途收掉用 Hide。
    /// 物件與網格由 Editor/GrandSpinStageBuilder 產生；這裡的數字全是視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class SpinLetters : MonoBehaviour
    {
        [Serializable]
        public class Letter
        {
            public Transform root;
            [Tooltip("拼成這個字的幾塊（root 的子物件，位置是拼好的樣子）")]
            public Renderer[] pieces = Array.Empty<Renderer>();
        }

        [SerializeField] Letter[] letters = Array.Empty<Letter>();
        [Tooltip("面向的鏡頭")]
        [SerializeField] Transform viewCamera;
        [Tooltip("正面的顏色：平常、剛出現與跟著拍子亮的那一下")]
        [SerializeField, ColorUsage(false, true)] Color face = new Color(1.5f, 0.1f, 0.06f);
        [SerializeField, ColorUsage(false, true)] Color hot = new Color(7f, 2.4f, 1.5f);
        [Tooltip("一塊飛進來拼上的時間、每一塊晚多久（秒）")]
        [SerializeField] Vector2 joinTime = new Vector2(0.3f, 0.05f);
        [Tooltip("從多遠飛進來（字高的倍數）、轉幾度")]
        [SerializeField] Vector2 joinFrom = new Vector2(1.6f, 260f);
        [Tooltip("亮一下多快暗回來（每秒）")]
        [Min(0.1f)] [SerializeField] float cool = 2.4f;
        [Tooltip("跟著鏡頭轉過來的平滑時間（秒）")]
        [Min(0.01f)] [SerializeField] float faceSmooth = 0.25f;
        [Tooltip("從鏡頭看過去，在場地中央後面多遠 (m)：貓在字的前面")]
        [Min(0f)] [SerializeField] float behind = 7f;
        [Tooltip("上下飄多少（m）、每秒幾下")]
        [SerializeField] Vector2 floating = new Vector2(0.16f, 0.45f);
        [Tooltip("炸飛的速度 (m/s)、往上多少、重力、轉速（度/秒）")]
        [SerializeField] Vector4 blast = new Vector4(20f, 7f, 22f, 520f);
        [Tooltip("炸飛後多久縮完（秒）")]
        [Min(0.05f)] [SerializeField] float blastTime = 0.95f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        class Piece
        {
            public Vector3 home, away, axis, velocity, from;
            public Quaternion turn;
            public float delay, spin;
        }

        MaterialPropertyBlock block;
        Piece[][] pieces;
        float[] age, heat;
        Vector3 rest;
        float yawVelocity, shatter = -1f, clock;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            rest = transform.localPosition;
            age = new float[letters.Length];
            heat = new float[letters.Length];
            pieces = new Piece[letters.Length][];
            for (int i = 0; i < letters.Length; i++)
            {
                pieces[i] = new Piece[letters[i].pieces.Length];
                for (int k = 0; k < pieces[i].Length; k++) pieces[i][k] = new Piece { home = letters[i].pieces[k].transform.localPosition };
            }
            Hide();
        }

        /// <summary>第 index 個字飛進來拼上。</summary>
        public void Show(int index)
        {
            if (index < 0 || index >= letters.Length) return;
            if (shatter >= 0f) Hide();
            if (Shown == 0) Face(0f);
            letters[index].root.gameObject.SetActive(true);
            age[index] = 0f;
            heat[index] = 1f;
            for (int k = 0; k < pieces[index].Length; k++)
            {
                var p = pieces[index][k];
                Vector2 around = UnityEngine.Random.insideUnitCircle.normalized;
                p.away = p.home + new Vector3(around.x, around.y, UnityEngine.Random.Range(-0.6f, 0.6f)) * joinFrom.x;
                p.axis = UnityEngine.Random.onUnitSphere;
                p.delay = k * joinTime.y;
            }
            Place(0f);
        }

        /// <summary>亮著的字跟著拍子亮一下（strength 0..1）。</summary>
        public void Pulse(float strength)
        {
            for (int i = 0; i < heat.Length; i++) heat[i] = Mathf.Max(heat[i], strength);
        }

        /// <summary>整排被 source（世界座標）炸飛、縮掉。</summary>
        public void Shatter(Vector3 source)
        {
            if (Shown == 0) return;
            shatter = 0f;
            for (int i = 0; i < letters.Length; i++)
            {
                for (int k = 0; k < pieces[i].Length; k++)
                {
                    var p = pieces[i][k];
                    var t = letters[i].pieces[k].transform;
                    p.from = t.position;
                    p.turn = t.rotation;
                    p.velocity = (t.position - source).normalized * (blast.x * UnityEngine.Random.Range(0.7f, 1.25f)) + Vector3.up * blast.y + UnityEngine.Random.insideUnitSphere * 5f;
                    p.axis = UnityEngine.Random.onUnitSphere;
                    p.spin = blast.w * UnityEngine.Random.Range(0.6f, 1.4f);
                }
            }
        }

        public void Hide()
        {
            shatter = -1f;
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i].root.gameObject.SetActive(false);
                heat[i] = 0f;
            }
        }

        int Shown
        {
            get
            {
                int n = 0;
                foreach (var l in letters) if (l.root.gameObject.activeSelf) n++;
                return n;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Shown == 0) return;
            clock += dt;
            if (shatter >= 0f) Fly(dt);
            else
            {
                Face(faceSmooth);
                Place(dt);
            }
            Tint(dt);
        }

        // 整排只繞著直立軸轉向鏡頭
        void Face(float smooth)
        {
            if (viewCamera == null) return;
            Vector3 to = transform.parent.position - viewCamera.position; // 字的正面是 −Z
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, now = transform.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, smooth > 0f ? Mathf.SmoothDampAngle(now, want, ref yawVelocity, smooth) : want, 0f);
            transform.localPosition = rest + transform.rotation * Vector3.forward * behind + Vector3.up * (Mathf.Sin(clock * floating.y * Mathf.PI * 2f) * floating.x);
        }

        void Place(float dt)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                if (!letters[i].root.gameObject.activeSelf) continue;
                age[i] += dt;
                for (int k = 0; k < pieces[i].Length; k++)
                {
                    var p = pieces[i][k];
                    float u = Mathf.Clamp01((age[i] - p.delay) / joinTime.x), left = 1f - u;
                    float s = 1f - left * left * left + Mathf.Sin(u * Mathf.PI) * 0.12f * u; // 衝過頭一點再卡緊
                    var t = letters[i].pieces[k].transform;
                    t.localPosition = Vector3.LerpUnclamped(p.away, p.home, s);
                    t.localRotation = Quaternion.AngleAxis(joinFrom.y * left * left, p.axis);
                    t.localScale = Vector3.one * Mathf.Clamp01(u * 2.5f);
                }
            }
        }

        void Fly(float dt)
        {
            shatter += dt;
            float u = shatter / blastTime;
            if (u >= 1f)
            {
                Hide();
                return;
            }
            for (int i = 0; i < letters.Length; i++)
            {
                for (int k = 0; k < pieces[i].Length; k++)
                {
                    var p = pieces[i][k];
                    var t = letters[i].pieces[k].transform;
                    t.position = p.from + p.velocity * shatter + Vector3.down * (0.5f * blast.z * shatter * shatter);
                    t.rotation = Quaternion.AngleAxis(p.spin * shatter, p.axis) * p.turn;
                    t.localScale = Vector3.one * (1f - u * u);
                }
            }
        }

        void Tint(float dt)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                heat[i] = Mathf.MoveTowards(heat[i], 0f, cool * dt);
                block.SetColor(BaseColorId, Color.Lerp(face, hot, heat[i] * heat[i]));
                foreach (var r in letters[i].pieces) r.SetPropertyBlock(block, 1); // 第 2 個材質是正面
            }
        }
    }
}
