using UnityEngine;

namespace Vesper.UI.Samples
{
    // Demo only. Individual flask prefabs are driven exclusively by your game.
    public sealed class FlaskGalleryDemo : MonoBehaviour
    {
        [SerializeField] private VesperFlask[] prefabs;
        [SerializeField] private RectTransform[] slots;
        private VesperFlask[] flasks;
        private static readonly float[] Times = { .60f, 1.85f, 3.10f, 4.75f };
        private static readonly float[] Levels = { .50f, 0f, .70f, 1f };
        private const float Cycle = 6.5f;
        private float elapsed;
        private int next;

        private void OnEnable()
        {
            elapsed = 0f;
            next = 0;
            if (flasks == null)
            {
                int count = Mathf.Min(prefabs == null ? 0 : prefabs.Length, slots == null ? 0 : slots.Length);
                flasks = new VesperFlask[count];
                for (int i = 0; i < count; ++i)
                {
                    if (prefabs[i] == null || slots[i] == null) continue;
                    flasks[i] = Instantiate(prefabs[i], slots[i], false);
                    RectTransform rect = (RectTransform)flasks[i].transform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
            }
            foreach (VesperFlask flask in flasks)
                if (flask != null) flask.SetFillImmediate(1f);
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= Cycle)
            {
                elapsed %= Cycle;
                next = 0;
                foreach (VesperFlask flask in flasks)
                    if (flask != null) flask.SetFillImmediate(1f);
            }
            while (next < Times.Length && elapsed >= Times[next])
            {
                foreach (VesperFlask flask in flasks)
                    if (flask != null) flask.SetFill(Levels[next]);
                ++next;
            }
        }
    }
}
