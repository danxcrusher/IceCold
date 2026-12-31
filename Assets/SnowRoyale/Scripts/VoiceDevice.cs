using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#elif UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace SnowRoyale
{
    public enum Mic { Off, Asking, On, Refused }

    /// <summary>
    /// The microphone, and a loudspeaker for every friend. Browsers do it in Voice.jslib, everything else here.
    /// </summary>
    public sealed class VoiceDevice : IDisposable
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void VoicePrepare();
        [DllImport("__Internal")] static extern void VoiceOpen();
        [DllImport("__Internal")] static extern void VoiceClose();
        [DllImport("__Internal")] static extern int VoiceState();
        [DllImport("__Internal")] static extern int VoiceRead(float[] sound);
        [DllImport("__Internal")] static extern void VoiceHear(int who, float[] sound, int count);
        [DllImport("__Internal")] static extern void VoicePlace(int who, float side, float volume);
        [DllImport("__Internal")] static extern void VoiceForget();

        public VoiceDevice(Transform home) => VoicePrepare();
        public Mic State => (Mic)VoiceState();
        public void Open() => VoiceOpen();
        public void Close() => VoiceClose();
        public bool Read(float[] sound) => VoiceRead(sound) == 1;
        public void Hear(int who, float[] sound) => VoiceHear(who, sound, sound.Length);
        // These voices do not go through Unity's own ears, so its volume is put in here.
        public void Place(int who, float side, float volume) => VoicePlace(who, side, volume * AudioListener.volume);
        public void Forget() => VoiceForget();
#else
        readonly Transform home;
        readonly Dictionary<int, VoiceSpeaker> speakers = new();
        float[] fresh = new float[4096];
        AudioClip clip;
        int read, rate, count;
        float sum, turn;
        readonly Queue<float> small = new();

        public VoiceDevice(Transform home) => this.home = home;

        public Mic State { get; private set; }

        public void Open()
        {
            Close();
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                State = Mic.Asking;
                var answer = new PermissionCallbacks();
                answer.PermissionGranted += _ => { if (State == Mic.Asking) Begin(); };
                answer.PermissionDenied += _ => { if (State == Mic.Asking) State = Mic.Refused; };
                Permission.RequestUserPermission(Permission.Microphone, answer);
                return;
            }
#endif
            Begin();
        }

        void Begin()
        {
            State = Mic.Refused;
            if (Microphone.devices.Length == 0) return;
            Microphone.GetDeviceCaps(null, out int least, out int most);
            // Both zero means that every speed works.
            rate = most == 0 ? 48000 : Mathf.Clamp(48000, least, most);
            clip = Microphone.Start(null, true, 1, rate);
            if (clip == null) return;
            read = 0;
            State = Mic.On;
        }

        public void Close()
        {
            if (clip != null)
            {
                Microphone.End(null);
                UnityEngine.Object.Destroy(clip);
                clip = null;
            }
            small.Clear();
            sum = turn = 0f;
            count = 0;
            State = Mic.Off;
        }

        /// <summary>Gets the next bit of voice from the microphone. False when there is not enough yet.</summary>
        public bool Read(float[] sound)
        {
            if (clip == null) return false;
            if (!Microphone.IsRecording(null)) { Close(); State = Mic.Refused; return false; }
            int here = Microphone.GetPosition(null), many = (here - read + clip.samples) % clip.samples;
            if (many > 0)
            {
                // GetData fills the whole list, also round the end of the clip.
                if (fresh.Length != many) fresh = new float[many];
                clip.GetData(fresh, read);
                read = here;
                int channels = Mathf.Max(1, clip.channels);
                for (int i = 0; i < many; i += channels)
                {
                    sum += fresh[i];
                    count++;
                    turn += (float)VoiceCodec.Rate / rate;
                    if (turn < 1f) continue;
                    turn -= 1f;
                    small.Enqueue(sum / count);
                    sum = 0f;
                    count = 0;
                }
                // After a long stop only the newest part matters.
                while (small.Count > VoiceCodec.Frame * 12) small.Dequeue();
            }
            if (small.Count < sound.Length) return false;
            for (int i = 0; i < sound.Length; i++) sound[i] = small.Dequeue();
            return true;
        }

        public void Hear(int who, float[] sound)
        {
            if (!speakers.TryGetValue(who, out VoiceSpeaker speaker))
            {
                speaker = new GameObject("Voice", typeof(AudioSource)).AddComponent<VoiceSpeaker>();
                speaker.transform.SetParent(home, false);
                speakers.Add(who, speaker);
            }
            speaker.Hear(sound);
        }

        public void Place(int who, float side, float volume)
        {
            if (speakers.TryGetValue(who, out VoiceSpeaker speaker)) speaker.Place(side, volume);
        }

        public void Forget()
        {
            foreach (VoiceSpeaker speaker in speakers.Values) if (speaker != null) UnityEngine.Object.Destroy(speaker.gameObject);
            speakers.Clear();
        }
#endif
        public void Dispose()
        {
            Close();
            Forget();
        }
    }
}
