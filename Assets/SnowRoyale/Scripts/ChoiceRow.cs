using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>A setting with a few buttons next to each other. The chosen one is orange.</summary>
    public sealed class ChoiceRow : MonoBehaviour
    {
        [SerializeField] Setting setting;
        [SerializeField] Button[] options;
        [Tooltip("What each button stands for, see GameSettings.")]
        [SerializeField] float[] values;
        [SerializeField] Color chosen = new Color(1f, 0.6f, 0.15f);
        [SerializeField] Color other = new Color(0.13f, 0.27f, 0.5f);

        void Awake()
        {
            for (int i = 0; i < options.Length; i++)
            {
                float value = values[i];
                options[i].onClick.AddListener(() => GameSettings.Set(setting, value));
            }
        }

        void OnEnable()
        {
            GameSettings.Changed += Show;
            Show(setting);
        }

        void OnDisable() => GameSettings.Changed -= Show;

        void Show(Setting changed)
        {
            if (changed != setting) return;
            float now = GameSettings.Get(setting);
            for (int i = 0; i < options.Length; i++) options[i].image.color = Mathf.Approximately(values[i], now) ? chosen : other;
        }
    }
}
