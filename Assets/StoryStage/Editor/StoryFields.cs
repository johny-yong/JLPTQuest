using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StoryStage.Editor
{
    public static class StoryFields
    {
        public static readonly Dictionary<string,string> Sources=new Dictionary<string,string>();
        public static readonly Dictionary<string,string> Outcomes=new Dictionary<string,string>();
        public static void Select(Rect rect,SerializedProperty p,bool outcome=false)
        {
            rect.width-=27;
            EditorGUI.PropertyField(rect,p,GUIContent.none);
            rect.x+=rect.width+2;rect.width=25;
            if(!GUI.Button(rect,"▼"))return;
            var menu=new GenericMenu();
            var obj=p.serializedObject.targetObject;
            var path=p.propertyPath;
            void Add(string label,string value)
            {
                menu.AddItem(new GUIContent(label),p.stringValue==value,()=>{
                    var serialized=new SerializedObject(obj);
                    var field=serialized.FindProperty(path);
                    if(field==null)return;
                    field.stringValue=value;
                    serialized.ApplyModifiedProperties();
                });
            }
            Add(outcome?"Return to Caller":"None","");
            if(!outcome && obj is StoryGraph graph)
            {
                var names=graph.defaults.Select(d=>d.key)
                    .Concat(graph.nodes.SelectMany(n=>n.choices).Select(o=>o.key))
                    .Concat(graph.nodes.SelectMany(n=>n.actions.Concat(n.lines.SelectMany(l=>l.cues))).Select(c=>c.key));
                foreach(string name in names.Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct())Add("Story/"+name,name);
            }
            foreach(var pair in outcome?Outcomes:Sources)Add(pair.Key,pair.Value);
            menu.ShowAsContext();
        }
    }
    [CustomPropertyDrawer(typeof(Rule))]
    public class RuleDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)=>46;
        public override void OnGUI(Rect r,SerializedProperty property,GUIContent label)
        {
            int indent=EditorGUI.indentLevel;
            r=EditorGUI.IndentedRect(r);EditorGUI.indentLevel=0;
            r.height=20;
            StoryFields.Select(r,property.FindPropertyRelative("key"));
            r.y+=23;r.width=(r.width-5)*.5f;
            EditorGUI.PropertyField(r,property.FindPropertyRelative("test"),GUIContent.none);
            r.x+=r.width+5;
            EditorGUI.PropertyField(r,property.FindPropertyRelative("value"),GUIContent.none);
            EditorGUI.indentLevel=indent;
        }
    }
}
