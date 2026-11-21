using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的佔位合成音（T39）：揮刀、上斬、上斬被擋、水平斬、刀尖刮地、刀刃反光。只在檔案不存在時生成（Assets/Audio/Placeholder/BerserkerCat），
    /// CombatFeedbackBuilder.BuildData 照 T11 的規則填進 CombatFeedbackData（只填空的或佔位的欄位）。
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
            foreach (var row in new[] { ("Slash", 0.35f), ("Upswing", 0.55f), ("Clash", 0.6f), ("Spin", 0.5f), ("Scrape", 0.45f), ("Glint", 0.4f) })
            {
                string path = DirectoryPath + "/" + row.Item1 + ".wav";
                if (!File.Exists(path))
                {
                    Write(path, Synthesize(row.Item1, row.Item2));
                    AssetDatabase.ImportAsset(path);
                }
                else if (AssetDatabase.LoadAssetAtPath<AudioClip>(path) == null) AssetDatabase.ImportAsset(path);
                clips.Add(row.Item1, AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            return new Dictionary<string, AudioClip[]>
            {
                { "berserkerSlash", new[] { clips["Slash"] } },
                { "berserkerUpswing", new[] { clips["Upswing"] } },
                { "berserkerUpswingClash", new[] { clips["Clash"] } },
                { "berserkerSpin", new[] { clips["Spin"] } },
                { "berserkerScrape", new[] { clips["Scrape"] } },
                { "berserkerGlint", new[] { clips["Glint"] } },
            };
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
