using UnityEngine;

namespace Vesper.UI
{
    // One transition owns the displayed height. A new target starts at the visible waterline.
    internal sealed class FlaskFillMotion
    {
        internal float Target { get; private set; }
        internal float Displayed { get; private set; }
        internal float Ripple { get; private set; }
        internal bool IsMoving => Displayed != Target || Ripple != 0f || rippleSpeed != 0f;

        private float start;
        private float elapsed;
        private float duration;
        private float rippleSpeed;

        internal void Snap(float value)
        {
            Target = Displayed = start = value;
            elapsed = duration = Ripple = rippleSpeed = 0f;
        }

        internal void Retarget(float value, float drainSeconds, float refillSeconds)
        {
            if (value == Target) return;

            float change = value - Target;
            float distance = Mathf.Abs(value - Displayed);
            float fullTravel = value < Displayed ? drainSeconds : refillSeconds;
            if (fullTravel <= 0f)
            {
                Snap(value);
                return;
            }

            Target = value;
            start = Displayed;
            elapsed = 0f;
            duration = fullTravel * Mathf.Lerp(0.30f, 1f, Mathf.Sqrt(distance));
            // An impact changes velocity, so the surface stays continuous on an interrupted refill.
            rippleSpeed = Mathf.Clamp(rippleSpeed - change * 1.3f, -1.25f, 1.25f);
        }

        internal void Advance(float seconds)
        {
            if (seconds <= 0f || !IsMoving) return;
            if (Displayed != Target)
            {
                elapsed += seconds;
                float t = Mathf.Clamp01(elapsed / duration);
                if (t >= 1f)
                {
                    Displayed = Target;
                }
                else
                {
                    float remaining = 1f - t;
                    float ease = Target < start
                        ? 1f - remaining * remaining * remaining
                        : Mathf.Lerp(t, t * t * (3f - 2f * t), 0.65f);
                    Displayed = Mathf.Lerp(start, Target, ease);
                }
            }

            if (Displayed == Target && (Target == 0f || Target == 1f))
            {
                Ripple = rippleSpeed = 0f;
                return;
            }

            // Closed-form damped motion gives the same settling time at different frame rates.
            const float decayRate = 6.5f;
            const float frequency = 13f;
            float previous = Ripple;
            float coefficient = (rippleSpeed + decayRate * previous) / frequency;
            float decay = Mathf.Exp(-decayRate * seconds);
            float angle = frequency * seconds;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            Ripple = decay * (previous * cos + coefficient * sin);
            rippleSpeed = decay * (rippleSpeed * cos - (decayRate * coefficient + frequency * previous) * sin);
            if (Mathf.Abs(Ripple) < 0.00004f && Mathf.Abs(rippleSpeed) < 0.0006f)
                Ripple = rippleSpeed = 0f;
        }
    }
}
