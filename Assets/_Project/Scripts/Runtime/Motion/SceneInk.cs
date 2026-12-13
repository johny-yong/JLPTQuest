using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SceneInk : MaskableGraphic
    {
        const int Columns = 192;
        const int Rows = 6;
        Texture2D painting;
        float coverage;
        bool horizontal, forward;
        public override Texture mainTexture => painting != null ? painting : Texture2D.whiteTexture;

        protected override void Awake()
        {
            base.Awake();
            painting = Resources.Load<Texture2D>("MoonGate");
        }

        public void Paint(float amount, Vector2 direction)
        {
            coverage = Mathf.Clamp01(amount);
            horizontal = Mathf.Abs(direction.x) > Mathf.Abs(direction.y);
            forward = (horizontal ? direction.x : direction.y) >= 0f;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (coverage <= 0 || r.width <= 0 || r.height <= 0) return;
            // Crop to fill without stretching the moon. Keep the roof visible on wider displays.
            float ratio = r.width * mainTexture.height / (r.height * mainTexture.width);
            Vector2 span = new Vector2(Mathf.Min(1, ratio), Mathf.Min(1, 1 / ratio));
            Vector2 origin = Vector2.Scale(Vector2.one - span, new Vector2(.48f, .60f));
            Color32 paper = painting != null ? new Color32(218, 224, 240, 255) : new Color32(19, 20, 34, 255);
            for (int i = 0; i <= Columns; ++i)
            {
                float u = (float)i / Columns;
                float bristle = Mathf.PerlinNoise(109 * u, 2.41f) - .5f;
                float curve = .19f * (u - .5f) + .052f * Mathf.Sin(6.28f * u + 2f)
                    + .055f * (Mathf.PerlinNoise(12 * u, 3.7f) - .5f) + .056f * bristle;
                float edge = Mathf.Lerp(-.24f, 1.24f, coverage) + (forward ? curve : -curve);
                int start = vh.currentVertCount;
                void Row(float depth, Color32 tint)
                {
                    float v = Mathf.Clamp01(forward ? depth : 1 - depth);
                    var p = horizontal ? new Vector2(v, u) : new Vector2(u, v);
                    vh.AddVert(Rect.NormalizedToPoint(r, p), tint, origin + Vector2.Scale(span, p));
                }
                Row(0, paper);
                Row(edge - .074f, paper);
                Row(edge - .028f, new Color32(109, 120, 154, 255));
                Row(edge - .014f, new Color32(60, 65, 86, 235));
                Row(edge - .008f, new Color32(255, 213, 138, 185));
                Row(edge + .018f * bristle, new Color32(235, 201, 140, 0));
                if (i == 0) continue;
                for (int j = start; j < start + Rows - 1; ++j)
                {
                    vh.AddTriangle(j - Rows, j - Rows + 1, j);
                    vh.AddTriangle(j, j - Rows + 1, j + 1);
                }
            }
        }
    }
}
