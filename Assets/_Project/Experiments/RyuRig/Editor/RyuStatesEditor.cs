using UnityEditor;
using UnityEngine;

namespace JLPTQuest.Experiments.EditorTools
{
    //A button per state under the usual fields, live in play mode
    [CustomEditor(typeof(RyuStates))]
    public class RyuStatesEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var states = (RyuStates)target;
            EditorGUILayout.Space();
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Press Play, then pick a state here or with the buttons in the scene.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Playing", states.Current.ToString(), EditorStyles.boldLabel);
            var names = System.Enum.GetNames(typeof(RyuState));
            for (int i = 0; i < names.Length; i += 4)
            {
                EditorGUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + 4, names.Length); j++)
                    if (GUILayout.Button(names[j])) states.Play((RyuState)j);
                EditorGUILayout.EndHorizontal();
            }
            Repaint();
        }
    }
}
