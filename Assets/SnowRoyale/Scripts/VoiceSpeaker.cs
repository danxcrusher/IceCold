using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Plays the voice of one friend outside of browsers, and evens out messages that come late.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoiceSpeaker : MonoBehaviour
    {
        /// <summary>Waits for this much voice before it begins, and never falls further behind than the second one.</summary>
        const int Ready = 1400, TooLate = 6000;

        readonly float[] ring = new float[VoiceCodec.Rate];
        AudioSource source;
        float step;
        long written;
        double at;
        bool playing;
        float left, right;

        void Awake()
        {
            step = (float)VoiceCodec.Rate / AudioSettings.outputSampleRate;
            source = GetComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.loop = true;
            source.priority = 0;
            // Unity skips players that nobody can hear, so this one stays loud although its own clip is silent.
            source.volume = 1f;
            // The player itself is silent. The voice is put in below, on its way to the ears.
            source.clip = AudioClip.Create("Voice", 4096, 1, AudioSettings.outputSampleRate, false);
            source.Play();
        }

        void OnDestroy() => Destroy(source.clip);

        public void Place(float side, float volume)
        {
            left = Mathf.Min(1f, 1f - side) * volume;
            right = Mathf.Min(1f, 1f + side) * volume;
        }

        public void Hear(float[] sound)
        {
            lock (ring)
            {
                foreach (float one in sound) ring[(int)(written++ % ring.Length)] = one;
                if (written - at > TooLate) at = written - Ready;
            }
        }

        // Unity calls this from its sound thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (ring)
            {
                if (!playing && written - at >= Ready) playing = true;
                for (int i = 0; i < data.Length; i += channels)
                {
                    float now = 0f;
                    if (playing && written - at >= 2)
                    {
                        long whole = (long)at;
                        float part = (float)(at - whole);
                        now = Mathf.Lerp(ring[(int)(whole % ring.Length)], ring[(int)((whole + 1) % ring.Length)], part);
                        at += step;
                    }
                    else playing = false;
                    data[i] = now * left;
                    for (int c = 1; c < channels; c++) data[i + c] = c == 1 ? now * right : 0f;
                }
            }
        }
    }
}
