using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的佔位合成音（T39）：揮刀、上斬、上斬被擋、水平斬、刀尖刮地、刀刃反光；T40 加哈氣、跳斬落地、擲刃出手、刀插地、消失、劍氣與鈴鐺；T41 加爪擊、起撲、撲空滑行、踢開；T42 加怒吼；T43 加接刀、狂嵐旋斬一圈、刀身裂紋亮起；T44 加墜月的六種；T45 加低沉呼嚕、打哈欠。
    /// 只在檔案不存在時生成（Assets/Audio/Placeholder/BerserkerCat），CombatFeedbackBuilder.BuildData 照 T11 的規則填進 CombatFeedbackData（只填空的或佔位的欄位）；
    /// 鈴鐺（3D）由 BerserkerCatBuilder 填進 BerserkerCatData.bellClip（空的時候）。
    /// </summary>
    public static class BerserkerCatAudioBuilder
    {
        public const string DirectoryPath = PlaceholderAudioBuilder.Dir + "/BerserkerCat";
        const int Rate = 22050;

        /// <summary>CombatFeedbackData 的欄位名稱 → 音效。</summary>
        public static Dictionary<string, AudioClip[]> BuildCombatCues()
        {
            DaoDunDogBuilder.EnsureFolder(DirectoryPath);
            var clips = new Dictionary<string, AudioClip>();
            foreach (var row in new[] { ("Slash", 0.35f), ("Upswing", 0.55f), ("Clash", 0.6f), ("Spin", 0.5f), ("Scrape", 0.45f), ("Glint", 0.4f),
                                        ("Hiss", 0.6f), ("JumpLand", 0.9f), ("Throw", 0.4f), ("Stick", 0.45f), ("Vanish", 0.4f), ("Wave", 0.6f),
                                        ("Claw", 0.25f), ("Pounce", 0.4f), ("Slide", 0.9f), ("Kick", 0.4f), ("Roar", 1.1f),
                                        ("Catch", 0.35f), ("Whirl", 0.4f), ("Rage", 1.2f),
                                        ("SlabRise", 0.9f), ("MoonRise", 1.6f), ("Heartbeat", 0.5f), ("Bonk", 0.4f), ("Moonfall", 1.6f), ("SlabBreak", 1.4f),
                                        ("Purr", 1.4f), ("Yawn", 1.3f), ("Sidestep", 0.3f) })
                clips.Add(row.Item1, GetClip(row.Item1, row.Item2));
            return new Dictionary<string, AudioClip[]>
            {
                { "berserkerSlash", new[] { clips["Slash"] } },
                { "berserkerUpswing", new[] { clips["Upswing"] } },
                { "berserkerUpswingClash", new[] { clips["Clash"] } },
                { "berserkerSpin", new[] { clips["Spin"] } },
                { "berserkerScrape", new[] { clips["Scrape"] } },
                { "berserkerGlint", new[] { clips["Glint"] } },
                { "berserkerHiss", new[] { clips["Hiss"] } },
                { "berserkerJumpLand", new[] { clips["JumpLand"] } },
                { "berserkerThrow", new[] { clips["Throw"] } },
                { "berserkerSwordStick", new[] { clips["Stick"] } },
                { "berserkerVanish", new[] { clips["Vanish"] } },
                { "berserkerBladeWave", new[] { clips["Wave"] } },
                { "berserkerClaw", new[] { clips["Claw"] } },
                { "berserkerPounce", new[] { clips["Pounce"] } },
                { "berserkerPounceSlide", new[] { clips["Slide"] } },
                { "berserkerKick", new[] { clips["Kick"] } },
                { "berserkerRoar", new[] { clips["Roar"] } },
                { "berserkerCatch", new[] { clips["Catch"] } },
                { "berserkerWhirl", new[] { clips["Whirl"] } },
                { "berserkerRage", new[] { clips["Rage"] } },
                { "berserkerSlabRise", new[] { clips["SlabRise"] } },
                { "berserkerMoonRise", new[] { clips["MoonRise"] } },
                { "berserkerHeartbeat", new[] { clips["Heartbeat"] } },
                { "berserkerSlabBonk", new[] { clips["Bonk"] } },
                { "berserkerMoonfall", new[] { clips["Moonfall"] } },
                { "berserkerSlabBreak", new[] { clips["SlabBreak"] } },
                { "berserkerPurr", new[] { clips["Purr"] } },
                { "berserkerYawn", new[] { clips["Yawn"] } },
                { "berserkerSidestep", new[] { clips["Sidestep"] } },
            };
        }

        /// <summary>鈴鐺（T40，3D 播放）：清脆的小鈴「叮鈴」。</summary>
        public static AudioClip BuildBellClip()
        {
            DaoDunDogBuilder.EnsureFolder(DirectoryPath);
            return GetClip("Bell", 0.5f);
        }

        /// <summary>熔岩山頂的遠雷（StormWeatherData.thunderClips）：三種長短與悶響不同的滾雷，只在檔案不存在時生成。</summary>
        public static AudioClip[] BuildThunderClips()
        {
            DaoDunDogBuilder.EnsureFolder(DirectoryPath);
            var clips = new AudioClip[3];
            for (int i = 0; i < clips.Length; i++) clips[i] = GetCustomClip($"Thunder{i + 1}", () => DistantThunder(i));
            return clips;
        }

        /// <summary>熔岩山頂的雨聲（循環播放，頭尾交叉淡化），只在檔案不存在時生成。</summary>
        public static AudioClip BuildRainClip()
        {
            DaoDunDogBuilder.EnsureFolder(DirectoryPath);
            return GetCustomClip("RainLoop", RainLoop);
        }

        static AudioClip GetCustomClip(string name, System.Func<float[]> synthesize)
        {
            string path = DirectoryPath + "/" + name + ".wav";
            if (!File.Exists(path))
            {
                Write(path, synthesize());
                AssetDatabase.ImportAsset(path);
            }
            else if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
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

        static AudioClip GetClip(string name, float duration)
        {
            string path = DirectoryPath + "/" + name + ".wav";
            if (!File.Exists(path))
            {
                Write(path, Synthesize(name, duration));
                AssetDatabase.ImportAsset(path);
            }
            else if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static float[] Synthesize(string name, float duration)
        {
            var samples = new float[Mathf.RoundToInt(duration * Rate)];
            var random = new System.Random(name.Length * 131);
            float low = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, u = t / duration;
                float noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.05f;
                float envelope = Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (duration - t) * 15f);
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
                    case "Rage": // 刀身裂紋亮起：低沉的嗡鳴往上升
                        value = (Mathf.Sin(2f * Mathf.PI * (60f + 50f * u) * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * (121f + 99f * u) * t) * 0.2f) *
                                Mathf.Min(1f, u * 3f) * (1f - u * 0.5f) + (noise - low) * 0.12f * u;
                        break;
                    case "SlabRise": // 岩板破土：低沉的轟隆加碎石
                        value = low * 2.2f * Mathf.Min(1f, u * 6f) * (1f - u) + noise * 0.35f * Mathf.Exp(-u * 3f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 23f));
                        break;
                    case "MoonRise": // 刀擲上天：破風往上飄、遠去
                        value = (noise - low) * 0.4f * (1f - u) * Mathf.Sin(u * Mathf.PI) + Mathf.Sin(2f * Mathf.PI * (180f + 420f * u) * t) * 0.15f * (1f - u);
                        break;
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
                    case "Moonfall": // 墜月劈下：重拍加長長的轟鳴
                        value = low * 2.6f * Mathf.Exp(-u * 3f) + Mathf.Sin(2f * Mathf.PI * 45f * t) * 0.6f * Mathf.Exp(-u * 2.5f) + noise * 0.45f * Mathf.Exp(-t * 6f);
                        break;
                    case "SlabBreak": // 岩板炸碎（Dec 3 起取代崩解）：一聲爆裂、低沉的轟、後面碎石落地的劈啪
                        value = noise * 0.9f * Mathf.Exp(-t * 16f) + low * 2.6f * Mathf.Exp(-u * 2.6f) +
                                Mathf.Sin(2f * Mathf.PI * (60f - 25f * u) * t) * 0.65f * Mathf.Exp(-u * 3.2f) +
                                noise * 0.35f * Mathf.Exp(-u * 1.6f) * Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 23f) * Mathf.Sin(t * 2f * Mathf.PI * 7f));
                        break;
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

        static void Write(string path, float[] samples)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (float sample in samples) w.Write((short)(sample * short.MaxValue));
            }
        }
    }
}
