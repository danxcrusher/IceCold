using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// The first page: choose a way to play, press Play, or open the settings. The picture hides the whole map, so the
    /// map is not drawn behind it and phones stay cool.
    /// </summary>
    public sealed class HomePage : MonoBehaviour
    {
        [SerializeField] MatchManager match;
        [SerializeField] SettingsPage settings;
        [SerializeField] LoginPage login;
        [SerializeField] FriendsPage friends;
        [Tooltip("Everything on this page.")]
        [SerializeField] GameObject page;
        [Tooltip("In the same order as GameMode.")]
        [SerializeField] Button[] modes;
        [SerializeField] Image[] modeFrames;
        [SerializeField] Button playButton;
        [SerializeField] Text playText;
        [SerializeField] Text status;
        [SerializeField] Button settingsButton;
        [SerializeField] Button friendsButton;
        [SerializeField] Button accountButton;
        [SerializeField] Text accountText;

        [Header("Life in the picture")]
        [SerializeField] Image[] lanterns;
        [SerializeField] RectTransform[] flakes;

        [SerializeField] Color chosen = new Color(1f, 0.6f, 0.15f);
        [SerializeField] Color other = new Color(0.45f, 0.7f, 1f, 0.55f);

        int mapLayers;
        bool busy;
        string shownStatus;

        void Awake()
        {
            for (int i = 0; i < modes.Length; i++)
            {
                int mode = i;
                modes[i].onClick.AddListener(() => GameSettings.Set(Setting.Mode, mode));
            }
            playButton.onClick.AddListener(match.Play);
            settingsButton.onClick.AddListener(() => settings.Open(false));
            accountButton.onClick.AddListener(login.Open);
            friendsButton.onClick.AddListener(friends.Open);
            match.StateChanged += OnStateChanged;
            GameSettings.Changed += OnSetting;
            Account.Changed += ShowAccount;
            Camera view = match.CameraRig.GetComponent<Camera>();
            mapLayers = view.cullingMask;
            Show(match.State == MatchState.Ready);
            ShowMode();
            ShowAccount();
        }

        void Start()
        {
            // The very first time, ask how they want to play. Later the choice is remembered.
            if (page.activeSelf && !Account.HasChosen) login.Open();
        }

        void OnDestroy()
        {
            match.StateChanged -= OnStateChanged;
            GameSettings.Changed -= OnSetting;
            Account.Changed -= ShowAccount;
        }

        void OnStateChanged(MatchState state) => Show(state == MatchState.Ready);

        void Show(bool on)
        {
            page.SetActive(on);
            match.CameraRig.GetComponent<Camera>().cullingMask = on ? 0 : mapLayers;
        }

        void OnSetting(Setting setting) { if (setting == Setting.Mode) ShowMode(); }

        void ShowMode()
        {
            for (int i = 0; i < modeFrames.Length; i++) modeFrames[i].color = i == (int)match.Mode ? chosen : other;
        }

        void ShowAccount() => accountText.text = Account.Label;

        void Update()
        {
            if (!page.activeSelf) return;
            if (busy != match.IsJoining)
            {
                busy = match.IsJoining;
                playText.text = busy ? "GET READY..." : "PLAY";
                playButton.interactable = friendsButton.interactable = settingsButton.interactable = accountButton.interactable = !busy;
                foreach (Button mode in modes) mode.interactable = !busy;
            }
            string text = match.OnlineStatus;
            if (shownStatus != text) status.text = shownStatus = text;

            // The lanterns flicker and snow falls.
            float t = Time.unscaledTime;
            for (int i = 0; i < lanterns.Length; i++)
            {
                Color glow = lanterns[i].color;
                glow.a = 0.42f + 0.2f * Mathf.PerlinNoise(t * 3f, i * 7.3f);
                lanterns[i].color = glow;
            }
            Vector2 size = ((RectTransform)page.transform).rect.size;
            for (int i = 0; i < flakes.Length; i++)
            {
                // Each flake has its own speed and place, made from its number.
                float a = Mathf.Repeat(i * 0.618034f, 1f), b = Mathf.Repeat(i * 0.754878f, 1f);
                float down = Mathf.Repeat(b + t * Mathf.Lerp(0.03f, 0.09f, a), 1f);
                float side = Mathf.Repeat(a + b * 3f - t * 0.012f + 0.012f * Mathf.Sin(t * 0.8f + i), 1f);
                flakes[i].anchoredPosition = new Vector2((side * 1.1f - 0.05f) * size.x, (1.05f - down * 1.1f) * size.y);
            }
        }
    }
}
