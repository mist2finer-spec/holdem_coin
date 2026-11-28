using UnityEngine;

namespace HaeeonSchool
{
    /// <summary>Used only by the standalone campus preview scene.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class SchoolTourCamera : MonoBehaviour
    {
        [Min(0)] public float metresPerSecond = 2.5f;
        public float startX = 3.2f;
        public float finishX = 56.8f;
        private float elapsed;
        private Camera tourCamera;

        private void Awake() => tourCamera = GetComponent<Camera>();

        private void Update()
        {
            elapsed += Time.deltaTime;
            float x = Mathf.Min(finishX, startX + Mathf.Max(0f, elapsed - 1.0f) * metresPerSecond);
            float gym = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 43f, x));
            PlaceCamera(tourCamera, x, gym);
        }

        public static void PlaceCamera(Camera camera, float x, float gym)
        {
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Lerp(5.1f, 5.75f, gym);
            var focus = new Vector3(x, Mathf.Lerp(1.28f, 1.75f, gym), 1.45f);
            camera.transform.SetPositionAndRotation(focus + new Vector3(0f, 4.8f, -18f),
                Quaternion.LookRotation(new Vector3(0f, -4.8f, 18f), Vector3.up));
        }
    }
}
