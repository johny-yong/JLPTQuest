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

        int tab;
        static readonly string[] Tabs = { "Profile", "Animations", "Playback", "Dialogue" };

        void Fields(params string[] keys)
        {
            foreach (var key in keys) EditorGUILayout.PropertyField(serializedObject.FindProperty(key), true);
        }

        static void Heading(string text)
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        static void SelectClip(SerializedProperty field, string label, string[] keys, string empty)
        {
            var options = new[] { empty }.Concat(keys).ToArray();
            int current = string.IsNullOrEmpty(field.stringValue) ? 0 : Array.IndexOf(keys, field.stringValue) + 1;
            if (current == 0 && !string.IsNullOrEmpty(field.stringValue))
            {
                current = options.Length;
                options = options.Concat(new[] { "Missing / " + field.stringValue }).ToArray();
                EditorGUILayout.HelpBox(label + " references a missing clip.", MessageType.Warning);
            }
            int selected = EditorGUILayout.Popup(label, current, options);
            if (selected != current) field.stringValue = selected == 0 ? "" : keys[selected - 1];
        }

        void Playback(string[] keys)
        {
            var slots = serializedObject.FindProperty("slots");
            var speeds = serializedObject.FindProperty("animationSpeeds");
            void Slot(string label, string key, string speed = null)
            {
                SelectClip(slots.FindPropertyRelative(key), label, keys, "Unassigned");
                if (speed == "-") return;
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(speeds.FindPropertyRelative(speed ?? key),
                    new GUIContent(key == "attack" ? "All attacks FPS" : "FPS"));
                EditorGUI.indentLevel--;
            }
            Heading("Home");
            Slot("Idle", "homeIdle");
            Slot("Talk", "homeTalk");
            Heading("Companion page");
            Slot("Corner character", "pageIdle", "companionPageIdle");
            Heading("Battle");
            Slot("Idle", "battleIdle");
            Slot("Attack", "attack");
            Slot("Rising", "rising", "-");
            Slot("Seal", "seal", "-");
            Slot("Block", "block");
            Slot("Hurt", "hurt");
            Slot("Cheer", "cheer");
            Fields("attackContactFrames", "blendIdleFrames");
            EditorGUILayout.HelpBox("Playback speeds apply to these slots. StoryStage uses the library timing. Unassigned Rising and Seal use Attack.", MessageType.Info);
        }

        void Library(CompanionData data)
        {
            EditorGUILayout.HelpBox("Add each animation once. Pick it in Playback or by name in StoryStage. Renaming a clip requires updating its references.", MessageType.Info);
            var list = serializedObject.FindProperty("animations");
            var tails = data.animations.Where(p => p != null && !string.IsNullOrWhiteSpace(p.name) &&
                string.IsNullOrEmpty(p.loopClip)).Select(p => p.name).Distinct().ToArray();
            for (int i = 0; i < list.arraySize; i++)
            {
                var row = list.GetArrayElementAtIndex(i);
                var name = row.FindPropertyRelative("name");
                var frames = row.FindPropertyRelative("frames");
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var title = string.IsNullOrWhiteSpace(name.stringValue) ? "New animation" : name.stringValue;
                        row.isExpanded = EditorGUILayout.Foldout(row.isExpanded, title + "   ·   " + frames.arraySize + " frames", true);
                        if (GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(62)) &&
                            EditorUtility.DisplayDialog("Remove animation?", title + " may be used by scenes or dialogue.", "Remove", "Cancel"))
                        {
                            list.DeleteArrayElementAtIndex(i);
                            break;
                        }
                    }
                    if (!row.isExpanded) continue;
                    EditorGUILayout.PropertyField(name);
                    EditorGUILayout.PropertyField(frames, true);
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("fps"), new GUIContent("Library FPS"));
                    var tail = row.FindPropertyRelative("loopClip");
                    SelectClip(tail, "Then loop", tails.Where(k => k != name.stringValue).ToArray(), "Use own frames");
                    if (string.IsNullOrEmpty(tail.stringValue))
                    {
                        var loop = row.FindPropertyRelative("loop");
                        EditorGUILayout.PropertyField(loop);
                        if (loop.boolValue)
                        {
                            EditorGUILayout.PropertyField(row.FindPropertyRelative("loopStart"));
                            EditorGUILayout.PropertyField(row.FindPropertyRelative("pingPong"));
                        }
                    }
                    else EditorGUILayout.HelpBox("The selected clip supplies the repeating frames and ping-pong setting. The reaction FPS applies throughout.", MessageType.Info);
                }
            }
            if (GUILayout.Button("+ Add animation"))
            {
                int index = list.arraySize++;
                var row = list.GetArrayElementAtIndex(index);
                row.FindPropertyRelative("name").stringValue = "";
                row.FindPropertyRelative("frames").ClearArray();
                row.FindPropertyRelative("fps").floatValue = 16;
                row.FindPropertyRelative("loopClip").stringValue = "";
                row.FindPropertyRelative("loop").boolValue = true;
                row.FindPropertyRelative("loopStart").intValue = 0;
                row.FindPropertyRelative("pingPong").boolValue = false;
                row.isExpanded = true;
            }
        }

        public override void OnInspectorGUI()
        {
            var data = (CompanionData)target;
            serializedObject.Update();
            tab = EditorGUIUtility.currentViewWidth < 365
                ? GUILayout.SelectionGrid(tab, Tabs, 2, EditorStyles.miniButton)
                : GUILayout.Toolbar(tab, Tabs);
            switch (tab)
            {
                case 0:
                    Fields("id", "displayName", "kana", "glyph", "role", "blurb");
                    Heading("Portrait and placement");
                    Fields("portrait", "avatar", "artFacesLeft", "homeOffset", "homeScale");
                    Fields("skillName", "skillGlyph", "skillText", "skillCharge");
                    break;
                case 1: Library(data); break;
                case 2: Playback(data.StoryPoses.Select(p => p.name).ToArray()); break;
                case 3:
                    Fields("meetingStory", "beginnerStory", "kanaStory", "readerStory", "homeStory",
                        "everydayConversation", "lines", "firstMeeting", "beginnerChat", "kanaCheckChat", "readerChat");
                    break;
            }
            if (serializedObject.ApplyModifiedProperties()) data.RefreshAnimations();
            if (tab != 1) return;
            if (AssetDatabase.GetAssetPath(data) == Root + "Data/Companions/Ryu.asset")
            {
                EditorGUILayout.LabelField("Ryū • Home and StoryStage", EditorStyles.boldLabel);
                var idle = data.Animation("Idle")?.frames;
                string path = idle?.Length > 0 && idle[0]
                    ? AssetDatabase.GetAssetPath(idle[0]) : "";
                bool current = path.StartsWith(Gaze, StringComparison.Ordinal);
                bool choice = EditorGUILayout.ToggleLeft("Use simplified Ryū (player gaze)", current);
                EditorGUILayout.HelpBox("Switches the Idle and Talking clips wherever assigned.", MessageType.Info);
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
            var names = new HashSet<string>();
            foreach (var pose in data.animations)
            {
                if (pose == null || string.IsNullOrWhiteSpace(pose.name) || !names.Add(pose.name))
                    EditorGUILayout.HelpBox("Each animation needs a unique, non-empty name.", MessageType.Error);
                else if (pose.frames == null || pose.frames.Length == 0 || pose.frames.Any(f => !f))
                    EditorGUILayout.HelpBox(pose.name + " has missing frames.", MessageType.Warning);
                else if (!string.IsNullOrEmpty(pose.loopClip) &&
                    !data.animations.Any(p => p != null && p.name == pose.loopClip && string.IsNullOrEmpty(p.loopClip)))
                    EditorGUILayout.HelpBox(pose.name + " needs a valid terminal loop.", MessageType.Warning);
                else if (pose.loop && pose.loopStart >= pose.frames.Length)
                    EditorGUILayout.HelpBox(pose.name + " has a loop start outside its frames.", MessageType.Warning);
            }
        }

        // Keep the existing frame order and timing, including the every-other-frame selection.
        public static void Apply(CompanionData data, ActorProfile actor, bool simplified)
        {
            if (!actor || actor.animationSource != data)
                throw new InvalidOperationException("This actor is linked to a different companion.");
            var idle = data.animations.Find(p => p.name == "Idle");
            var talk = data.animations.Find(p => p.name == "Talking");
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

            var storyIdle = Map(idle.frames);
            var storyTalk = Map(talk.frames);
            Undo.RecordObject(data, Label);
            idle.frames = storyIdle;
            talk.frames = storyTalk;
            EditorUtility.SetDirty(data);
            data.RefreshAnimations();
            AssetDatabase.SaveAssetIfDirty(data);
        }
    }
}


