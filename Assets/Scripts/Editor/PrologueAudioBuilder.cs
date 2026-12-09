using System.Collections.Generic;
using UnityEngine;
namespace BossFight.EditorTools
{
    /// <summary>
    /// 序章、休息區的佔位合成音（演出、教學、大樹守衛、環境音、序章的三段音樂），只在檔案不存在時生成；換成正式音效後重跑不會蓋掉。
    /// Dec 9 起每個聲音都登記在音效對照表（SoundTableEditor.Ensure：表裡已經有檔案的列不動），檔案位置照第一個用它的 ID。
    /// Build 回傳「合成用的名字 → 音效 ID」，演出 Timeline、教學、序章演出資料用 ID。
    /// </summary>
    public static class PrologueAudioBuilder
    {
        const int Rate = 22050;

        // 合成用的名字、長度、放檔案的 ID（第一個用它的）
        static readonly (string name, float duration, string id)[] Files =
        {
            ("Giggle", 1f, "sfx.prologue_cutscene.giggle"), ("Rumble", 4f, "sfx.prologue_cutscene.rumble"), ("Crack", 1.5f, "sfx.prologue_cutscene.crack"),
            ("Eruption", 1.5f, "sfx.prologue_cutscene.eruption"), ("Heartbeat", 0.65f, "sfx.prologue_cutscene.heartbeat"), ("Roar", 2f, "sfx.prologue_cutscene.roar"),
            ("Wave", 1f, "sfx.prologue_cutscene.wave"), ("Wither", 2.5f, "sfx.prologue_cutscene.wither"), ("Sink", 2.5f, "sfx.prologue_cutscene.sink"),
            ("Surprise", 0.6f, "sfx.prologue_cutscene.surprise"), ("Fire", 4f, "amb.hub.campfire"), ("Birds", 4f, "amb.prologue.birds"),
            ("Victory", 3f, "sfx.prologue_cutscene.victory"), ("Phase1", 8f, "music.prologue.guardian_phase1"), ("Phase2", 8f, "music.prologue.guardian_phase2"),
            ("Tutorial", 8f, "music.prologue.tutorial"), ("Wind", 6f, "amb.prologue.wind"),
            ("VineStrike", 0.45f, "sfx.guardian.vine_strike"), ("LeafBlade", 0.4f, "sfx.guardian.leaf_blade"), ("RootBurst", 0.6f, "sfx.guardian.root_burst"),
            ("SeedBlast", 0.7f, "sfx.guardian.seed_blast"), ("Summon", 1.2f, "sfx.guardian.summon"), ("WoodKnock", 0.25f, "sfx.guardian.bark_peel"),
            ("Chatter", 0.6f, "sfx.tutorial.daisy_chatter"), ("Tremor", 1.6f, "sfx.tutorial.rumble"), ("Toss", 0.35f, "sfx.tutorial.bone_toss"),
        };

        // 其他用到同一個檔案的 ID：(ID, 檔案的名字, 音量)。上面那一列自己的音量也在這裡
        static readonly (string id, string name, float volume)[] Sounds =
        {
            ("sfx.prologue_cutscene.giggle", "Giggle", 1f), ("sfx.prologue_cutscene.rumble", "Rumble", 1f), ("sfx.prologue_cutscene.crack", "Crack", 1f),
            ("sfx.prologue_cutscene.eruption", "Eruption", 1f), ("sfx.prologue_cutscene.heartbeat", "Heartbeat", 1f), ("sfx.prologue_cutscene.roar", "Roar", 1f),
            ("sfx.prologue_cutscene.wave", "Wave", 1f), ("sfx.prologue_cutscene.wither", "Wither", 1f), ("sfx.prologue_cutscene.sink", "Sink", 1f),
            ("sfx.prologue_cutscene.surprise", "Surprise", 1f), ("sfx.prologue_cutscene.victory", "Victory", 1f),
            ("sfx.prologue_cutscene.fire", "Fire", 1f), ("sfx.prologue_cutscene.birds", "Birds", 1f),
            ("amb.hub.campfire", "Fire", 0.08f), ("amb.hub.birds", "Birds", 0.035f), ("amb.prologue.birds", "Birds", 0.035f), ("amb.prologue.wind", "Wind", 0.12f),
            ("music.prologue.tutorial", "Tutorial", 1f), ("music.prologue.guardian_phase1", "Phase1", 1f), ("music.prologue.guardian_phase2", "Phase2", 1f),
            ("sfx.guardian.vine_strike", "VineStrike", 0.75f), ("sfx.guardian.leaf_blade", "LeafBlade", 0.55f), ("sfx.guardian.root_burst", "RootBurst", 0.85f),
            ("sfx.guardian.seed_blast", "SeedBlast", 0.8f), ("sfx.guardian.summon", "Summon", 0.8f), ("sfx.guardian.bark_peel", "WoodKnock", 0.6f),
            ("sfx.tutorial.sapling_hurt", "WoodKnock", 0.7f), ("sfx.tutorial.daisy_chatter", "Chatter", 0.5f),
            ("sfx.tutorial.rumble", "Tremor", 0.7f), ("sfx.tutorial.distant_roar", "Roar", 0.45f), ("sfx.tutorial.bone_toss", "Toss", 0.5f),
        };

