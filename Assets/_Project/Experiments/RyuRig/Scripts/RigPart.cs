using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest.Experiments
{
    public enum RigRole { Tail, Brush, Body, Face, Hair, EyeL, EyeR, Mouth, BackHair, Horns }
    public enum RigVariant { Normal, Closed, Happy, Open, Frown, Half, Worried, Grin }

    /*
        One cut-out layer drawn as a grid of quads, so the rig can bend it like a Live2D art mesh.
        Its rect matches where the layer sat in the original art (artRect, in art pixels).
        Every frame the rig moves each grid point and sets the colour (tint and fade).
    */
    [RequireComponent(typeof(CanvasRenderer))]
    public class RigPart : MaskableGraphic
    {
        [SerializeField] private Texture2D texture;
        [SerializeField] private RigRole role;
        [SerializeField] private RigVariant variant;
        [SerializeField] private RectInt artRect;
        [SerializeField] private Vector2Int grid = new Vector2Int(12, 12);

        public RyuRig Rig { get; set; }
        public RigRole Role => role;
        public RigVariant Variant => variant;
        public RectInt ArtRect => artRect;

        public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;

        public void Setup(Texture2D newTexture, RigRole newRole, RigVariant newVariant, RectInt newArtRect, Vector2Int newGrid)
        {
            texture = newTexture;
            role = newRole;
            variant = newVariant;
            artRect = newArtRect;
            grid = newGrid;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            int cols = Mathf.Max(1, grid.x), rows = Mathf.Max(1, grid.y);
            float pixelsPerArt = artRect.width > 0 ? rect.width / artRect.width : 1f;
            Color32 tint = color;

            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows; //0 top, 1 bottom
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    var art = new Vector2(artRect.x + u * artRect.width, artRect.y + v * artRect.height);
                    Vector2 move = Rig != null ? Rig.Offset(this, art) : Vector2.zero;
                    var local = new Vector2(rect.xMin + u * rect.width + move.x * pixelsPerArt, rect.yMax - v * rect.height - move.y * pixelsPerArt);
                    vh.AddVert(local, tint, new Vector2(u, 1f - v));
                }
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i = r * (cols + 1) + c;
                    vh.AddTriangle(i, i + 1, i + cols + 2);
                    vh.AddTriangle(i, i + cols + 2, i + cols + 1);
                }
            }
        }
    }
}
