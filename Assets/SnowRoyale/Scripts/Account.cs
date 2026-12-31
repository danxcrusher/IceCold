using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Who is playing. Unity's own login service keeps the list of players and their passwords, so this game never saves
    /// a password and never sees anybody else's. Without an account everybody plays as a guest.
    /// </summary>
    public static class Account
    {
        const string KindKey = "account.kind", NameKey = "account.name";
        const string Guest = "guest", Email = "email", Google = "google";

        public static event Action Changed;

        static string Kind => PlayerPrefs.GetString(KindKey, string.Empty);
        /// <summary>False until the player has logged in or said that they want to be a guest.</summary>
        public static bool HasChosen => Kind.Length > 0;
        public static bool IsLoggedIn => Kind is Email or Google;
        public static string Label => IsLoggedIn ? PlayerPrefs.GetString(NameKey, "Logged in") : "Guest";

        /// <summary>Makes sure Unity knows this player. Guests get a number on their first online match.</summary>
        public static async Task ReadyAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            // This also brings back whoever logged in on this device before.
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public static void PlayAsGuest()
        {
            if (!IsLoggedIn) Remember(Guest, string.Empty);
        }

        /// <returns>What went wrong in words for the player, or null when it worked.</returns>
        public static Task<string> LogInAsync(string email, string password) => TryAsync(email, password, async () =>
        {
            LeaveOld();
            await AuthenticationService.Instance.SignInWithUsernamePasswordAsync(NameFor(email), password);
        });

        /// <returns>What went wrong in words for the player, or null when it worked.</returns>
        public static Task<string> CreateAsync(string email, string password) => TryAsync(email, password, async () =>
        {
            LeaveOld();
            await AuthenticationService.Instance.SignUpWithUsernamePasswordAsync(NameFor(email), password);
        });

        static async Task<string> TryAsync(string email, string password, Func<Task> action)
        {
            email = email.Trim();
            int at = email.IndexOf('@');
            if (at < 1 || email.IndexOf('.', at) < at + 2 || email.EndsWith(".")) return "That does not look like an email address.";
            if (!IsStrong(password)) return "The password needs 8 to 30 characters, with a big letter, a small letter, a number and a sign like ! or ?";
            return await AskAsync(action, Email, email);
        }

        static async Task<string> AskAsync(Func<Task> action, string kind, string shown)
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                await action();
                Remember(kind, shown);
                return null;
            }
            catch (AuthenticationException e) when (e.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                return "There is already an account with this email. Press Log in.";
            }
            catch (RequestFailedException e)
            {
                Debug.LogWarning($"Login failed: {e.ErrorCode}");
                if (e.ErrorCode is CommonErrorCodes.TransportError or CommonErrorCodes.Timeout) return "No internet. Check it and try again.";
                if (e.ErrorCode == CommonErrorCodes.TooManyRequests) return "Too many tries. Wait a minute and try again.";
                return kind == Google ? "Google login did not work. Try again." : "The email or the password is not right.";
            }
        }

        public static void LogOut()
        {
            if (UnityServices.State == ServicesInitializationState.Initialized) LeaveOld();
            Remember(Guest, string.Empty);
        }

        static void LeaveOld()
        {
            if (AuthenticationService.Instance.IsSignedIn || AuthenticationService.Instance.SessionTokenExists)
                AuthenticationService.Instance.SignOut(true);
        }

        static void Remember(string kind, string name)
        {
            PlayerPrefs.SetString(KindKey, kind);
            PlayerPrefs.SetString(NameKey, name);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static bool IsStrong(string password)
        {
            bool big = false, small = false, number = false, sign = false;
            foreach (char c in password)
            {
                big |= char.IsUpper(c);
                small |= char.IsLower(c);
                number |= char.IsDigit(c);
                sign |= !char.IsLetterOrDigit(c);
            }
            return password.Length is >= 8 and <= 30 && big && small && number && sign;
        }

        /// <summary>
        /// Unity allows only 20 characters for a login name, which is too short for many emails. So the name is a code
        /// made from the email. The same email always gives the same code, and nobody can read the email from it.
        /// </summary>
        static string NameFor(string email)
        {
            const string letters = "abcdefghijklmnopqrstuvwxyz234567";
            using SHA256 mixer = SHA256.Create();
            byte[] mixed = mixer.ComputeHash(Encoding.UTF8.GetBytes("snowroyale:" + email.Trim().ToLowerInvariant()));
            var name = new StringBuilder(20);
            for (int i = 0; i < 20; i++) name.Append(letters[mixed[i] & 31]);
            return name.ToString();
        }

        // ---------- Google, only on the web ----------

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void GoogleOpen(string clientId);
        [DllImport("__Internal")] static extern void GoogleClose();
        [DllImport("__Internal")] static extern string GoogleAnswer();
#else
        static void GoogleOpen(string clientId) { }
        static void GoogleClose() { }
        static string GoogleAnswer() => "closed";
#endif

        /// <summary>Shows Google's own login button and window. The Google password stays with Google.</summary>
        public static async Task<string> GoogleAsync(string clientId)
        {
            GoogleOpen(clientId);
            string answer = string.Empty;
            while (answer.Length == 0)
            {
                await Task.Yield();
                answer = GoogleAnswer();
            }
            GoogleClose();
            if (answer == "closed") return string.Empty;
            if (answer == "blocked") return "Google could not be reached. Try again.";
            return await AskAsync(async () =>
            {
                LeaveOld();
                await AuthenticationService.Instance.SignInWithGoogleAsync(answer);
            }, Google, "Google player");
        }
    }
}
