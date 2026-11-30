using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Vesper.UI
{
    [AddComponentMenu("UI/Vesper/Flask Liquid Graphic")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FlaskLiquidGraphic : MaskableGraphic
    {
        [SerializeField] private Sprite artwork;
        [SerializeField] private bool surface;
        private float level = 1f;
        private float ripple;
        private float low;
        private float high = 1f;
        private const int Columns = 48;
        private static readonly float[] Offsets = { -.018f, -.008f, -.0015f, .0005f, .004f };
        private static readonly float[] Opacity = { 0f, .28f, .83f, .92f, 0f };

        public override Texture mainTexture => artwork != null ? artwork.texture : base.mainTexture;

        internal void SetState(float value, float wave, float bottom, float top)
        {
            if (level == value && wave == ripple && bottom == low && top == high) return;
            level = value;
            ripple = wave;
            low = bottom;
            high = top;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (artwork == null || level <= 0f || (surface && level >= 1f)) return;

            Rect rect = GetPixelAdjustedRect();
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 0f) return;
            // Match the square full-rect sprites on the Image layers, including non-central pivots.
            Vector2 pivot = rectTransform.pivot;
            Vector2 origin = rect.min + Vector2.Scale(rect.size - Vector2.one * size, pivot);
            Vector4 uv = DataUtility.GetOuterUV(artwork);
            int segments = level >= 1f ? 1 : Columns;
            int rows = surface ? Offsets.Length : 2;
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(level, 1f - level) / .05f));
            for (int i = 0; i <= segments; ++i)
            {
                float x = (float)i / segments;
                float sway = ripple * (.68f * Mathf.Sin(8.4f * x - 3.3f) + .32f * Mathf.Sin(15.6f * x + .5f));
                float resting = .0021f * Mathf.Cos(10f * x + .8f);
                float water = Mathf.Lerp(low, high, level) + edge * (resting + sway);
                for (int row = 0; row < rows; ++row)
                {
                    float y = surface ? Mathf.Clamp01(water + Offsets[row])
                        : (row == 0 ? 0f : (level >= 1f ? 1f : Mathf.Clamp01(water)));
                    Color tint = color;
                    if (surface) tint.a *= edge * Opacity[row];
                    mesh.AddVert(origin + new Vector2(x, y) * size, (Color32)tint,
                        new Vector2(Mathf.Lerp(uv.x, uv.z, x), Mathf.Lerp(uv.y, uv.w, y)));
                    if (i == 0 || row == 0) continue;
                    int left = (i - 1) * rows + row - 1;
                    mesh.AddTriangle(left, left + 1, left + rows + 1);
                    mesh.AddTriangle(left + rows + 1, left + rows, left);
                }
            }
        }
    }
}
