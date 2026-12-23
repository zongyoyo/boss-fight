using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 遠處的雷雨閃電（狂戰貓場景）：每 intervalMin–intervalMax 秒在場地外遠方的天空劈一道鋸齒閃電柱（LineRenderer，執行期隨機折線），
    /// 同時讓閃光燈（不投影子的方向光，平常強度 0）亮一兩下照亮場地，delay 秒後播雷聲（2D，AudioManager）。
    /// 跟著遊戲時間走（暫停、畫面停頓時停住）。墜月期間由 Cutscene 層的 BerserkerCatFinisherStage 呼叫 SetDimmed，亮度乘 finisherScale。
    /// 純表現，不影響戰鬥；閃電的位置與時間是隨機的，數值在 StormWeatherData。
    /// </summary>
    [DisallowMultipleComponent]
    public class StormLightning : MonoBehaviour
    {
        [SerializeField] StormWeatherData data;
        [Tooltip("閃光燈（方向光、不投影子、平常強度 0）")]
        [SerializeField] Light flashLight;
        [Tooltip("閃電柱：主幹與分岔輪流用（world space 的 LineRenderer）")]
        [SerializeField] LineRenderer[] bolts = new LineRenderer[0];
        [Tooltip("場地中心")]
        [SerializeField] Transform center;
        [SerializeField] AudioManager audioManager;

        float nextStrike, boltTimer = -1f, thunderAt = -1f, flashTimer = -1f, secondFlashAt = -1f;
        float scale = 1f;
        MaterialPropertyBlock block;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        static readonly int FlashId = Shader.PropertyToID("_StormFlash");
        readonly HashSet<object> holders = new HashSet<object>();
        Vector3 flashFrom = Vector3.up;

        /// <summary>閃光的亮度 0..1（天空與霧跟著亮，ArenaAtmosphere 訂閱）；只在閃的那幾幀送。</summary>
        public event Action<float> OnFlash;

        /// <summary>目前亮著的閃電數（Debug 與測試用）。</summary>
        public int Strikes { get; private set; }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (flashLight != null) flashLight.intensity = 0f;
            foreach (var b in bolts) if (b != null) b.enabled = false;
            nextStrike = data != null ? data.firstDelay : float.PositiveInfinity;
        }

        /// <summary>墜月期間變暗（使用者決定：照常打、亮度低一點）。</summary>
        public void SetDimmed(bool dimmed) => scale = dimmed && data != null ? data.finisherScale : 1f;

        /// <summary>先不要劈（正在閃的照樣閃完）：還沒變成暴風雨、或 Boss 正在出落雷招式。各來源分開登記，全部放開才繼續倒數。</summary>
        public void SetHeld(object source, bool held)
        {
            if (held) holders.Add(source);
            else holders.Remove(source);
        }

        void OnDisable() => Shader.SetGlobalVector(FlashId, Vector4.zero);

        /// <summary>立刻劈一道（測試用）。</summary>
        public void StrikeNow() => nextStrike = 0f;

        void Update()
        {
            if (data == null) return;
            float dt = Time.deltaTime;
            UpdateBolts(dt);
            UpdateFlash(dt);
            if (holders.Count == 0) nextStrike -= dt;
            if (nextStrike <= 0f && holders.Count == 0)
            {
                Strike();
                nextStrike = UnityEngine.Random.Range(data.intervalMin, Mathf.Max(data.intervalMin, data.intervalMax));
            }
            if (thunderAt >= 0f)
            {
                thunderAt -= dt;
                if (thunderAt < 0f) Thunder();
            }
        }

        void Strike()
        {
            Strikes++;
            Vector3 c = center != null ? center.position : Vector3.zero;
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float distance = UnityEngine.Random.Range(data.distanceMin, Mathf.Max(data.distanceMin, data.distanceMax));
            Vector3 top = c + dir * distance + Vector3.up * data.boltTop;
            Vector3 bottom = c + dir * (distance + UnityEngine.Random.Range(-8f, 8f)) + Vector3.Cross(Vector3.up, dir) * UnityEngine.Random.Range(-12f, 12f) + Vector3.up * data.boltBottom;

            int used = 0;
            if (bolts.Length > 0 && bolts[0] != null)
            {
                var points = Jagged(top, bottom, data.boltSegments, data.boltJitter);
                SetBolt(bolts[0], points, data.boltWidth);
                used = 1;
                int branches = Mathf.Min(bolts.Length - 1, UnityEngine.Random.Range(0, data.maxBranches + 1));
                for (int i = 0; i < branches; i++)
                {
                    var from = points[UnityEngine.Random.Range(1, Mathf.Max(2, points.Length - 2))];
                    Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * UnityEngine.Random.Range(-1f, 1f) + dir * UnityEngine.Random.Range(-0.3f, 0.3f);
                    Vector3 to = from + side * UnityEngine.Random.Range(10f, 22f) + Vector3.down * UnityEngine.Random.Range(10f, 24f);
                    SetBolt(bolts[used], Jagged(from, to, Mathf.Max(3, data.boltSegments / 2), data.boltJitter * 0.6f), data.boltWidth * 0.55f);
                    used++;
                }
            }
            for (int i = used; i < bolts.Length; i++) if (bolts[i] != null) bolts[i].enabled = false;
            boltTimer = data.boltTime;

            if (flashLight != null)
            {
                flashLight.transform.rotation = Quaternion.LookRotation((c - top).normalized);
                flashLight.color = data.flashColor;
            }
            flashFrom = (top - c).normalized;
            flashTimer = 0f;
            secondFlashAt = UnityEngine.Random.value < data.doubleFlashChance ? data.doubleFlashDelay : -1f;
            thunderAt = UnityEngine.Random.Range(data.thunderDelayMin, Mathf.Max(data.thunderDelayMin, data.thunderDelayMax));
        }

        static Vector3[] Jagged(Vector3 from, Vector3 to, int segments, float jitter)
        {
            var points = new Vector3[segments + 1];
            Vector3 axis = to - from;
            Vector3 side = Vector3.Cross(axis, Vector3.up);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 depth = Vector3.Cross(axis, side).normalized;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 p = from + axis * t;
                if (i > 0 && i < segments) p += side * UnityEngine.Random.Range(-jitter, jitter) + depth * UnityEngine.Random.Range(-jitter, jitter) * 0.5f;
                points[i] = p;
            }
            return points;
        }

        void SetBolt(LineRenderer line, Vector3[] points, float width)
        {
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.widthMultiplier = width;
            line.enabled = true;
        }

        // 閃電柱閃爍幾下後消失
        void UpdateBolts(float dt)
        {
            if (boltTimer < 0f) return;
            boltTimer -= dt;
            float t = 1f - Mathf.Clamp01(boltTimer / Mathf.Max(0.01f, data.boltTime));
            float flicker = (Mathf.Sin(t * 40f) > -0.3f ? 1f : 0.25f) * (1f - t * t);
            block.SetColor(ColorId, data.boltColor * (flicker * scale));
            foreach (var b in bolts)
            {
                if (b == null || !b.enabled) continue;
                b.SetPropertyBlock(block);
                if (boltTimer < 0f) b.enabled = false;
            }
        }

        void UpdateFlash(float dt)
        {
            if (flashLight == null) return;
            if (flashTimer < 0f)
            {
                flashLight.intensity = 0f;
                return;
            }
            flashTimer += dt;
            float ft = Mathf.Max(0.01f, data.flashTime);
            float a = Pulse(flashTimer / ft);
            if (secondFlashAt >= 0f) a = Mathf.Max(a, 0.8f * Pulse((flashTimer - secondFlashAt) / ft));
            flashLight.intensity = data.flashIntensity * a * scale;
            float end = Mathf.Max(ft, secondFlashAt >= 0f ? secondFlashAt + ft : 0f);
            if (flashTimer >= end)
            {
                flashTimer = -1f;
                a = 0f;
            }
            Shader.SetGlobalVector(FlashId, new Vector4(flashFrom.x, flashFrom.y, flashFrom.z, a * scale)); // 雷雲 shader 讀
            OnFlash?.Invoke(a * scale);
        }

        // 0..1 的閃光：一下子亮起、再快速暗掉
        static float Pulse(float t)
        {
            if (t < 0f || t > 1f) return 0f;
            return t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f;
        }

        void Thunder()
        {
            if (audioManager != null) audioManager.Play(data.thunderSound);
        }
    }
}
