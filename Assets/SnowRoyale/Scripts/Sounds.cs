using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>Every sound in the game. There is one file for each name in the Sounds folder, all made with ElevenLabs.</summary>
    public enum Sound
    {
        Pistol, Rifle, Sniper, Launcher, Boom, StepA, StepB, StepC, StepIce, Hit, Hurt, MagOut, MagIn, PickUp, Win, Lose, Wind, Howl, Lock, Unlock, Rumble, Roll,
        Final, Shatter, Chip, Bolt, Crack, Land
    }

    /// <summary>
    /// Plays the sounds. Each comes from its own place around the yeti: the top of the screen is in front of you, the bottom
    /// is behind you. Far away things are quiet and dull. This object is the ears, so the AudioListener sits on it.
    /// Browsers can do real sound in all directions for headphones. Elsewhere, things behind you sound duller.
    /// The N key turns everything off and on.
    /// </summary>
    public sealed partial class Sounds : MonoBehaviour
    {
        const int Voices = 16;
        const float FullVolume = 7f;
        /// <summary>How far steps and shots can be heard, in metres.</summary>
        public const float StepReach = 24f, ShotReach = 50f;
        /// <summary>A little stays in both ears. Completely in one ear feels wrong with headphones.</summary>
        const float MostSide = 0.9f;
        /// <summary>Closer than this many metres a sound is all around you.</summary>
        const float AllAround = 3f;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void SoundAllAround(int on);
        // Browsers count forward the other way round, and Unity turns only the listener for them.
        const float Ahead = -1f;
#else
        static void SoundAllAround(int on) { }
        const float Ahead = 1f;
#endif
        const string OffKey = "sound.off2";

        [SerializeField] AudioClip[] clips;
        [SerializeField, Range(0f, 1f)] float shots = 0.5f, booms = 0.85f, steps = 0.45f, wind = 0.75f;

        [AutoStaticsCleanup] static Sounds current;

        /// <summary>One long sound on two players. Each is silent when its file starts again, so you never hear the seam.</summary>
        struct Loop
        {
            public AudioSource a, b;

            public void Play(float volume, float pitch)
            {
                float half = Mathf.Sin(Mathf.PI * a.time / a.clip.length);
                a.volume = volume * half * half;
                b.volume = volume * (1f - half * half);
                a.pitch = b.pitch = pitch * (current == null ? 1f : current.slow);
            }

            /// <param name="one">1: from one side only, 0: from everywhere.</param>
            public void From(Vector3 way, float one)
            {
                way.y = 0f;
                a.spatialBlend = b.spatialBlend = way.sqrMagnitude < 1f ? 0f : MostSide * one;
                a.transform.localPosition = b.transform.localPosition = new Vector3(way.x, 0f, way.z * Ahead).normalized * 10f;
            }
        }

        readonly AudioSource[] voices = new AudioSource[Voices];
        readonly AudioLowPassFilter[] dull = new AudioLowPassFilter[Voices];
        readonly Vector3[] spots = new Vector3[Voices];
        readonly float[] startedAt = new float[Voices];
        /// <summary>The normal pitch of what each player plays. Zero for sounds that slow motion leaves alone.</summary>
        readonly float[] pitches = new float[Voices];
        /// <summary>1 normally, lower while time runs slowly.</summary>
        float slow = 1f;
        float chipAt;
        /// <summary>Switched off with the N key.</summary>
        bool off;
        Loop breeze, howl, rumble;
        Vector3 ears;
        float hurtAt, hitAt;

        void Awake()
        {
            current = this;
            SoundAllAround(SnowLight.Extras > 0 ? 1 : 0);
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = Speaker(null);
                if (Application.platform == RuntimePlatform.WebGLPlayer) continue;
                dull[i] = voices[i].gameObject.AddComponent<AudioLowPassFilter>();
                dull[i].enabled = false;
            }
            breeze = MakeLoop(Sound.Wind);
            howl = MakeLoop(Sound.Howl);
            rumble = MakeLoop(Sound.Rumble);
            off = PlayerPrefs.GetInt(OffKey, 0) == 1;
            GameSettings.Changed += OnSetting;
            OnSetting(Setting.Volume);
        }

        void OnDestroy()
        {
            GameSettings.Changed -= OnSetting;
            if (current == this) current = null;
        }

        void OnSetting(Setting setting)
        {
            if (setting == Setting.Volume) AudioListener.volume = off ? 0f : GameSettings.Get(setting);
        }

        AudioSource Speaker(AudioClip clip)
        {
            var source = new GameObject("Speaker").AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            // We work out the volume ourselves, so Unity only does the direction.
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 5000f;
            source.maxDistance = 5001f;
            source.clip = clip;
            return source;
        }

        Loop MakeLoop(Sound sound)
        {
            var loop = new Loop { a = Speaker(clips[(int)sound]), b = Speaker(clips[(int)sound]) };
            loop.a.loop = loop.b.loop = true;
            loop.a.volume = loop.b.volume = 0f;
            loop.a.Play();
            loop.b.time = loop.b.clip.length * 0.5f;
            loop.b.Play();
            return loop;
        }

        void Update()
        {
            for (int i = 0; i < Voices; i++)
                if (voices[i].isPlaying) Aim(i);
            Keyboard keys = Keyboard.current;
            if (keys == null || !keys.nKey.wasPressedThisFrame || IsTyping) return;
            off = !off;
            OnSetting(Setting.Volume);
            PlayerPrefs.SetInt(OffKey, off ? 1 : 0);
        }

        /// <summary>An N in a lobby code, an email or a password must not switch the sound off.</summary>
        static bool IsTyping
        {
            get
            {
                EventSystem events = EventSystem.current;
                return events != null && events.currentSelectedGameObject != null && events.currentSelectedGameObject.GetComponent<InputField>() != null;
            }
        }

        /// <summary>Lets a player sound from its spot, also while you run past it.</summary>
        void Aim(int i)
        {
            Vector3 to = spots[i] - ears;
            to.y = 0f;
            float far = to.magnitude;
            AudioSource voice = voices[i];
            voice.spatialBlend = MostSide * Mathf.Clamp01(far / AllAround);
            voice.transform.localPosition = new Vector3(to.x, 0f, to.z * Ahead);
            if (dull[i] == null) return;
            float behind = far < 0.1f ? 0f : Mathf.Clamp01(-to.z / far) * Mathf.Clamp01(far / AllAround);
            float muffled = Mathf.Max(behind * 0.75f, Mathf.InverseLerp(15f, 60f, far) * 0.8f);
            dull[i].enabled = muffled > 0.03f;
            dull[i].cutoffFrequency = Mathf.Lerp(12000f, 2200f, Mathf.Sqrt(muffled));
        }

        /// <summary>Called every frame with the place of the yeti you watch.</summary>
        /// <param name="outward">The way from the middle of the circle to the yeti: the nearest edge of the storm is there.</param>
        /// <param name="deep">0 in the safe circle, 1 in the storm.</param>
        /// <param name="near">0 far from the storm, 1 at its edge.</param>
        /// <param name="power">How hard it blows, 0 to 1.</param>
        public static void Weather(Vector3 middle, Vector3 outward, float deep, float near, float power)
        {
            if (current == null) return;
            current.ears = middle;
            float storm = Mathf.Max(deep, near * 0.35f) * (0.6f + 0.4f * power), wind = current.wind * GameSettings.Get(Setting.Wind);
            // Outside, the storm roars from its edge. Inside, it is all around.
            current.rumble.From(outward, 1f - deep);
            current.howl.From(outward, 1f - deep);
            current.breeze.Play(wind * Mathf.Lerp(0.14f, 1f, storm), 0.9f + 0.25f * storm);
            // The avalanche roars at its front, and loudest while it moves.
            current.rumble.Play(wind * near * near * Mathf.Lerp(0.3f, 1.2f, power), 0.85f + 0.2f * power);
            current.howl.Play(wind * 0.45f * storm, 0.85f + 0.3f * storm * power);
        }

        public static void Shot(WeaponData weapon, Vector3 at, bool mine)
        {
            if (current == null) return;
            float punch = weapon.damage * weapon.pellets;
            Sound sound = weapon.Explodes ? Sound.Launcher : weapon.pistol ? Sound.Pistol : punch >= 35f ? Sound.Sniper : Sound.Rifle;
            // Heavier guns of the same kind sound lower.
            float pitch = weapon.Explodes ? 1f : weapon.pistol ? Mathf.Lerp(1.2f, 0.85f, punch / 40f)
                : sound == Sound.Sniper ? Mathf.Lerp(1.15f, 0.85f, (punch - 40f) / 40f) : Mathf.Lerp(1.25f, 0.85f, (punch - 8f) / 16f);
            current.Play(sound, at, current.shots * (mine ? 1f : 0.85f), ShotReach, pitch);
        }

        public static void Boom(Vector3 at)
        {
            if (current != null) current.Play(Sound.Boom, at, current.booms, 65f, 1f);
        }

        /// <param name="snow">1 in snow, 0 on ice.</param>
        public static void Step(Vector3 at, float snow)
        {
            if (current == null) return;
            Sound sound = snow < 0.5f ? Sound.StepIce : Sound.StepA + Random.Range(0, 3);
            // Your own steps are quiet, so that you hear the others.
            bool own = (at - current.ears).sqrMagnitude < 0.5f;
            current.Play(sound, at, current.steps * (own ? 0.4f : 1f), StepReach, 1f);
        }

        /// <summary>A body rolls through the snow.</summary>
        public static void Roll(Vector3 at)
        {
            if (current != null) current.Play(Sound.Roll, at, current.steps * 1.2f, StepReach, 1f);
        }

        /// <summary>We hit somebody.</summary>
        public static void Hit(Vector3 at)
        {
            if (current == null || Time.unscaledTime < current.hitAt) return;
            current.hitAt = Time.unscaledTime + 0.05f;
            current.Play(Sound.Hit, at, 0.4f, 60f, 1f);
        }

        /// <summary>Somebody hit us.</summary>
        public static void Hurt(Vector3 at)
        {
            if (current == null || Time.unscaledTime < current.hurtAt) return;
            current.hurtAt = Time.unscaledTime + 0.12f;
            current.Play(Sound.Hurt, at, 0.6f, 60f, 1f);
        }

        /// <summary>Makes everything sound deep and long while time runs slowly.</summary>
        /// <param name="speed">1 is normal speed.</param>
        public static void SlowDown(float speed)
        {
            if (current == null) return;
            current.slow = speed >= 1f ? 1f : Mathf.Lerp(0.4f, 1f, speed);
            for (int i = 0; i < Voices; i++)
                if (current.pitches[i] > 0f) current.voices[i].pitch = current.pitches[i] * current.slow;
        }

        /// <summary>A bullet knocks a bit off an ice crate.</summary>
        public static void Chip(Vector3 at)
        {
            if (current == null || Time.unscaledTime < current.chipAt) return;
            current.chipAt = Time.unscaledTime + 0.05f;
            current.Play(Sound.Chip, at, 0.4f, 30f, 1f);
        }

        public static void Shatter(Vector3 at)
        {
            if (current != null) current.Play(Sound.Shatter, at, 0.75f, 45f, 1f);
        }

        /// <summary>A trunk breaks.</summary>
        public static void Crack(Vector3 at)
        {
            if (current != null) current.Play(Sound.Crack, at, 0.7f, 45f, 1f);
        }

        /// <summary>Something heavy comes down in the snow.</summary>
        public static void Land(Vector3 at)
        {
            if (current != null) current.Play(Sound.Land, at, 0.6f, 40f, 1f);
        }

        /// <summary>One of the sounds of a reload.</summary>
        public static void Handle(Sound sound, Vector3 at, bool mine)
        {
            if (current != null) current.Play(sound, at, mine ? 0.45f : 0.3f, mine ? 100f : 16f, 1f);
        }

        /// <summary>For things that only happen to the player: guns, winning and losing.</summary>
        public static void Note(Sound sound, float volume = 0.5f)
        {
            if (current != null) current.Play(sound, current.ears, volume, 100f, 1f);
        }

        void Play(Sound sound, Vector3 at, float volume, float reach, float pitch)
        {
            float x = at.x - ears.x, z = at.z - ears.z;
            float far = Mathf.InverseLerp(reach, FullVolume, Mathf.Sqrt(x * x + z * z));
            volume *= far * far;
            if (volume < 0.01f) return;

            // Use a free player, or else the one that began longest ago.
            int best = 0;
            for (int i = 0; i < Voices; i++)
            {
                if (!voices[i].isPlaying) { best = i; break; }
                if (startedAt[i] < startedAt[best]) best = i;
            }
            startedAt[best] = Time.unscaledTime;
            AudioSource voice = voices[best];
            voice.clip = clips[(int)sound];
            voice.volume = volume;
            spots[best] = at;
            Aim(best);
            // Never exactly the same twice, except for music.
            bool music = sound >= Sound.PickUp && sound < Sound.Roll || sound == Sound.Final;
            pitches[best] = music ? 0f : pitch * Random.Range(0.94f, 1.06f);
            voice.pitch = music ? pitch : pitches[best] * slow;
            voice.Play();
        }
    }
}
