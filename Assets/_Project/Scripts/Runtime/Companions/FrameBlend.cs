using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
	/*
        Fades one sprite frame into the next on a UI Image, for slow idle loops.
        The AI-drawn frames differ slightly in small details, so cutting straight between them flickers.
        Each frame now holds still for most of its time and only dissolves into the next one near the end,
        so the loop keeps its hand-drawn timing instead of smearing (the "soap opera" look).
        Show with no next frame turns the overlay off, which is how action clips keep their hard cuts.
    */
	public sealed class FrameBlend
	{
		//Share of each frame spent dissolving into the next. 0 = hard cut, 1 = the old constant smear.
		public static float BlendWindow = 0.25f;

		private readonly Image baseImage;
		private Image overlay;

		public FrameBlend(Image image) { baseImage = image; }

		public void Show(Sprite current, Sprite next, float t)
		{
			baseImage.sprite = current;
			float blend = Dissolve(t);
			if (next == null || next == current || blend <= 0f) { Hide(); return; }
			if (overlay == null) Create();
			overlay.enabled = baseImage.enabled;
			overlay.sprite = next;
			overlay.preserveAspect = baseImage.preserveAspect;
			overlay.rectTransform.localScale = Vector3.one;
			Color c = baseImage.color;
			c.a *= blend;
			overlay.color = c;
		}

		//Holds at 0 until the window starts, then eases to 1 by the end of the frame
		private static float Dissolve(float t)
		{
			if (BlendWindow <= 0f) return 0f;
			float window = Mathf.Clamp01(BlendWindow);
			float k = Mathf.Clamp01((Mathf.Clamp01(t) - (1f - window)) / window);
			return k * k * (3f - 2f * k);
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
			overlay = (Image)go.GetComponent(typeof(Image));
			overlay.raycastTarget = false;
			overlay.material = baseImage.material;
			overlay.useSpriteMesh = baseImage.useSpriteMesh;
		}
	}
}