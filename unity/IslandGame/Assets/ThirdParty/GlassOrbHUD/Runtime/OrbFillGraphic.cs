using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace GlassOrbUI
{
    [AddComponentMenu("UI/Glass Orb Fill Graphic")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OrbFillGraphic : MaskableGraphic
    {
        public enum Part { Liquid, Surface }

        // Artwork calibration for the shared 1024 x 1024 sprite canvas.
        private const float Radius = 476f / 1024f;
        private const float BandHeight = 0.046f;
        private const float SurfaceUV = 0.74f;
        private const int Segments = 96;

        [SerializeField] private Sprite artwork;
        [SerializeField] private Part part;
        private float level = 1f;
        private float ripple;

        public override Texture mainTexture =>
            artwork != null ? artwork.texture : base.mainTexture;

        internal void SetSurfaceState(float value, float waveOffset)
        {
            if (level == value && ripple == waveOffset) return;
            level = value;
            ripple = waveOffset;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (artwork == null || level <= 0f || (part == Part.Surface && level >= 1f))
                return;

            Rect rect = GetPixelAdjustedRect();
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 0f) return;
            Vector2 origin = rect.center - Vector2.one * (size * 0.5f);
            Vector4 uv = DataUtility.GetOuterUV(artwork);
            float height = level * 2f - 1f;
            float horizon = 0.5f + Radius * height;
            float chord = Mathf.Sqrt(Mathf.Max(0f, 1f - height * height));
            float halfWidth = Radius * chord;
            bool isSurface = part == Part.Surface;
            Color tint = color;
            if (isSurface)
                tint.a *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(level, 1f - level) / 0.022f));
            Color32 vertexColor = tint;
            int segments = level >= 1f ? 1 : Segments;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float x = isSurface ? 0.5f + (t * 2f - 1f) * halfWidth : t;
                float s = halfWidth > 0f ? Mathf.Clamp((x - 0.5f) / halfWidth, -1f, 1f) : 0f;
                float wave = -0.0024f + 0.00145f * Mathf.Sin(5.7f * s + 0.28f)
                                      + 0.0007f * Mathf.Sin(14f * s - 0.5f);
                // The odd wave profile raises one side and lowers the other without shifting the mean height.
                float slosh = ripple * (0.78f * Mathf.Sin(Mathf.PI * s) + 0.22f * Mathf.Sin(2f * Mathf.PI * s));
                float top = horizon + chord * chord * (1f - s * s) * (wave + slosh);
                float bottom = 0f;
                float uvBottom = 0f;
                float uvTop = level >= 1f ? 1f : top;
                if (level >= 1f) top = 1f;

                if (isSurface)
                {
                    // Pin the meniscus ends to the inside of the vessel.
                    float band = BandHeight * chord * Mathf.Min(1f, 3f * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s)));
                    float localX = x - 0.5f;
                    float circleY = Mathf.Sqrt(Mathf.Max(0f, Radius * Radius - localX * localX));
                    float low = Mathf.Clamp(top - SurfaceUV * band, 0.5f - circleY, 0.5f + circleY);
                    float high = Mathf.Clamp(top + (1f - SurfaceUV) * band, 0.5f - circleY, 0.5f + circleY);
                    float divisor = Mathf.Max(band, 0.000001f);
                    uvBottom = Mathf.Clamp01(SurfaceUV + (low - top) / divisor);
                    uvTop = Mathf.Clamp01(SurfaceUV + (high - top) / divisor);
                    bottom = low;
                    top = high;
                }

                float u = Mathf.Lerp(uv.x, uv.z, t);
                AddVertex(mesh, origin, size, x, bottom, u, Mathf.Lerp(uv.y, uv.w, uvBottom), vertexColor);
                AddVertex(mesh, origin, size, x, top, u, Mathf.Lerp(uv.y, uv.w, uvTop), vertexColor);
                if (i == 0) continue;
                int first = (i - 1) * 2;
                mesh.AddTriangle(first, first + 1, first + 3);
                mesh.AddTriangle(first + 3, first + 2, first);
            }
        }

        private static void AddVertex(VertexHelper mesh, Vector2 origin, float size,
            float x, float y, float u, float v, Color32 tint)
        {
            Vector2 position = origin + new Vector2(x, y) * size;
            mesh.AddVert(position, tint, new Vector2(u, v));
        }
    }
}
