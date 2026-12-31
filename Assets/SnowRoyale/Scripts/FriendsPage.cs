using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>A lobby only for friends: one hosts it and gives the others a short code to type in.</summary>
    public sealed partial class FriendsPage : MonoBehaviour
    {
        [SerializeField] MatchManager match;
        [SerializeField] GameObject page;
        [Tooltip("What you see before and after you are in a lobby.")]
        [SerializeField] GameObject outside, inside;
        [SerializeField] Button hostButton;
        [SerializeField] InputField code;
        [SerializeField] Button joinButton;
        [SerializeField] Text message;
        [SerializeField] Text codeText;
        [SerializeField] Text peopleText;
        [SerializeField] Button startButton;
        [SerializeField] Button botsButton;
        [SerializeField] Text botsText;
        [SerializeField] Button closeButton;

        /// <summary>After a match with friends, this page opens again.</summary>
        [AutoStaticsCleanup] public static bool OpenAtOnce;

        string shownPeople;

        void Awake()
        {
            hostButton.onClick.AddListener(() => match.PlayWithFriends(null));
            joinButton.onClick.AddListener(Join);
            startButton.onClick.AddListener(() => { if (Lobby != null) Lobby.StartNow(); });
            botsButton.onClick.AddListener(() => { if (Lobby != null) Lobby.WantBots(!Lobby.HasBots); });
            closeButton.onClick.AddListener(Close);
            // Codes only have big letters and numbers.
            code.onValidateInput += (_, _, letter) => char.IsLetterOrDigit(letter) ? char.ToUpperInvariant(letter) : '\0';
            page.SetActive(false);
        }

        void Start()
        {
            if (!OpenAtOnce) return;
            OpenAtOnce = false;
            Open();
        }

        /// <summary>The lobby we are in, or null.</summary>
        static NetMatch Lobby => NetMatch.Current != null && NetMatch.Current.IsSpawned ? NetMatch.Current : null;

        public void Open()
        {
            code.text = string.Empty;
            page.SetActive(true);
            Update();
        }

        void Join()
        {
            if (code.text.Length > 0) match.PlayWithFriends(code.text);
        }

        void Close()
        {
            match.LeaveLobby();
            page.SetActive(false);
        }

        void Update()
        {
            if (!page.activeSelf) return;
            if (match.State != MatchState.Ready) { page.SetActive(false); return; }
            string lobbyCode = match.LobbyCode;
            bool there = match.IsJoining && lobbyCode != null && Lobby != null;
            if (outside.activeSelf == there) outside.SetActive(!there);
            if (inside.activeSelf != there) inside.SetActive(there);
            if (!there)
            {
                hostButton.interactable = joinButton.interactable = code.interactable = !match.IsJoining;
                if (message.text != match.OnlineStatus) message.text = match.OnlineStatus;
                return;
            }

            NetMatch lobby = Lobby;
            if (codeText.text != lobbyCode) codeText.text = lobbyCode;
            bool mine = lobby.IsOwner, waiting = lobby.IsHeld;
            if (startButton.gameObject.activeSelf != (mine && waiting)) startButton.gameObject.SetActive(mine && waiting);
            if (botsButton.gameObject.activeSelf != (mine && waiting)) botsButton.gameObject.SetActive(mine && waiting);
            string bots = lobby.HasBots ? "BOTS: YES" : "BOTS: NO";
            if (botsText.text != bots) botsText.text = bots;
            int people = lobby.PlayerCount;
            string text = $"{people} {(people == 1 ? "player" : "players")} here\n"
                + (!waiting ? $"Starting in {lobby.SecondsToStart}"
                    : !mine ? "Waiting for the host to press START"
                    : people == 1 ? "Give this code to your friends" : "Press START when everybody is here");
            if (shownPeople != text) peopleText.text = shownPeople = text;
        }
    }
}
