using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Finds other players on the internet and puts everyone in the same room.</summary>
    public sealed class OnlineSession : MonoBehaviour
    {
        const int Attempts = 3;
        const float RetryDelay = 2f;

        [SerializeField] NetMatch matchPrefab;
        [Tooltip("The most real people in one match. Bots fill the other places.")]
        /// <summary>
        /// Only games with the same number meet online. Raise it whenever a change means that an older app
        /// would not understand a newer one: other messages, other weapons, or another map.
        /// </summary>
        const string OnlineVersion = "2";

        [SerializeField, Range(2, 30)] int maxPlayers = 30;
        [Tooltip("How many seconds a new room waits for more people before it starts.")]
        [SerializeField, Range(3f, 60f)] float lobbySeconds = 30f;

        ISession session;
        bool busy;
        bool leaving;
        bool refereeSpawned;

        /// <summary>Something to show the player while they wait, or empty.</summary>
        public string Status { get; private set; } = string.Empty;
        public int MaxPlayers => maxPlayers;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;

        /// <returns>True once this player is in a room that has not started yet.</returns>
        public async Task<bool> JoinAsync()
        {
            if (busy || session != null) return false;
            busy = true;
            Status = "Connecting...";
            string problem = string.Empty;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                try
                {
                    if (await TryJoinAsync()) { busy = false; return true; }
                    // The match started just before we got in, so look for another room.
                    problem = "Could not find a match. Try again.";
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Online play failed, attempt {attempt + 1}: {e.Message}");
                    problem = "Could not connect. Check your internet and try again.";
                }
                if (this == null) return false;
                await LeaveAsync();
                if (this == null) return false;
                if (attempt + 1 == Attempts) break;
                Status = "Trying again...";
                await Awaitable.WaitForSecondsAsync(RetryDelay);
                if (this == null) return false;
            }
            Status = problem;
            busy = false;
            return false;
        }

        async Task<bool> TryJoinAsync()
        {
            // After a restart the old connection object can clear this while the new one is already here.
            if (NetworkManager.Singleton == null) FindAnyObjectByType<NetworkManager>().SetSingleton();
            // Web browsers can only talk to the server this way.
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                NetworkManager.Singleton.GetComponent<UnityTransport>().UseWebSockets = true;

            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();

            Status = "Looking for players...";
            session = await MultiplayerService.Instance.MatchmakeSessionAsync(
                new QuickJoinOptions
                {
                    CreateSession = true,
                    Filters = new List<FilterOption> { new(FilterField.StringIndex1, OnlineVersion, FilterOperation.Equal) }
                },
                new SessionOptions
                {
                    MaxPlayers = maxPlayers,
                    SessionProperties = new Dictionary<string, SessionProperty>
                    {
                        ["version"] = new(OnlineVersion, VisibilityPropertyOptions.Public, PropertyIndex.String1)
                    }
                }.WithDistributedAuthorityNetwork());
            return this != null && await WaitForRefereeAsync();
        }

        public async Task LeaveAsync()
        {
            ISession old = session;
            session = null;
            refereeSpawned = false;
            if (old == null) return;
            leaving = true;
            try { await old.LeaveAsync(); }
            catch (Exception e) { Debug.LogWarning($"Leaving the room failed: {e.Message}"); }
            leaving = false;
        }

        /// <summary>Stops new people from joining a match that has begun.</summary>
        public async void CloseRoom()
        {
            if (session == null || !session.IsHost) return;
            try
            {
                IHostSession host = session.AsHost();
                host.IsLocked = true;
                await host.SavePropertiesAsync();
            }
            catch (Exception e) { Debug.LogWarning($"Closing the room failed: {e.Message}"); }
        }

        async Task<bool> WaitForRefereeAsync()
        {
            float giveUp = Time.realtimeSinceStartup + 15f;
            while (this != null && Time.realtimeSinceStartup < giveUp)
            {
                NetworkManager net = NetworkManager.Singleton;
                if (NetMatch.Current != null) return !NetMatch.Current.Started;
                if (net != null && net.IsConnectedClient && net.LocalClient.IsSessionOwner && !refereeSpawned)
                {
                    refereeSpawned = true;
                    NetMatch referee = Instantiate(matchPrefab);
                    referee.Prepare(lobbySeconds);
                    referee.NetworkObject.Spawn();
                }
                await Task.Yield();
            }
            return false;
        }

        void Update()
        {
            if (busy || leaving || session == null) return;
            NetMatch referee = NetMatch.Current;
            if (referee == null || referee.Started) Status = string.Empty;
            else
            {
                int people = referee.PlayerCount;
                Status = $"{people} {(people == 1 ? "player" : "players")} here. Starting in {referee.SecondsToStart}\nBots fill the other places";
            }
        }
    }
}
