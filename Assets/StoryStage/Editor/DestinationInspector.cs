using UnityEngine;
using UnityEditor;
using System.Linq;

namespace StoryStage.Editor
{
    [CustomEditor(typeof(StoryDestination))]
    public sealed class DestinationInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty P(string key)=>serializedObject.FindProperty(key);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(P("type"));
            if(EditorGUI.EndChangeCheck())P("target").stringValue="";
            var kind=(DestinationType)P("type").enumValueIndex;
            if(kind==DestinationType.Return)
                EditorGUILayout.HelpBox("Return to Caller — finish and hand control back to the calling script.",MessageType.Info);
            var field=P("target");
            if(kind==DestinationType.PlayStory)EditorGUILayout.PropertyField(P("story"));
            else if(kind==DestinationType.LoadScene)
            {
                var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(field.stringValue);
                EditorGUI.BeginChangeCheck();
                scene=(SceneAsset)EditorGUILayout.ObjectField("Scene",scene,typeof(SceneAsset),false);
                if(EditorGUI.EndChangeCheck())field.stringValue=scene?AssetDatabase.GetAssetPath(scene):"";
                if(scene&&!EditorBuildSettings.scenes.Any(s=>s.enabled&&s.path==field.stringValue))
                    EditorGUILayout.HelpBox("Enable this scene in Build Profiles.",MessageType.Warning);
            }
            else if(kind==DestinationType.CustomEvent)EditorGUILayout.PropertyField(field,new GUIContent("Signal key"));
            else if(kind!=DestinationType.Return)
            {
                string prefix=kind==DestinationType.MenuScreen?"menu.":"battle.";
                var items=StoryFields.Outcomes.Where(x=>x.Value.StartsWith(prefix)).ToList();
                if(items.Count>0)
                {
                    var names=new[]{"Choose…"}.Concat(items.Select(x=>x.Key)).ToArray();
                    int i=EditorGUILayout.Popup("Destination",1+items.FindIndex(x=>x.Value==prefix+field.stringValue),names);
                    if(i>0)field.stringValue=items[i-1].Value.Substring(prefix.Length);
                }
                else EditorGUILayout.PropertyField(field);
            }
            EditorGUILayout.PropertyField(P("transition"));
            if(P("transition").enumValueIndex==0)EditorGUILayout.PropertyField(P("direction"));
            if(kind==DestinationType.MenuScreen||kind==DestinationType.PlayStory)
                EditorGUILayout.PropertyField(P("allowPreview"));
            else if(kind!=DestinationType.Return)
                EditorGUILayout.HelpBox("Runs in gameplay only. Preview stops at End.",MessageType.Info);
            serializedObject.ApplyModifiedProperties();
            var issue=((StoryDestination)target).Issue;
            if(issue!=null)EditorGUILayout.HelpBox(issue,MessageType.Warning);
        }
    }
}
