using BossFight.Core;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的佔位合成音（T39）：揮刀、上斬、上斬被擋、水平斬、刀尖刮地、刀刃反光；T40 加哈氣、跳斬落地、擲刃出手、刀插地、消失、劍氣與鈴鐺；T41 加爪擊、起撲、撲空滑行、踢開；T42 加怒吼；T43 加接刀、狂嵐旋斬一圈、刀身裂紋亮起；T44 加墜月的六種；T45 加低沉呼嚕、打哈欠；Dec 25 加墜月新演出的五種（綻開、蓄勢、鐘、斬月、吸入）；新招的拖刀、突刺、肩撞、劈地、十字劍氣、拔刀卡住與拔出；
    /// 熔岩山頂（Dec 3）的遠雷與雨聲。Dec 9 起每個聲音都登記在音效對照表（SoundTableEditor.Ensure：表裡已經有檔案的列不動），
    /// 檔案只在不存在時生成（位置照 ID：Assets/Audio/Sfx/BerserkerCat、Sfx/Weather、Ambient/LavaSummit）；換成正式音效後重跑不會蓋掉。
    /// CombatFeedbackBuilder.BuildData、BerserkerCatBuilder（鈴鐺）、BerserkerCatSceneryBuilder（雷、雨）呼叫。
    /// </summary>
    public static class BerserkerCatAudioBuilder
    {
        const int Rate = 22050;

        /// <summary>狂戰貓招式的聲音（CombatFeedbackData 的 berserker* 欄位用的 ID）：合成並登記，(ID, 合成用的名字, 長度, 音量)。</summary>
        public static void BuildCombatSounds()
        {
            foreach (var row in new[]
            {
                ("slash", "Slash", 0.35f, 0.7f), ("upswing", "Upswing", 0.55f, 0.9f), ("upswing_clash", "Clash", 0.6f, 1f), ("spin", "Spin", 0.5f, 0.85f),
                ("scrape", "Scrape", 0.45f, 0.6f), ("glint", "Glint", 0.4f, 0.55f), ("hiss", "Hiss", 0.6f, 0.8f), ("jump_land", "JumpLand", 0.9f, 1f),
                ("throw", "Throw", 0.4f, 0.7f), ("sword_stick", "Stick", 0.45f, 0.75f), ("vanish", "Vanish", 0.4f, 0.6f), ("blade_wave", "Wave", 0.6f, 0.85f),
                ("claw", "Claw", 0.25f, 0.7f), ("pounce", "Pounce", 0.4f, 0.75f), ("pounce_slide", "Slide", 0.9f, 0.65f), ("kick", "Kick", 0.4f, 0.85f),
                ("roar", "Roar", 1.1f, 0.9f), ("catch", "Catch", 0.35f, 0.7f), ("whirl", "Whirl", 0.4f, 0.8f), ("rage", "Rage", 1.2f, 0.9f),
                ("slab_rise", "SlabRise", 0.9f, 0.85f), ("moon_rise", "MoonRise", 1.2f, 0.8f), ("heartbeat", "Heartbeat", 0.5f, 0.7f),
                ("slab_bonk", "Bonk", 0.4f, 0.8f), ("moonfall", "Moonfall", 3f, 1f), ("slab_break", "SlabBreak", 1.4f, 1f),
                ("purr", "Purr", 1.4f, 0.45f), ("yawn", "Yawn", 1.3f, 0.7f), ("sidestep", "Sidestep", 0.3f, 0.6f),
                ("moon_bloom", "MoonBloom", 2.2f, 0.9f), ("moon_swell", "MoonSwell", 2.1f, 0.75f), ("moon_toll", "MoonToll", 3.2f, 1f),
                ("moon_cut", "MoonCut", 0.7f, 0.95f), ("moon_implode", "MoonImplode", 0.6f, 0.85f),
                ("drag", "Drag", 1f, 0.7f), ("thrust", "Thrust", 0.35f, 0.9f), ("bash", "Bash", 0.4f, 0.95f), ("chop", "Chop", 0.7f, 1f),
                ("cross_wave", "CrossWave", 0.55f, 0.9f), ("pull", "Pull", 0.35f, 0.7f), ("pull_free", "PullFree", 0.55f, 1f),
            })
            {
                string id = "sfx.berserker_cat." + row.Item1;
                SoundTableEditor.Ensure(id, GetClip(id, row.Item2, row.Item3), row.Item4);
            }
        }

        /// <summary>鈴鐺（T40，3D 播放）：清脆的小鈴「叮鈴」。登記 sfx.berserker_cat.bell（音量 0.8、音高 ±8%、4–40 m）。</summary>
        public static SoundId BuildBell()
        {
            const string id = "sfx.berserker_cat.bell";
            return SoundTableEditor.Ensure(id, GetClip(id, "Bell", 0.5f), 0.8f, e =>
            {
                e.pitchMin = 0.92f;
                e.pitchMax = 1.08f;
                e.minDistance = 4f;
                e.maxDistance = 40f;
            });
        }

        /// <summary>熔岩山頂的遠雷（sfx.weather.thunder）：三種長短與悶響不同的滾雷，只在檔案不存在時生成。</summary>
        public static SoundId BuildThunder()
        {
            const string id = "sfx.weather.thunder";
            var clips = new AudioClip[3];
            for (int i = 0; i < clips.Length; i++)
            {
                int variant = i;
                clips[i] = SoundTableEditor.Synth(id, () => DistantThunder(variant), Rate, i, clips.Length, false);
            }
            return SoundTableEditor.Ensure(id, clips, 0.85f);
        }

        /// <summary>熔岩山頂的雨聲（amb.lava_summit.rain，循環播放，頭尾交叉淡化），只在檔案不存在時生成。</summary>
        public static SoundId BuildRain()
        {
            const string id = "amb.lava_summit.rain";
            return SoundTableEditor.Ensure(id, SoundTableEditor.Synth(id, RainLoop, Rate, 0, 1, false), 0.32f);
        }

        // 遠雷：沒有尖銳的炸裂，低通的轟隆聲忽大忽小地滾過去
        static float[] DistantThunder(int variant)
        {
            float duration = 2.6f + variant * 0.7f;
            var random = new System.Random(911 + variant * 17);
            var samples = new float[Mathf.RoundToInt(duration * Rate)];
            float lp = 0f, lp2 = 0f, lp3 = 0f;
            float rollRate = 1.6f + variant * 0.9f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.025f;
                lp3 += (lp2 - lp3) * 0.04f;
                float attack = Mathf.Clamp01(t / (0.18f + 0.1f * variant));
                float roll = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * rollRate * t + variant) * Mathf.Sin(2f * Mathf.PI * 0.7f * t + 1.3f);
                float body = lp3 * 26f * roll * Mathf.Exp(-t * (1.1f - variant * 0.15f)) * attack;
                float crackle = (lp - lp2) * 2.2f * Mathf.Exp(-t * 5f) * attack;
                float tail = Mathf.Clamp01((duration - t) / 0.4f);
                samples[i] = Mathf.Clamp((body + crackle) * tail, -0.9f, 0.9f);
            }
            return samples;
        }

        // 雨：帶通的白雜訊加上零星的雨滴聲；最後 0.5 秒跟開頭交叉淡化，循環時接得起來
        static float[] RainLoop()
        {
            const float duration = 6f, fade = 0.5f;
            int total = Mathf.RoundToInt((duration + fade) * Rate);
            var random = new System.Random(4242);
            var raw = new float[total];
            float lp = 0f, hp = 0f, drop = 0f;
            for (int i = 0; i < total; i++)
            {
                float noise = (float)random.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.35f;
                hp += (lp - hp) * 0.02f;
                if (random.NextDouble() < 0.0016) drop = ((float)random.NextDouble() * 0.5f + 0.3f) * (random.NextDouble() < 0.5 ? 1f : -1f);
                drop *= 0.985f;
                float t = i / (float)Rate;
                float swell = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 0.21f * t);
                raw[i] = (lp - hp) * 0.42f * swell + drop * noise * 0.5f;
            }
            int length = Mathf.RoundToInt(duration * Rate), overlap = total - length;
            var samples = new float[length];
            for (int i = 0; i < length; i++) samples[i] = raw[i];
            for (int i = 0; i < overlap; i++)
            {
                float w = i / (float)overlap; // 開頭從尾巴（多出來的那段）淡進來
                samples[i] = raw[length + i] * (1f - w) + raw[i] * w;
            }
            for (int i = 0; i < length; i++) samples[i] = Mathf.Clamp(samples[i], -0.85f, 0.85f);
            return samples;
        }

        static AudioClip GetClip(string id, string name, float duration) =>
            SoundTableEditor.Synth(id, () => Synthesize(name, duration), Rate, 0, 1, false);

        static float[] Synthesize(string name, float duration)
        {
            var samples = new float[Mathf.RoundToInt(duration * Rate)];
            var random = new System.Random(name.Length * 131);
            float low = 0f, mid = 0f, deep = 0f;
            // 淡入淡出的速率（1/秒）：預設約 17 ms 起、67 ms 收；重擊要硬的起音、長尾巴要慢收
            float attack = 60f, release = 15f;
            switch (name)
            {
                case "MoonBloom": attack = 500f; release = 4f; break;
                case "MoonSwell": release = 150f; break; // 戛然而止（約 7 ms，不爆音）
                case "MoonToll": attack = 700f; release = 3f; break;
                case "MoonCut": attack = 500f; break;
                case "Moonfall": attack = 2000f; release = 3f; break;
                case "Chop": case "PullFree": attack = 500f; release = 10f; break;
                case "CrossWave": release = 10f; break;
            }
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, u = t / duration;
                float noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.05f;
                mid += (noise - mid) * 0.3f;
                deep += (low - deep) * 0.03f;
                float envelope = Mathf.Min(1f, t * attack) * Mathf.Min(1f, (duration - t) * release);
                float value;
                switch (name)
                {
                    case "Slash": // 重刀破風：高頻雜訊掃過
                        value = (noise - low) * Mathf.Sin(u * Mathf.PI) * 0.7f + low * Mathf.Exp(-u * 4f) * 0.6f;
                        break;
                    case "Upswing": // 破風 + 土石
                        value = (noise - low) * Mathf.Sin(Mathf.Min(1f, u * 1.6f) * Mathf.PI) * 0.6f +
                                Mathf.Sin(2f * Mathf.PI * (90f - 40f * u) * t) * Mathf.Exp(-u * 5f) * 0.45f + low * 1.5f * Mathf.Exp(-u * 3f);
                        break;
                    case "Clash": // 金屬撞擊：幾個不和諧的高音
                        value = (Mathf.Sin(2f * Mathf.PI * 1380f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 2210f * t) * 0.25f +
                                 Mathf.Sin(2f * Mathf.PI * 3130f * t) * 0.15f) * Mathf.Exp(-t * 9f) + noise * Mathf.Exp(-t * 40f) * 0.5f;
                        break;
                    case "Spin": // 一圈的低沉破風
                        value = low * 2.2f * Mathf.Sin(u * Mathf.PI) + (noise - low) * 0.3f * Mathf.Sin(u * Mathf.PI * 2f);
                        break;
                    case "Scrape": // 刀尖刮地：粗糙的中頻摩擦
                        value = (noise - low) * (0.4f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 37f)) * (1f - u * 0.6f) + low * 1.2f * Mathf.Exp(-u * 6f);
                        break;
                    case "Hiss": // 貓的哈氣：高頻雜訊，起音快、尾巴拖長
                        value = (noise - low) * 0.75f * Mathf.Min(1f, u * 12f) * (1f - u) * (0.8f + 0.2f * Mathf.Sin(t * 2f * Mathf.PI * 23f));
                        break;
                    case "JumpLand": // 重劈落地：低頻轟、碎土
                        value = Mathf.Sin(2f * Mathf.PI * (55f - 25f * u) * t) * Mathf.Exp(-u * 4f) * 0.8f + low * 2.2f * Mathf.Exp(-u * 3f) +
                                noise * Mathf.Exp(-t * 25f) * 0.4f;
                        break;
                    case "Throw": // 刀甩出去：一聲破風
                        value = (noise - low) * Mathf.Sin(u * Mathf.PI) * 0.6f + low * Mathf.Sin(u * Mathf.PI) * 0.8f;
                        break;
                    case "Stick": // 刀插進地面：短促的悶擊加一點金屬
                        value = low * 2f * Mathf.Exp(-u * 7f) + Mathf.Sin(2f * Mathf.PI * 960f * t) * Mathf.Exp(-t * 18f) * 0.25f;
                        break;
                    case "Vanish": // 化為殘影：往上掃的氣音
                        value = (noise - low) * 0.5f * Mathf.Sin(u * Mathf.PI) + Mathf.Sin(2f * Mathf.PI * (300f + 900f * u) * t) * 0.12f * (1f - u);
                        break;
                    case "Wave": // 劍氣：尖銳的破風拉長
                        value = (noise - low) * 0.7f * Mathf.Sin(Mathf.Min(1f, u * 1.3f) * Mathf.PI) + Mathf.Sin(2f * Mathf.PI * 1800f * t) * 0.08f * (1f - u);
                        break;
                    case "Claw": // 爪子撕過：短促、偏高頻的三道刮聲
                        value = (noise - low) * 0.8f * Mathf.Exp(-u * 5f) * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)));
                        break;
                    case "Pounce": // 起撲：一聲低沉的破風
                        value = low * 2f * Mathf.Sin(u * Mathf.PI) + (noise - low) * 0.35f * Mathf.Sin(u * Mathf.PI);
                        break;
                    case "Slide": // 撲空滑行：爪子刮地、慢慢停下
                        value = (noise - low) * (0.45f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 29f)) * (1f - u) + low * 1.4f * (1f - u) * Mathf.Exp(-u * 2f);
                        break;
                    case "Kick": // 踢開：悶擊
                        value = Mathf.Sin(2f * Mathf.PI * (110f - 50f * u) * t) * Mathf.Exp(-u * 6f) * 0.7f + low * 1.8f * Mathf.Exp(-u * 8f) +
                                noise * Mathf.Exp(-t * 50f) * 0.3f;
                        break;
                    case "Roar": // 咆哮：低沉的吼聲（兩個顫動的低音）加粗糙的氣音，前段爆發、後段拖長
                        value = (Mathf.Sin(2f * Mathf.PI * (95f + 25f * Mathf.Sin(u * Mathf.PI)) * t) * 0.45f +
                                 Mathf.Sin(2f * Mathf.PI * 143f * t + Mathf.Sin(t * 2f * Mathf.PI * 31f) * 2f) * 0.3f) *
                                (0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 17f)) * Mathf.Min(1f, u * 8f) * (1f - u * 0.7f) +
                                (noise - low) * 0.25f * (1f - u) + low * 1.6f * Mathf.Exp(-u * 3f);
                        break;
                    case "Catch": // 接刀：握柄的悶響加一點金屬
                        value = low * 1.8f * Mathf.Exp(-u * 9f) + Mathf.Sin(2f * Mathf.PI * 740f * t) * Mathf.Exp(-t * 14f) * 0.3f +
                                noise * Mathf.Exp(-t * 60f) * 0.3f;
                        break;
                    case "Whirl": // 狂嵐旋斬一圈：比水平斬急促、偏高的破風
                        value = (noise - low) * 0.55f * Mathf.Sin(u * Mathf.PI) + low * 1.8f * Mathf.Sin(u * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(u * Mathf.PI * 4f));
                        break;
                    case "Rage": // 舉刀、裂紋亮起到鐵殼炸開：低沉的嗡鳴往上升
                        value = (Mathf.Sin(2f * Mathf.PI * (60f + 50f * u) * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * (121f + 99f * u) * t) * 0.2f) *
                                Mathf.Min(1f, u * 3f) * (1f - u * 0.5f) + (noise - low) * 0.12f * u;
                        break;
                    case "SlabRise": // 岩板破土：低沉的轟隆加碎石
                        value = low * 2.2f * Mathf.Min(1f, u * 6f) * (1f - u) + noise * 0.35f * Mathf.Exp(-u * 3f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 23f));
                        break;
                    case "MoonRise": // 刀擲上天：旋轉的刀一聲聲破風，越轉越快越高、往上遠去
                    {
                        float spin = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (5f * t + 14f * t * t * t / 3f));
                        float air = (mid - low) * (1f - u) * 1.3f + (noise - mid) * (0.25f + 0.75f * u) * 0.6f;
                        float phase = 2f * Mathf.PI * (280f * t + 1100f * t * u * u / 3f);
                        float blade = Mathf.Sin(phase) * 0.2f + Mathf.Sin(2.76f * phase) * 0.09f;
                        float fade = Mathf.Pow(Mathf.Clamp01(1f - u), 1.1f);
                        value = (air * 1.5f + blade * (0.5f + u)) * (0.12f + 0.88f * spin * spin) * fade * 0.85f + low * 1.4f * Decay(14f, t);
                        break;
                    }
                    case "MoonBloom": // 刀尖「叮」一聲星芒，接著巨大的暗色低鳴打開（低音加五度、慢拍頻），上面浮一層像合唱的五度和弦
                    {
                        float ting = (Sine(3136f, t) * 0.36f + Sine(4699f, t) * 0.2f + Sine(6272f, t) * 0.08f) * Decay(7f, t) +
                                     Sine(3143f, t) * 0.1f * Decay(2.5f, t);
                        float s = Mathf.Max(0f, t - 0.07f);
                        float open = Mathf.Clamp01(s / 0.16f) * Decay(1.1f, Mathf.Max(0f, s - 0.45f));
                        float sub = Sine(46f, s) * 0.42f + Sine(47.3f, s) * 0.2f + Sine(69f, s) * 0.26f + Sine(92.6f, s) * 0.14f + Sine(138.5f, s) * 0.07f;
                        float thump = low * 1.6f * Decay(5f, s) * Mathf.Clamp01(s * 200f);
                        float choirIn = Mathf.Clamp01(s / 0.7f) * Decay(1.4f, Mathf.Max(0f, s - 0.9f));
                        float vib = 0.35f * Sine(5.1f, t);
                        float choir = Voice(184f, 1f, vib, t) + Voice(276f, 1.3f, vib, t) + Voice(368f, 1.6f, vib, t);
                        value = (ting * 0.8f + sub * open * 0.62f + thump * 0.5f + choir * choirIn * 0.033f + (noise - mid) * 0.025f * choirIn) * 1.33f;
                        break;
                    }
                    case "MoonSwell": // 從幾乎無聲推到繃緊：低鳴往上爬、氣音變亮、顫動越來越快，到尾端直接斷掉（接鐘聲）
                    {
                        float phase = 2f * Mathf.PI * (55f * t + 55f * t * u * u / 3f);
                        float drone = Mathf.Sin(phase) * 0.3f + Mathf.Sin(1.5f * phase) * 0.22f + Mathf.Sin(2.01f * phase) * 0.18f +
                                      Mathf.Sin(3.02f * phase) * 0.14f * u + Mathf.Sin(4.03f * phase) * 0.12f * u * u + Mathf.Sin(6.05f * phase) * 0.07f * u * u * u;
                        float breath = (mid - low) * 0.9f * u + (noise - mid) * 0.22f * u * u;
                        float whine = Mathf.Sin(2f * Mathf.PI * (330f * t + 520f * t * u * u * u / 4f)) * 0.09f * u * u * u;
                        float tremolo = 1f - (0.15f + 0.45f * u) * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (3f * t + 17f * t * u * u / 3f)));
                        float gain = 0.025f + 0.975f * u * u * Mathf.Sqrt(u);
                        value = (drone + breath + whine) * gain * tremolo * 0.8f;
                        break;
                    }
                    case "MoonToll": // 寺廟大鐘（基音 62 Hz、不和諧泛音、慢拍頻）加硬槌頭；倒數用，軟削波補泛音讓小喇叭也聽得到
                    {
                        float body = Partial(1f, 0.42f, 0.7f, 0.7f, t) + Partial(2f, 0.34f, 0.9f, 1.1f, t) + Partial(2.4f, 0.3f, 1.1f, 1.6f, t) +
                                     Partial(3f, 0.25f, 1.35f, 0.9f, t) + Partial(4.5f, 0.2f, 1.9f, 2.3f, t) + Partial(5.35f, 0.17f, 2.4f, 1.8f, t);
                        float mallet = (noise - low) * 0.7f * Decay(70f, t) + mid * 1.2f * Decay(22f, t) +
                                       Sine(551f, t) * 0.2f * Decay(8f, t) + Sine(827f, t) * 0.13f * Decay(12f, t);
                        value = SoftClip((body * 1.15f + mallet) * 1.25f) * 0.83f;
                        break;
                    }
                    case "MoonCut": // 極利的一刀、往下墜的金屬尖嘯，接著一聲深沉的崩裂
                    {
                        float near = (t - 0.06f) / 0.045f;
                        float swish = ((noise - mid) * 0.9f + (mid - low) * 0.6f) * Mathf.Exp(-near * near);
                        float s = Mathf.Max(0f, t - 0.035f);
                        float phase = 2f * Mathf.PI * (1500f * s + 2800f * (1f - Decay(7f, s)) / 7f);
                        float scream = (Mathf.Sin(phase) * 0.34f + Mathf.Sin(1.47f * phase) * 0.2f + Mathf.Sin(0.52f * phase) * 0.16f) *
                                       Decay(7.5f, s) * Mathf.Clamp01(s * 250f);
                        float c = Mathf.Max(0f, t - 0.23f);
                        float crack = (noise * 0.9f * Decay(45f, c) + Mathf.Sin(2f * Mathf.PI * (42f * c + 110f * (1f - Decay(14f, c)) / 14f)) * 0.85f * Decay(8f, c) +
                                       low * 2.2f * Decay(9f, c) + (noise - mid) * 0.25f * Decay(9f, c) * Mathf.Max(0f, Sine(31f, c))) *
                                      Mathf.Clamp01((t - 0.23f) * 600f);
                        value = SoftClip((swish + scream + crack) * 1.15f) * 0.83f;
                        break;
                    }
                    case "MoonImplode": // 倒放般的吸入：音高與音量指數往上衝，最後 60 ms 全靜
                    {
                        float end = duration - 0.06f;
                        float r = Mathf.Clamp01(t / end);
                        float rate = Mathf.Log(1500f / 80f) / end;
                        float phase = 2f * Mathf.PI * 80f * (Mathf.Exp(rate * t) - 1f) / rate;
                        float tone = Mathf.Sin(phase) * 0.34f + Mathf.Sin(1.5f * phase) * 0.2f + Mathf.Sin(2.02f * phase) * 0.12f;
                        float air = (mid - low) * (1f - r) * 1.4f + (noise - mid) * r * r * 0.75f;
                        value = (tone + air) * Mathf.Exp(5f * (r - 1f)) * Mathf.Clamp01((end - t) * 250f) * 0.73f;
                        break;
                    }
                    case "Moonfall": // 墜月爆炸：全場最重的一下。硬起音、低音 90 → 28 Hz、寬頻爆風拖長長的轟鳴，0.8 秒後碎石劈啪
                    {
                        float hit = noise * 1.1f * Decay(110f, t) + (noise - mid) * 0.5f * Decay(30f, t);
                        float phase = 2f * Mathf.PI * (28f * t + 62f * (1f - Decay(3.2f, t)) / 3.2f);
                        float sub = Mathf.Sin(phase) * 0.75f * Decay(0.95f, t) + Mathf.Sin(2f * phase) * 0.28f * Decay(2.6f, t);
                        float blast = mid * 1.2f * Decay(4f, t) + (noise - low) * 0.22f * Decay(2.6f, t) + low * 2f * Decay(1.5f, t);
                        float rumble = deep * 7f * Decay(0.75f, t) * (0.75f + 0.25f * Sine(3.7f, t) * Sine(1.3f, t));
                        float s = Mathf.Max(0f, t - 0.8f);
                        float grain = Mathf.Max(0f, Sine(23f, t) * Sine(7.3f, t));
                        float debris = (noise - low) * grain * grain * grain * (0.6f + 0.4f * Sine(3.1f, t)) * Decay(1.3f, s) * Mathf.Clamp01(s * 5f) * 0.55f;
                        value = SoftClip((hit + sub + blast + rumble + debris) * 1.05f) * 0.84f;
                        break;
                    }
                    case "Purr": // 低沉呼嚕：約 25 Hz 的顫動調變一個低音與氣音，吸氣、吐氣兩段
                        value = (Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.5f + low * 1.8f) * (0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 25f)) *
                                Mathf.Sin(Mathf.Min(1f, u * 2f) * Mathf.PI) * (u < 0.5f ? 0.8f : 1f);
                        break;
                    case "Yawn": // 打哈欠：音高往上再往下滑的長氣音，尾巴帶一點吱聲
                        value = (Mathf.Sin(2f * Mathf.PI * (180f + 220f * Mathf.Sin(u * Mathf.PI)) * t) * 0.3f + (noise - low) * 0.25f + low * 0.8f) *
                                Mathf.Sin(u * Mathf.PI) + Mathf.Sin(2f * Mathf.PI * 900f * t) * 0.12f * Mathf.Max(0f, u - 0.75f) * 4f * (1f - u) * 4f;
                        break;
                    case "Sidestep": // 墊步：腳掌擦地的短促沙沙聲加一下輕輕的落地悶響
                        value = (noise - low) * 0.5f * Mathf.Exp(-t * 22f) * Mathf.Sin(Mathf.Min(1f, t * 60f) * Mathf.PI * 0.5f) +
                                Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.6f * Mathf.Exp(-Mathf.Max(0f, t - 0.12f) * 30f) * (t > 0.12f ? 1f : 0f);
                        break;
                    case "Heartbeat": // 心跳：兩下低沉的「咚咚」
                        value = Mathf.Sin(2f * Mathf.PI * 55f * t) * (Mathf.Exp(-t * 18f) + 0.7f * Mathf.Exp(-Mathf.Max(0f, t - 0.18f) * 18f) * (t > 0.18f ? 1f : 0f));
                        break;
                    case "Bonk": // 撞上岩板：悶悶的「哚」
                        value = Mathf.Sin(2f * Mathf.PI * (210f - 120f * u) * t) * Mathf.Exp(-t * 16f) * 0.9f + noise * Mathf.Exp(-t * 70f) * 0.3f;
                        break;
                    case "SlabBreak": // 岩板炸碎（Dec 3 起取代崩解）：一聲爆裂、低沉的轟、後面碎石落地的劈啪
                        value = noise * 0.9f * Mathf.Exp(-t * 16f) + low * 2.6f * Mathf.Exp(-u * 2.6f) +
                                Mathf.Sin(2f * Mathf.PI * (60f - 25f * u) * t) * 0.65f * Mathf.Exp(-u * 3.2f) +
                                noise * 0.35f * Mathf.Exp(-u * 1.6f) * Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 23f) * Mathf.Sin(t * 2f * Mathf.PI * 7f));
                        break;
                    case "Drag": // 拖刀衝刺：刀尖在石地上高速拖行，粗糙摩擦加金屬鳴響、不規則磕碰，越來越響越高
                    {
                        float phase = 2f * Mathf.PI * (620f * t + 760f * t * u * u / 3f);
                        float grit = 0.62f + 0.38f * Sine(47f, t) * Sine(13.7f, t) + 0.2f * Sine(83f, t) * Sine(5.3f, t);
                        float scrape = ((mid - low) * (1.5f - 0.6f * u) + (noise - mid) * (0.2f + 0.55f * u)) * grit;
                        float ring = (Mathf.Sin(phase) * 0.13f + Mathf.Sin(2.76f * phase) * 0.08f + Mathf.Sin(5.4f * phase) * 0.035f * u) * (0.7f + 0.3f * Sine(19f, t));
                        float knock = Knock(t - 0.06f, 0.8f, noise) + Knock(t - 0.21f, 0.55f, noise) + Knock(t - 0.34f, 0.9f, noise) +
                                      Knock(t - 0.52f, 0.6f, noise) + Knock(t - 0.61f, 1f, noise) + Knock(t - 0.77f, 0.7f, noise);
                        value = SoftClip(((scrape + ring) * (0.4f + 0.6f * u * u) + knock * 0.6f) * 1.45f) * 0.84f;
                        break;
                    }
                    case "Thrust": // 突刺：急起的細高氣流、往上的哨音，末端一聲小金屬「鏘」
                    {
                        float x = t / 0.07f;
                        float stab = x < 1f ? x * x * x : Decay(13f, t - 0.07f);
                        float whistle = Mathf.Sin(2f * Mathf.PI * (900f * t + 2600f * t * t));
                        float s = Mathf.Max(0f, t - 0.065f);
                        float shing = (Sine(4310f, s) * 0.2f + Sine(6480f, s) * 0.11f + Sine(8120f, s) * 0.05f) * Decay(13f, s) * Mathf.Clamp01(s * 500f);
                        value = ((noise - mid) * 0.66f * stab + whistle * 0.17f * stab + shing * 0.8f) * 0.95f;
                        break;
                    }
                    case "Bash": // 鐵肩甲衝撞：60 ms 身體破風，接悶重撞擊與短鐵響
                    {
                        float whoosh = (mid - low) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.075f)) * 1.1f;
                        float c = Mathf.Max(0f, t - 0.06f);
                        float thump = Sine(1f, 48f * c + 75f * (1f - Decay(18f, c)) / 18f) * 0.85f * Decay(12f, c) + low * 2.4f * Decay(14f, c) +
                                      noise * 0.55f * Decay(110f, c);
                        float clank = (Sine(523f, c) * 0.2f + Sine(847f, c) * 0.17f + Sine(1391f, c) * 0.13f + Sine(2237f, c) * 0.07f) * Decay(17f, c);
                        value = SoftClip(whoosh + (thump + clank) * Mathf.Clamp01((t - 0.06f) * 700f) * 1.1f) * 0.82f;
                        break;
                    }
                    case "Chop": // 劈進腳前石地：硬脆裂響、低沉一頓、幾顆碎石（比跳斬落地小）
                    {
                        float crack = noise * 0.8f * Decay(65f, t) + (noise - mid) * 0.5f * Decay(28f, t);
                        float thump = Sine(1f, 46f * t + 70f * (1f - Decay(16f, t)) / 16f) * 0.7f * Decay(9f, t) + low * 2f * Decay(10f, t);
                        float steel = (Sine(1187f, t) * 0.11f + Sine(1873f, t) * 0.07f) * Decay(16f, t);
                        float grain = (noise - mid) * 0.6f + (mid - low) * 0.4f;
                        float bits = Bit(t - 0.11f, 0.9f, grain) + Bit(t - 0.16f, 0.5f, grain) + Bit(t - 0.23f, 0.75f, grain) +
                                     Bit(t - 0.31f, 0.4f, grain) + Bit(t - 0.39f, 0.55f, grain) + Bit(t - 0.5f, 0.3f, grain);
                        value = SoftClip((crack + thump + steel + bits * 0.8f) * 1.05f) * 0.82f;
                        break;
                    }
                    case "CrossWave": // 血月刃的劍氣：比劍氣暗、帶飢渴的低吼，尾巴是略不和諧的鳴響
                    {
                        float swell = Mathf.Sin(Mathf.Min(1f, u * 2.2f) * Mathf.PI * 0.5f) * Decay(7f, Mathf.Max(0f, t - 0.11f));
                        float air = ((mid - low) * 1.5f + (noise - mid) * (0.45f - 0.3f * u)) * swell;
                        float growl = Mathf.Sin(2f * Mathf.PI * (150f * t - 55f * t * t) + 1.8f * Sine(37f, t)) * 0.3f * swell;
                        float ring = (Sine(587f, t) + Sine(622f, t) * 0.85f + Sine(831f, t) * 0.6f + Sine(1245f, t) * 0.35f + Sine(1319f, t) * 0.25f) *
                                     0.075f * Mathf.Clamp01((t - 0.03f) * 14f) * Decay(4.5f, t);
                        value = SoftClip((air + growl + ring) * 1.7f) * 0.82f;
                        break;
                    }
                    case "Pull": // 拔不動：刀卡在石頭裡一頓一頓的磨擦呻吟，沒有往上走
                    {
                        float slip = Mathf.Max(0f, Sine(31f, t + 0.006f * Sine(7f, t)));
                        slip = 0.25f + 0.75f * slip * slip;
                        float grind = ((mid - low) * 1.5f + (noise - mid) * 0.22f) * slip;
                        float groan = Mathf.Sin(2f * Mathf.PI * 131f * t + 1.8f * Sine(37f, t)) * 0.22f +
                                      Mathf.Sin(2f * Mathf.PI * 417f * t + 1.4f * Sine(31f, t)) * 0.12f * slip + Sine(1130f, t) * 0.05f * slip;
                        value = SoftClip((grind + groan) * Mathf.Sin(Mathf.PI * u) * 1.25f) * 0.84f;
                        break;
                    }
                    case "PullFree": // 拔出：石頭崩一下，接往上揚的金屬長鳴與氣流
                    {
                        float crunch = noise * 0.6f * Decay(40f, t) + low * 2.2f * Decay(18f, t) +
                                       (noise - mid) * 0.55f * Decay(14f, t) * Mathf.Max(0f, Sine(61f, t));
                        float s = Mathf.Max(0f, t - 0.06f);
                        float gate = Mathf.Clamp01(s * 40f);
                        float phase = 2f * Mathf.PI * (820f * s + 700f * (s - (1f - Decay(6f, s)) / 6f));
                        float ring = (Mathf.Sin(phase) * 0.24f + Mathf.Sin(1.51f * phase) * 0.14f + Mathf.Sin(2.76f * phase) * 0.11f +
                                      Mathf.Sin(4.07f * phase) * 0.05f) * Decay(5.5f, s) * gate;
                        float air = (noise - mid) * 0.3f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(s / 0.4f)) * gate;
                        value = SoftClip((crunch + ring * 1.3f + air * 1.3f) * 1.3f) * 0.82f;
                        break;
                    }
                    case "Bell": // 柄尾的小鈴：兩個高音、慢慢衰減
                        value = (Mathf.Sin(2f * Mathf.PI * 3520f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 4410f * t) * 0.2f +
                                 Mathf.Sin(2f * Mathf.PI * 5280f * t) * 0.08f) * Mathf.Exp(-t * 7f) * (1f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 18f));
                        break;
                    default: // Glint：清脆的「叮」
                        value = (Mathf.Sin(2f * Mathf.PI * 2640f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 3960f * t) * 0.15f) * Mathf.Exp(-t * 10f);
                        break;
                }
                samples[i] = Mathf.Clamp(value * envelope, -0.85f, 0.85f);
            }
            return samples;
        }

        // 拖刀的一下磕碰（k：距磕碰時刻的秒數）
        static float Knock(float k, float gain, float noise) =>
            k > 0f ? gain * (Sine(230f, k) * 0.34f + noise * 0.25f) * Decay(70f, k) * Mathf.Clamp01(k * 900f) : 0f;

        // 一顆碎石
        static float Bit(float k, float gain, float grain) => k > 0f ? gain * grain * Decay(75f, k) * Mathf.Clamp01(k * 900f) : 0f;

        static float Sine(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);

        static float Decay(float rate, float t) => Mathf.Exp(-rate * t);

        // 軟削波：壓住峰值、不會削出平台
        static float SoftClip(float x) => (float)System.Math.Tanh(x);

        // 合唱的一個音：兩個微微走音的聲部加一點八度
        static float Voice(float frequency, float depth, float vibrato, float t)
        {
            float w = 2f * Mathf.PI * frequency;
            return Mathf.Sin(w * t + vibrato * depth) + Mathf.Sin(w * 1.007f * t - vibrato) + 0.3f * Mathf.Sin(w * 2.003f * t + vibrato);
        }

        // 鐘的一個泛音（基音 62 Hz 的倍數），旁邊差 beat Hz 的副音做出拍頻
        static float Partial(float ratio, float amplitude, float decay, float beat, float t)
        {
            float frequency = 62f * ratio;
            return (Sine(frequency, t) + 0.4f * Sine(frequency + beat, t)) * amplitude * Decay(decay, t);
        }
    }
}
