using System;
using System.Collections.Generic;
using System.Linq;
using StoryStage;
using UnityEditor;
using UnityEngine;

namespace JLPTQuest.EditorTools
{
    [CustomEditor(typeof(CompanionData))]
    public sealed class CompanionDataEditor : UnityEditor.Editor
    {
        const string Root = "Assets/_Project/";
        const string Art = Root + "Art/Characters/Ryu/Animated/";
        const string Gaze = Art + "PlayerGaze/";
        const string Label = "Switch Ryū animations";

        public override void OnInspectorGUI()
        {
            var data = (CompanionData)target;
            if (AssetDatabase.GetAssetPath(data) == Root + "Data/Companions/Ryu.asset")
            {
                EditorGUILayout.LabelField("Ryū • Home and StoryStage", EditorStyles.boldLabel);
                string path = data.homeFrames?.Length > 0 && data.homeFrames[0]
                    ? AssetDatabase.GetAssetPath(data.homeFrames[0]) : "";
                bool current = path.StartsWith(Gaze, StringComparison.Ordinal);
                bool choice = EditorGUILayout.ToggleLeft("Use simplified Ryū (player gaze)", current);
                EditorGUILayout.HelpBox("Switches idle and talking in Home and StoryStage. Uncheck to use the original art.", MessageType.Info);
                if (choice != current)
                {
                    try
                    {
                        var actor = AssetDatabase.LoadAssetAtPath<ActorProfile>(Root + "Data/Narrative/Ryu.asset");
                        Apply(data, actor, choice);
                        serializedObject.Update();
                    }
                    catch (InvalidOperationException error)
                    {
                        EditorUtility.DisplayDialog(Label, error.Message, "OK");
                    }
                }
            }
            DrawDefaultInspector();
        }

        // Keep the existing frame order and timing, including the every-other-frame selection.
        public static void Apply(CompanionData data, ActorProfile actor, bool simplified)
        {
            var idle = actor?.Find("Idle");
            var talk = actor?.Find("Talking");
            if (idle == null || talk == null)
                throw new InvalidOperationException("Missing Ryū StoryStage expressions.");

            var sheets = new Dictionary<string, Sprite[]>();
            Sprite[] Map(Sprite[] source)
            {
                if (source == null || source.Length == 0)
                    throw new InvalidOperationException("Missing animation frames.");
                var result = new Sprite[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    var frame = source[i];
                    if (!frame) throw new InvalidOperationException("Missing sprite at frame " + i);
                    string file = System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(frame));
                    string path = (simplified ? Gaze : Art) + file;
                    if (!sheets.TryGetValue(path, out var sprites))
                        sheets[path] = sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                    result[i] = sprites.FirstOrDefault(s => s.name == frame.name);
                    if (!result[i]) throw new InvalidOperationException("Missing " + frame.name + " in " + path);
                }
                return result;
            }

            // Resolve both assets completely before changing either one.
            var homeIdle = Map(data.homeFrames);
            var homeTalk = Map(data.homeTalkFrames);
            var storyIdle = Map(idle.frames);
            var storyTalk = Map(talk.frames);
            Undo.RecordObjects(new UnityEngine.Object[] { data, actor }, Label);
            data.homeFrames = homeIdle;
            data.homeTalkFrames = homeTalk;
            idle.frames = storyIdle;
            talk.frames = storyTalk;
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(actor);
            AssetDatabase.SaveAssetIfDirty(data);
            AssetDatabase.SaveAssetIfDirty(actor);
        }
    }
}


