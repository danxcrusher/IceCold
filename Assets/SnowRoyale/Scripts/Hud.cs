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
        [SerializeField] LiquidBar healthBar, armorBar;
        [SerializeField] Text boostText;
        [SerializeField] RectTransform zoneArrow;
        [SerializeField] Button swapButton;
        [SerializeField] Text swapText;
        [SerializeField] GameObject endPanel;
        [SerializeField] Text endTitle;
        [SerializeField] Text endDetail;
        [SerializeField] Button againButton;
        [SerializeField] Button homeButton;

        MatchManager match;
        Rect appliedSafeArea;
        WeaponData shownWeapon;
        WeaponData shownSwap;
        int shownAlive = -1;
        int shownKills = -1;
        int shownAmmo = -1;
        int shownStorm = -1;
        int shownBoost = -1, shownScan = -1;
        float feedUntil;
        CanvasGroup cover;

        public void Init(MatchManager owner)
        {
            match = owner;
            match.StateChanged += OnStateChanged;
            againButton.onClick.AddListener(() => match.Restart(true));
            homeButton.onClick.AddListener(() => match.Restart(false));
            swapButton.onClick.AddListener(match.SwapWeapon);
            swapButton.gameObject.SetActive(false);
            endPanel.SetActive(false);
            feedText.text = string.Empty;
        }

        void OnDestroy()
        {
            if (match != null) match.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(MatchState state)
        {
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

        public void Tick()
        {
            ApplySafeArea();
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

            healthBar.Show(player.Health / player.MaxHealth);

            float armor = player.Armor / Combatant.FullArmor;
            if (armorBar.gameObject.activeSelf != armor > 0f) armorBar.gameObject.SetActive(armor > 0f);
            armorBar.Show(armor);
            int boost = Mathf.CeilToInt(player.BoostLeft), scan = Mathf.CeilToInt(player.ScanLeft);
            if (shownBoost != boost || shownScan != scan)
            {
                shownBoost = boost;
                shownScan = scan;
                boostText.text = (scan > 0 ? $"UAV  {scan}\n" : string.Empty) + (boost > 0 ? $"SPEED +{Mathf.RoundToInt((Combatant.Boost - 1f) * 100f)}%  {boost}" : string.Empty);
            }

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
            if (storm.IsCalm)
            {
                if (zoneArrow.gameObject.activeSelf) zoneArrow.gameObject.SetActive(false);
                if (shownStorm == -2) return;
                shownStorm = -2;
                stormText.color = Color.white;
                stormText.text = "Practice: the bots do not shoot";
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
