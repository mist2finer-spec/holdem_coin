using UnityEngine;

namespace GlassOrbUI
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("UI/Glass Orb HUD")]
    public sealed class GlassOrbHUD : MonoBehaviour
    {
        [Tooltip("Target fill. In Play Mode the visible surface animates toward this value.")]
        [SerializeField, Range(0f, 1f)] private float fill = 1f;
        [SerializeField] private OrbFillGraphic liquid;
        [SerializeField] private OrbFillGraphic surface;

        [Header("Fill animation")]
        [Tooltip("Seconds for a full-to-empty change. Smaller changes take less time.")]
        [SerializeField, Min(0f)] private float drainSeconds = 0.32f;
        [Tooltip("Seconds for an empty-to-full change. Smaller changes take less time.")]
        [SerializeField, Min(0f)] private float refillSeconds = 0.72f;
        [Tooltip("Strength of the settling wave. Zero keeps the animated waterline steady.")]
        [SerializeField, Range(0f, 2f)] private float rippleStrength = 1f;
        [SerializeField] private bool useUnscaledTime = true;

        private readonly OrbFillMotion motion = new OrbFillMotion();
        private bool initialized;

        // NormalizedValue is the game target. DisplayedValue is the currently visible liquid height.
        public float NormalizedValue => fill;
        public float DisplayedValue => initialized ? motion.Displayed : fill;

        public void SetValue(float current, float maximum) =>
            SetNormalized(maximum > 0f ? current / maximum : 0f);

        public void SetNormalized(float value)
        {
            fill = Sanitize(value);
            if (!initialized || !isActiveAndEnabled || !Application.IsPlaying(gameObject))
            {
                SetNormalizedImmediate(fill);
                return;
            }
            motion.Retarget(fill, drainSeconds, refillSeconds);
            Draw();
        }

        // Use for first-time binding, save-game loads, respawns or a pooled HUD's new owner.
        public void SetValueImmediate(float current, float maximum) =>
            SetNormalizedImmediate(maximum > 0f ? current / maximum : 0f);

        public void SetNormalizedImmediate(float value)
        {
            fill = Sanitize(value);
            initialized = true;
            motion.Snap(fill);
            Draw();
        }

        private static float Sanitize(float value) =>
            float.IsNaN(value) ? 0f : Mathf.Clamp01(value);

        private void OnEnable() => SetNormalizedImmediate(fill);

        // An Animator already supplies interpolated samples when it drives the Fill field.
        private void OnDidApplyAnimationProperties() => SetNormalizedImmediate(fill);

        private void Update()
        {
            // Inspector edits enter the same transition as gameplay calls during Play Mode.
            if (fill != motion.Target) SetNormalized(fill);
            if (!motion.IsMoving) return;
            motion.Advance(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
            Draw();
        }

        private void Draw()
        {
            float wave = motion.Ripple * rippleStrength;
            if (liquid != null) liquid.SetSurfaceState(motion.Displayed, wave);
            if (surface != null) surface.SetSurfaceState(motion.Displayed, wave);
        }
    }
}
