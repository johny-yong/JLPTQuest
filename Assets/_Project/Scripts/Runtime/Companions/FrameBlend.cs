using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Fades one sprite frame into the next on a UI Image, for slow idle loops.
        The AI-drawn frames differ slightly in small details, so cutting straight between them flickers.
        A second Image is laid over the first and shows the next frame at a growing opacity.
        Show with no next frame turns the overlay off, which is how action clips keep their hard cuts.
    */
    public sealed class FrameBlend
    {
        private readonly Image baseImage;
        private Image overlay;

        public FrameBlend(Image image) { baseImage = image; }

        public void Show(Sprite current, Sprite next, float t)
        {
            baseImage.sprite = current;
            if (next == null || next == current || t <= 0f) { Hide(); return; }
            if (overlay == null) Create();
            overlay.enabled = baseImage.enabled;
            overlay.sprite = next;
            overlay.preserveAspect = baseImage.preserveAspect;
            Color c = baseImage.color;
            c.a *= Mathf.Clamp01(t);
            overlay.color = c;
        }

        public void Hide()
        {
            if (overlay != null) overlay.enabled = false;
        }

        private void Create()
        {
            var go = new GameObject("Frame Blend", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(baseImage.rectTransform, false);
            rect.SetSiblingIndex(0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            overlay = go.GetComponent<Image>();
            overlay.raycastTarget = false;
            overlay.material = baseImage.material;
            overlay.useSpriteMesh = baseImage.useSpriteMesh;
        }
    }
}
