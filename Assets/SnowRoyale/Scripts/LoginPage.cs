using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>Log in with email or Google, make an account, or play as a guest.</summary>
    public sealed class LoginPage : MonoBehaviour
    {
        [Tooltip("The number Google gives to this game. Without it the Google button stays hidden.")]
        [SerializeField] string googleClientId = string.Empty;
        [SerializeField] GameObject page;
        [Tooltip("What you see before and after logging in.")]
        [SerializeField] GameObject outside, inside;
        [SerializeField] InputField email;
        [SerializeField] InputField password;
        [SerializeField] Text message;
        [SerializeField] Text who;
        [SerializeField] Button loginButton;
        [SerializeField] Button createButton;
        [SerializeField] Button googleButton;
        [SerializeField] Button guestButton;
        [SerializeField] Button logoutButton;
        [SerializeField] Button closeButton;

        bool busy;

        void Awake()
        {
            loginButton.onClick.AddListener(() => Run(() => Account.LogInAsync(email.text, password.text)));
            createButton.onClick.AddListener(() => Run(() => Account.CreateAsync(email.text, password.text)));
            googleButton.onClick.AddListener(() => Run(() => Account.GoogleAsync(googleClientId)));
            guestButton.onClick.AddListener(() => { Account.PlayAsGuest(); Close(); });
            logoutButton.onClick.AddListener(() => { Account.LogOut(); Show(); });
            closeButton.onClick.AddListener(Close);
            googleButton.gameObject.SetActive(googleClientId.Length > 0 && Application.platform == RuntimePlatform.WebGLPlayer);
        }

        public void Open()
        {
            page.SetActive(true);
            message.text = string.Empty;
            Show();
        }

        void Show()
        {
            outside.SetActive(!Account.IsLoggedIn);
            inside.SetActive(Account.IsLoggedIn);
            who.text = $"Logged in as\n{Account.Label}";
        }

        void Close()
        {
            // Never keep a password longer than needed.
            password.text = string.Empty;
            page.SetActive(false);
        }

        async void Run(Func<Task<string>> action)
        {
            if (busy) return;
            SetBusy(true);
            message.text = "One moment...";
            string problem;
            try { problem = await action(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                problem = "Something went wrong. Try again.";
            }
            if (this == null) return;
            SetBusy(false);
            message.text = problem ?? string.Empty;
            if (problem != null) return;
            password.text = string.Empty;
            Show();
        }

        void SetBusy(bool on)
        {
            busy = on;
            foreach (Button button in new[] { loginButton, createButton, googleButton, guestButton, closeButton }) button.interactable = !on;
        }
    }
}
