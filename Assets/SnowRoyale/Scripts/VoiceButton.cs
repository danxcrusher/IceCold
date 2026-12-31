using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>Switches the microphone on and off and shows which it is. Only there when talking is possible.</summary>
    public sealed class VoiceButton : MonoBehaviour
    {
        [SerializeField] VoiceChat voice;
        [SerializeField] Button button;
        [SerializeField] Image plate;
        [Tooltip("The line through the microphone while it is off.")]
        [SerializeField] GameObject slash;
        [Tooltip("Only on the big button in the lobby.")]
        [SerializeField] Text words;
        [SerializeField] Color off = new(0.16f, 0.2f, 0.3f, 0.85f), on = new(0.16f, 0.62f, 0.36f, 0.95f), talking = new(0.35f, 0.9f, 0.45f, 1f);

        void Awake() => button.onClick.AddListener(voice.Toggle);

        void Update()
        {
            bool there = voice.IsPossible;
            if (button.gameObject.activeSelf != there) button.gameObject.SetActive(there);
            if (!there) return;
            Mic state = voice.State;
            bool open = state == Mic.On && voice.MayTalk;
            Color colour = !open ? off : voice.IsTalking ? talking : on;
            if (plate.color != colour) plate.color = colour;
            if (slash.activeSelf == open) slash.SetActive(!open);
            if (words == null) return;
            string text = state switch
            {
                Mic.On => "VOICE IS ON",
                Mic.Asking => "ALLOW THE MICROPHONE",
                Mic.Refused => "NO MICROPHONE",
                _ => "VOICE IS OFF",
            };
            if (words.text != text) words.text = text;
        }
    }
}
