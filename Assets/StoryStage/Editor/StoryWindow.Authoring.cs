using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StoryStage.Editor
{
    public sealed partial class StoryWindow
    {
        string paste="";
        int activeLine;
        ActorProfile moving;
        Cue movingCue;
        Vector2 grabOffset;
        [SerializeField] List<Fact> simulated = new List<Fact>();
        [SerializeField] List<string> openFolds = new List<string>();

        /*
            Which rows are open lives here instead of Unity's own expanded flags, so nothing outside this window can shut them.
            Keys use the node's id rather than its index, so they survive nodes being added or removed.
        */
        string FoldKey(SerializedProperty p)
        {
            var path=p.propertyPath;
            const string head="nodes.Array.data[";
            if(path.StartsWith(head))
            {
                int close=path.IndexOf(']');
                if(int.TryParse(path.Substring(head.Length,close-head.Length),out int i)&&i<story.nodes.Count)return story.nodes[i].id+path.Substring(close+1);
            }
            return path;
        }
        void SetOpen(SerializedProperty p,bool open)
        {
            EndFieldEdit();
            var key=FoldKey(p);
            if(!open)openFolds.Remove(key);
            else if(!openFolds.Contains(key))openFolds.Add(key);
        }
        //Drawn as a toggle so it never grabs keyboard focus, a stray arrow or Enter key while editing used to close it
        bool FoldRow(SerializedProperty p,string label)
        {
            bool open=openFolds.Contains(FoldKey(p));
            var rect=EditorGUILayout.GetControlRect(false,18,EditorStyles.foldout,GUILayout.MinWidth(40));
            bool now=GUI.Toggle(rect,open,label,EditorStyles.foldout);
            if(now!=open)SetOpen(p,now);
            return now;
        }
        //Open rows follow their item when a list is reordered, instead of staying on the same slot number
        void Reindex(SerializedProperty list,Func<int,int> map)
        {
            EndFieldEdit();
            string prefix=FoldKey(list)+".Array.data[";
            var moved=new List<string>();
            for(int k=openFolds.Count-1;k>=0;k--)
            {
                var key=openFolds[k];
                if(!key.StartsWith(prefix))continue;
                int close=key.IndexOf(']',prefix.Length);
                if(close<0||!int.TryParse(key.Substring(prefix.Length,close-prefix.Length),out int i))continue;
                openFolds.RemoveAt(k);
                int to=map(i);
                if(to>=0)moved.Add(prefix+to+key.Substring(close));
            }
            foreach(var key in moved)if(!openFolds.Contains(key))openFolds.Add(key);
        }
        static string Shorten(string text,int max=46)
        {
            text=(text??"").Replace('\n',' ');
            return text.Length<=max?text:text.Substring(0,max-1)+"…";
        }
        static void Field(SerializedProperty root,string key,string label=null)
        {
            var p=root.FindPropertyRelative(key);
            EditorGUILayout.PropertyField(p,new GUIContent(label??p.displayName,p.tooltip),true);
        }
        void ActorField(SerializedProperty item)
        {
            var p=item.FindPropertyRelative("actor");
            var actors=story.cast.Where(a=>a).Distinct().ToList();
            var current=p.objectReferenceValue as ActorProfile;
            if(current&&!actors.Contains(current))actors.Add(current);
            string[] labels=new[]{"Narrator"}.Concat(actors.Select(a=>a.displayName)).ToArray();
            int index=EditorGUILayout.Popup("Speaker",actors.IndexOf(current)+1,labels);
            var chosen=index==0?null:actors[index-1];
            if(chosen!=current)
            {
                EndFieldEdit();
                p.objectReferenceValue=chosen;
            }
            var actor=p.objectReferenceValue as ActorProfile;
            if(!actor)return;
            var names=new[]{"Keep pose"}.Concat(actor.Expressions.Where(x=>x!=null&&!string.IsNullOrWhiteSpace(x.name)).Select(x=>x.name).Distinct()).ToArray();
            var pose=item.FindPropertyRelative("expression");
            void Choose(string label, SerializedProperty field)
            {
                int index = string.IsNullOrEmpty(field.stringValue) ? 0 : Array.IndexOf(names, field.stringValue);
                // Opening a graph with a missing or temporarily unlinked pose must not erase its key.
                var options = names;
                if (index < 0)
                {
                    index = names.Length;
                    options = names.Concat(new[] { "Missing / " + field.stringValue }).ToArray();
                }
                int choice = EditorGUILayout.Popup(label, index, options);
                if (choice != index) field.stringValue = choice == 0 ? "" : names[choice];
            }
            Choose("Expression", pose);
            var after = item.FindPropertyRelative("afterTyping");
            if (after != null) Choose("After typing", after);
        }
        void Cues(SerializedProperty list,bool timing)
        {
            for(int i=0;i<list.arraySize;i++)
            {
                var p=list.GetArrayElementAtIndex(i);
                var type=p.FindPropertyRelative("effect");
                bool open;
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        open=FoldRow(p,(i+1)+"  "+type.enumDisplayNames[type.enumValueIndex]);
                        if(i>0 && GUILayout.Button("↑",GUILayout.Width(27))){int at=i;list.MoveArrayElement(at,at-1);Reindex(list,x=>x==at?at-1:x==at-1?at:x);return;}
                        if(GUILayout.Button("−",GUILayout.Width(27))){int at=i;list.DeleteArrayElementAtIndex(at);Reindex(list,x=>x==at?-1:x>at?x-1:x);return;}
                    }
                    if(!open) continue;
                    EditorGUI.BeginChangeCheck();
                    Field(p,"effect");
                    if(EditorGUI.EndChangeCheck())EndFieldEdit();
                    var k=(Effect)type.enumValueIndex;
                    if(timing)Field(p,"timing");
                    if(i>0)Field(p,"parallel","With previous");
                    Field(p,"delay");
                    if(k<=Effect.StopMusic) Field(p,"seconds");
                    if(k<=Effect.Scale)ActorField(p);
                    if(k==Effect.Enter||k==Effect.Move||k==Effect.Illustration||k==Effect.Emote||k==Effect.Pan)
                    {
                        Field(p,"position");
                        if(k!=Effect.Pan)
                        {
                            using(new EditorGUILayout.HorizontalScope())
                            {
                                float y=k==Effect.Enter||k==Effect.Move?0:.55f;
                                foreach(string slot in new[]{"Left","Center","Right"})
                                    if(GUILayout.Button(slot))p.FindPropertyRelative("position").vector2Value=new Vector2(slot=="Left"?.26f:slot=="Right"?.74f:.5f,y);
                            }
                        }
                    }
                    if(k==Effect.Enter||k==Effect.Scale||k==Effect.Zoom||k==Effect.Emote||k==Effect.Illustration||
                       k==Effect.CameraShake||k==Effect.Particles||k==Effect.Jump||k==Effect.Bow||k==Effect.Laugh||k==Effect.Shake||
                       k==Effect.Sound||k==Effect.Volume||k==Effect.Music||k==Effect.Ambience)Field(p,"amount");
                    if(k==Effect.Background)Field(p,"background");
                    if(k==Effect.Illustration||k==Effect.Emote||k==Effect.Particles)Field(p,"sprite");
                    if(k==Effect.Particles)Field(p,"prefab");
                    if(k==Effect.Emote||k==Effect.Flash||k==Effect.Fade||k==Effect.Illustration||k==Effect.Particles)Field(p,"color");
                    if(k==Effect.Emote)Field(p,"value","Symbol");
                    if(k==Effect.Music||k==Effect.Sound||k==Effect.Ambience||k==Effect.Voice)Field(p,"audio");
                    if(k>=Effect.Set){Field(p,"key");Field(p,"value");}
                    if(k==Effect.RewardOnce)Field(p,"rewardId");
                }
            }
            if(GUILayout.Button("+  Action"))
            {
                int i=list.arraySize++;
                var p=list.GetArrayElementAtIndex(i);
                p.boxedValue=new Cue();SetOpen(p,true);
            }
        }
        void Lines(SerializedProperty lines,bool simple)
        {
            for(int i=0;i<lines.arraySize;i++)
            {
                var p=lines.GetArrayElementAtIndex(i);
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    bool open=true;
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        int at=i;
                        if(simple)GUILayout.Label("Line "+(i+1),EditorStyles.boldLabel);
                        else open=FoldRow(p,(i+1)+"   "+Shorten(p.FindPropertyRelative("text").stringValue));
                        if(i>0&&GUILayout.Button("↑",GUILayout.Width(26))){lines.MoveArrayElement(at,at-1);Reindex(lines,x=>x==at?at-1:x==at-1?at:x);return;}
                        if(i<lines.arraySize-1&&GUILayout.Button("↓",GUILayout.Width(26))){lines.MoveArrayElement(at,at+1);Reindex(lines,x=>x==at?at+1:x==at+1?at:x);return;}
                        if(GUILayout.Button("+",GUILayout.Width(26))){Reindex(lines,x=>x>at?x+1:x);lines.InsertArrayElementAtIndex(at+1);var insert=lines.GetArrayElementAtIndex(at+1);insert.boxedValue=new Beat();SetOpen(insert,true);return;}
                        if(GUILayout.Button("−",GUILayout.Width(26))){lines.DeleteArrayElementAtIndex(at);Reindex(lines,x=>x==at?-1:x>at?x-1:x);return;}
                    }
                    if(!open)continue;
                    ActorField(p);Field(p,"text","Dialogue");Field(p,"reply","Continue text");
                    if(!simple)
                    {
                        Field(p,"translation");Field(p,"voice");Field(p,"speed","Letters / sec");
                        Cues(p.FindPropertyRelative("cues"),true);
                    }
                }
            }
            if(GUILayout.Button("+  Line"))
            {
                var p=lines.GetArrayElementAtIndex(lines.arraySize++);
                p.boxedValue=new Beat();SetOpen(p,true);
            }
        }
        void Destination(SerializedProperty p,string label)
        {
            var names=new[]{"Unconnected"}.Concat(story.nodes.Select(n=>n.title)).ToArray();
            int old=story.nodes.FindIndex(n=>n.id==p.stringValue)+1;
            int i=EditorGUILayout.Popup(label,old,names);
            if(i!=old)p.stringValue=i==0?"":story.nodes[i-1].id;
        }
        void Inspector()
        {
            var so=new SerializedObject(story);
            var n=Pick;
            if(n==null)
            {
                GUILayout.Label("Story settings",EditorStyles.boldLabel);
                foreach(var key in new[]{"title","storyId","skin","background","cast","defaults"}) EditorGUILayout.PropertyField(so.FindProperty(key),true);
                Destination(so.FindProperty("entry"),"Start");
                EditorGUILayout.HelpBox("Read variables in dialogue with {{key}}. Values start at 0 unless defined above.",MessageType.Info);
            }
            else
            {
                var p=so.FindProperty("nodes").GetArrayElementAtIndex(story.nodes.IndexOf(n));
                GUILayout.Label(n.kind.ToString().ToUpperInvariant(),EditorStyles.boldLabel);
                Field(p,"title");Field(p,"chapter");Field(p,"notes");
                if(n.kind==Kind.Dialogue||n.kind==Kind.Choice) Lines(p.FindPropertyRelative("lines"),false);
                if(n.kind==Kind.Condition)
                {
                    EditorGUILayout.HelpBox("Pick a value with ▼ or type a variable. Use 1 for true and 0 for false. Leave Match any off to require every rule.",MessageType.Info);
                    Field(p,"any","Match any");Field(p,"rules");
                }
                if(n.kind==Kind.Actions)Cues(p.FindPropertyRelative("actions"),false);
                if(n.kind==Kind.End)
                {
                    GUILayout.Label("On completion",EditorStyles.boldLabel);
                    var destination=p.FindPropertyRelative("destination");
                    EditorGUILayout.PropertyField(destination);
                    var asset=destination.objectReferenceValue as StoryDestination;
                    var outcome=p.FindPropertyRelative("outcome");
                    if(!asset)StoryFields.Select(EditorGUILayout.GetControlRect(),outcome,true);
                    if(asset ? asset.type==DestinationType.Return : string.IsNullOrEmpty(outcome.stringValue))
                        EditorGUILayout.HelpBox("Return to Caller — the script that started this conversation decides what happens next.",MessageType.Info);
                    else if(asset)
                        EditorGUILayout.HelpBox(ObjectNames.NicifyVariableName(asset.type.ToString())+" → "+
                            (asset.type==DestinationType.PlayStory?(asset.story?asset.story.name:"Choose a story"):asset.target)+
                            "\nThis asset overrides the outcome field.",MessageType.Info);
                }
                if(n.kind==Kind.Choice)
                {
                    var opts=p.FindPropertyRelative("choices");
                    for(int i=0;i<opts.arraySize;i++)
                    {
                        var o=opts.GetArrayElementAtIndex(i);
                        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        {
                            Field(o,"label","Reply "+(i+1));Destination(o.FindPropertyRelative("target"),"Go to");
                            Field(o,"key","Remember as");Field(o,"value");Field(o,"requires");
                            if(GUILayout.Button("Remove reply")){EndFieldEdit();opts.DeleteArrayElementAtIndex(i);break;}
                        }
                    }
                    if(GUILayout.Button("+  Reply")){EndFieldEdit();opts.GetArrayElementAtIndex(opts.arraySize++).boxedValue=new Option();}
                }
                else if(n.kind!=Kind.End)Destination(p.FindPropertyRelative("next"),n.kind==Kind.Condition?"If true":"Next");
                if(n.kind==Kind.Condition)Destination(p.FindPropertyRelative("otherwise"),"If false");
                if(n.kind==Kind.Checkpoint)EditorGUILayout.HelpBox("Save variables and resume at the next node. Place a stage setup there.",MessageType.Info);
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("Set start"))Edit("Start",()=>story.entry=n.id);
                    if(GUILayout.Button("Duplicate"))Duplicate(n);
                    if(GUILayout.Button("Delete")){Remove(n);return;}
                }
            }
            if(so.ApplyModifiedProperties())Repaint();
            GUILayout.Space(13);
            GUILayout.Label("Preview variables",EditorStyles.boldLabel);
            var window=new SerializedObject(this);
            EditorGUILayout.PropertyField(window.FindProperty("simulated"),new GUIContent("Overrides"),true);
            window.ApplyModifiedPropertiesWithoutUndo();
        }
        void Script()
        {
            GUILayout.Label("MANUSCRIPT",EditorStyles.boldLabel);
            var so=new SerializedObject(story);
            for(int i=0;i<story.nodes.Count;i++)
            {
                var n=story.nodes[i];if(n.kind!=Kind.Dialogue&&n.kind!=Kind.Choice)continue;
                if(!string.IsNullOrEmpty(query)&&!(n.title+string.Join(" ",n.lines.Select(b=>b.text))).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
                if(GUILayout.Button(n.title,EditorStyles.toolbarButton))Select(n);
                Lines(so.FindProperty("nodes").GetArrayElementAtIndex(i).FindPropertyRelative("lines"),true);
                foreach(var o in n.choices)GUILayout.Label("   ↳  "+o.label+"   →   "+story.Find(o.target)?.title);
                GUILayout.Space(10);
            }
            so.ApplyModifiedProperties();
            if(Pick==null||!(Pick.kind==Kind.Dialogue||Pick.kind==Kind.Choice))return;
            GUILayout.Label("Paste into "+Pick.title+"   ·   one Speaker: line per row");
            paste=EditorGUILayout.TextArea(paste,GUILayout.MinHeight(76));
            if(GUILayout.Button("Append lines"))Edit("Paste script",()=>{
                foreach(string row in paste.Split('\n'))
                {
                    if(string.IsNullOrWhiteSpace(row))continue;
                    int sep=row.IndexOf(':');
                    var actor=sep>0?story.cast.Find(a=>a&&a.displayName.Equals(row.Substring(0,sep).Trim(),StringComparison.OrdinalIgnoreCase)):null;
                    Pick.lines.Add(new Beat{actor=actor,text=(actor?row.Substring(sep+1):row).Trim()});
                }
                paste="";
            });
        }
        void Stage(float width)
        {
            ratio=GUILayout.Toolbar(ratio,new[]{"9:16","4:3","16:9","21:9"});
            var aspect=new[]{.5625f,4f/3,16f/9,21f/9}[ratio];
            float h=Mathf.Min(position.height-158,width/aspect),w=h*aspect;
            var rect=GUILayoutUtility.GetRect(width,h);
            rect.x+=(rect.width-w)*.5f;rect.width=w;
            EditorGUI.DrawRect(rect,bg);
            var node=Pick;
            if(node==null){GUILayout.Label("Select a node to block a scene.");return;}
            activeLine=Mathf.Clamp(activeLine,0,Mathf.Max(0,node.lines.Count-1));
            indices[node.id]=activeLine;
            BuildFrames();
            var frame=frames[node];
            if(frame.backdrop)GUI.DrawTexture(rect,frame.backdrop,ScaleMode.ScaleAndCrop);
            var beat=node.lines.Count>0?node.lines[activeLine]:null;
            var list=node.kind==Kind.Actions?node.actions:beat?.cues;
            GUI.BeginGroup(rect);
            var e=Event.current;
            float layer=h*(.922f-(aspect>1.18f?.205f:.174f));
            ActorProfile hit=null;
            foreach(var pair in frame.cast.OrderBy(k=>k.Key==frame.focus))
            {
                var spr=pair.Key.Still(pair.Value.pose);if(!spr)continue;
                var dest=FigureRect(pair.Key,pair.Value,spr,w,h);
                var uv=spr.rect;uv.x/=spr.texture.width;uv.width/=spr.texture.width;uv.y/=spr.texture.height;uv.height/=spr.texture.height;
                if(pair.Value.flip){uv.x+=uv.width;uv.width=-uv.width;}
                var old=GUI.color;
                if(frame.focus && pair.Key!=frame.focus)GUI.color=new Color(.62f,.62f,.62f);
                GUI.DrawTextureWithTexCoords(dest,spr.texture,uv);
                GUI.color=old;
                if(dest.Contains(e.mousePosition))hit=pair.Key;
            }
            Vector2 pointer=new Vector2(e.mousePosition.x/w,-e.mousePosition.y/layer);
            if(list!=null&&hit&&e.type==EventType.MouseDown&&e.button==0)
            {
                moving=hit;grabOffset=frame.cast[hit].pos-pointer;
                movingCue=list.LastOrDefault(c=>c.actor==hit&&(c.effect==Effect.Move||c.effect==Effect.Enter)&&(beat==null||c.timing!=Timing.After));
                e.Use();
            }
            if(list!=null&&moving&&e.type==EventType.MouseDrag)
            {
                Edit("Position actor",()=>{
                    if(movingCue==null)
                    {
                        movingCue=new Cue{effect=Effect.Enter,actor=moving,amount=frame.cast[moving].scale,timing=Timing.Before,seconds=0};
                        list.Insert(0,movingCue);
                    }
                    var pos=pointer+grabOffset;
                    movingCue.position=new Vector2(Mathf.Clamp01(pos.x),Mathf.Clamp(pos.y,-.5f,1));
                });
                e.Use();
            }
            if(e.rawType==EventType.MouseUp){moving=null;movingCue=null;}
            var panel=PanelRect(node,w,h);
            EditorGUI.DrawRect(panel,new Color(.06f,.08f,.13f,.94f));
            Text(new Rect(panel.x+10,panel.y+3,panel.width-20,20),beat?.actor?beat.actor.displayName:node.title,gold,12,true);
            GUI.Label(new Rect(panel.x+10,panel.y+23,panel.width-20,panel.height-24),beat?.text??"",EditorStyles.wordWrappedLabel);
            GUI.EndGroup();
            if(beat!=null&&node.lines.Count>1)activeLine=EditorGUILayout.IntSlider("Line",activeLine+1,1,node.lines.Count)-1;
            indices[node.id]=activeLine;
            if(varied.Contains(node))GUILayout.Label("Positions vary by branch. Showing one route.");
            GUILayout.Label("Blocking preview · drag actors on this line. Play for full effects.",EditorStyles.wordWrappedMiniLabel);
            if(list==null)return;
            foreach(var actor in story.cast.Where(a=>a))
                if(GUILayout.Button("+ Stage "+actor.displayName))Edit("Stage actor",()=>list.Add(new Cue{effect=Effect.Enter,actor=actor}));
        }
        void Checks()
        {
            var issues=story.Validate();
            EditorGUILayout.HelpBox(issues.Count==0?"No structural issues found.":issues.Count+" items to review",issues.Count==0?MessageType.Info:MessageType.Warning);
            foreach(var issue in issues)if(GUILayout.Button(issue,EditorStyles.wordWrappedLabel))
            {var n=story.nodes.Find(x=>issue.StartsWith(x.title+" ·"));if(n!=null){Select(n,true);mode=0;}}
        }
        void Preview(string from)
        {
            AssetDatabase.SaveAssetIfDirty(story);
            StoryPreview.Request(story,from,simulated);
        }
    }
}
