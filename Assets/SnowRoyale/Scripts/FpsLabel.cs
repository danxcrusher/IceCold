using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>Shows how many pictures a second the game draws, for players who switched it on.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class FpsLabel : MonoBehaviour
    {
        Text label;
        float time;
        int frames;

        void Awake()
        {
            label = GetComponent<Text>();
            GameSettings.Changed += OnSetting;
            OnSetting(Setting.ShowSpeed);
        }

        void OnDestroy() => GameSettings.Changed -= OnSetting;

        void OnSetting(Setting setting) { if (setting == Setting.ShowSpeed) label.enabled = GameSettings.IsOn(setting); }

        void Update()
        {
            if (!label.enabled) return;
            time += Time.unscaledDeltaTime;
            frames++;
            if (time < 0.5f) return;
            label.text = $"{frames / time:0} fps";
            time = 0f;
            frames = 0;
        }
    }
}
