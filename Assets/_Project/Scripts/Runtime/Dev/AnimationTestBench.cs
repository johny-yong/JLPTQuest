using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Animation Test scene: play any clip of any companion exactly as the game shows it.
        Reads CompanionData.Clips(), so new companions and new clips show up with no extra work.
        Same FrameBlend crossfade and the same wide-frame sizing as battle, so what you see here is what ships.

        Keys: Space play/pause, Left/Right step a frame, Up/Down change clip, Tab next companion.
    */
    public class AnimationTestBench : MonoBehaviour
    {
        [SerializeField] private List<CompanionData> companions = new List<CompanionData>();
        [SerializeField] private Image art;
        [SerializeField] private Image backdrop;
        [SerializeField] private RectTransform canvasRect;

        private static readonly Color[] Backdrops =
        {
            new Color(0.12f, 0.11f, 0.18f), new Color(0.93f, 0.90f, 0.84f), new Color(0.35f, 0.35f, 0.35f), new Color(0f, 0.69f, 0.25f)
        };
        private static readonly string[] BackdropNames = { "Night", "Paper", "Grey", "Green" };

        private int companionIndex, clipIndex, backdropIndex;
        private List<CompanionClip> clips = new List<CompanionClip>();
        private float frameTime;
        private bool playing = true, returnToNext = true, forceLoop, blend, flip;
        private float fpsOverride; //0 = use the asset's speed
        private float zoom = 1f;
        private float hitFlash;
        private int lastFrame = -1;
        private FrameBlend frameBlend;
        private Vector2 scroll;
        private float maxAspect = 1f; //Widest frame of this companion, so every clip fits at the same character size
        private bool Portrait => Screen.height > Screen.width;

        private CompanionData Companion => companions.Count > 0 ? companions[Mathf.Clamp(companionIndex, 0, companions.Count - 1)] : null;
        private CompanionClip Clip => clips.Count > 0 ? clips[Mathf.Clamp(clipIndex, 0, clips.Count - 1)] : default;
        private float Fps => fpsOverride > 0f ? fpsOverride : Mathf.Max(1f, Clip.fps);

        void Start()
        {
            companions.RemoveAll(c => c == null);
            frameBlend = new FrameBlend(art);
            art.preserveAspect = true;
            SelectCompanion(0);
        }

        private void SelectCompanion(int index)
        {
            if (companions.Count == 0) return;
            companionIndex = (index + companions.Count) % companions.Count;
            var c = Companion;
            clips = c.Clips();
            maxAspect = 1f;
            foreach (var cl in clips)
                if (cl.HasFrames)
                    foreach (var f in cl.frames)
                        if (f != null) maxAspect = Mathf.Max(maxAspect, f.rect.width / f.rect.height);
            blend = c.blendIdleFrames;
            flip = c.artFacesLeft;
            SelectClip(0);
        }

        private void SelectClip(int index)
        {
            if (clips.Count == 0) return;
            clipIndex = (index + clips.Count) % clips.Count;
            frameTime = 0f; lastFrame = -1; fpsOverride = 0f; playing = true;
        }

        private void SelectClip(string name)
        {
            int i = clips.FindIndex(c => c.name == name);
            if (i >= 0) { clipIndex = i; frameTime = 0f; lastFrame = -1; fpsOverride = 0f; }
        }

        void Update()
        {
            if (backdrop != null) backdrop.color = Backdrops[backdropIndex];
            var clip = Clip;
            if (!clip.HasFrames) { art.enabled = false; frameBlend?.Hide(); return; }
            art.enabled = true;

            if (playing) frameTime += Time.deltaTime * Fps;
            int count = clip.frames.Length;
            bool loops = clip.loops || forceLoop;
            if (frameTime >= count)
            {
                if (clip.storyPose != null && clip.loops)
                {
                    int start = Mathf.Clamp(clip.storyPose.loopStart, 0, count - 1);
                    int length = count - start;
                    int period = clip.storyPose.pingPong ? Mathf.Max(1, 2 * (length - 1)) : length;
                    frameTime = start + (frameTime - start) % period;
                }
                else if (loops) frameTime %= count;
                else if (returnToNext && !string.IsNullOrEmpty(clip.next)) { SelectClip(clip.next); clip = Clip; if (!clip.HasFrames) return; count = clip.frames.Length; }
                else { frameTime = count - 0.001f; playing = false; }
            }
            int index = clip.storyPose?.FrameAt((int)frameTime) ?? Mathf.Clamp((int)frameTime, 0, count - 1);
            if (index != lastFrame && index == clip.contactFrame) hitFlash = 0.25f;
            lastFrame = index;
            hitFlash -= Time.deltaTime;

            //Blend only on loops, like the game (action clips always hard-cut)
            Sprite next = blend && clip.loops && count > 1 ? clip.frames[clip.storyPose?.FrameAt((int)frameTime + 1) ?? (index + 1) % count] : null;
            frameBlend.Show(clip.frames[index], next, frameTime - Mathf.Floor(frameTime));
            Fit(clip.frames[index]);
        }

        //Wider frames widen the box, so the character keeps its size and centre, the same as CompanionView
        private void Fit(Sprite sprite)
        {
            if (sprite == null) return;
            float aspect = sprite.rect.width / sprite.rect.height;
            var rt = art.rectTransform;
            //Art area: top part in portrait, right part in landscape (the controls take the rest)
            Vector2 size = canvasRect != null ? canvasRect.rect.size : new Vector2(1920f, 1080f);
            Rect area = Portrait ? new Rect(0f, size.y * 0.42f, size.x, size.y * 0.58f)
                                 : new Rect(size.x * 0.25f, 0f, size.x * 0.75f, size.y);
            float baseHeight = Mathf.Min(area.height * 0.92f, area.width * 0.96f / maxAspect);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.anchoredPosition = area.center;
            rt.sizeDelta = new Vector2(baseHeight * aspect, baseHeight) * zoom;
            rt.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        }

        void OnGUI()
        {
            //Layout in a virtual 1080-wide (portrait) or 1080-tall (landscape) space, scaled to the screen
            float s = Mathf.Min(Screen.width, Screen.height) / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = Screen.height / s;
            HandleKeys();

            Rect panel = Portrait ? new Rect(16f, h * 0.42f + 8f, w - 32f, h * 0.58f - 24f) : new Rect(16f, 16f, Mathf.Min(460f, w * 0.25f - 24f), h - 32f);
            GUILayout.BeginArea(panel, GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            var big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
            var normal = new GUIStyle(GUI.skin.label) { fontSize = 26, wordWrap = true };
            var button = new GUIStyle(GUI.skin.button) { fontSize = 28, fixedHeight = 56 };
            var toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 26 };

            GUILayout.Label("Animation Test", big);
            if (companions.Count == 0)
            {
                GUILayout.Label("No CompanionData assets found. Create one with Create > JLPT Quest > Companion.", normal);
                GUILayout.EndScrollView(); GUILayout.EndArea(); return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", button, GUILayout.Width(70))) SelectCompanion(companionIndex - 1);
            GUILayout.Label(Companion.displayName + "  (" + (companionIndex + 1) + "/" + companions.Count + ")", big);
            if (GUILayout.Button(">", button, GUILayout.Width(70))) SelectCompanion(companionIndex + 1);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            int perRow = Portrait ? 2 : 1;
            for (int i = 0; i < clips.Count; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                var c = clips[i];
                string label = c.name + (c.HasFrames ? "  " + c.frames.Length + "f" : "  (empty)");
                GUI.color = i == clipIndex ? new Color(1f, 0.85f, 0.4f) : (c.HasFrames ? Color.white : new Color(1f, 1f, 1f, 0.4f));
                if (GUILayout.Button(label, button)) SelectClip(i);
                if (i % perRow == perRow - 1 || i == clips.Count - 1) GUILayout.EndHorizontal();
            }
            GUI.color = Color.white;
            GUILayout.Space(10);

            var clip = Clip;
            if (clip.HasFrames)
            {
                int index = clip.storyPose?.FrameAt((int)frameTime) ?? Mathf.Clamp((int)frameTime, 0, clip.frames.Length - 1);
                var sprite = clip.frames[index];
                GUILayout.Label("Frame " + index + " / " + (clip.frames.Length - 1) + "   " + (sprite != null ? sprite.name : "missing"), normal);
                GUILayout.Label("Unique drawings " + CountUnique(clip.frames) + "   Length " + (clip.frames.Length / Fps).ToString("0.00") + " s", normal);
                if (sprite != null) GUILayout.Label("Frame size " + sprite.rect.width + " x " + sprite.rect.height, normal);
                if (clip.contactFrame >= 0) GUILayout.Label("Hit frame " + clip.contactFrame + (hitFlash > 0f ? "   HIT!" : ""), normal);

                float shown = clip.storyPose != null ? index : frameTime;
                float scrub = GUILayout.HorizontalSlider(shown, 0f, clip.frames.Length - 0.001f, GUILayout.Height(40));
                if (!Mathf.Approximately(scrub, shown)) { frameTime = scrub; playing = false; }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("|<", button)) { frameTime = Mathf.Floor(frameTime) - 1f; if (frameTime < 0) frameTime += clip.frames.Length; playing = false; }
                if (GUILayout.Button(playing ? "Pause" : "Play", button)) { if (!playing && frameTime >= clip.frames.Length - 0.01f) frameTime = 0f; playing = !playing; }
                if (GUILayout.Button(">|", button)) { frameTime = (Mathf.Floor(frameTime) + 1f) % clip.frames.Length; playing = false; }
                if (GUILayout.Button("Restart", button)) { frameTime = 0f; playing = true; }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(10);
            GUILayout.Label("Speed  " + Fps.ToString("0.#") + " fps" + (fpsOverride > 0f ? "   (asset " + clip.fps + ")" : "   (from asset)"), normal);
            float f = GUILayout.HorizontalSlider(Fps, 1f, 48f, GUILayout.Height(40));
            if (!Mathf.Approximately(f, Fps)) fpsOverride = Mathf.Round(f);
            GUILayout.BeginHorizontal();
            foreach (var preset in new[] { 8f, 10f, 12f, 16f, 24f, 30f })
                if (GUILayout.Button(preset.ToString(), button)) fpsOverride = preset;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUI.enabled = fpsOverride > 0f;
            if (GUILayout.Button("Reset to asset", button)) fpsOverride = 0f;
#if UNITY_EDITOR
            if (GUILayout.Button("Save to asset", button))
            {
                UnityEditor.Undo.RecordObject(Companion, "Animation speed");
                Companion.SetClipSpeed(clip.name, fpsOverride);
                UnityEditor.EditorUtility.SetDirty(Companion);
                UnityEditor.AssetDatabase.SaveAssets();
                clips = Companion.Clips(); fpsOverride = 0f;
            }
#endif
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            blend = GUILayout.Toggle(blend, " Blend loop frames (crossfade)", toggle);
            forceLoop = GUILayout.Toggle(forceLoop, " Loop one-shot clips", toggle);
            returnToNext = GUILayout.Toggle(returnToNext, " Return to idle after one-shots (like the game)", toggle);
            flip = GUILayout.Toggle(flip, " Flip art", toggle);
            GUILayout.Label("Zoom " + zoom.ToString("0.00"), normal);
            zoom = GUILayout.HorizontalSlider(zoom, 0.4f, 2.5f, GUILayout.Height(40));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Backdrops.Length; i++)
                if (GUILayout.Button(BackdropNames[i], button)) backdropIndex = i;
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Space play/pause   Left/Right step   Up/Down clip   Tab companion", normal);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (hitFlash > 0f)
            {
                var hit = new GUIStyle(GUI.skin.label) { fontSize = 90, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                GUI.color = new Color(1f, 0.3f, 0.2f);
                GUI.Label(Portrait ? new Rect(0f, 40f, w, 120f) : new Rect(w * 0.25f, 40f, w * 0.75f, 120f), "HIT", hit);
                GUI.color = Color.white;
            }
        }

        private void HandleKeys()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            var clip = Clip;
            int n = clip.HasFrames ? clip.frames.Length : 1;
            switch (e.keyCode)
            {
                case KeyCode.Space: playing = !playing; break;
                case KeyCode.RightArrow: frameTime = (Mathf.Floor(frameTime) + 1f) % n; playing = false; break;
                case KeyCode.LeftArrow: frameTime = Mathf.Floor(frameTime) - 1f; if (frameTime < 0) frameTime += n; playing = false; break;
                case KeyCode.DownArrow: SelectClip(clipIndex + 1); break;
                case KeyCode.UpArrow: SelectClip(clipIndex - 1); break;
                case KeyCode.Tab: SelectCompanion(companionIndex + 1); break;
                default: return;
            }
            e.Use();
        }

        private static int CountUnique(Sprite[] frames)
        {
            var set = new HashSet<Sprite>(frames);
            set.Remove(null);
            return set.Count;
        }

#if UNITY_EDITOR
        //Keeps the list in step with every CompanionData in the project, so new companions appear on their own
        void OnValidate()
        {
            var found = new List<CompanionData>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:CompanionData"))
            {
                var c = UnityEditor.AssetDatabase.LoadAssetAtPath<CompanionData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (c != null) found.Add(c);
            }
            if (found.Count != companions.Count || !found.TrueForAll(companions.Contains)) companions = found;
        }
#endif
    }
}
