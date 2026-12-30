using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>On-screen text and buttons. Text is only rebuilt when a value changes.</summary>
    public sealed class Hud : MonoBehaviour
    {
        const float FeedSeconds = 4f;

        [SerializeField] RectTransform safeArea;
        [SerializeField] Text aliveText;
        [SerializeField] Text killsText;
        [SerializeField] Text stormText;
        [SerializeField] Text weaponText;
        [SerializeField] Text feedText;
        [SerializeField] RectTransform healthFill;
        [SerializeField] RectTransform zoneArrow;
        [SerializeField] Button swapButton;
        [SerializeField] Text swapText;
        [SerializeField] GameObject startPanel;
        [SerializeField] Button startButton;
        [SerializeField] Button onlineButton;
        [SerializeField] Text onlineStatus;
        [SerializeField] GameObject endPanel;
        [SerializeField] Text endTitle;
        [SerializeField] Text endDetail;
        [SerializeField] Button againButton;

        MatchManager match;
        Rect appliedSafeArea;
        WeaponData shownWeapon;
        WeaponData shownSwap;
        int shownAlive = -1;
        int shownKills = -1;
        int shownAmmo = -1;
        int shownStorm = -1;
        string shownStatus;
        float feedUntil;
        CanvasGroup cover;

        public void Init(MatchManager owner)
        {
            match = owner;
            match.StateChanged += OnStateChanged;
            startButton.onClick.AddListener(match.StartMatch);
            onlineButton.onClick.AddListener(match.PlayOnline);
            againButton.onClick.AddListener(match.Restart);
            swapButton.onClick.AddListener(match.SwapWeapon);
            swapButton.gameObject.SetActive(false);
            endPanel.SetActive(false);
            startPanel.SetActive(true);
            feedText.text = string.Empty;
        }

        void OnDestroy()
        {
            if (match != null) match.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(MatchState state)
        {
            startPanel.SetActive(state == MatchState.Ready);
            if (state == MatchState.Countdown || state == MatchState.Running) feedText.text = string.Empty;
            bool over = state == MatchState.Won || state == MatchState.Lost || state == MatchState.Disconnected;
            endPanel.SetActive(over);
            // Nothing covers the picture while the last knockout is shown.
            if (cover == null) cover = safeArea.gameObject.AddComponent<CanvasGroup>();
            cover.alpha = state == MatchState.Finale ? 0f : 1f;
            if (!over) return;
            if (state == MatchState.Disconnected)
            {
                endTitle.text = "CONNECTION LOST";
                endDetail.text = "Check your internet and try again";
                return;
            }
            endTitle.text = state == MatchState.Won ? "LAST ONE STANDING!" : "YOU'RE OUT";
            endDetail.text = $"Placed #{match.Placement} of {match.TotalCount}   |   {match.Player.Kills} eliminations";
        }

        public void ShowElimination(Combatant victim, Combatant attacker)
        {
            feedText.text = attacker == null
                ? $"{victim.DisplayName} froze in the storm"
                : $"{attacker.DisplayName} eliminated {victim.DisplayName}";
            feedUntil = Time.time + FeedSeconds;
        }

        public void ShowLeft(Combatant who)
        {
            feedText.text = $"{who.DisplayName} left the match";
            feedUntil = Time.time + FeedSeconds;
        }

        void TickMenu()
        {
            if (match.State != MatchState.Ready) return;
            bool idle = !match.IsJoining;
            if (startButton.gameObject.activeSelf != idle) startButton.gameObject.SetActive(idle);
            if (onlineButton.gameObject.activeSelf != idle)
            {
                onlineButton.gameObject.SetActive(idle);
                // While waiting, the message moves up to where the buttons were.
                onlineStatus.rectTransform.anchoredPosition = new Vector2(0f, idle ? -270f : -70f);
            }
            string status = match.OnlineStatus;
            if (shownStatus == status) return;
            shownStatus = status;
            onlineStatus.text = status;
        }

        public void Tick()
        {
            ApplySafeArea();
            TickMenu();
            Combatant player = match.Player;
            if (player == null) return;

            if (shownAlive != match.AliveCount)
            {
                shownAlive = match.AliveCount;
                aliveText.text = $"{shownAlive} alive";
            }
            if (shownKills != player.Kills)
            {
                shownKills = player.Kills;
                killsText.text = $"{shownKills} eliminations";
            }

            int ammo = player.IsReloading ? -2 : player.Ammo;
            if (shownWeapon != player.Weapon || shownAmmo != ammo)
            {
                shownWeapon = player.Weapon;
                shownAmmo = ammo;
                weaponText.text = player.IsReloading
                    ? $"{shownWeapon.displayName}\nReloading"
                    : $"{shownWeapon.displayName}\n{ammo} / {shownWeapon.magazine}";
            }

            float health = player.Health / player.MaxHealth;
            if (!Mathf.Approximately(healthFill.localScale.x, health)) healthFill.localScale = new Vector3(health, 1f, 1f);

            TickStorm(player);
            TickSwap(player);

            if (feedUntil > 0f && Time.time > feedUntil)
            {
                feedUntil = 0f;
                feedText.text = string.Empty;
            }
        }

        void TickStorm(Combatant player)
        {
            Storm storm = match.Storm;
            if (match.State == MatchState.Countdown)
            {
                shownStorm = -1;
                stormText.color = Color.white;
                stormText.text = $"Get ready! {match.SecondsToStart}";
                return;
            }
            bool outside = player.IsAlive && storm.IsOutside(player.Position);
            int seconds = Mathf.CeilToInt(storm.SecondsToChange);
            int key = seconds * 4 + (storm.IsShrinking ? 1 : 0) + (outside ? 2 : 0);
            if (shownStorm != key)
            {
                shownStorm = key;
                string timer = storm.IsFinished ? "Final storm"
                    : storm.IsShrinking ? $"Storm closing: {seconds}s" : $"Storm moves in {seconds}s";
                stormText.text = outside ? "GET OUT OF THE STORM!" : timer;
                stormText.color = outside ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }

            Vector3 to = storm.NextCenter - player.Position;
            to.y = 0f;
            bool show = player.IsAlive && to.magnitude > storm.NextRadius;
            if (zoneArrow.gameObject.activeSelf != show) zoneArrow.gameObject.SetActive(show);
            if (show) zoneArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.z, to.x) * Mathf.Rad2Deg - 90f);
        }

        void TickSwap(Combatant player)
        {
            WeaponData offer = match.State == MatchState.Running && player.IsAlive ? match.Loot.Peek(player) : null;
            if (shownSwap == offer) return;
            shownSwap = offer;
            swapButton.gameObject.SetActive(offer != null);
            if (offer != null) swapText.text = Application.isMobilePlatform ? $"Take {offer.displayName}" : $"Take {offer.displayName} (E)";
        }

        void ApplySafeArea()
        {
            Rect safe = Screen.safeArea;
            if (safe == appliedSafeArea || Screen.width == 0 || Screen.height == 0) return;
            appliedSafeArea = safe;
            safeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        }
    }
}
