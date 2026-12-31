using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>A setting that can have any amount, shown in percent.</summary>
    public sealed class SliderRow : MonoBehaviour
    {
        [SerializeField] Setting setting;
        [SerializeField] Slider slider;
        [SerializeField] Text number;

        void Awake() => slider.onValueChanged.AddListener(value =>
        {
            GameSettings.Set(setting, Mathf.Round(value * 20f) / 20f);
            Show();
        });

        void OnEnable()
        {
            GameSettings.Changed += OnSetting;
            OnSetting(setting);
        }

        void OnDisable() => GameSettings.Changed -= OnSetting;

        void OnSetting(Setting changed)
        {
            if (changed != setting) return;
            slider.SetValueWithoutNotify(GameSettings.Get(setting));
            Show();
        }

        void Show() => number.text = $"{Mathf.RoundToInt(GameSettings.Get(setting) * 100f)}%";
    }
}
