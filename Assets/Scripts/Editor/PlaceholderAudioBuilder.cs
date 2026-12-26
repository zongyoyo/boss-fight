using BossFight.Core;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 程序合成 OIIA 貓的佔位音效（44.1 kHz 單聲道 16-bit WAV）：
    /// 演出用的腳步（沙地 4 步，1.3 秒）、風聲（8 秒無縫循環）、法陣嗡鳴（4 秒，前 2.5 秒漸強）、雷聲（1.5 秒，炸裂聲接低頻悶雷）、唱片刮擦（0.55 秒，轉階段音樂中斷）；
    /// 戰鬥的打擊回饋（T11，BuildCombatSounds）：揮刀、命中、格擋、盾反、受擊、預兆、Boss 的撞牆與落地…。
    /// Dec 9 起每個聲音都登記在音效對照表（SoundTableEditor.Ensure：表裡已經有的列不動），檔案位置照 ID（Assets/Audio/Sfx/Player、Sfx/OiiaCat…）；
    /// 檔案每次重建覆寫，但只覆寫還標著佔位的列在用的檔案（換成正式音效、取消佔位後重建不會蓋掉）。
    /// 選單 Tools > Audio > Build Placeholder Sounds；IntroCutsceneBuilder、CombatFeedbackBuilder 也會呼叫。
    /// </summary>
    public static class PlaceholderAudioBuilder
    {
        const int Rate = 44100;

        /// <summary>演出 Timeline 用的音效 ID。</summary>
        public struct Result
        {
            public SoundId footsteps;
            public SoundId wind;
            public SoundId hum;
            public SoundId thunder;
            public SoundId scratch;
        }

        [MenuItem("Tools/Audio/Build Placeholder Sounds")]
        public static void BuildFromMenu()
        {
            Build();
            BuildCombatSounds();
            SoundTableEditor.Save();
        }

        /// <summary>演出的佔位音效（開場、轉階段）。</summary>
        public static Result Build()
        {
            var r = new Result
            {
                footsteps = Synth("sfx.oiia_cutscene.footsteps", Footsteps, 1f),
                wind = Synth("amb.oiia_cutscene.wind", Wind, 1f),
                hum = Synth("sfx.oiia_cutscene.circle_hum", Hum, 1f),
                thunder = SoundTableEditor.Ensure("sfx.oiia_cutscene.thunder", BuildThunder(), 1f),
                scratch = Synth("sfx.oiia_cutscene.record_scratch", Scratch, 1f),
            };
            SoundTableEditor.Save();
            Debug.Log("[Audio] OIIA 貓的演出佔位音效已建立並登記在音效對照表");
            return r;
        }

        // 雷聲：落雷（sfx.oiia_cat.lightning）與演出的雷（sfx.oiia_cutscene.thunder）共用一個檔案，放在落雷那裡
        static AudioClip BuildThunder()
        {
            var clip = SoundTableEditor.Synth("sfx.oiia_cat.lightning", Thunder, Rate);
            SoundTableEditor.Ensure("sfx.oiia_cat.lightning", clip, 0.55f);
            return clip;
        }

        static SoundId Synth(string id, System.Func<float[]> make, float volume) =>
            SoundTableEditor.Ensure(id, SoundTableEditor.Synth(id, make, Rate), volume);

        // ---------- 合成 ----------

        // 沙地腳步：每步是一小段低通雜訊加一點低頻悶響
        static float[] Footsteps()
        {
            var rnd = new System.Random(11);
            var s = new float[Seconds(1.3f)];
            float[] steps = { 0.04f, 0.37f, 0.70f, 1.02f };
            foreach (float start in steps)
            {
                int i0 = Seconds(start);
                float lp = 0f;
                for (int i = 0; i < Seconds(0.16f) && i0 + i < s.Length; i++)
                {
                    float t = i / (float)Rate;
                    lp += (Noise(rnd) - lp) * 0.25f;
                    float env = Mathf.Exp(-t * 30f);
                    float thump = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 45f);
                    s[i0 + i] += (lp * 0.9f + thump * 0.6f) * env;
                }
            }
            return Normalize(s, 0.6f);
        }

        // 風：低通雜訊，截止頻率與音量慢慢起伏；多做 1 秒和開頭交叉淡化，循環時接得起來
        static float[] Wind()
        {
            var rnd = new System.Random(23);
            int loop = Seconds(8f), fade = Seconds(1f);
            var raw = new float[loop + fade];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.125f * t) + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.375f * t + 1.3f);
                float k = 0.015f + 0.02f * gust;
                lp += (Noise(rnd) - lp) * k;
                lp2 += (lp - lp2) * k;
                raw[i] = lp2 * gust;
            }
            var s = new float[loop];
            for (int i = 0; i < loop; i++)
            {
                float w = i < fade ? i / (float)fade : 1f;
                s[i] = raw[i] * w + (i < fade ? raw[loop + i] * (1f - w) : 0f);
            }
            return Normalize(s, 0.5f);
        }

        // 嗡鳴：55 Hz 加泛音、微微走音產生拍頻，前 2.5 秒漸強，最後 30 ms 收掉避免爆音
        static float[] Hum()
        {
            var s = new float[Seconds(4f)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float v = Mathf.Sin(2f * Mathf.PI * 55f * t)
                          + 0.6f * Mathf.Sin(2f * Mathf.PI * 55.7f * t)
                          + 0.45f * Mathf.Sin(2f * Mathf.PI * 110f * t)
                          + 0.25f * Mathf.Sin(2f * Mathf.PI * 165.4f * t)
                          + 0.15f * Mathf.Sin(2f * Mathf.PI * 220f * t);
                float swell = Mathf.Clamp01(t / 2.5f);
                float env = swell * swell * (1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 5f * t));
                float tail = Mathf.Clamp01((4f - t) / 0.03f);
                s[i] = v * env * tail;
            }
            return Normalize(s, 0.7f);
        }

        // 雷：開頭 0.12 秒的白雜訊炸裂，接著低通悶雷忽大忽小地衰減，1.5 秒內收完
        static float[] Thunder()
        {
            var rnd = new System.Random(37);
            var s = new float[Seconds(1.5f)];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(rnd);
                float crack = n * Mathf.Exp(-t * 28f);
                lp += (n - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.02f;
                float flicker = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 7f * t) * Mathf.Sin(2f * Mathf.PI * 2.3f * t);
                float rumble = lp2 * 14f * flicker * Mathf.Exp(-t * 2.4f) * Mathf.Clamp01(t / 0.05f);
                float tail = Mathf.Clamp01((1.5f - t) / 0.3f);
                s[i] = (crack * 0.8f + rumble) * tail;
            }
            return Normalize(s, 0.95f);
        }

        // 唱片刮擦：音高快速來回晃、整體往下滑的鋸齒波，加一點沙沙的雜訊，0.55 秒內收掉
        static float[] Scratch()
        {
            var rnd = new System.Random(31);
            const float length = 0.55f;
            var s = new float[Seconds(length)];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float wobble = Mathf.Sin(2f * Mathf.PI * 9f * t);
                float f = Mathf.Lerp(900f, 140f, t / length) * (1f + 0.6f * wobble);
                phase += f / Rate;
                float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;
                lp += (Noise(rnd) - lp) * 0.5f;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 3f) * Mathf.Clamp01((length - t) / 0.05f);
                s[i] = (saw * 0.6f + lp * 0.45f) * env;
            }
            return Normalize(s, 0.8f);
        }

        // ---------- 戰鬥音效（T11） ----------

        /// <summary>合成戰鬥音效並登記在音效對照表（玩家 sfx.player.*、Boss 共通 sfx.boss.*、OIIA 貓的招式 sfx.oiia_cat.*）；落雷跟演出的雷共用一個檔案。</summary>
        public static void BuildCombatSounds()
        {
            BuildThunder();
            var r = new Dictionary<string, System.Func<AudioClip[]>>
            {
                ["swing"] = () => Variants("sfx.player.swing", 0.45f, 3, v => Whoosh(101 + v, 0.18f + 0.02f * v, 500f * (1f + 0.08f * v), 2600f * (1f - 0.06f * v), 0.45f, 0.6f)),
                ["heavySwing"] = () => One("sfx.player.heavy_swing", 0.6f, () => Whoosh(111, 0.38f, 250f, 1600f, 0.55f, 0.7f)),
                ["hit"] = () => Variants("sfx.player.hit", 0.7f, 3, v => Thud(121 + v, 0.16f, 180f * (1f + 0.07f * v), 70f, 0.8f, 22f, 0.85f)),
                ["comboFinisherHit"] = () => One("sfx.player.combo_finisher_hit", 0.85f, () => Thud(131, 0.26f, 160f, 55f, 1f, 14f, 0.9f)),
                ["heavyHit"] = () => One("sfx.player.heavy_hit", 1f, () => Mix(0.95f, (Thud(141, 0.45f, 140f, 40f, 1.2f, 8f, 1f), 0f, 1f),
                                                         (Metal(142, 0.3f, new[] { 900f, 1340f }, 18f, 0f, 1f), 0f, 0.25f))),
                ["executionHit"] = () => One("sfx.player.execution_hit", 1f, () => Mix(0.98f, (Thud(151, 0.8f, 120f, 30f, 1.4f, 5f, 1f), 0f, 1f),
                                                              (Metal(152, 0.9f, new[] { 660f, 990f, 1485f }, 4f, 0f, 1f), 0.02f, 0.35f))),
                ["hitDeflected"] = () => One("sfx.player.hit_deflected", 0.5f, () => Metal(161, 0.25f, new[] { 2200f, 3300f, 4700f }, 25f, 0.4f, 0.5f)),
                ["hurt"] = () => One("sfx.player.hurt", 0.9f, () => Mix(0.9f, (Thud(171, 0.3f, 220f, 60f, 1.3f, 12f, 1f), 0f, 1f), (Tone(0.14f, 900f, 480f, 0f, 1f), 0.03f, 0.3f))),
                // 試玩回饋 1：格擋與盾反改成刀碰撞的高頻聲（高頻泛音＋短促的刮擦噪音），沒有低頻悶響
                ["block"] = () => One("sfx.player.block", 1f, () => Mix(1f, (Metal(181, 0.45f, new[] { 2794f, 4186f, 5588f, 7458f }, 11f, 0.35f, 1f), 0f, 1f),
                                                (Whoosh(182, 0.06f, 5000f, 9000f, 0.05f, 1f), 0f, 0.45f))),
                ["guardBreak"] = () => One("sfx.player.guard_break", 1f, () => Mix(0.95f, (Metal(191, 0.7f, new[] { 400f, 950f, 1600f }, 6f, 1f, 1f), 0f, 0.8f),
                                                             (Thud(192, 0.6f, 120f, 35f, 1.5f, 6f, 1f), 0f, 1f),
                                                             (Whoosh(193, 0.4f, 3000f, 300f, 0.1f, 1f), 0.05f, 0.4f))),
                ["parry"] = () => One("sfx.player.parry", 1f, () => Mix(1f, (Metal(201, 1.1f, new[] { 3520f, 4699f, 6272f, 8372f }, 3.2f, 0.4f, 1f), 0f, 1f),
                                                (Whoosh(202, 0.08f, 6000f, 10000f, 0.05f, 1f), 0f, 0.5f),
                                                (Metal(203, 0.7f, new[] { 5274f, 7040f }, 5f, 0f, 1f), 0.05f, 0.45f))),
                ["evade"] = () => One("sfx.player.evade", 0.5f, () => Whoosh(211, 0.22f, 1200f, 4000f, 0.3f, 0.45f)),
                ["roll"] = () => One("sfx.player.roll", 0.4f, () => Mix(0.5f, (Whoosh(221, 0.32f, 200f, 900f, 0.4f, 1f), 0f, 1f), (Thud(222, 0.08f, 120f, 70f, 0.6f, 40f, 1f), 0.25f, 0.4f))),
                ["jump"] = () => One("sfx.player.jump", 0.35f, () => Thud(231, 0.12f, 140f, 260f, 0.6f, 25f, 0.45f)),
                ["heal"] = () => One("sfx.player.heal", 0.6f, () => Mix(0.6f, (Thud(241, 0.12f, 300f, 120f, 1.5f, 30f, 1f), 0.05f, 1f),
                                                 (Thud(242, 0.12f, 280f, 110f, 1.5f, 30f, 1f), 0.4f, 0.9f),
                                                 (Thud(243, 0.12f, 320f, 120f, 1.5f, 30f, 1f), 0.75f, 1f))),
                ["boneEarned"] = () => One("sfx.player.bone_earned", 0.55f, () => Mix(0.55f, (Metal(244, 0.25f, new[] { 1319f, 2637f }, 14f, 0f, 1f), 0f, 0.8f),
                                                             (Metal(245, 0.45f, new[] { 1976f, 3951f }, 8f, 0f, 1f), 0.09f, 1f))),
                ["telegraphBlockable"] = () => One("sfx.boss.telegraph_blockable", 0.6f, () => Metal(251, 0.5f, new[] { 1760f, 2640f, 3520f }, 7f, 0f, 0.6f)),
                ["telegraphUnblockable"] = () => One("sfx.boss.telegraph_unblockable", 0.75f, () => Buzz(0.45f, 200f, 0.18f, 0.05f, 0.7f)),
                ["pawSwipe"] = () => One("sfx.oiia_cat.paw_swipe", 0.6f, () => Mix(0.6f, (Whoosh(261, 0.25f, 300f, 1800f, 0.5f, 1f), 0f, 1f), (Thud(262, 0.2f, 120f, 50f, 0.8f, 18f, 1f), 0.12f, 0.8f))),
                ["pawFinisher"] = () => One("sfx.oiia_cat.paw_finisher", 0.85f, () => Mix(0.85f, (Whoosh(271, 0.3f, 300f, 1800f, 0.5f, 1f), 0f, 0.8f), (Zap(272, 0.5f, 1f), 0.12f, 0.8f),
                                                               (Thud(273, 0.35f, 110f, 40f, 1f, 10f, 1f), 0.12f, 1f))),
                ["wallSlam"] = () => One("sfx.oiia_cat.wall_slam", 1f, () => Mix(1f, (Thud(281, 1f, 90f, 28f, 1.6f, 4f, 1f), 0f, 1f), (Whoosh(282, 0.8f, 1200f, 150f, 0.05f, 1f), 0.02f, 0.5f))),
                ["pounceLanding"] = () => One("sfx.oiia_cat.pounce_landing", 0.85f, () => Thud(291, 0.5f, 110f, 35f, 1.2f, 8f, 0.85f)),
                ["phantomLanding"] = () => One("sfx.oiia_cat.phantom_landing", 0.55f, () => Mix(0.55f, (Thud(301, 0.35f, 160f, 60f, 0.6f, 12f, 1f), 0f, 1f),
                                                                    (Metal(302, 0.5f, new[] { 1200f, 1800f }, 6f, 0f, 1f), 0f, 0.3f))),
                ["shockwave"] = () => One("sfx.oiia_cat.shockwave", 0.85f, () => Mix(0.85f, (Thud(311, 0.4f, 100f, 40f, 1f, 8f, 1f), 0f, 1f), (Whoosh(312, 0.8f, 1500f, 200f, 0.15f, 1f), 0f, 0.7f))),
                ["tornado"] = () => One("sfx.oiia_cat.tornado", 0.75f, () => Whoosh(321, 1.4f, 200f, 700f, 0.6f, 0.75f)),
                ["grandSpinLanding"] = () => One("sfx.oiia_cat.grand_spin_landing", 1f, () => Mix(1f, (Thud(331, 1.6f, 70f, 22f, 2f, 2.5f, 1f), 0f, 1f),
                                                                     (Whoosh(332, 1.2f, 2000f, 150f, 0.05f, 1f), 0f, 0.6f),
                                                                     (Metal(333, 1.5f, new[] { 180f, 270f }, 2f, 0f, 1f), 0f, 0.2f))),
                // 連招新招：甩尾、蹬地、頭槌、哈氣、乾嘔、吐毛球、毛球破掉、陀螺連爪
                ["tailSweep"] = () => One("sfx.oiia_cat.tail_sweep", 0.8f, () => Mix(0.85f, (Whoosh(401, 0.34f, 260f, 1500f, 0.4f, 1f), 0f, 1f), (Thud(402, 0.22f, 130f, 55f, 1.2f, 16f, 1f), 0.08f, 0.6f))),
                ["oiiaDash"] = () => One("sfx.oiia_cat.dash", 0.65f, () => Mix(0.7f, (Thud(411, 0.1f, 170f, 80f, 1.3f, 34f, 1f), 0f, 0.7f), (Whoosh(412, 0.3f, 500f, 2600f, 0.3f, 1f), 0.02f, 1f))),
                ["headButt"] = () => One("sfx.oiia_cat.head_butt", 0.95f, () => Mix(0.95f, (Thud(421, 0.32f, 210f, 60f, 0.7f, 13f, 1f), 0f, 1f), (Tone(0.16f, 620f, 300f, 0f, 1f), 0.01f, 0.45f))),
                ["hiss"] = () => One("sfx.oiia_cat.hiss", 0.6f, () => Mix(0.7f, (Whoosh(431, 0.42f, 5200f, 7600f, 0.15f, 1f), 0f, 1f), (Whoosh(432, 0.3f, 2600f, 3400f, 0.1f, 1f), 0f, 0.5f))),
                ["gag"] = () => One("sfx.oiia_cat.gag", 0.6f, () => Mix(0.7f, (Tone(0.13f, 190f, 330f, 30f, 1f), 0f, 1f), (Thud(441, 0.12f, 160f, 90f, 2f, 28f, 1f), 0.02f, 0.7f))),
                ["spit"] = () => One("sfx.oiia_cat.spit", 0.8f, () => Mix(0.85f, (Tone(0.2f, 420f, 170f, 24f, 1f), 0f, 0.8f), (Whoosh(451, 0.24f, 700f, 2600f, 0.1f, 1f), 0.02f, 1f))),
                ["hairballPop"] = () => One("sfx.oiia_cat.hairball_pop", 0.75f, () => Mix(0.8f, (Thud(461, 0.2f, 260f, 90f, 2.2f, 20f, 1f), 0f, 1f), (Whoosh(462, 0.18f, 1800f, 500f, 0.05f, 1f), 0f, 0.6f))),
                ["spinClaw"] = () => Variants("sfx.oiia_cat.spin_claw", 0.8f, 2, v => Mix(0.85f, (Whoosh(471 + v, 0.3f, 600f, 3200f * (1f + 0.1f * v), 0.35f, 1f), 0f, 1f),
                                                                                        (Metal(481 + v, 0.2f, new[] { 2600f, 3900f }, 22f, 0.5f, 1f), 0.08f, 0.22f))),
                // 大迴旋：貓自己唱 O、I、I、A，底下是越轉越急的風；拍子的長度最短 2 秒，每個音連風聲都在 2 秒內收完
                ["ultStare"] = () => One("sfx.oiia_cat.ult_stare", 0.7f, () => Mix(0.8f, (Whoosh(501, 0.13f, 900f, 5200f, 0.6f, 1f), 0f, 1f), (Whoosh(502, 0.2f, 4800f, 260f, 0.15f, 1f), 0.11f, 1f),
                                                      (Tone(0.2f, 1500f, 180f, 0f, 1f), 0.11f, 0.35f))),
                ["ultRise"] = () => One("sfx.oiia_cat.ult_rise", 0.9f, () => Mix(0.95f, (Thud(511, 0.4f, 130f, 45f, 1.3f, 9f, 1f), 0f, 0.8f), (Whoosh(512, 1f, 220f, 2600f, 0.75f, 1f), 0f, 1f),
                                                      (Spinning(513, 1f, 5f, 16f, 1f), 0f, 0.6f))),
                ["ultNoteO"] = () => One("sfx.oiia_cat.ult_note_o", 0.95f, () => Mix(0.95f, (Vowel(0.62f, 392f, 370f, 480f, 850f, 2500f, 1f), 0f, 1f), (Thud(521, 0.5f, 90f, 34f, 1.2f, 7f, 1f), 0f, 0.8f),
                                                      (Spinning(522, 1.95f, 7f, 9f, 1f), 0f, 0.45f))),
                ["ultNoteI"] = () => One("sfx.oiia_cat.ult_note_i", 0.95f, () => Mix(0.95f, (Vowel(0.55f, 523f, 540f, 330f, 2350f, 3100f, 1f), 0f, 1f), (Thud(531, 0.5f, 100f, 38f, 1.2f, 7f, 1f), 0f, 0.8f),
                                                      (Spinning(532, 1.95f, 10f, 13f, 1f), 0f, 0.5f))),
                ["ultNoteLast"] = () => One("sfx.oiia_cat.ult_note_last", 1f, () => Mix(0.95f, (Vowel(0.55f, 659f, 700f, 350f, 2500f, 3300f, 1f), 0f, 1f), (Thud(541, 0.5f, 115f, 42f, 1.2f, 7f, 1f), 0f, 0.8f),
                                                      (Spinning(542, 1.95f, 14f, 22f, 1f), 0f, 0.6f), (Tone(1.9f, 220f, 880f, 0f, 1f), 0.05f, 0.14f))),
                ["ultTick"] = () => One("sfx.oiia_cat.ult_tick", 0.5f, () => Mix(0.7f, (Thud(551, 0.12f, 240f, 110f, 1.5f, 32f, 1f), 0f, 1f), (Whoosh(552, 0.07f, 3800f, 2600f, 0.05f, 1f), 0f, 0.6f))),
                // 玻璃碎掉：幾個不合拍的高音、碎片掉一地
                ["ultZoneBreak"] = () => One("sfx.oiia_cat.ult_zone_break", 0.9f, () => Mix(0.85f, (Tone(0.3f, 2710f, 2590f, 0f, 1f), 0f, 0.5f), (Tone(0.24f, 3890f, 3700f, 0f, 1f), 0.012f, 0.35f), (Tone(0.2f, 1830f, 1500f, 0f, 1f), 0f, 0.5f),
                                                      (Whoosh(591, 0.16f, 6200f, 3200f, 0.04f, 1f), 0f, 0.9f), (Tone(0.1f, 4650f, 4300f, 0f, 1f), 0.13f, 0.22f), (Tone(0.09f, 3420f, 3200f, 0f, 1f), 0.21f, 0.2f), (Tone(0.08f, 5100f, 4800f, 0f, 1f), 0.29f, 0.14f),
                                                      (Thud(592, 0.16f, 210f, 90f, 1.3f, 22f, 1f), 0f, 0.6f))),
                ["ultBeat"] = () => One("sfx.oiia_cat.ult_beat", 0.85f, () => Mix(0.95f, (Thud(561, 0.5f, 105f, 32f, 1.6f, 7f, 1f), 0f, 1f), (Zap(562, 0.35f, 1f), 0f, 0.5f),
                                                      (Tone(0.35f, 900f, 160f, 0f, 1f), 0f, 0.4f))),
                ["ultDive"] = () => One("sfx.oiia_cat.ult_dive", 1f, () => Mix(1f, (Vowel(0.9f, 880f, 330f, 850f, 1350f, 2700f, 1f), 0f, 1f), (Whoosh(571, 0.32f, 3800f, 500f, 0.7f, 1f), 0f, 0.9f))),
                ["ultTopple"] = () => One("sfx.oiia_cat.ult_topple", 0.8f, () => Mix(0.85f, (Wobble(1.35f, 520f, 190f, 7f, 2f, 1f), 0f, 0.8f), (Thud(581, 0.35f, 150f, 55f, 1.3f, 12f, 1f), 1.35f, 1f),
                                                      (Vowel(0.4f, 420f, 250f, 520f, 1150f, 2500f, 1f), 1.42f, 0.5f))),
                ["stunned"] = () => One("sfx.boss.stunned", 0.8f, () => Mix(0.8f, (Tone(0.8f, 900f, 400f, 8f, 1f), 0f, 1f), (Tone(0.08f, 2400f, 3000f, 0f, 1f), 0.15f, 0.4f),
                                                      (Tone(0.08f, 2600f, 3200f, 0f, 1f), 0.45f, 0.4f))),
                ["defeated"] = () => One("sfx.boss.defeated", 1f, () => Mix(1f, (Thud(341, 1.4f, 80f, 25f, 1.5f, 3f, 1f), 0f, 1f), (Tone(1.2f, 500f, 100f, 5f, 1f), 0.1f, 0.3f))),
            };
            foreach (var make in r.Values) make();
            Debug.Log("[Audio] 戰鬥佔位音效已建立並登記在音效對照表");
        }

        static AudioClip[] One(string id, float volume, System.Func<float[]> make)
        {
            var clips = new[] { SoundTableEditor.Synth(id, make, Rate) };
            SoundTableEditor.Ensure(id, clips, volume);
            return clips;
        }

        static AudioClip[] Variants(string id, float volume, int count, System.Func<int, float[]> make)
        {
            var clips = new AudioClip[count];
            for (int v = 0; v < count; v++)
            {
                int variant = v;
                clips[v] = SoundTableEditor.Synth(id, () => make(variant), Rate, v, count);
            }
            SoundTableEditor.Ensure(id, clips, volume);
            return clips;
        }

        // 一階低通的係數（截止頻率 f）
        static float K(float f) => 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Max(1f, f) / Rate);

        // 收尾 20 ms 淡出，避免爆音
        static float Tail(float t, float dur) => Mathf.Clamp01((dur - t) / 0.02f);

        // 呼的一聲：帶通雜訊，中心頻率 f0 → f1 滑動；在 peakAt（0..1）最大聲
        static float[] Whoosh(int seed, float dur, float f0, float f1, float peakAt, float peak)
        {
            var rnd = new System.Random(seed);
            var s = new float[Seconds(dur)];
            float a = 0f, b = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur;
                float f = Mathf.Lerp(f0, f1, u);
                float n = Noise(rnd);
                a += (n - a) * K(f * 1.5f);
                b += (a - b) * K(f * 0.5f);
                float env = u < peakAt ? Mathf.SmoothStep(0f, 1f, u / peakAt) : Mathf.Pow(1f - (u - peakAt) / (1f - peakAt), 2f);
                s[i] = (a - b) * env * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 悶響：音高 f0 → f1 指數滑動的正弦，加一段低通雜訊的「啪」；decay 越大越短
        static float[] Thud(int seed, float dur, float f0, float f1, float noise, float decay, float peak)
        {
            var rnd = new System.Random(seed);
            var s = new float[Seconds(dur)];
            float phase = 0f, lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur;
                float f = f0 * Mathf.Pow(f1 / f0, u);
                phase += f / Rate;
                float tone = Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Exp(-t * decay);
                lp += (Noise(rnd) - lp) * K(2500f);
                float crack = lp * noise * Mathf.Exp(-t * decay * 3f);
                s[i] = (tone + crack) * Mathf.Clamp01(t / 0.002f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 金屬聲：幾個不成倍數的泛音各自衰減（高的衰減快），開頭一點雜訊的敲擊
        static float[] Metal(int seed, float dur, float[] freqs, float decay, float noise, float peak)
        {
            var rnd = new System.Random(seed);
            var s = new float[Seconds(dur)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, v = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    v += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * Mathf.Exp(-t * decay * (1f + 0.5f * k)) / (1f + 0.3f * k);
                v += Noise(rnd) * noise * Mathf.Exp(-t * 200f);
                s[i] = v * Mathf.Clamp01(t / 0.001f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 滑音：f0 → f1 的正弦，可加顫音（vibrato Hz）
        static float[] Tone(float dur, float f0, float f1, float vibrato, float peak)
        {
            var s = new float[Seconds(dur)];
            float phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur;
                float f = Mathf.Lerp(f0, f1, u) * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * vibrato * t));
                phase += f / Rate;
                s[i] = Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Clamp01(t / 0.01f) * (1f - u * 0.5f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 貓唱一個母音：鋸齒波經過三個共振峰（f1、f2、f3 決定是 O、I 還是 A），音高 from → to、帶一點抖音
        static float[] Vowel(float dur, float from, float to, float f1, float f2, float f3, float peak)
        {
            var s = new float[Seconds(dur)];
            float[] centre = { f1, f2, f3 }, gain = { 1f, 0.75f, 0.35f }, x1 = new float[3], x2 = new float[3], y1 = new float[3], y2 = new float[3];
            float phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur;
                float slide = Mathf.Lerp(from * 0.86f, from, Mathf.Clamp01(t / 0.06f)); // 從低一點滑上去，像喵的開頭
                float f = Mathf.Lerp(slide, to, u) * (1f + 0.018f * Mathf.Sin(2f * Mathf.PI * 6.5f * t));
                phase = Mathf.Repeat(phase + f / Rate, 1f);
                float x = 1f - 2f * phase, sum = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float w = 2f * Mathf.PI * centre[k] / Rate, a = Mathf.Sin(w) / (2f * (4f + 3f * k)), y = (a * (x - x2[k]) + 2f * Mathf.Cos(w) * y1[k] - (1f - a) * y2[k]) / (1f + a);
                    x2[k] = x1[k]; x1[k] = x; y2[k] = y1[k]; y1[k] = y;
                    sum += y * gain[k];
                }
                s[i] = (sum + x * 0.05f) * Mathf.Clamp01(t / 0.015f) * Mathf.Pow(1f - u, 0.6f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 轉圈的風：帶通雜訊一圈一圈地忽大忽小，每秒 from → to 圈，越轉越高
        static float[] Spinning(int seed, float dur, float from, float to, float peak)
        {
            var rnd = new System.Random(seed);
            var s = new float[Seconds(dur)];
            float a = 0f, b = 0f, phase = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur, rate = Mathf.Lerp(from, to, u);
                phase += rate / Rate;
                float near = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * phase), f = (260f + 45f * rate) * (0.7f + 0.9f * near), n = Noise(rnd);
                a += (n - a) * K(f * 1.4f);
                b += (a - b) * K(f * 0.6f);
                s[i] = (a - b) * (0.2f + 0.8f * near * near) * Mathf.Clamp01(t / 0.08f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 快停的陀螺：音高 from → to 往下掉，晃的速度每秒 fast → slow 下
        static float[] Wobble(float dur, float from, float to, float fast, float slow, float peak)
        {
            var s = new float[Seconds(dur)];
            float phase = 0f, turn = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, u = t / dur;
                turn += Mathf.Lerp(fast, slow, u) / Rate;
                float swing = Mathf.Sin(2f * Mathf.PI * turn);
                phase += Mathf.Lerp(from, to, u) * (1f + 0.22f * swing) / Rate;
                s[i] = (Mathf.Sin(2f * Mathf.PI * phase) + 0.3f * Mathf.Sin(4f * Mathf.PI * phase)) * (0.45f + 0.55f * Mathf.Abs(swing)) * Mathf.Clamp01(t / 0.03f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 警告嗡嗡聲：兩個略為走音的方波脈衝（pulse 秒、間隔 gap 秒），低通後比較不刺耳
        static float[] Buzz(float dur, float f, float pulse, float gap, float peak)
        {
            var s = new float[Seconds(dur)];
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float local = t % (pulse + gap);
                float gate = local < pulse ? Mathf.Clamp01(local / 0.005f) * Mathf.Clamp01((pulse - local) / 0.01f) : 0f;
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) + 0.7f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * 1.51f * t));
                lp += (sq - lp) * K(1800f);
                s[i] = lp * gate * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 電流聲：雜訊被 60 Hz 方波斷斷續續地開關，加一點 120 Hz 嗡聲
        static float[] Zap(int seed, float dur, float peak)
        {
            var rnd = new System.Random(seed);
            var s = new float[Seconds(dur)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float gate = Mathf.Sin(2f * Mathf.PI * 60f * t) > 0.2f ? 1f : 0.15f;
                float v = Noise(rnd) * gate + 0.4f * Mathf.Sin(2f * Mathf.PI * 120f * t);
                s[i] = v * Mathf.Exp(-t * 6f) * Tail(t, dur);
            }
            return Normalize(s, peak);
        }

        // 疊加幾段（樣本, 開始秒數, 音量），整體正規化到 peak
        static float[] Mix(float peak, params (float[] samples, float at, float gain)[] parts)
        {
            int length = 0;
            foreach (var p in parts) length = Mathf.Max(length, Seconds(p.at) + p.samples.Length);
            var s = new float[length];
            foreach (var p in parts)
            {
                int offset = Seconds(p.at);
                for (int i = 0; i < p.samples.Length; i++) s[offset + i] += p.samples[i] * p.gain;
            }
            return Normalize(s, peak);
        }

        // ---------- 工具 ----------

        static int Seconds(float sec) => Mathf.RoundToInt(sec * Rate);

        static float Noise(System.Random rnd) => (float)(rnd.NextDouble() * 2.0 - 1.0);

        static float[] Normalize(float[] s, float peak)
        {
            float max = 1e-6f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }
    }
}
