using UnityEngine;

namespace Asterwind.UI
{
    [ExecuteAlways]
    public sealed class AsterSafeArea : MonoBehaviour
    {
        private Rect lastArea;
        private Vector2 lastSize;
        private RectTransform parentRect;
        private Canvas canvas;

        private void OnEnable() { lastSize = Vector2.zero; CacheParent(); }
        private void OnTransformParentChanged() { lastSize = Vector2.zero; CacheParent(); }

        private void CacheParent()
        {
            parentRect = transform.parent as RectTransform;
            canvas = GetComponentInParent<Canvas>();
        }

        private void LateUpdate()
        {
            if (parentRect == null || canvas == null) return;
            Rect bounds = parentRect.rect;
            Rect safe = Screen.safeArea;
            if (bounds.width <= 0f || bounds.height <= 0f || safe.width <= 0f || safe.height <= 0f) return;
            if (safe == lastArea && bounds.size == lastSize) return;
            Canvas root = canvas.rootCanvas;
            Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, safe.min, camera, out Vector2 lower) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, safe.max, camera, out Vector2 upper)) return;
            RectTransform view = (RectTransform)transform;
            view.anchorMin = Rect.PointToNormalized(bounds, lower);
            view.anchorMax = Rect.PointToNormalized(bounds, upper);
            view.offsetMin = view.offsetMax = Vector2.zero;
            lastArea = safe; lastSize = bounds.size;
        }
    }
}
