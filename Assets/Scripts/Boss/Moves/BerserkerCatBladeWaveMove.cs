using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss.Moves
{
    /// <summary>
    /// 瞬刃劍氣（T40）：丟出啟動的取刀技（玩家離刀插點 2.7 m 以上），白光可擋，結束架式右後。數值讀 BerserkerCatBladeWaveData。
    /// 預兆前段 vanishTime：化為殘影消失（BerserkerCatAfterimage、模型藏起來、無敵、關掉本體碰撞），原地鈴鐺一響（3D）、BerserkerVanish，刀周圍的地面泛白光。
    /// 現身（停頓開始）：鎖定方向（瞄準玩家當下的位置），站到刀背對玩家的那一側、右手握住刀柄（場上的刀換成手上的刀），
    /// 地上寬 waveWidth、長 waveLength 的白色長方形從刀往外填滿，填滿那一刻出招。
    /// 出招：拔刀橫揮（WaveFollow），劍氣（月牙）waveTime 秒從刀推進到底，判定是前緣這一幀掃過的方塊（反應中）；地上留一道刀痕 scarTime 秒。
    /// End／Interrupt 一定解除隱藏、無敵與碰撞。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatBladeWaveMove : BerserkerCatMove
    {
        [Header("判定與範圍")]
        [Tooltip("劍氣的判定（獨立的子物件：每幀擺到劍氣前緣），attacker 指向 Boss 根物件")]
        [SerializeField] Hitbox hitbox;
        [Tooltip("地面範圍提示（執行時生成兩份：預示線、刀痕）")]
        [SerializeField] GroundTelegraph telegraphPrefab;

        [Header("殘影與特效（視覺）")]
        [Tooltip("消失時留在原地的殘影")]
        [SerializeField] BerserkerCatAfterimage afterimage;
        [Tooltip("刀周圍的地面泛白光")]
        [SerializeField] TimedFx glowPrefab;
        [SerializeField] [ColorUsage(true, true)] Color glowColor = new Color(3f, 3f, 3.2f, 1f);
        [Min(0f)] [SerializeField] float glowSize = 1.8f;
        [Tooltip("劍氣的月牙（執行時生成一份，招式自己移動與淡出）")]
        [SerializeField] Renderer wavePrefab;
        [SerializeField] [ColorUsage(true, true)] Color waveColor = new Color(3f, 3f, 3.3f, 1f);
        [Tooltip("月牙離地高度 (m)")]
        [SerializeField] float waveHeight = 1f;
        [Tooltip("地上刀痕的顏色與寬度 (m)")]
        [SerializeField] [ColorUsage(true, true)] Color scarColor = new Color(0.9f, 0.9f, 0.95f, 0.8f);
        [Min(0.01f)] [SerializeField] float scarWidth = 0.35f;

        BerserkerCatBladeWaveData Wave => Data as BerserkerCatBladeWaveData;

        GroundTelegraph area, scar;
        Renderer waveFx;
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        float timer, front, scarTimer = -1f;
        bool vanished, appeared, hitOpen, waving;
        Vector3 swordPoint, dir;

        /// <summary>現在是消失的狀態（無敵）。</summary>
        public bool Vanished => vanished;
        /// <summary>鎖定的劍氣方向（現身後）。</summary>
        public Vector3 Direction => dir;
        public Vector3 SwordPoint => swordPoint;
        /// <summary>劍氣前緣離刀多遠 (m)。</summary>
        public float Front => front;

        void Awake()
        {
            if (Wave == null) Debug.LogError($"[狂戰貓] {name} 的資料不是 BerserkerCatBladeWaveData。", this);
            block = new MaterialPropertyBlock();
            if (telegraphPrefab != null)
            {
                area = Instantiate(telegraphPrefab);
                area.name = $"{name}_Telegraph";
                scar = Instantiate(telegraphPrefab);
                scar.name = $"{name}_Scar";
            }
            if (wavePrefab != null)
            {
                waveFx = Instantiate(wavePrefab);
                waveFx.name = $"{name}_Wave";
                waveFx.enabled = false;
            }
        }

        void OnDestroy()
        {
            if (area != null) Destroy(area.gameObject);
            if (scar != null) Destroy(scar.gameObject);
            if (waveFx != null) Destroy(waveFx.gameObject);
        }

        void OnEnable()
        {
            if (hitbox != null) hitbox.OnHit += ReportHit;
        }

        void OnDisable()
        {
            if (hitbox != null) hitbox.OnHit -= ReportHit;
        }

        // 刀痕在招式結束後還留著
        void Update()
        {
            if (scarTimer < 0f) return;
            scarTimer -= Time.deltaTime;
            if (scarTimer > 0f) return;
            scarTimer = -1f;
            if (scar != null) scar.Hide();
        }

        public override void BeginTelegraph()
        {
            timer = 0f;
            appeared = hitOpen = waving = false;
            front = 0f;
            swordPoint = SwordPointOr(Boss.transform.position + Flat(Boss.transform.forward).normalized);
            if (afterimage != null) afterimage.Capture();
            if (Bell != null) Bell.Ring(Boss.transform.position + Vector3.up * 1.5f);
            Impact(BossImpactKind.BerserkerVanish, Boss.transform.position + Vector3.up * 1.5f);
            SetVanished(true);
            TimedFx.Spawn(glowPrefab, swordPoint + Vector3.up * 0.03f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), glowColor, glowSize);
            if (Wave.vanishTime <= 0f) Appear();
        }

        // 不呼叫 base（FaceTarget）：現身時鎖定方向
        public override void TickTelegraph(float dt)
        {
            timer += dt;
            if (!appeared && timer >= Wave.vanishTime) Appear();
            if (appeared && area != null)
            {
                float aim = Mathf.Max(0.01f, TelegraphTime - Wave.vanishTime);
                area.SetFill((timer - Wave.vanishTime) / aim);
            }
        }

        public override void BeginActive()
        {
            if (!appeared) Appear();
            var w = Wave;
            timer = 0f;
            front = 0f;
            waving = true;
            Poser.Swing(BerserkerCatMovePose.WaveFollow, w.swingTime);
            if (hitbox != null)
            {
                hitbox.transform.SetPositionAndRotation(swordPoint, Quaternion.LookRotation(dir));
                hitbox.SetBox(new Vector3(0f, w.hitHeight * 0.5f, 0f), new Vector3(w.waveWidth, w.hitHeight, 0.01f));
                hitbox.Activate(new DamageInfo(Damage, Data.canBlock, Data.canParry, 0f, reaction: w.reaction));
                hitOpen = true;
            }
            if (area != null)
            {
                area.SetFill(1f);
                area.Strike();
            }
            if (scar != null)
            {
                scar.ShowRect(swordPoint, dir, 0.01f, scarWidth, scarColor);
                scar.SetFill(1f);
            }
            scarTimer = -1f;
            if (waveFx != null) waveFx.enabled = true;
            Impact(BossImpactKind.BerserkerBladeWave, swordPoint + Vector3.up * waveHeight);
            PlaceWave(0f, 1f);
        }

        public override bool TickActive(float dt)
        {
            var w = Wave;
            float previous = front;
            front = Mathf.Min(w.waveLength, front + w.waveLength / w.waveTime * dt);
            // 判定：前緣這一幀掃過的一段（至少寬 0.6 m，不會在幀與幀之間漏掉）
            if (hitbox != null)
            {
                float from = Mathf.Max(0f, Mathf.Min(previous, front - MinSweep));
                float length = front - from;
                hitbox.transform.SetPositionAndRotation(swordPoint + dir * (from + length * 0.5f), Quaternion.LookRotation(dir));
                hitbox.SetBox(new Vector3(0f, w.hitHeight * 0.5f, 0f), new Vector3(w.waveWidth, w.hitHeight, length));
            }
            if (scar != null) scar.MoveRect(swordPoint, dir, Mathf.Max(0.01f, front), scarWidth);
            float u = front / w.waveLength;
            PlaceWave(front, u > 0.8f ? (1f - u) / 0.2f : 1f);
            if (front < w.waveLength) return false;
            FinishWave();
            return true;
        }

        public override void BeginRecovery() => CloseHit();

        public override void End()
        {
            if (waving) FinishWave();
            CloseHit();
            SetVanished(false);
            if (area != null) area.HideImmediate();
            Poser.ClearMovePose();
            Poser.SetSwordHeld(null);
            Poser.ResetPose();
        }

        const float MinSweep = 0.6f;

        void Appear()
        {
            appeared = true;
            var target = Boss.Target;
            Vector3 to = target != null ? Flat(target.position - swordPoint) : Vector3.zero;
            dir = to.sqrMagnitude > 1e-4f ? to.normalized : Flat(Boss.transform.forward).normalized;
            Vector3 stand = StandToGrip(swordPoint, dir, BerserkerCatMovePose.WaveGrip);
            Boss.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(dir));
            SetVanished(false);
            if (FieldSword != null && FieldSword.OnField) FieldSword.Hide();
            Poser.SetSwordHeld(true);
            Poser.SetMovePoseImmediate(BerserkerCatMovePose.WaveGrip);
            if (area != null)
            {
                area.ShowRect(swordPoint, dir, Wave.waveLength, Wave.waveWidth, Data.canBlock);
                area.SetFill(0f);
            }
        }

        void SetVanished(bool on)
        {
            if (vanished == on) return;
            vanished = on;
            Poser.SetHidden(on);
            SetInvulnerable(on);
            Boss.SetBodyCollision(!on);
        }

        void FinishWave()
        {
            waving = false;
            CloseHit();
            if (waveFx != null) waveFx.enabled = false;
            if (area != null) area.Hide();
            if (scar != null && scar.IsVisible) scarTimer = Wave.scarTime;
        }

        void CloseHit()
        {
            if (hitOpen && hitbox != null) hitbox.Deactivate();
            hitOpen = false;
        }

        void PlaceWave(float distance, float alpha)
        {
            if (waveFx == null) return;
            waveFx.transform.SetPositionAndRotation(swordPoint + dir * distance + Vector3.up * waveHeight, Quaternion.LookRotation(dir));
            waveFx.transform.localScale = Vector3.one * Wave.waveWidth;
            Color c = waveColor * alpha;
            c.a = waveColor.a * alpha;
            waveFx.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            waveFx.SetPropertyBlock(block);
        }
    }
}
