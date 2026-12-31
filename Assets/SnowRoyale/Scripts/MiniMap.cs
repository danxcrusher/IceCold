using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// The small map in the corner, with you in the middle. A tap on it, or the M key, opens the whole map. The game goes
    /// on meanwhile, and the sticks beside the big map still work.
    /// </summary>
    public sealed class MiniMap : MonoBehaviour
    {
        /// <summary>Seconds between two looks. Nobody can see the difference on a small map, and it saves power.</summary>
        const float Interval = 0.06f;

        [SerializeField] MatchManager match;
        [SerializeField] GameObject small;
        [SerializeField] RawImage smallPicture;
        [SerializeField] MapMarks smallMarks;
        [SerializeField] Button openButton;
        [SerializeField] GameObject big;
        [SerializeField] MapMarks bigMarks;
        [SerializeField] Button closeButton;
        [Tooltip("Metres from the middle of the picture of the map to its edge.")]
        [SerializeField] float pictureHalf = 280f;
        [Tooltip("Metres from you to the edge of the small map.")]
        [SerializeField, Range(30f, 200f)] float reach = 80f;

        float next;

        public bool IsBig => big.activeSelf;

        void Awake()
        {
            openButton.onClick.AddListener(() => ShowBig(true));
            closeButton.onClick.AddListener(() => ShowBig(false));
            small.SetActive(false);
            big.SetActive(false);
        }

        void ShowBig(bool on)
        {
            big.SetActive(on);
            next = 0f;
        }

        void LateUpdate()
        {
            Combatant player = match.Player;
            bool playing = player != null && player.IsAlive && match.State is MatchState.Countdown or MatchState.Running;
            if (small.activeSelf != playing)
            {
                small.SetActive(playing);
                if (!playing) ShowBig(false);
            }
            if (!playing || player == null) return;
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame
                || Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame) ShowBig(!IsBig);

            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            var here = new Vector2(player.Position.x, player.Position.z);
            bool all = player.ScanLeft > 0f;
            float width = reach / pictureHalf;
            smallPicture.uvRect = new Rect(0.5f + here.x / (pictureHalf * 2f) - width * 0.5f, 0.5f + here.y / (pictureHalf * 2f) - width * 0.5f, width, width);
            smallMarks.Show(match, here, reach, all);
            if (IsBig) bigMarks.Show(match, Vector2.zero, pictureHalf, all);
        }
    }
}
