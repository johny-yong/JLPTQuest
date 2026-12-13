using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Real motion blur on a panel coming in.
        uGUI can't blur a live hierarchy, so for the length of the entrance the panel is borrowed: moved onto an
        off-screen canvas that a hidden camera renders into a texture, and a stand-in image shows that texture
        sliding in with a directional blur that eases off as it lands. Then the panel goes straight back where it was.
        The panel keeps running the whole time (animations, text), it just can't be tapped until it lands.
        One at a time: if one is already streaking, the next one gets a plain pop instead.
    */
    public static class PanelStreak
    {
        private const int MotionLayer = 31;
        public const float Seconds = 0.4f;

        private static Camera camera;
        private static Canvas canvas;
        private static CanvasScaler scaler;
        private static RectTransform frame;
        private static RenderTexture texture;
        private static bool busy;

        public static void In(RectTransform panel, Vector2 from, float seconds = Seconds, float distance = 0.14f)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy || !Application.isPlaying) return;
            Canvas source = panel.GetComponentInParent<Canvas>();
            source = source != null ? source.rootCanvas : null;
            Material material = ScreenTransition.BlurMaterial();
            if (busy || source == null || source.renderMode != RenderMode.ScreenSpaceOverlay || material == null)
            {
                Motion.PopIn(panel, 0f, 0.96f, 0.3f);
                return;
            }
            Motion.Start(Run(panel, source, material, from.normalized, seconds, distance));
        }

        private static IEnumerator Run(RectTransform panel, Canvas source, Material material, Vector2 from, float seconds, float distance)
        {
            busy = true;
            Setup(source);
            var sourceRect = (RectTransform)source.transform;
            var parent = (RectTransform)panel.parent;
            int index = panel.GetSiblingIndex();
            Vector2 canvasSize = sourceRect.rect.size;

            //The frame on the hidden canvas sits exactly where the panel's parent sits on the real one
            Rect area = AreaIn(sourceRect, parent);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = Vector2.zero;
            frame.anchoredPosition = area.position;
            frame.sizeDelta = area.size;
            frame.localScale = Vector3.one;

            var standIn = new GameObject("Streak · " + panel.name, typeof(RectTransform), typeof(RawImage));
            var standRect = (RectTransform)standIn.transform;
            standRect.SetParent(parent, false);
            standRect.SetSiblingIndex(index);
            standRect.anchorMin = Vector2.zero;
            standRect.anchorMax = Vector2.one;
            standRect.offsetMin = standRect.offsetMax = Vector2.zero;
            var image = standIn.GetComponent<RawImage>();
            image.texture = texture;
            image.material = material;
            image.raycastTarget = true;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.uvRect = new Rect((area.x + canvasSize.x * 0.5f) / canvasSize.x, (area.y + canvasSize.y * 0.5f) / canvasSize.y,
                area.width / canvasSize.x, area.height / canvasSize.y);

            var layers = new Dictionary<Transform, int>();
            foreach (Transform t in panel.GetComponentsInChildren<Transform>(true)) layers[t] = t.gameObject.layer;
            panel.SetParent(frame, false);
            foreach (Transform t in layers.Keys) t.gameObject.layer = MotionLayer;
            camera.enabled = true;
            yield return null; //One render into the texture before it shows

            Vector2 offset = Vector2.Scale(from, area.size) * distance;
            float time = 0f;
            while (time < 1f && panel != null && standIn != null)
            {
                time = Mathf.Min(1f, time + Time.unscaledDeltaTime / seconds);
                float landing = Motion.OutCubic(time);
                standRect.anchoredPosition = offset * (1f - landing);
                Vector2 blur = -from * 0.11f * (1f - Motion.OutQuint(time));
                material.SetVector("_Blur", new Vector4(blur.x * area.size.x / canvasSize.x, blur.y * area.size.y / canvasSize.y, 0f, 0f));
                image.color = new Color(1f, 1f, 1f, Mathf.Clamp01(time * 3f));
                yield return null;
            }

            if (panel != null && parent != null)
            {
                panel.SetParent(parent, false);
                panel.SetSiblingIndex(index);
                foreach (var pair in layers)
                    if (pair.Key != null) pair.Key.gameObject.layer = pair.Value;
            }
            if (standIn != null) Object.Destroy(standIn);
            Object.Destroy(material);
            camera.enabled = false;
            busy = false;
        }

        //target's rectangle in the canvas's own space, centred on the canvas like its local coordinates
        private static Rect AreaIn(RectTransform canvasRect, RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min = canvasRect.InverseTransformPoint(corners[0]);
            Vector2 max = canvasRect.InverseTransformPoint(corners[2]);
            return new Rect(min, max - min);
        }

        private static void Setup(Canvas source)
        {
            if (camera == null)
            {
                var go = new GameObject("Panel Streak Rig");
                Object.DontDestroyOnLoad(go);
                camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.cullingMask = 1 << MotionLayer;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 50f;
                camera.depth = -50f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                go.transform.position = new Vector3(-10000f, -10000f, 0f);

                var canvasGo = new GameObject("Panel Streak Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvasGo.transform.SetParent(go.transform, false);
                canvasGo.layer = MotionLayer;
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 10f;
                scaler = canvasGo.GetComponent<CanvasScaler>();

                var frameGo = new GameObject("Frame", typeof(RectTransform));
                frameGo.layer = MotionLayer;
                frame = (RectTransform)frameGo.transform;
                frame.SetParent(canvasGo.transform, false);
            }

            //Same size and the same scaling as the real canvas, so the borrowed panel lays out exactly the same
            if (texture == null || texture.width != Screen.width || texture.height != Screen.height)
            {
                if (texture != null) texture.Release();
                texture = new RenderTexture(Screen.width, Screen.height, 16, RenderTextureFormat.ARGB32);
            }
            camera.targetTexture = texture;
            CanvasScaler real = source.GetComponent<CanvasScaler>();
            if (real != null)
            {
                scaler.uiScaleMode = real.uiScaleMode;
                scaler.referenceResolution = real.referenceResolution;
                scaler.screenMatchMode = real.screenMatchMode;
                scaler.matchWidthOrHeight = real.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = real.referencePixelsPerUnit;
                scaler.scaleFactor = real.scaleFactor;
            }
            foreach (Camera other in Camera.allCameras)
                if (other != camera) other.cullingMask &= ~(1 << MotionLayer);
        }
    }
}
