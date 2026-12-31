using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// Talking with friends who are near. The microphone is always off until the player switches it on, and it goes off by
    /// itself when they leave. It only works in lobbies with friends, so strangers can neither talk nor listen.
    /// In a match only fighters close by hear you. Before and after the fight everybody in the lobby does.
    /// </summary>
    public sealed partial class VoiceChat : MonoBehaviour
    {
        /// <summary>How far a voice reaches, and up to where it is at full volume, in metres.</summary>
        const float Reach = 28f, Close = 5f;
        /// <summary>Messages (0.04 seconds each) that still go out after the last loud one, so ends of words are not cut.</summary>
        const int Rest = 10;
        /// <summary>Everything quieter than this is not a voice.</summary>
        const float Quiet = 0.006f;

        [SerializeField] MatchManager match;
        [Tooltip("Small pictures over the heads of the yetis who are talking.")]
        [SerializeField] RectTransform[] marks;

        [AutoStaticsCleanup] public static VoiceChat Current { get; private set; }

        sealed class Friend
        {
            public int number;
            public float heardAt = -9f;
        }

        readonly Dictionary<ulong, Friend> friends = new();
        readonly List<ulong> listeners = new();
        float[] sound = new float[VoiceCodec.Frame], before = new float[VoiceCodec.Frame];
        readonly float[] arrived = new float[VoiceCodec.Frame];
        VoiceDevice device;
        int guess, size, rest;
        float noise = 0.01f;

        public Mic State => device == null ? Mic.Off : device.State;
        /// <summary>True while our own voice goes out.</summary>
        public bool IsTalking => State == Mic.On && rest > 0;
        /// <summary>For tests: how many messages of friends we have heard.</summary>
        public int Heard { get; private set; }

        /// <summary>Only with friends.</summary>
        public bool IsPossible => match.LobbyCode != null && match.State != MatchState.Disconnected && Net != null;

        static NetMatch Net => NetMatch.Current != null && NetMatch.Current.IsSpawned ? NetMatch.Current : null;

        /// <summary>While others still fight, the ones who are out may listen but not give hints.</summary>
        public bool MayTalk => !Fighting || match.Player != null && match.Player.IsAlive;

        bool Fighting => match.State is MatchState.Running or MatchState.Finale || match.State == MatchState.Lost && match.AliveCount > 1;

        void Awake() => Current = this;

        void OnDestroy()
        {
            device?.Dispose();
            if (Current == this) Current = null;
        }

        // Nobody should be listened to while the game is not on the screen.
        void OnApplicationPause(bool paused)
        {
            if (paused) device?.Close();
        }

        public void Toggle()
        {
            if (!IsPossible) return;
            if (State is Mic.On or Mic.Asking) device.Close();
            else
            {
                rest = 0;
                device.Open();
            }
        }

        void Update()
        {
            if (!IsPossible)
            {
                if (device == null) return;
                device.Dispose();
                device = null;
                friends.Clear();
                return;
            }
            device ??= new VoiceDevice(transform);
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.vKey.wasPressedThisFrame && match.State != MatchState.Ready) Toggle();

            while (device.Read(sound))
            {
                Speak();
                (sound, before) = (before, sound);
            }
            foreach (var (id, friend) in friends) Place(id, friend);
        }

        void Speak()
        {
            float sum = 0f;
            foreach (float one in sound) sum += one * one;
            float loud = Mathf.Sqrt(sum / sound.Length);
            // Learns how loud the room is: quickly when it gets quieter, slowly when it gets louder.
            noise = Mathf.Lerp(noise, loud, loud < noise ? 0.2f : 0.004f);
            bool began = rest == 0;
            if (loud > Mathf.Max(Quiet, noise * 2.5f)) rest = Rest;
            else if (rest > 0) rest--;
            if (rest == 0 || !MayTalk) return;
            // The bit just before belongs to the first word.
            if (began) Send(before);
            Send(sound);
        }

        void Send(float[] frame)
        {
            byte[] data = VoiceCodec.Pack(frame, ref guess, ref size);
            NetMatch net = Net;
            listeners.Clear();
            foreach (ulong id in net.NetworkManager.ConnectedClientsIds)
            {
                if (id == net.NetworkManager.LocalClientId) continue;
                Combatant other = Fighting ? FighterOf(id) : null;
                // It is not even sent to fighters who are too far away.
                if (other != null && other.IsAlive && Flat(other.Position - match.Player.Position).magnitude > Reach) continue;
                listeners.Add(id);
            }
            if (listeners.Count > 0) net.SendVoice(listeners, data);
        }

        /// <summary>A bit of voice of another player arrived.</summary>
        public void Hear(ulong from, byte[] data)
        {
            if (!IsPossible || device == null || GameSettings.Get(Setting.Voices) < 0.01f || !VoiceCodec.Unpack(data, arrived)) return;
            if (!friends.TryGetValue(from, out Friend friend)) friends.Add(from, friend = new Friend { number = friends.Count });
            Heard++;
            friend.heardAt = Time.unscaledTime;
            device.Hear(friend.number, arrived);
        }

        /// <summary>Near friends are loud, far ones quiet, and each sounds from its side.</summary>
        void Place(ulong id, Friend friend)
        {
            float volume = 1f, side = 0f;
            if (Fighting)
            {
                Combatant other = FighterOf(id);
                Vector2 way = other == null ? Vector2.zero : Flat(other.Position - match.Watched);
                float far = way.magnitude, near = Mathf.InverseLerp(Reach, Close, far);
                volume = other == null || !other.IsAlive ? 0f : near * near;
                side = far < 0.1f ? 0f : way.x / Mathf.Max(far, Close) * 0.8f;
            }
            device.Place(friend.number, side, volume * GameSettings.Get(Setting.Voices));
        }

        static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        Combatant FighterOf(ulong player)
        {
            foreach (Combatant one in match.Fighters)
                if (one != null && one.IsOnline && !one.Net.IsBot && one.Net.OwnerClientId == player) return one;
            return null;
        }

        // After MatchManager has moved the camera.
        void LateUpdate()
        {
            int used = 0;
            if (Fighting)
                foreach (var (id, friend) in friends)
                {
                    if (used == marks.Length || Time.unscaledTime - friend.heardAt > 0.3f) continue;
                    Combatant other = FighterOf(id);
                    if (other == null || !other.IsAlive) continue;
                    RectTransform mark = marks[used++];
                    mark.position = (Vector2)match.CameraRig.View.WorldToScreenPoint(other.Position + Vector3.up * 3.2f);
                    mark.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 14f));
                    if (!mark.gameObject.activeSelf) mark.gameObject.SetActive(true);
                }
            for (; used < marks.Length; used++)
                if (marks[used].gameObject.activeSelf) marks[used].gameObject.SetActive(false);
        }
    }
}
