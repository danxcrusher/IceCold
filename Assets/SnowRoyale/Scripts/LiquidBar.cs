using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// A bar on the screen that looks like liquid in a glass tube. The amount glides to its new place, a hit makes waves,
    /// and what was lost stays bright for a moment.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class LiquidBar : MonoBehaviour
    {
        /// <summary>Seconds before the bright lost part follows, and how fast it does (whole bars in a second).</summary>
        const float Wait = 0.35f, Follow = 0.7f;

        static readonly int Fill = Shader.PropertyToID("_Fill"), Late = Shader.PropertyToID("_Late"),
            Slosh = Shader.PropertyToID("_Slosh"), Size = Shader.PropertyToID("_Size"), Liquid = Shader.PropertyToID("_Liquid");

        [SerializeField] Color full = new(0.2f, 0.84f, 0.5f), half = new(1f, 0.68f, 0.2f), empty = new(1f, 0.26f, 0.26f);

        Material paint;
        float wanted = -1f, shown, late, slosh, stay;

        void Awake()
        {
            var image = GetComponent<Image>();
            // A copy of its own, so that the health and the vest can show different amounts.
            paint = image.material = new Material(image.material);
            Rect room = ((RectTransform)transform).rect;
            paint.SetVector(Size, new Vector4(room.width, room.height));
        }

        void OnDestroy() => Destroy(paint);

        /// <summary>It starts with the right amount when it appears again.</summary>
        void OnDisable() => wanted = -1f;

        /// <param name="amount">From 0, empty, to 1, full.</param>
        public void Show(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (paint == null) return;
            float time = Time.deltaTime;
            if (wanted < 0f)
            {
                shown = late = amount;
                slosh = 0f;
            }
            else if (Mathf.Abs(amount - wanted) > 0.001f)
            {
                slosh = Mathf.Min(1f, slosh + 0.35f + Mathf.Abs(amount - wanted) * 2f);
                if (amount < wanted) stay = Wait;
            }
            else if (shown == amount && late == amount && slosh == 0f) return;
            wanted = amount;

            shown = Mathf.Lerp(amount, shown, Mathf.Exp(-11f * time));
            if (Mathf.Abs(shown - amount) < 0.001f) shown = amount;
            slosh = Mathf.MoveTowards(slosh, 0f, time * 0.9f);
            stay -= time;
            if (late < shown) late = shown;
            else if (stay <= 0f) late = Mathf.MoveTowards(late, shown, time * Follow);

            paint.SetFloat(Fill, shown);
            paint.SetFloat(Late, late);
            paint.SetFloat(Slosh, slosh);
            paint.SetColor(Liquid, shown > 0.5f ? Color.Lerp(half, full, (shown - 0.5f) * 4f) : Color.Lerp(empty, half, (shown - 0.2f) * 3.3f));
        }
    }
}
