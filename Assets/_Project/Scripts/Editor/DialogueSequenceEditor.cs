using UnityEditor;
using UnityEngine;

namespace JLPTQuest.EditorTools
{
    [CustomEditor(typeof(DialogueSequence))]
    public sealed class DialogueSequenceEditor : Editor
    {
        DialogueSequence.Reader preview;
        bool finished;
        string previewName = "Ryū";
        SerializedProperty lines;

        void OnEnable() => lines = serializedObject.FindProperty("lines");

        void Insert(int i)
        {
            lines.InsertArrayElementAtIndex(i);
            var item = lines.GetArrayElementAtIndex(i);
            foreach (var field in new[] { "text", "reply", "other", "response", "otherResponse", "continueLabel" })
                item.FindPropertyRelative(field).stringValue = "";
            item.isExpanded = true;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("Lines play from top to bottom. Use {name} for the companion. A blank reply shows Continue. Empty lines are skipped.", MessageType.Info);
            for (int i = 0; i < lines.arraySize; i++)
            {
                var item = lines.GetArrayElementAtIndex(i);
                var text = item.FindPropertyRelative("text");
                bool changed = false;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string title = text.stringValue.Replace('\n', ' ');
                        if (title.Length > 26) title = title.Substring(0, 26) + "…";
                        item.isExpanded = EditorGUILayout.Foldout(item.isExpanded, (i + 1) + ". " +
                            (item.isExpanded || title.Length == 0 ? "Line" : title), true);
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("↑", GUILayout.Width(28))) { lines.MoveArrayElement(i, i - 1); changed = true; }
                        using (new EditorGUI.DisabledScope(i == lines.arraySize - 1))
                            if (GUILayout.Button("↓", GUILayout.Width(28))) { lines.MoveArrayElement(i, i + 1); changed = true; }
                        if (GUILayout.Button(new GUIContent("+", "Insert below"), GUILayout.Width(28))) { Insert(i + 1); changed = true; }
                        if (GUILayout.Button(new GUIContent("−", "Remove this line"), GUILayout.Width(28))) { lines.DeleteArrayElementAtIndex(i); changed = true; }
                    }
                    if (changed) break;
                    if (string.IsNullOrWhiteSpace(text.stringValue)) EditorGUILayout.LabelField("Blank line · skipped", EditorStyles.miniLabel);
                    if (!item.isExpanded) continue;
                    EditorGUILayout.PropertyField(text, new GUIContent("Companion"));
                    var reply = item.FindPropertyRelative("reply");
                    var other = item.FindPropertyRelative("other");
                    var a = item.FindPropertyRelative("response");
                    var b = item.FindPropertyRelative("otherResponse");
                    EditorGUILayout.PropertyField(reply, new GUIContent("Player reply"));
                    EditorGUILayout.PropertyField(other, new GUIContent("Second reply (optional)"));
                    bool two = !string.IsNullOrWhiteSpace(other.stringValue);
                    if (two || a.stringValue.Length > 0 || b.stringValue.Length > 0)
                    {
                        EditorGUILayout.PropertyField(a, new GUIContent("Reaction to first reply"));
                        EditorGUILayout.PropertyField(b, new GUIContent("Reaction to second reply"));
                        if (!two && b.stringValue.Length > 0)
                            EditorGUILayout.HelpBox("Add a second reply to reach its reaction.", MessageType.Warning);
                        if (two && (a.stringValue.Length == 0 || b.stringValue.Length == 0))
                            EditorGUILayout.HelpBox("A reply without a reaction goes straight to the next line.", MessageType.Info);
                        EditorGUILayout.PropertyField(item.FindPropertyRelative("continueLabel"), new GUIContent("After reaction"));
                    }
                }
            }
            if (GUILayout.Button("+ Add line")) Insert(lines.arraySize);
            if (serializedObject.ApplyModifiedProperties()) preview = null;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Conversation preview", EditorStyles.boldLabel);
            previewName = EditorGUILayout.TextField("Companion name", previewName);
            if (GUILayout.Button(preview == null ? "Preview" : "Restart preview"))
            {
                preview = new DialogueSequence.Reader((DialogueSequence)target);
                finished = false;
            }
            if (preview == null) return;
            if (finished || !preview.HasLine)
            {
                EditorGUILayout.LabelField(finished ? "End of conversation" : "Add a line to begin.");
                return;
            }
            var turn = preview.Current.For(previewName);
            EditorGUILayout.HelpBox(turn.text, MessageType.None);
            if (GUILayout.Button(turn.reply)) finished = !preview.Advance();
            if (turn.other != null && GUILayout.Button(turn.other)) finished = !preview.Advance(true);
            if (preview.CanBack && GUILayout.Button("Back")) preview.Back();
        }

        [MenuItem("Tools/JLPT Quest/Dialogue/First Meeting")]
        static void OpenFirst()
        {
            var story = AssetDatabase.LoadAssetAtPath<DialogueSequence>("Assets/_Project/Data/Dialogue/First Meeting.asset");
            if (story) { Selection.activeObject = story; EditorGUIUtility.PingObject(story); }
        }
    }
}
