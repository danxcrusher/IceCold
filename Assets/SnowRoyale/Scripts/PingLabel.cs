using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// Shows how long a message needs to the online server and back, in milliseconds. Low is good.
    /// Green is good internet, yellow is so-so and red is bad. It hides when playing alone.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class PingLabel : MonoBehaviour
    {
        const float Interval = 0.5f;
        /// <summary>The others normally talk 20 times a second. After this many seconds of silence something is stuck.</summary>
        const float Stuck = 0.6f;

        [Tooltip("Up to this many milliseconds the number is green.")]
        [SerializeField] int good = 150;
        [Tooltip("Up to this many milliseconds the number is yellow, and above it is red.")]
        [SerializeField] int fair = 300;
        [SerializeField] Color goodColour = new(0.36f, 1f, 0.42f);
        [SerializeField] Color fairColour = new(1f, 0.86f, 0.25f);
        [SerializeField] Color badColour = new(1f, 0.33f, 0.28f);

        Text label;
        float next;
        float smooth;
        int shown = -1;

        void Awake()
        {
            label = GetComponent<Text>();
            label.enabled = false;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;

            NetMatch match = NetMatch.Current;
            NetworkManager net = NetworkManager.Singleton;
            bool online = match != null && net != null && net.IsConnectedClient;
            if (label.enabled != online) label.enabled = online;
            if (!online) { smooth = 0f; shown = -1; return; }

            float ping = net.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            if (ping <= 0f) return;
            smooth = smooth <= 0f ? ping : Mathf.Lerp(smooth, ping, 0.4f);
            // While nothing gets through, no new ping is measured either, so show how long we have been waiting.
            float silence = match.Silence;
            Show(Mathf.Min(999, Mathf.RoundToInt(silence > Stuck ? Mathf.Max(smooth, silence * 1000f) : smooth)));
        }

        public void Show(int ping)
        {
            if (ping == shown) return;
            shown = ping;
            label.text = $"{ping} ms";
            label.color = ping <= good ? goodColour : ping <= fair ? fairColour : badColour;
        }
    }
}
