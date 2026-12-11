using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JLPTQuest.Experiments.EditorTools
{
    /*
        Builds a rig test scene from cut layers and their rig.json: the night scene behind, Ryū's rig,
        and a button per state. Two rigs:
        - First cut: RyuRigTest.unity from Art/ (the battle art, cut by hand)
        - Gemini: RyuRigTestGemini.unity from ArtGemini/ (a front-facing redraw with matching expression edits)
        Safe to run again, each rebuilds its scene from scratch. Neither scene is in the build settings.
    */
    public static class RyuRigTestBuilder
    {
        private const string Root = "Assets/_Project/Experiments/RyuRig/";

        private struct PartSpec
        {
            public string file;
            public RigRole role;
            public RigVariant variant;
            public Vector2Int grid;

            public PartSpec(string file, RigRole role, RigVariant variant, int cols, int rows)
            {
                this.file = file;
                this.role = role;
                this.variant = variant;
                grid = new Vector2Int(cols, rows);
            }
        }

        private class RigSetup
        {
            public string artFolder, prefix, scenePath;
            public Vector2 size; //Art size in pixels
            public float scale; //Canvas units per art pixel
            public Vector2 position; //Where the art's top centre sits, from the top of the canvas
            public PartSpec[] parts; //Back to front
        }

        private static readonly RigSetup FirstCut = new RigSetup
        {
            artFolder = Root + "Art",
            prefix = "Ryu_",
            scenePath = Root + "RyuRigTest.unity",
            size = new Vector2(683, 660),
            scale = 1.75f,
            position = new Vector2(-40f, -725f),
            parts = new[]
            {
                new PartSpec("Tail", RigRole.Tail, RigVariant.Normal, 18, 28),
                new PartSpec("Brush", RigRole.Brush, RigVariant.Normal, 8, 12),
                new PartSpec("Body", RigRole.Body, RigVariant.Normal, 26, 26),
                new PartSpec("Face", RigRole.Face, RigVariant.Normal, 10, 12),
                new PartSpec("EyeL", RigRole.EyeL, RigVariant.Normal, 4, 8),
                new PartSpec("EyeLClosed", RigRole.EyeL, RigVariant.Closed, 4, 4),
                new PartSpec("EyeLHappy", RigRole.EyeL, RigVariant.Happy, 4, 4),
                new PartSpec("EyeR", RigRole.EyeR, RigVariant.Normal, 4, 8),
                new PartSpec("EyeRClosed", RigRole.EyeR, RigVariant.Closed, 4, 4),
                new PartSpec("EyeRHappy", RigRole.EyeR, RigVariant.Happy, 4, 4),
                new PartSpec("Mouth", RigRole.Mouth, RigVariant.Normal, 4, 4),
                new PartSpec("MouthFrown", RigRole.Mouth, RigVariant.Frown, 4, 4),
                new PartSpec("MouthOpen", RigRole.Mouth, RigVariant.Open, 4, 8),
                new PartSpec("Hair", RigRole.Hair, RigVariant.Normal, 20, 20),
            }
        };

        private static readonly RigSetup Gemini = new RigSetup
        {
            artFolder = Root + "ArtGemini",
            prefix = "Ryu2_",
            scenePath = Root + "RyuRigTestGemini.unity",
            size = new Vector2(765, 1024),
            scale = 1.25f,
            position = new Vector2(0f, -40f),
            parts = new[]
            {
                new PartSpec("Tail", RigRole.Tail, RigVariant.Normal, 14, 26),
                new PartSpec("BackHair", RigRole.BackHair, RigVariant.Normal, 16, 16),
                new PartSpec("Body", RigRole.Body, RigVariant.Normal, 24, 44),
                new PartSpec("Horns", RigRole.Horns, RigVariant.Normal, 8, 6),
                new PartSpec("Face", RigRole.Face, RigVariant.Normal, 10, 12),
                new PartSpec("EyeL", RigRole.EyeL, RigVariant.Normal, 4, 4),
                new PartSpec("EyeLWorried", RigRole.EyeL, RigVariant.Worried, 4, 4),
                new PartSpec("EyeLHalf", RigRole.EyeL, RigVariant.Half, 4, 4),
                new PartSpec("EyeLClosed", RigRole.EyeL, RigVariant.Closed, 4, 4),
                new PartSpec("EyeLHappy", RigRole.EyeL, RigVariant.Happy, 4, 4),
                new PartSpec("EyeR", RigRole.EyeR, RigVariant.Normal, 4, 4),
                new PartSpec("EyeRWorried", RigRole.EyeR, RigVariant.Worried, 4, 4),
                new PartSpec("EyeRHalf", RigRole.EyeR, RigVariant.Half, 4, 4),
                new PartSpec("EyeRClosed", RigRole.EyeR, RigVariant.Closed, 4, 4),
                new PartSpec("EyeRHappy", RigRole.EyeR, RigVariant.Happy, 4, 4),
                new PartSpec("Mouth", RigRole.Mouth, RigVariant.Normal, 4, 4),
                new PartSpec("MouthFrown", RigRole.Mouth, RigVariant.Frown, 4, 4),
                new PartSpec("MouthOpen", RigRole.Mouth, RigVariant.Open, 4, 6),
                new PartSpec("MouthGrin", RigRole.Mouth, RigVariant.Grin, 4, 6),
                new PartSpec("Hair", RigRole.Hair, RigVariant.Normal, 16, 16),
                new PartSpec("Brush", RigRole.Brush, RigVariant.Normal, 4, 18),
            }
        };

        [MenuItem("Tools/JLPT Quest/Experiments/Build Ryū Rig Test Scene")]
        public static void BuildMenu()
        {
            Debug.Log(Build());
        }

        [MenuItem("Tools/JLPT Quest/Experiments/Build Ryū Rig Test Scene (Gemini)")]
        public static void BuildGeminiMenu()
        {
            Debug.Log(BuildGemini());
        }

        public static string Build() => Build(FirstCut);
        public static string BuildGemini() => Build(Gemini);

        private static string Build(RigSetup setup)
        {
            ImportArt(setup.artFolder);
            string json = File.ReadAllText(setup.artFolder + "/rig.json");
            Dictionary<string, float[]> rects = ReadBlock(json, "parts");
            Dictionary<string, float[]> marks = ReadBlock(json, "landmarks");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Fill(scene, setup, rects, marks);
                EditorSceneManager.SaveScene(scene, setup.scenePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.Refresh();
            return "Built " + setup.scenePath;
        }

        private static void ImportArt(string folder)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
        }

        //rig.json has one entry per line inside each block: "Name": [numbers]. Missing block, empty result
        private static Dictionary<string, float[]> ReadBlock(string json, string block)
        {
            var result = new Dictionary<string, float[]>();
            int start = json.IndexOf("\"" + block + "\"");
            if (start < 0) return result;
            int open = json.IndexOf('{', start);
            int close = json.IndexOf('}', open);
            foreach (string line in json.Substring(open + 1, close - open - 1).Split('\n'))
            {
                int q1 = line.IndexOf('"');
                int q2 = q1 >= 0 ? line.IndexOf('"', q1 + 1) : -1;
                int b1 = line.IndexOf('['), b2 = line.IndexOf(']');
                if (q1 < 0 || q2 < 0 || b1 < 0 || b2 < 0) continue;
                string name = line.Substring(q1 + 1, q2 - q1 - 1);
                string[] n = line.Substring(b1 + 1, b2 - b1 - 1).Split(',');
                var values = new float[n.Length];
                for (int i = 0; i < n.Length; i++) values[i] = float.Parse(n[i].Trim(), CultureInfo.InvariantCulture);
                result[name] = values;
            }
            return result;
        }

        //Landmark names in rig.json match the fields of RigLandmarks
        private static void ApplyLandmarks(RyuRig rig, Dictionary<string, float[]> marks)
        {
            var so = new SerializedObject(rig);
            foreach (KeyValuePair<string, float[]> mark in marks)
            {
                SerializedProperty p = so.FindProperty("marks." + mark.Key);
                if (p == null) { Debug.LogWarning("rig.json landmark not on RigLandmarks: " + mark.Key); continue; }
                float[] v = mark.Value;
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Vector2: p.vector2Value = new Vector2(v[0], v.Length > 1 ? v[1] : 0f); break;
                    case SerializedPropertyType.Float: p.floatValue = v[0]; break;
                    case SerializedPropertyType.Boolean: p.boolValue = v[0] != 0f; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Fill(Scene scene, RigSetup setup, Dictionary<string, float[]> rects, Dictionary<string, float[]> marks)
        {
            var cameraObject = new GameObject("Main Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = InkColors.Night;
            cameraObject.tag = "MainCamera";

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(events, scene);

            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f;
            Transform canvas = canvasObject.transform;

            Prefab("Assets/_Project/Prefabs/Scenery.prefab", canvas);

            //The rig: every layer where it sat in the art, back to front
            float scale = setup.scale;
            var rigRect = Node("Ryū Rig", canvas);
            rigRect.anchorMin = rigRect.anchorMax = new Vector2(0.5f, 1f);
            rigRect.pivot = new Vector2(0.5f, 1f);
            rigRect.sizeDelta = setup.size * scale;
            rigRect.anchoredPosition = setup.position;
            rigRect.gameObject.AddComponent<ParallaxLayer>().Depth = 1f;
            var rig = rigRect.gameObject.AddComponent<RyuRig>();
            var states = rigRect.gameObject.AddComponent<RyuStates>();
            Wire(states, "rig", rig);
            ApplyLandmarks(rig, marks);

            var parts = new List<RigPart>();
            foreach (PartSpec spec in setup.parts)
            {
                float[] v = rects[spec.file];
                var r = new RectInt((int)v[0], (int)v[1], (int)v[2], (int)v[3]);
                var rect = Node(spec.file, rigRect);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(r.x * scale, -r.y * scale);
                rect.sizeDelta = new Vector2(r.width * scale, r.height * scale);
                var part = rect.gameObject.AddComponent<RigPart>();
                part.raycastTarget = false;
                part.Setup(AssetDatabase.LoadAssetAtPath<Texture2D>(setup.artFolder + "/" + setup.prefix + spec.file + ".png"), spec.role, spec.variant, r, spec.grid);
                parts.Add(part);
            }
            rig.SetParts(parts);

            Prefab("Assets/_Project/Prefabs/Finish.prefab", canvas);
            BuildPanel(canvas, states);
        }

        private static void BuildPanel(Transform canvas, RyuStates states)
        {
            Sprite tile = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/UI/Ink/TileShade.png");
            TMP_FontAsset bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/MPlusRounded/MPLUSRounded1c-Bold SDF.asset");

            var panel = Node("State Panel", canvas);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.offsetMin = new Vector2(30f, 30f);
            panel.offsetMax = new Vector2(-30f, 520f);
            var plate = panel.gameObject.AddComponent<Image>();
            plate.sprite = tile;
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 0.7f;
            plate.color = InkColors.WithAlpha(InkColors.LacquerLow, 0.92f);

            var label = Node("Playing", panel);
            label.anchorMin = new Vector2(0f, 1f);
            label.anchorMax = new Vector2(1f, 1f);
            label.pivot = new Vector2(0.5f, 1f);
            label.offsetMin = new Vector2(40f, -100f);
            label.offsetMax = new Vector2(-40f, -30f);
            var labelText = Text(label, "Playing: Idle", bold, 40, InkColors.GoldLight, TextAlignmentOptions.Left);

            var gridRect = Node("Buttons", panel);
            gridRect.anchorMin = new Vector2(0f, 0f);
            gridRect.anchorMax = new Vector2(1f, 1f);
            gridRect.offsetMin = new Vector2(40f, 120f);
            gridRect.offsetMax = new Vector2(-40f, -115f);
            var grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(232f, 116f);
            grid.spacing = new Vector2(16f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;

            string[] names = System.Enum.GetNames(typeof(RyuState));
            var buttons = new Object[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var b = Node(names[i], gridRect);
                var image = b.gameObject.AddComponent<Image>();
                image.sprite = tile;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1.2f;
                image.color = InkColors.Lacquer;
                var button = b.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var text = Node("Label", b);
                text.anchorMin = Vector2.zero;
                text.anchorMax = Vector2.one;
                text.offsetMin = text.offsetMax = Vector2.zero;
                Text(text, names[i] == "LookAround" ? "Look around" : names[i], bold, 36, InkColors.Moon, TextAlignmentOptions.Center);
                buttons[i] = button;
            }

            //Loop One-Shots: Attack, Hurt and Cheer repeat so they're easy to study
            var toggleRect = Node("Loop One-Shots", panel);
            toggleRect.anchorMin = new Vector2(0f, 0f);
            toggleRect.anchorMax = new Vector2(1f, 0f);
            toggleRect.pivot = new Vector2(0.5f, 0f);
            toggleRect.offsetMin = new Vector2(40f, 30f);
            toggleRect.offsetMax = new Vector2(-40f, 100f);
            var box = Node("Box", toggleRect);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.pivot = new Vector2(0f, 0.5f);
            box.sizeDelta = new Vector2(64f, 64f);
            var boxImage = box.gameObject.AddComponent<Image>();
            boxImage.sprite = tile;
            boxImage.type = Image.Type.Sliced;
            boxImage.pixelsPerUnitMultiplier = 2.4f;
            boxImage.color = InkColors.NightDeep;
            var check = Node("Check", box);
            check.anchorMin = Vector2.zero;
            check.anchorMax = Vector2.one;
            check.offsetMin = new Vector2(12f, 12f);
            check.offsetMax = new Vector2(-12f, -12f);
            var checkImage = check.gameObject.AddComponent<Image>();
            checkImage.sprite = tile;
            checkImage.type = Image.Type.Sliced;
            checkImage.pixelsPerUnitMultiplier = 3.2f;
            checkImage.color = InkColors.Matcha;
            var toggle = toggleRect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = boxImage;
            toggle.graphic = checkImage;
            toggle.isOn = false;
            var toggleLabel = Node("Label", toggleRect);
            toggleLabel.anchorMin = new Vector2(0f, 0f);
            toggleLabel.anchorMax = new Vector2(1f, 1f);
            toggleLabel.offsetMin = new Vector2(90f, 0f);
            toggleLabel.offsetMax = Vector2.zero;
            Text(toggleLabel, "Repeat Attack, Hurt and Cheer", bold, 34, InkColors.MoonSoft, TextAlignmentOptions.Left);

            var view = panel.gameObject.AddComponent<RigTestPanel>();
            Wire(view, "states", states);
            Wire(view, "loopToggle", toggle);
            Wire(view, "label", labelText);
            var so = new SerializedObject(view);
            var array = so.FindProperty("buttons");
            array.arraySize = buttons.Length;
            for (int i = 0; i < buttons.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Prefab(string path, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI Text(RectTransform rect, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
