using UnityEngine;
using UnityEngine.EventSystems;

namespace Asterwind.UI
{
    public sealed class AsterJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform thumb;
        [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.09f;
        private int? pointer;
        public Vector2 Value { get; private set; }

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue || data.button != PointerEventData.InputButton.Left) return;
            pointer = data.pointerId;
            OnDrag(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId) return;
            RectTransform pad = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                pad, data.position, data.pressEventCamera, out Vector2 local)) return;
            float radius = Mathf.Min(pad.rect.width, pad.rect.height) * 0.31f;
            if (radius <= 0f) return;
            Vector2 delta = Vector2.ClampMagnitude((local - pad.rect.center) / radius, 1f);
            thumb.anchoredPosition = delta * radius;
            float magnitude = delta.magnitude;
            Value = magnitude <= deadZone ? Vector2.zero :
                delta.normalized * Mathf.InverseLerp(deadZone, 1f, magnitude);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (pointer == data.pointerId) Center();
        }

        private void OnApplicationFocus(bool focused) { if (!focused) Center(); }
        private void OnDisable() => Center();

        private void Center()
        {
            pointer = null;
            Value = Vector2.zero;
            if (thumb != null) thumb.anchoredPosition = Vector2.zero;
        }
    }
}
