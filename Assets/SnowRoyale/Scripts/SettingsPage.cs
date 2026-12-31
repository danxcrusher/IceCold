using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>The settings, opened from the home page or during a match. The rows on it work by themselves.</summary>
    public sealed class SettingsPage : MonoBehaviour
    {
        [SerializeField] MatchManager match;
        [SerializeField] TouchLayout layout;
        [SerializeField] GameObject page;
        [SerializeField] Button[] tabs;
        [SerializeField] GameObject[] sheets;
        [SerializeField] Button closeButton;
        [SerializeField] Button leaveButton;
        [SerializeField] Button adjustButton;
        [Tooltip("The button in a corner during a match.")]
        [SerializeField] Button matchButton;
        [Tooltip("Only phones can choose a speed. Browsers and computers follow the screen.")]
        [SerializeField] GameObject speedRow;
        [SerializeField] Color chosen = new Color(1f, 0.6f, 0.15f);
        [SerializeField] Color other = new Color(0.13f, 0.27f, 0.5f);

        bool stopped;

        public bool IsOpen => page.activeSelf;

        void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                int tab = i;
                tabs[i].onClick.AddListener(() => ShowTab(tab));
            }
            closeButton.onClick.AddListener(Close);
            leaveButton.onClick.AddListener(() => { Close(); match.Restart(false); });
            adjustButton.onClick.AddListener(() => { page.SetActive(false); layout.Edit(() => page.SetActive(true)); });
            matchButton.onClick.AddListener(() => Open(true));
            match.StateChanged += OnStateChanged;
            speedRow.SetActive(Application.isEditor || Application.platform is RuntimePlatform.Android or RuntimePlatform.IPhonePlayer);
            page.SetActive(false);
            OnStateChanged(match.State);
            ShowTab(0);
        }

        void OnDestroy()
        {
            match.StateChanged -= OnStateChanged;
            Continue();
        }

        void OnStateChanged(MatchState state)
        {
            bool playing = state == MatchState.Countdown || state == MatchState.Running;
            matchButton.gameObject.SetActive(playing);
            // Nothing may cover the last knockout.
            if (!playing && IsOpen) Close();
        }

        void Update()
        {
            bool pressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame
                || Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
            if (!pressed || layout.IsEditing) return;
            if (IsOpen) Close();
            else if (matchButton.gameObject.activeSelf) Open(true);
        }

        public void Open(bool inMatch)
        {
            leaveButton.gameObject.SetActive(inMatch);
            page.SetActive(true);
            // Alone, the world waits. Online the others play on.
            if (!inMatch || match.IsOnline || match.State != MatchState.Running) return;
            stopped = true;
            Time.timeScale = 0f;
        }

        void Close()
        {
            page.SetActive(false);
            PlayerPrefs.Save();
            Continue();
        }

        void Continue()
        {
            if (!stopped) return;
            stopped = false;
            Time.timeScale = 1f;
        }

        void ShowTab(int tab)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                sheets[i].SetActive(i == tab);
                tabs[i].image.color = i == tab ? chosen : other;
            }
        }
    }
}
