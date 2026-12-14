using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Screen changes with motion blur. The frame on screen right now gets captured, laid over everything,
        then the new screen is swapped in underneath while the old one streaks off in a blur and fades.
        Scene loads instead pass under a brush of ink, with no full-screen snapshot or blur.
        Lives on its own overlay canvas that survives scene loads, and swallows taps while it plays.
    */
    public class ScreenTransition : MonoBehaviour
    {
        public const float SwapSeconds = 0.38f;
        public const float LoadSeconds = 1.38f;
        private const float LoadHold = 0.46f;
        private SceneInk ink;
        private bool covered;
        private bool loadingScene;
        private bool waitingForOpening;

        // Battle.Start runs under the incoming wipe. Let that same wipe reveal the story.
        internal static bool HoldForOpening()
        {
            if (!instance || !instance.loadingScene) return false;
            instance.waitingForOpening = true;
            return true;
        }

        internal static void OpeningReady()
        {
            if (instance) instance.waitingForOpening = false;
        }

        private IEnumerator LoadUnderInk(string scene)
        {
            loadingScene = true;
            try
            {
                var load = SceneManager.LoadSceneAsync(scene);
                if (load != null) yield return load;
                yield return null;
                while (waitingForOpening) yield return null;
            }
            finally
            {
                loadingScene = waitingForOpening = false;
            }
        }
        private string queuedScene;
        private float revealAt;

        private Vector2 sweepDirection;
        public static IEnumerator CoverDialogue(Vector2 direction=default, bool immediate=false)
        {
            var t=Get();
            while(t.busy)yield return null;
            t.Begin(20);
            t.EnableInk();
            t.sweepDirection=direction==default?Vector2.up:direction;
            if (immediate) t.ink.Paint(1f, t.sweepDirection);
            else yield return t.Sweep(true,t.sweepDirection,(LoadSeconds-LoadHold)*.45f);
            t.covered=true;
            t.revealAt=Time.realtimeSinceStartup+LoadHold;
        }

        public static IEnumerator RevealDialogue()
        {
            var t=Get();
            try
            {
                if(!string.IsNullOrEmpty(t.queuedScene))
                {
                    var target=t.queuedScene;
                    t.queuedScene=null;
                    yield return t.LoadUnderInk(target);
                }
                yield return null;
                while(Time.realtimeSinceStartup<t.revealAt)yield return null;
                t.covered=false;
                yield return t.Sweep(false,-t.sweepDirection,(LoadSeconds-LoadHold)*.55f);
            }
            finally
            {
                t.ink.enabled=false;
                t.covered=t.busy=false;
                t.queuedScene=null;
            }
        }

        private static ScreenTransition instance;
        private RawImage overlay;
        private RectTransform canvasRect;
        private Material material;
        private RenderTexture capture;
        private bool busy;
        private float busySince;
        private float busyLimit;

        public static bool Busy => instance != null && instance.busy;
        public static Material BlurMaterial() => MotionShader != null ? new Material(MotionShader) : null;

        private static Shader shader;
        private static Shader MotionShader => shader != null ? shader : shader = Resources.Load<Shader>("Shaders/UIMotionBlur");

        private static ScreenTransition Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("Screen Transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            instance = go.AddComponent<ScreenTransition>();
            instance.canvasRect = (RectTransform)go.transform;

            var image = new GameObject("Snapshot", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)image.transform;
            rect.SetParent(go.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            instance.overlay = image.GetComponent<RawImage>();
            instance.overlay.raycastTarget = true;
            instance.overlay.enabled = false;
            instance.material = BlurMaterial();
            if (instance.material != null)
            {
                instance.material.SetFloat("_Opaque", 1f);
                instance.overlay.material = instance.material;
            }
            return instance;
        }

        //Swap runs while the old frame covers the screen, then the old frame streaks off toward direction
        public static void Swap(Action swap, Vector2 direction, float seconds = SwapSeconds)
        {
            if (!Application.isPlaying) { swap?.Invoke(); return; }
            ScreenTransition t = Get();
            if (t.busy) { swap?.Invoke(); return; }
            t.StartCoroutine(t.SwapRoutine(swap, direction, seconds));
        }

        public static void LoadScene(string scene, Vector2 direction)
        {
            ScreenTransition t = Get();
            if (t.busy)
            {
                if(t.covered){t.queuedScene=scene;return;}
                if (t.ink != null && t.ink.enabled) return;
                t.StopAllCoroutines();
                t.overlay.enabled = false;
            }
            t.StartCoroutine(t.InkRoutine(scene, direction, LoadSeconds));
        }

        private void Begin(float limit)
        {
            busy = true;
            busySince = Time.realtimeSinceStartup;
            busyLimit = limit;
        }

        //Never let a transition trap the screen: if one ever stalls (the app lost focus mid streak, an error), clear it
        void Update()
        {
            if (!busy || Time.realtimeSinceStartup - busySince < busyLimit) return;
            StopAllCoroutines();
            covered=false;queuedScene=null;
            loadingScene = waitingForOpening = false;
            if (ink != null) ink.enabled = false;
            overlay.enabled = false;
            busy = false;
        }

        private IEnumerator SwapRoutine(Action swap, Vector2 direction, float seconds)
        {
            Begin(seconds + 2.5f);
            yield return Capture();
            try { swap?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); } //Whatever the new screen does, the old frame still has to get out of the way
            yield return null;
            yield return StreakOut(direction, seconds);
            busy = false;
        }

        private void EnableInk()
        {
            if (ink == null)
            {
                var go = new GameObject("Scene ink", typeof(RectTransform), typeof(CanvasRenderer), typeof(SceneInk));
                ink = go.GetComponent<SceneInk>();
                var rect = ink.rectTransform;
                rect.SetParent(canvasRect, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            ink.enabled = true;
        }

        private IEnumerator InkRoutine(string scene, Vector2 direction, float seconds)
        {
            Begin(20f);
            EnableInk();
            try
            {
                const float hold = LoadHold;
                float travel = seconds - hold;
                yield return Sweep(true, direction, travel * .45f);
                // Scene loading counts toward the time the painting is fully visible.
                float revealAt = Time.realtimeSinceStartup + hold;
                yield return LoadUnderInk(scene);
                while (Time.realtimeSinceStartup < revealAt) yield return null;
                yield return Sweep(false, -direction, travel * .55f);
            }
            finally
            {
                if (ink != null) ink.enabled = false;
                busy = false;
            }
        }

        private IEnumerator Sweep(bool cover, Vector2 direction, float seconds)
        {
            float t = 0f;
            while (t < 1f)
            {
                // Ignore the loading hitch and keep running when leaving a paused battle.
                t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, .04f) / seconds);
                float amount = Mathf.Lerp(t, Mathf.SmoothStep(0f, 1f, t), .55f);
                ink.Paint(cover ? amount : 1f - amount, direction);
                yield return null;
            }
        }

        private IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            if (capture == null || capture.width != Screen.width || capture.height != Screen.height)
            {
                if (capture != null) capture.Release();
                capture = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(capture);
            overlay.texture = capture;
            //The capture comes out upside down where texture coordinates start at the top
            overlay.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            overlay.rectTransform.anchoredPosition = Vector2.zero;
            overlay.color = Color.white;
            SetBlur(Vector2.zero);
            overlay.enabled = true;
        }

        //Speeds up as it leaves, the blur grows with the speed, and it's gone just before the end
        private IEnumerator StreakOut(Vector2 direction, float seconds)
        {
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.up;
            Vector2 size = canvasRect.rect.size;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                float travel = Motion.InCubic(t);
                overlay.rectTransform.anchoredPosition = Vector2.Scale(direction, size) * 0.32f * travel;
                SetBlur(direction * 0.16f * Mathf.Sin(Mathf.Min(1f, t * 1.4f) * Mathf.PI * 0.5f));
                overlay.color = new Color(1f, 1f, 1f, 1f - Motion.InCubic(Mathf.Min(1f, t * 1.1f)));
                yield return null;
            }
            overlay.enabled = false;
        }

        private void SetBlur(Vector2 uv)
        {
            if (material != null) material.SetVector("_Blur", new Vector4(uv.x, uv.y, 0f, 0f));
        }

        void OnDestroy()
        {
            if (capture != null) capture.Release();
            if (instance == this) instance = null;
        }
    }
}
