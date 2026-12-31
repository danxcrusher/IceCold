using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// Puts the sticks, the buttons and the small map where the player wants them, in the size they want. In editing mode
    /// every piece can be dragged, and the one that was touched last gets its own size. For left-handed players the
    /// controls are mirrored.
    /// </summary>
    public sealed class TouchLayout : MonoBehaviour
    {
        /// <summary>The smallest and the biggest size of a piece, and the clearest everything can get.</summary>
        public const float Small = 0.5f, Big = 1.8f, Clear = 0.1f;

        [Serializable]
        public struct Piece
        {
            [Tooltip("The place and size are remembered under this name.")]
            public string name;
            [Tooltip("What the player reads.")]
            public string title;
            [Tooltip("What moves: a round button, or the ring of a stick.")]
            public RectTransform rect;
            [Tooltip("Only for sticks: the half of the screen that belongs to it.")]
            public VirtualStick stick;
            [Tooltip("Looks like the piece while everything is arranged. For pieces that are not always on the screen.")]
            public RectTransform copy;
            [Tooltip("Stays on its side for left-handed players.")]
            public bool stays;
        }

        [SerializeField] Piece[] pieces;
        [SerializeField] GameObject touchRoot;
        [Tooltip("Everything that becomes see-through together.")]
        [SerializeField] CanvasGroup[] looks;
        [Tooltip("Lifts the sticks and buttons above every page while they are edited.")]
        [SerializeField] Canvas layer;
        [Tooltip("The sliders and the Done button. No piece can cover them.")]
        [SerializeField] Canvas tools;
        [SerializeField] GameObject editor;
        [SerializeField] Button doneButton;
        [SerializeField] Button resetButton;
        [SerializeField] Slider sizeSlider;
        [SerializeField] Text sizeName, sizeNumber;

        static readonly Color Idle = new(1f, 0.6f, 0.15f, 0.18f), Chosen = new(1f, 0.6f, 0.15f, 0.5f);

        // Where everything is without changes, for right-handed players. The anchor is the corner it belongs to: 0 left, 1 right.
        Vector2[] normal;
        float[] side;
        DragSpot[] handles;
        int chosen;
        Action done;
        bool wasShown;

        public bool IsEditing => done != null;

        void Awake()
        {
            normal = Array.ConvertAll(pieces, p => p.rect.anchoredPosition);
            side = Array.ConvertAll(pieces, p => p.rect.anchorMin.x);
            GameSettings.Changed += OnSetting;
            doneButton.onClick.AddListener(Finish);
            resetButton.onClick.AddListener(() =>
            {
                foreach (Piece piece in pieces) GameSettings.ForgetSpot(piece.name);
                GameSettings.Set(Setting.Solid, 1f);
                Place();
                Choose(chosen);
            });
            sizeSlider.minValue = Small;
            sizeSlider.maxValue = Big;
            sizeSlider.onValueChanged.AddListener(Resize);
            editor.SetActive(false);
            Place();
        }

        void OnDestroy() => GameSettings.Changed -= OnSetting;

        void OnSetting(Setting setting)
        {
            if (setting is Setting.Solid or Setting.LeftHanded) Place();
        }

        void Place()
        {
            foreach (CanvasGroup look in looks) look.alpha = GameSettings.Get(Setting.Solid);
            for (int i = 0; i < pieces.Length; i++)
            {
                Piece piece = pieces[i];
                bool mirror = IsMirrored(piece);
                Vector2 spot = GameSettings.Spot(piece.name, normal[i]);
                if (mirror) spot.x = -spot.x;
                float corner = mirror ? 1f - side[i] : side[i], size = GameSettings.Size(piece.name);
                Put(piece.rect, corner, spot, size);
                if (piece.copy != null) Put(piece.copy, corner, spot, size);
                if (piece.stick != null)
                {
                    var area = (RectTransform)piece.stick.transform;
                    area.anchorMin = new Vector2(corner > 0.5f ? 0.5f : 0f, area.anchorMin.y);
                    area.anchorMax = new Vector2(corner > 0.5f ? 1f : 0.5f, area.anchorMax.y);
                    piece.stick.Home = spot;
                }
                else if (piece.rect.TryGetComponent(out HoldButton button)) button.Size = size;
            }
        }

        static void Put(RectTransform rect, float corner, Vector2 spot, float size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(corner, rect.anchorMin.y);
            rect.anchoredPosition = spot;
            rect.localScale = Vector3.one * size;
        }

        static bool IsMirrored(Piece piece) => !piece.stays && GameSettings.IsOn(Setting.LeftHanded);

        static RectTransform Moved(Piece piece) => piece.copy != null ? piece.copy : piece.rect;

        /// <summary>Lets the player drag everything around.</summary>
        /// <param name="whenDone">What happens after they press Done.</param>
        public void Edit(Action whenDone)
        {
            done = whenDone;
            wasShown = touchRoot.activeSelf;
            touchRoot.SetActive(true);
            editor.SetActive(true);
            layer.overrideSorting = true;
            layer.sortingOrder = 50;
            tools.overrideSorting = true;
            tools.sortingOrder = 60;
            SetSticks(false);
            handles = new DragSpot[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                int number = i;
                // A clear sheet over each piece catches the finger, so nothing is pressed by accident.
                var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image), typeof(DragSpot));
                var rect = (RectTransform)handle.transform;
                rect.SetParent(Moved(pieces[i]), false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                handles[i] = handle.GetComponent<DragSpot>();
                // The shooting stick comes up under the thumb, so it has a size but no place.
                bool fixedPlace = pieces[i].stick != null && pieces[i].stick.AppearsOnTouch;
                handles[i].Begin(Moved(pieces[i]), !fixedPlace, () => Choose(number), () => Keep(pieces[number]));
            }
            Choose(0);
        }

        void Choose(int number)
        {
            chosen = number;
            if (handles != null)
                for (int i = 0; i < handles.Length; i++) handles[i].GetComponent<Image>().color = i == number ? Chosen : Idle;
            float size = GameSettings.Size(pieces[number].name);
            sizeSlider.SetValueWithoutNotify(size);
            sizeName.text = pieces[number].title;
            sizeNumber.text = $"{Mathf.RoundToInt(size * 100f)}%";
        }

        void Resize(float size)
        {
            if (!IsEditing) return;
            GameSettings.SetSize(pieces[chosen].name, Mathf.Round(size * 20f) / 20f);
            Place();
            // Something that grew at the edge must not stick out.
            if (handles[chosen].StayInside()) Keep(pieces[chosen]);
            Choose(chosen);
        }

        void Keep(Piece piece)
        {
            Vector2 spot = Moved(piece).anchoredPosition;
            if (IsMirrored(piece)) spot.x = -spot.x;
            GameSettings.SetSpot(piece.name, spot);
            Place();
        }

        /// <summary>
        /// Each stick owns half of the screen. While editing, that would cover the Done button. And the stick that is
        /// normally invisible has to be seen.
        /// </summary>
        void SetSticks(bool playing)
        {
            foreach (Piece piece in pieces)
            {
                if (piece.stick == null) continue;
                piece.stick.GetComponent<Graphic>().raycastTarget = playing;
                piece.stick.AlwaysShown = !playing;
            }
        }

        void Finish()
        {
            SetSticks(true);
            foreach (DragSpot handle in handles) Destroy(handle.gameObject);
            handles = null;
            layer.overrideSorting = false;
            editor.SetActive(false);
            touchRoot.SetActive(wasShown);
            PlayerPrefs.Save();
            Action next = done;
            done = null;
            next?.Invoke();
        }
    }
}