        /// <summary>合成（只補不存在的檔案）並登記所有序章、休息區的聲音。</summary>
        public static void Build()
        {
            var clips = new Dictionary<string, AudioClip>();
            foreach (var f in Files)
            {
                var row = f;
                clips[row.name] = SoundTableEditor.Synth(row.id, () => Synthesize(row.name, row.duration), Rate, 0, 1, false);
            }
            foreach (var sound in Sounds) SoundTableEditor.Ensure(sound.id, clips[sound.name], sound.volume);
        }

        static float[] Synthesize(string name, float duration)
        {
            var samples = new float[Mathf.RoundToInt(duration * Rate)];
            var random = new System.Random(name.Length * 97); float low = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, u = t / duration;
                float noise = (float)random.NextDouble() * 2f - 1f; low += (noise - low) * 0.018f;
                float envelope = Mathf.Min(1f, t * 30f) * Mathf.Min(1f, (duration - t) * 12f);
                float value;
                if (name == "Tutorial")
                {
                    float beat = (t * 2f) % 1f; float[] melody = { 261.63f, 329.63f, 392f, 329.63f, 293.66f, 349.23f, 440f, 392f };
                    value = Mathf.Sin(t * melody[((int)(t * 2f)) % melody.Length] * 2f * Mathf.PI) * Mathf.Exp(-beat * 7f) * 0.2f;
                }
                else if (name == "Wind") value = low * 0.7f;
                else if (name == "Phase1" || name == "Phase2")
                {
                    float bpm = name == "Phase2" ? 132f : 108f, beat = (t * bpm / 60f) % 1f;
                    float bass = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-beat * 11f);
                    float hat = noise * Mathf.Exp(-((beat * 2f) % 1f) * 35f) * 0.12f;
                    value = bass * 0.45f + hat + Mathf.Sin(2f * Mathf.PI * 82.4f * t) * 0.08f;
                }
                else if (name == "Heartbeat") value = Mathf.Sin(2f * Mathf.PI * (48f - u * 15f) * t) * Mathf.Exp(-t * 9f) * 0.8f;
                else if (name == "Birds" || name == "Giggle" || name == "Surprise")
                    value = Mathf.Sin(2f * Mathf.PI * (name == "Birds" ? 1500f : 320f) * t + Mathf.Sin(t * 32f) * 10f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (name == "Birds" ? 8f : 25f))), 8f) * 0.25f;
                else if (name == "Victory")
                {
                    int note = Mathf.Min(3, (int)(t * 2f)); float[] notes = { 261.63f, 329.63f, 392f, 523.25f };
                    value = Mathf.Sin(t * notes[note] * 2f * Mathf.PI) * (0.25f + 0.1f * Mathf.Sin(t * notes[note] * 4f * Mathf.PI)) * Mathf.Exp(-u * 2f);
                }
                else if (name == "Fire") value = low * 0.5f + (noise > 0.992f ? noise * 0.35f : 0f);
                else if (name == "Tremor") value = (low * 2.2f + Mathf.Sin(t * 2f * Mathf.PI * 32f) * 0.3f) * Mathf.Sin(u * Mathf.PI);
                else if (name == "Toss") value = Mathf.Sin(2f * Mathf.PI * (380f + 900f * u) * t) * (1f - u) * 0.35f;
                else if (name == "Rumble") value = (low * 2f + Mathf.Sin(t * 2f * Mathf.PI * 35f) * 0.28f) * u;
                else if (name == "VineStrike")
                    value = (noise - low) * Mathf.Sin(u * Mathf.PI) * 0.7f + (u > 0.75f ? noise * Mathf.Exp(-(u - 0.75f) * 30f) * 0.6f : 0f);
                else if (name == "LeafBlade")
                    value = Mathf.Sin(2f * Mathf.PI * (1200f + 800f * u) * t) * 0.15f * Mathf.Sin(u * Mathf.PI) + (noise - low) * 0.15f * (1f - u);
                else if (name == "RootBurst")
                    value = Mathf.Sin(2f * Mathf.PI * (70f - 30f * u) * t) * Mathf.Exp(-u * 5f) * 0.6f + noise * Mathf.Exp(-u * 8f) * 0.35f;
                else if (name == "SeedBlast")
                    value = noise * Mathf.Exp(-u * 10f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-u * 4f) * 0.5f;
                else if (name == "WoodKnock")
                    value = Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-t * 35f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 760f * t) * Mathf.Exp(-t * 50f) * 0.3f;
                else if (name == "Chatter")
                {
                    // 五個音節，每個音節換一個音高，像動物森友會的咕噥
                    const int syllables = 5;
                    int syllable = Mathf.Min(syllables - 1, (int)(u * syllables));
                    float pitch = 520f + 180f * Mathf.Sin(syllable * 2.3f);
                    float gate = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(u * syllables * Mathf.PI)), 2f);
                    value = Mathf.Sin(2f * Mathf.PI * pitch * t + Mathf.Sin(t * 40f) * 2f) * gate * 0.25f;
                }
                else if (name == "Roar" || name == "Summon") value = (low * 2f + Mathf.Sin(t * 2f * Mathf.PI * (60f - u * 20f)) * 0.3f) * Mathf.Sin(u * Mathf.PI);
                else value = (low * 2f + noise * 0.25f) * Mathf.Exp(-u * 3f);
                samples[i] = Mathf.Clamp(value * envelope, -0.85f, 0.85f);
            }
            return samples;
        }
    }
}
