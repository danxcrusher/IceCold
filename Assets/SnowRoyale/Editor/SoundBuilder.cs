using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Random = System.Random;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes every sound of the game out of noise and simple waves, so all of them are our own.
    /// Change a number here, then use the menu "SnowRoyale/Build Sounds" to hear the difference.
    /// </summary>
    public static class SoundBuilder
    {
        const string Folder = "Assets/SnowRoyale/Sounds/";
        const int Rate = 32000;

        [MenuItem("SnowRoyale/Build Sounds")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            var clips = new AudioClip[Enum.GetValues(typeof(Sound)).Length];
            void Make(Sound sound, float[] wave, float loud = 0.9f) => clips[(int)sound] = Save(sound.ToString(), wave, loud);

            // A shot is a short crack, a rush of air that gets darker, and a low thump.
            Make(Sound.Pistol, Shot(1, 0.35f, 0.010f, 0.045f, 5200f, 210f, 0.55f));
            Make(Sound.Rifle, Shot(2, 0.42f, 0.012f, 0.060f, 4300f, 160f, 0.75f));
            Make(Sound.Sniper, Shot(3, 1.10f, 0.018f, 0.150f, 3800f, 120f, 1f));
            Make(Sound.Launcher, Shot(4, 0.45f, 0.004f, 0.050f, 900f, 190f, 1.6f));
            Make(Sound.Boom, Boom());
            Make(Sound.StepA, Crunch(11, 0.20f, 1500f));
            Make(Sound.StepB, Crunch(12, 0.18f, 1900f));
            Make(Sound.StepC, Crunch(13, 0.22f, 1250f));
            Make(Sound.StepIce, Tap());
            Make(Sound.Hit, Thud(21, 0.14f, 520f, 240f, 0.6f));
            Make(Sound.Hurt, Thud(22, 0.30f, 210f, 70f, 1f));
            Make(Sound.MagOut, Clicks(0f, 0.09f));
            Make(Sound.MagIn, Clicks(0f, 0.035f));
            Make(Sound.Bolt, Clicks(0f, 0.12f));
            Make(Sound.Chip, Ice(61, 0.16f, 3));
            Make(Sound.Shatter, Ice(62, 0.95f, 26));
            Make(Sound.Final, LastHit());
            Make(Sound.PickUp, Tune(0.09f, 0.35f, 392f, 587f));
            Make(Sound.Win, Tune(0.15f, 1.3f, 392f, 494f, 587f, 784f));
            Make(Sound.Lose, Tune(0.24f, 1.3f, 392f, 330f, 262f));
            Make(Sound.Wind, Wind(31, 260f, 0.8f, 0.35f));
            Make(Sound.Howl, Wind(32, 620f, 6f, 0.75f));
            Make(Sound.Rumble, Wind(33, 95f, 0.9f, 0.5f));
            Make(Sound.Lock, Tune(0.06f, 0.18f, 880f, 1175f));
            Make(Sound.Roll, Crunch(15, 0.55f, 800f));
            Make(Sound.Unlock, Tune(0.06f, 0.18f, 784f, 523f));

            var sounds = UnityEngine.Object.FindAnyObjectByType<Sounds>();
            if (sounds == null) sounds = new GameObject("Sounds").AddComponent<Sounds>();
            var so = new SerializedObject(sounds);
            SerializedProperty list = so.FindProperty("clips");
            list.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(sounds.gameObject.scene);
            EditorSceneManager.SaveScene(sounds.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        // ---------- The sounds ----------

        static float[] Shot(int seed, float seconds, float crack, float rush, float bright, float thump, float weight)
        {
            var random = new Random(seed);
            float air = 0f, dull = 0f, turn = 0f;
            return Fill(seconds, t =>
            {
                float noise = Noise(random);
                Soften(ref air, noise, bright * Mathf.Exp(-t / (rush * 2.5f)) + 250f);
                Soften(ref dull, noise, 500f);
                turn += (thump * Mathf.Exp(-t / 0.05f) + 45f) / Rate;
                float wave = (noise - air) * Mathf.Exp(-t / crack) * 0.8f
                    + air * Mathf.Exp(-t / rush) * 1.6f
                    + Sine(turn) * Mathf.Exp(-t / (0.045f + rush * 0.3f)) * weight
                    + dull * Mathf.Exp(-t / (seconds * 0.3f)) * 0.7f;
                return Squash(wave * 1.6f);
            });
        }

        static float[] Boom()
        {
            var random = new Random(6);
            float air = 0f, dull = 0f, turn = 0f, crackle = 0f;
            return Fill(1.7f, t =>
            {
                float noise = Noise(random);
                Soften(ref air, noise, 3000f * Mathf.Exp(-t / 0.12f) + 120f);
                Soften(ref dull, noise, 180f);
                turn += (85f * Mathf.Exp(-t / 0.18f) + 32f) / Rate;
                // Bits of ice and snow that come down afterwards.
                if (t > 0.25f && random.NextDouble() < 0.0016f) crackle = Mathf.Exp(-(t - 0.25f) * 2.5f);
                crackle *= 0.994f;
                float wave = air * Mathf.Exp(-t / 0.22f) * 2.2f + Sine(turn) * Mathf.Exp(-t / 0.35f) * 1.3f
                    + dull * Mathf.Exp(-t / 0.6f) * 2.5f + noise * crackle * 0.16f;
                return Squash(wave * 1.5f);
            });
        }

        /// <summary>Breaking ice: a crack, and then pieces that ring as they fall on each other.</summary>
        static float[] Ice(int seed, float seconds, int pieces)
        {
            var random = new Random(seed);
            var when = new float[pieces];
            var tone = new float[pieces];
            for (int i = 0; i < pieces; i++)
            {
                when[i] = seconds * 0.7f * Mathf.Pow((float)random.NextDouble(), 1.8f);
                tone[i] = 1500f + 3800f * (float)random.NextDouble();
            }
            float air = 0f;
            return Fill(seconds, t =>
            {
                float noise = Noise(random), wave = 0f;
                Soften(ref air, noise, 900f);
                for (int i = 0; i < pieces; i++)
                {
                    float s = t - when[i];
                    if (s > 0f && s < 0.25f) wave += Sine(tone[i] * s) * Mathf.Exp(-s / 0.028f) * 0.35f;
                }
                return Squash(wave + (noise - air) * Mathf.Exp(-t / 0.02f) * 0.9f + air * Mathf.Exp(-t / 0.09f) * 1.8f);
            });
        }

        /// <summary>The last knockout: a hit like a drum, air that is sucked in, and a low tone that slowly sinks.</summary>
        static float[] LastHit()
        {
            var random = new Random(63);
            float air = 0f, turn = 0f, fifth = 0f, low = 0f, band = 0f;
            return Fill(2.7f, t =>
            {
                float noise = Noise(random);
                Soften(ref air, noise, 2400f * Mathf.Exp(-t / 0.1f) + 90f);
                float tone = 34f + 62f * Mathf.Exp(-t / 0.16f) - 5f * t;
                turn += tone / Rate;
                fifth += tone * 3.01f / Rate;
                // The rush of air grows until time runs normally again.
                float rise = Mathf.Clamp01((t - 0.9f) / 1.3f);
                Ring(ref low, ref band, noise, 380f + 1500f * rise * rise, 2.5f);
                return Squash(Sine(turn) * Mathf.Exp(-t / 0.9f) * 1.5f + Sine(fifth) * Mathf.Exp(-t / 0.5f) * 0.25f
                    + air * Mathf.Exp(-t / 0.16f) * 2f + band * rise * rise * (t < 2.2f ? 0.5f : 0.5f * Mathf.Exp(-(t - 2.2f) / 0.08f)));
            });
        }

        /// <summary>A foot in snow: many tiny grains that break one after the other.</summary>
        static float[] Crunch(int seed, float seconds, float tone)
        {
            var random = new Random(seed);
            float grain = 0f, low = 0f, band = 0f;
            return Fill(seconds, t =>
            {
                float press = Mathf.Sin(Mathf.PI * Mathf.Sqrt(t / seconds));
                if (random.NextDouble() < 0.02f + 0.05f * press) grain = 0.4f + 0.6f * (float)random.NextDouble();
                grain *= 0.975f;
                Ring(ref low, ref band, Noise(random) * (grain + 0.12f), tone, 0.9f);
                return (band + low * 0.5f) * press;
            });
        }

        static float[] Tap()
        {
            var random = new Random(14);
            float low = 0f, band = 0f;
            return Fill(0.09f, t =>
            {
                Ring(ref low, ref band, Noise(random) * Mathf.Exp(-t / 0.004f), 2300f, 5f);
                return band * Mathf.Exp(-t / 0.025f);
            });
        }

        static float[] Thud(int seed, float seconds, float from, float to, float dirt)
        {
            var random = new Random(seed);
            float air = 0f, turn = 0f;
            return Fill(seconds, t =>
            {
                Soften(ref air, Noise(random), 1400f);
                turn += (to + (from - to) * Mathf.Exp(-t / 0.03f)) / Rate;
                return Squash(Sine(turn) * Mathf.Exp(-t / (seconds * 0.28f)) * 1.3f + air * Mathf.Exp(-t / 0.018f) * dirt * 2f);
            });
        }

        static float[] Clicks(params float[] moments)
        {
            var random = new Random(41);
            float low = 0f, band = 0f;
            return Fill(moments[^1] + 0.09f, t =>
            {
                float push = 0f;
                foreach (float moment in moments) if (t >= moment) push = Mathf.Exp(-(t - moment) / 0.0035f);
                Ring(ref low, ref band, Noise(random) * push, 2900f, 3f);
                return band + low * 0.4f;
            });
        }

        /// <summary>Plucked strings: a little bit of noise that goes round and round until it sings.</summary>
        static float[] Tune(float gap, float ring, params float[] notes)
        {
            var wave = new float[(int)((gap * (notes.Length - 1) + ring) * Rate)];
            var random = new Random(51);
            for (int n = 0; n < notes.Length; n++)
            {
                var loop = new float[Mathf.RoundToInt(Rate / notes[n])];
                float soft = 0f;
                for (int i = 0; i < loop.Length; i++) { Soften(ref soft, Noise(random), 2600f); loop[i] = soft; }
                int start = (int)(gap * n * Rate), length = (int)(ring * Rate);
                for (int i = 0; i < length && start + i < wave.Length; i++)
                {
                    int here = i % loop.Length, next = (i + 1) % loop.Length;
                    wave[start + i] += loop[here] * Mathf.Exp(-3f * i / length);
                    loop[here] = (loop[here] + loop[next]) * 0.4985f;
                }
            }
            return wave;
        }

        /// <summary>Air through a gap whose size keeps changing. A high ring value makes it howl.</summary>
        static float[] Wind(int seed, float tone, float ring, float swing)
        {
            var random = new Random(seed);
            float low = 0f, band = 0f;
            return Fill(9f, t =>
            {
                float gust = 0.5f + 0.25f * Sine(t * 0.23f) + 0.17f * Sine(t * 0.61f + 0.3f) + 0.08f * Sine(t * 1.37f + 0.7f);
                Ring(ref low, ref band, Noise(random), tone * (1f + swing * (gust * 2f - 1f) * 0.6f), ring);
                return (band + (ring < 2f ? low * 0.8f : 0f)) * (0.45f + 0.55f * gust);
            });
        }

        // ---------- Tools ----------

        static float Noise(Random random) => (float)random.NextDouble() * 2f - 1f;
        static float Sine(float turns) => Mathf.Sin(turns * Mathf.PI * 2f);
        static float Squash(float wave) => (float)Math.Tanh(wave);

        /// <summary>Takes away everything higher than the given tone.</summary>
        static void Soften(ref float memory, float wave, float tone) =>
            memory += (wave - memory) * (1f - Mathf.Exp(-2f * Mathf.PI * tone / Rate));

        /// <summary>Keeps only what is close to the given tone. The higher the ring, the narrower.</summary>
        static void Ring(ref float low, ref float band, float wave, float tone, float ring)
        {
            float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(tone, Rate / 7f) / Rate);
            low += f * band;
            band += f * (wave - low - band / ring);
        }

        static float[] Fill(float seconds, Func<float, float> wave)
        {
            var all = new float[(int)(seconds * Rate)];
            for (int i = 0; i < all.Length; i++) all[i] = wave((float)i / Rate);
            return all;
        }

        static AudioClip Save(string name, float[] wave, float loud)
        {
            float most = 0.0001f;
            foreach (float w in wave) most = Mathf.Max(most, Mathf.Abs(w));
            int fade = Rate / 100;
            string path = $"{Folder}{name}.wav";
            using (var file = new BinaryWriter(File.Create(path)))
            {
                file.Write(0x46464952); file.Write(36 + wave.Length * 2); file.Write(0x45564157); // RIFF, WAVE
                file.Write(0x20746D66); file.Write(16); file.Write((short)1); file.Write((short)1); // fmt: plain numbers, one speaker
                file.Write(Rate); file.Write(Rate * 2); file.Write((short)2); file.Write((short)16);
                file.Write(0x61746164); file.Write(wave.Length * 2); // data
                for (int i = 0; i < wave.Length; i++)
                    // The last moment fades out, so nothing ends with a click.
                    file.Write((short)(wave[i] / most * loud * Mathf.Min(1f, (float)(wave.Length - 1 - i) / fade) * 32767f));
            }
            AssetDatabase.ImportAsset(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = wave.Length > Rate * 4 ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
