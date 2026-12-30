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
        const int Attempts = 4;
        const float RetryDelay = 2f;
        /// <summary>Somebody alone looks for a better room this often, in seconds. A bit of luck keeps two games out of step.</summary>
        const float LookAgainMin = 1.5f, LookAgainMax = 2.5f;
        /// <summary>With less time than this, changing rooms would take too long.</summary>
        const int TooLateToMove = 3;
        /// <summary>
        /// A new room is in the list at once, but Unity needs 10 to 20 seconds to get it ready. So a room this young
        /// can still answer. Somebody who closes the web page leaves an empty room in the list, which never does.
        /// </summary>
        const float ReadyAfter = 30f, LeastPatience = 8f;
        /// <summary>How long a match may be late, in seconds, before we go somewhere else.</summary>
        const float NoStart = 4f;

        [SerializeField] NetMatch matchPrefab;
        [Tooltip("The most real people in one match. Bots fill the other places.")]
        /// <summary>
        /// Only games with the same number meet online. Raise it whenever a change means that an older app
        /// would not understand a newer one: other messages, other weapons, or another map.
        /// </summary>
        const string OnlineVersion = "5";

        [SerializeField, Range(2, 30)] int maxPlayers = 30;
        [Tooltip("How many seconds a new room waits for more people before it starts.")]
        [SerializeField, Range(3f, 60f)] float lobbySeconds = 20f;

        ISession session;
        [Tooltip("Where in the world new rooms are while we do not know yet which place is closest.")]
        [SerializeField] string serverRegion = "europe-north1";

        bool busy;
        bool gathering;
        readonly HashSet<string> deadRooms = new();
        float openedAt;
        float roomAge;
        bool closestFailed;
        bool leaving;
        bool refereeSpawned;

        /// <summary>Something to show the player while they wait, or empty.</summary>
        public string Status { get; private set; } = string.Empty;
        public int MaxPlayers => maxPlayers;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;

        void Start() => ServerFinder.Begin(serverRegion);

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
                    if (await TryJoinAsync() && await GatherAsync()) { busy = false; return true; }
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

        /// <summary>
        /// Stays with the player until the match starts. Two people who press Play at the same moment do not see each
        /// other's new room yet, so each opens one. While somebody waits alone, this keeps looking for the other room
        /// and moves there. It also leaves rooms whose match never starts.
        /// </summary>
        /// <returns>False when the room or the connection got lost, so that the caller tries again.</returns>
        async Task<bool> GatherAsync()
        {
            gathering = true;
            try
            {
                float lookAt = Time.realtimeSinceStartup + NextLook(), counting = Time.realtimeSinceStartup;
                while (true)
                {
                    await Task.Yield();
                    if (this == null || session == null || !IsConnected || NetMatch.Current == null) return false;
                    if (NetMatch.Current.Started) return true;

                    float now = Time.realtimeSinceStartup;
                    if (NetMatch.Current.SecondsToStart > 0) counting = now;
                    else if (now - counting > NoStart) { deadRooms.Add(session.Id); return false; }

                    if (!IsAlone || now < lookAt) continue;
                    string better = await FindRoomAsync(session.Id);
                    lookAt = Time.realtimeSinceStartup + NextLook();
                    // Somebody may have come in while we were looking.
                    if (this == null || better == null || !IsAlone) continue;

                    gathering = false;
                    Status = "Found somebody! Joining...";
                    await LeaveAsync();
                    if (this == null || !await TryJoinAsync(better)) return false;
                    gathering = true;
                    lookAt = Time.realtimeSinceStartup + NextLook();
                    counting = Time.realtimeSinceStartup;
                }
            }
            finally { gathering = false; }
        }

        static float NextLook() => UnityEngine.Random.Range(LookAgainMin, LookAgainMax);

        static bool IsAlone => NetMatch.Current != null && !NetMatch.Current.Started && NetMatch.Current.PlayerCount == 1
            && NetMatch.Current.SecondsToStart > TooLateToMove;

        /// <summary>
        /// A room with more people is better. Of two rooms with one person each, both games must pick the same one, or
        /// they would swap places for ever. So the one whose name comes first in the alphabet wins.
        /// </summary>
        /// <param name="mine">The room we are alone in, or null.</param>
        /// <returns>The best room to go to, or null to stay or to open a new one.</returns>
        async Task<string> FindRoomAsync(string mine)
        {
            try
            {
                QuerySessionsResults found = await MultiplayerService.Instance.QuerySessionsAsync(
                    new QuerySessionsOptions { FilterOptions = SameVersion() });
                // The clock of a device can be wrong. Once we have our own room, its birthday shows the real time.
                DateTime now = DateTime.UtcNow;
                foreach (ISessionInfo room in found.Sessions)
                    if (room.Id == mine && openedAt > 0f) now = room.Created.AddSeconds(Time.realtimeSinceStartup - openedAt);

                string best = mine;
                int most = 1;
                foreach (ISessionInfo room in found.Sessions)
                {
                    int people = room.MaxPlayers - room.AvailableSlots;
                    if (room.Id == mine || room.IsLocked || room.AvailableSlots <= 0 || deadRooms.Contains(room.Id)) continue;
                    if (people <= 1 && (now - room.Created).TotalSeconds > lobbySeconds + ReadyAfter) continue;
                    if (people < most || (people == most && best != null && string.CompareOrdinal(room.Id, best) >= 0)) continue;
                    best = room.Id;
                    most = people;
                    roomAge = Mathf.Max(0f, (float)(now - room.Created).TotalSeconds);
                }
                return best == mine ? null : best;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Looking for other rooms failed: {e.Message}");
                return null;
            }
        }

        static List<FilterOption> SameVersion() => new() { new(FilterField.StringIndex1, OnlineVersion, FilterOperation.Equal) };

        /// <param name="room">Where to go, or null to take any room or open a new one.</param>
        async Task<bool> TryJoinAsync(string room = null)
        {
            // After a restart the old connection object can clear this while the new one is already here.
            if (NetworkManager.Singleton == null) FindAnyObjectByType<NetworkManager>().SetSingleton();
#if UNITY_WEBGL
            // Web browsers can only talk to the server this way. The Editor does the same while it is set to web.
            NetworkManager.Singleton.GetComponent<UnityTransport>().UseWebSockets = true;
#endif

            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();

            if (room == null)
            {
                Status = "Looking for players...";
                room = await FindRoomAsync(null);
                if (this == null) return false;
                if (room == null)
                {
                    // Unity allows one look a second. If a friend pressed Play at the same moment, one of us is a little faster and the other finds that room.
                    await Awaitable.WaitForSecondsAsync(UnityEngine.Random.Range(1.1f, 2.6f));
                    if (this == null) return false;
                    room = await FindRoomAsync(null);
                    if (this == null) return false;
                }
            }
            if (room != null)
            {
                // Whatever goes wrong there, do not try the same room twice.
                deadRooms.Add(room);
                openedAt = 0f;
                session = await MultiplayerService.Instance.JoinSessionByIdAsync(room);
                if (this == null || !await WaitForRefereeAsync(Mathf.Max(LeastPatience, ReadyAfter - roomAge))) return false;
                deadRooms.Remove(room);
                return true;
            }

            // If the closest place does not work, the next try uses the usual one.
            bool closest = !closestFailed && ServerFinder.Best != null;
            string place = closest ? ServerFinder.Best : serverRegion;
            closestFailed = closest;
            session = await MultiplayerService.Instance.CreateSessionAsync(
                new SessionOptions
                {
                    MaxPlayers = maxPlayers,
                    SessionProperties = new Dictionary<string, SessionProperty>
                    {
                        ["version"] = new(OnlineVersion, VisibilityPropertyOptions.Public, PropertyIndex.String1)
                    }
                }.WithDistributedAuthorityNetwork(place));
            openedAt = Time.realtimeSinceStartup;
            closestFailed = false;
            return this != null && await WaitForRefereeAsync(15f);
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

        async Task<bool> WaitForRefereeAsync(float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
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
            if ((busy && !gathering) || leaving || session == null) return;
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
