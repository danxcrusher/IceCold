using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The battle music: strings, drums and a big gong. It is loud on the home page and quiet in a match, so that you can
    /// still hear steps. When only a few fighters are left, it gets louder. The end melts into the beginning.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        /// <summary>Seconds in which the end and the beginning play together.</summary>
        const float Overlap = 3f;
        /// <summary>From this many fighters on the match is exciting.</summary>
        const int Few = 5;

        [SerializeField] MatchManager match;
        [SerializeField] AudioClip clip;
        [SerializeField, Range(0f, 1f)] float home = 0.55f, fight = 0.2f, last = 0.36f;

        readonly AudioSource[] players = new AudioSource[2];
        int now;
        float volume;

        void Awake()
        {
            for (int i = 0; i < players.Length; i++)
            {
                AudioSource player = players[i] = gameObject.AddComponent<AudioSource>();
                player.playOnAwake = false;
                player.clip = clip;
                player.spatialBlend = 0f;
                // Sounds of the fight are more important when too many play at once.
                player.priority = 0;
                player.volume = 0f;
            }
        }

        float Wanted => match.State switch
        {
            MatchState.Ready => home,
            MatchState.Countdown => last,
            MatchState.Running => match.AliveCount <= Few ? last : fight,
            // Winning, losing and the last knockout have sounds of their own.
            _ => fight * 0.5f,
        };

        void Update()
        {
            float choice = GameSettings.Get(Setting.Music);
            AudioSource player = players[now], other = players[1 - now];
            if (choice <= 0.01f)
            {
                if (player.isPlaying) player.Stop();
                if (other.isPlaying) other.Stop();
                volume = 0f;
                return;
            }
            if (!player.isPlaying && !other.isPlaying) player.Play();
            else if (player.isPlaying && player.time > clip.length - Overlap)
            {
                now = 1 - now;
                (player, other) = (other, player);
                player.time = 0f;
                player.Play();
            }
            volume = Mathf.MoveTowards(volume, Wanted * choice, Time.unscaledDeltaTime * 0.4f);
            // The beginning is a gong, so it starts at once while the old end fades away.
            player.volume = volume;
            other.volume = other.isPlaying ? volume * Mathf.Clamp01((clip.length - other.time) / Overlap) : 0f;
        }
    }
}
