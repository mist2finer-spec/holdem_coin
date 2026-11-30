using UnityEngine;
using UnityEngine.UI;

namespace Asterwind.UI
{
    public sealed class AsterMinimap : MonoBehaviour
    {
        [SerializeField] private Image map;
        [SerializeField] private RectTransform player;
        [SerializeField] private RectTransform waypoint;

        public void SetMap(Sprite sprite) => map.sprite = sprite;

        // Bottom-left of the map texture is (0,0). Heading increases clockwise from north.
        public void SetPlayer(Vector2 uv, float headingDegrees)
        {
            Position(player, uv);
            player.localRotation = Quaternion.Euler(0f, 0f, -headingDegrees);
        }

        public void SetWaypoint(Vector2 uv, bool visible = true)
        {
            waypoint.gameObject.SetActive(visible);
            Position(waypoint, uv);
        }

        private static void Position(RectTransform marker, Vector2 point)
        {
            point = new Vector2(Mathf.Clamp01(point.x), Mathf.Clamp01(point.y));
            marker.anchorMin = marker.anchorMax = point;
            marker.anchoredPosition = Vector2.zero;
        }
    }
}
