using UnityEngine;

namespace Vesper.UI
{
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("UI/Vesper/Flask")]
    public sealed class VesperFlask : MonoBehaviour
    {
        [Range(0f, 1f), SerializeField] private float fill = 1f;
        [SerializeField, Min(0f)] private float drainSeconds = .48f;
        [SerializeField, Min(0f)] private float refillSeconds = .95f;
        [SerializeField, Range(0f, 2f)] private float rippleStrength = 1f;
        [SerializeField] private bool hideWhenEmpty;
        [SerializeField, Min(0f)] private float fadeSeconds = .18f;
        [SerializeField] private bool useUnscaledTime = true;
        [Header("Artwork")]
        [SerializeField] private FlaskLiquidGraphic liquid;
        [SerializeField] private FlaskLiquidGraphic surface;
        [SerializeField] private CanvasGroup visuals;
        [SerializeField, Range(0f, 1f)] private float chamberBottom;
        [SerializeField, Range(0f, 1f)] private float chamberTop = 1f;

        private readonly FlaskFillMotion motion = new FlaskFillMotion();
        private bool initialized;
        public float Fill => fill;
        public float DisplayedFill => initialized ? motion.Displayed : fill;

        public void SetCharges(int current, int maximum) =>
            SetFill(maximum > 0 ? (float)current / maximum : 0f);

        public void SetFill(float value)
        {
            fill = Sanitize(value);
            if (!initialized || !isActiveAndEnabled || !Application.IsPlaying(gameObject))
            {
                SetFillImmediate(fill);
                return;
            }
            motion.Retarget(fill, drainSeconds, refillSeconds);
            Draw();
        }

        public void SetFillImmediate(float value)
        {
            fill = Sanitize(value);
            motion.Snap(fill);
            initialized = true;
            Draw();
            if (visuals != null) visuals.alpha = DesiredOpacity;
        }

        private static float Sanitize(float value) => float.IsNaN(value) ? 0f : Mathf.Clamp01(value);
        private float DesiredOpacity => hideWhenEmpty && fill <= 0f && motion.Displayed <= 0f ? 0f : 1f;
        private void OnEnable() => SetFillImmediate(fill);
        private void OnDidApplyAnimationProperties() => SetFillImmediate(fill);

        private void Update()
        {
            if (!Application.IsPlaying(gameObject))
            {
                SetFillImmediate(fill);
                return;
            }
            if (fill != motion.Target) SetFill(fill);
            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (motion.IsMoving) motion.Advance(dt);
            Draw();
            if (visuals != null && visuals.alpha != DesiredOpacity)
                visuals.alpha = fadeSeconds <= 0f ? DesiredOpacity :
                    Mathf.MoveTowards(visuals.alpha, DesiredOpacity, dt / fadeSeconds);
        }

        private void Draw()
        {
            float wave = motion.Ripple * rippleStrength;
            if (liquid != null) liquid.SetState(motion.Displayed, wave, chamberBottom, chamberTop);
            if (surface != null) surface.SetState(motion.Displayed, wave, chamberBottom, chamberTop);
        }
    }
}
