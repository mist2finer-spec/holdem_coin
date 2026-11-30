using GlassOrbUI;
using UnityEngine;

namespace Vesper.UI.Samples
{
    public sealed class VesperResourceDemo : MonoBehaviour
    {
        [SerializeField] private GlassOrbHUD health;
        [SerializeField] private GlassOrbHUD mana;
        private static readonly float[] Times = { 0.65f, 1.55f, 1.89f, 2.85f };
        private static readonly float[] Health = { 0.28f, 0.85f, 0.48f, 0.76f };
        private static readonly float[] Mana = { 0.37f, 0.66f, 0.44f, 0.58f };
        private int eventIndex;
        private float clock;

        private void OnEnable() => ResetMeters();
        private void ResetMeters()
        {
            clock = 0f;
            eventIndex = 0;
            health.SetNormalizedImmediate(0.76f);
            mana.SetNormalizedImmediate(0.58f);
        }

        private void Update()
        {
            clock += Time.unscaledDeltaTime;
            if (clock >= 4.5f) ResetMeters();
            while (eventIndex < Times.Length && clock >= Times[eventIndex])
            {
                health.SetNormalized(Health[eventIndex]);
                mana.SetNormalized(Mana[eventIndex]);
                eventIndex++;
            }
        }
    }
}
