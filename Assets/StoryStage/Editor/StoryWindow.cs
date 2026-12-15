using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StoryStage.Editor
{
    [CustomEditor(typeof(StoryGraph))]
    public sealed class StoryGraphInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if(GUILayout.Button("Open Story Stage",GUILayout.Height(34))) StoryWindow.Open((StoryGraph)target);
            DrawDefaultInspector();
        }
    }

    public sealed partial class StoryWindow : EditorWindow
    {
        [SerializeField] StoryGraph story;
        [SerializeField] string selected, query="";
        [SerializeField] int mode,ratio;
        [SerializeField] Vector2 pan=new Vector2(34,54);
        [SerializeField] float zoom=1;
        Vector2 scroll,writerScroll,navScroll;
        string dragged,linkFrom;
        int port;
        readonly HashSet<string> group=new HashSet<string>();
        HashSet<string> baseline;
        Vector2 anchor;
        Rect marquee;
        bool boxing,panning;
        int dragUndo=-1;
        bool Marked(Node n)=>selected==n.id||group.Contains(n.id);
        Node Pick => story ? story.Find(selected) : null;
        const float W=208;
        static readonly Color bg=Hex("151923"),card=Hex("252B39"),gold=Hex("F2C780"),muted=Hex("B0BECE");
        static Color Hex(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
        static Color Tone(Kind k)=>Hex(new[]{"75D9C0","FFBB79","BFA4FF","7DBDF6","EDD58B","EF969D"}[(int)k]);
        static void Text(Rect r,string value,Color color,int size=12,bool bold=false)
        {
            var style=new GUIStyle(EditorStyles.label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,clipping=TextClipping.Clip};
            style.normal.textColor=color;GUI.Label(r,value,style);
        }
        [UnityEditor.Callbacks.OnOpenAsset]
        static bool OpenStoryAsset(int instanceId, int line)
        {
            var graph = EditorUtility.InstanceIDToObject(instanceId) as StoryGraph;
            if (!graph) return false;

            Open(graph);
            return true;
        }

        [MenuItem("Window/Story Stage/Story Editor")]
        public static void Launch()=>Open(Selection.activeObject as StoryGraph);
        public static void Open(StoryGraph graph)
        {
            var w=GetWindow<StoryWindow>("Story Stage");
            w.minSize=new Vector2(880,510);
            if(graph)w.Bind(graph);
            w.Show();
        }
        void OnEnable(){Undo.undoRedoPerformed+=Refresh;}
        void OnDisable(){Undo.undoRedoPerformed-=Refresh;}
        void Refresh(){Repaint();}
        static void EndFieldEdit()
        {
            GUI.FocusControl(null);
            GUIUtility.keyboardControl=0;
            EditorGUIUtility.editingTextField=false;
        }
        void Bind(StoryGraph asset)
        {
            indices.Clear();group.Clear();story=asset;selected=asset?asset.entry:null;linkFrom=dragged=null;pan=new Vector2(30,60);zoom=.79f;
            scroll=writerScroll=Vector2.zero;query="";Repaint();
        }
        void Edit(string label,Action action)
        {
            Undo.RecordObject(story,label);action();EditorUtility.SetDirty(story);Repaint();
        }
        void Select(Node n,bool center=false)
        {
            group.Clear();selected=n?.id;activeLine=n==null?0:FrameIndex(n);scroll=Vector2.zero;
            if(n!=null&&center)pan=new Vector2(42,84)-n.position*zoom;
            if(Event.current!=null)EndFieldEdit();
            Repaint();
        }
        void Add(Kind kind,Vector2 point)
        {
            Edit("Add story node",()=>{
                var n=story.Add(kind,kind+" "+(story.nodes.Count+1),point);
                if(kind==Kind.Dialogue||kind==Kind.Choice)n.lines.Add(new Beat());
                if(kind==Kind.Choice)n.choices.AddRange(new[]{new Option{label="Yes"},new Option{label="No"}});
                if(!string.IsNullOrEmpty(linkFrom)&&story.Find(linkFrom)!=null && port<story.Find(linkFrom).Ports)
                    story.Find(linkFrom).Connect(port,n.id);
                linkFrom=null;Select(n);
            });
        }
        void Remove(Node n)
        {
            var ids=story.nodes.Where(x=>Marked(n)?Marked(x):x==n).Select(x=>x.id).ToHashSet();
            Edit("Delete story nodes",()=>{
                story.nodes.RemoveAll(x=>ids.Contains(x.id));
                foreach(var a in story.nodes)for(int i=0;i<a.Ports;i++)if(ids.Contains(a.Link(i)))a.Connect(i,null);
                if(ids.Contains(story.entry))story.entry=story.nodes.FirstOrDefault()?.id;
                Select(null);dragged=linkFrom=null;
            });
        }
        void Duplicate(Node n)
        {
            Edit("Duplicate node",()=>{
                var copy=JsonUtility.FromJson<Node>(JsonUtility.ToJson(n));copy.id=Guid.NewGuid().ToString("N");
                copy.title+=" copy";copy.position+=new Vector2(32,58);story.nodes.Add(copy);Select(copy);
            });
        }
        void OnGUI()
        {
            var full=new Rect(0,0,position.width,position.height);
            EditorGUI.DrawRect(full,bg);
            using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("  STORY  STAGE",EditorStyles.boldLabel,GUILayout.Width(106));
                var chosen=(StoryGraph)EditorGUILayout.ObjectField(story,typeof(StoryGraph),false,GUILayout.Width(172));
                if(chosen!=story){EndFieldEdit();Bind(chosen);}
                if(GUILayout.Button("New",EditorStyles.toolbarButton,GUILayout.Width(44)))Create();
                GUILayout.Space(8);
                int nextMode=GUILayout.Toolbar(mode,new[]{"Graph","Script","Stage","Checks"},EditorStyles.toolbarButton,GUILayout.Width(258));
                if(nextMode!=mode){EndFieldEdit();mode=nextMode;}
                GUILayout.FlexibleSpace();
                if(story)
                {
                    if(GUILayout.Button("Undo",EditorStyles.toolbarButton))Undo.PerformUndo();
                    if(GUILayout.Button("Save",EditorStyles.toolbarButton))AssetDatabase.SaveAssetIfDirty(story);
                    if(GUILayout.Button("▶  Play",EditorStyles.toolbarButton))Preview(null);
                    if(GUILayout.Button("From node",EditorStyles.toolbarButton))Preview(selected);
                }
            }
            if(!story){GUI.Label(new Rect(30,60,550,60),"Choose a Story asset above or click New to start.",EditorStyles.largeLabel);return;}
            float side=Mathf.Clamp(position.width*.29f,314,420);
            Rect nav=new Rect(0,22,157,position.height-22);
            Rect canvas=new Rect(157,22,position.width-157-side,position.height-22);
            Rect inspector=new Rect(canvas.xMax,22,side,canvas.height);
            EditorGUI.DrawRect(nav,Hex("202530"));EditorGUI.DrawRect(inspector,Hex("262B36"));
            GUILayout.BeginArea(nav);
            GUILayout.Space(10);
            GUILayout.Label("  STORY",EditorStyles.boldLabel);
            if(GUILayout.Button("Cast & settings"))Select(null);
            query=EditorGUILayout.TextField(query,EditorStyles.toolbarSearchField);
            navScroll=EditorGUILayout.BeginScrollView(navScroll);
            foreach(var n in story.nodes.ToArray())
            {
                if(!string.IsNullOrWhiteSpace(query)&&!(n.title+n.notes+n.chapter+string.Join(" ",n.lines.Select(l=>l.text))).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
                GUI.contentColor=Tone(n.kind);
                if(GUILayout.Button((story.entry==n.id?"▶ ":"")+n.title,n==Pick?EditorStyles.toolbarButton:EditorStyles.label))Select(n,true);
                GUI.contentColor=Color.white;
            }
            EditorGUILayout.EndScrollView();
            GUILayout.Label("  ADD NODE",EditorStyles.boldLabel);
            foreach(Kind k in Enum.GetValues(typeof(Kind)))
                if(GUILayout.Button("+  "+k))Add(k,((canvas.size-new Vector2(W,110))*.5f-pan)/zoom+Vector2.one*(story.nodes.Count%6)*15);
            GUILayout.Space(8);GUILayout.EndArea();
            // IMGUI numbers controls in draw order. Keep every inspector field
            // ahead of the changing graph/preview, even on repaint-only passes.
            GUILayout.BeginArea(inspector);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            float prev=EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth=102;
                Inspector();
            }
            finally
            {
                EditorGUIUtility.labelWidth=prev;
                EditorGUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            if(mode==0)Graph(canvas);
            else
            {
                GUILayout.BeginArea(canvas);writerScroll=EditorGUILayout.BeginScrollView(writerScroll);
                if(mode==1)Script();else if(mode==2)Stage(canvas.width-24);else Checks();
                EditorGUILayout.EndScrollView();GUILayout.EndArea();
            }
        }
        void Create()
        {
            string path=EditorUtility.SaveFilePanelInProject("New story","New story","asset","Choose a project folder");
            if(string.IsNullOrEmpty(path))return;
            var g=CreateInstance<StoryGraph>();g.title=System.IO.Path.GetFileNameWithoutExtension(path);
            g.storyId=Guid.NewGuid().ToString("N");
            var a=g.Add(Kind.Dialogue,"Opening",Vector2.zero);
            a.lines.Add(new Beat{text="Your first line."});
            a.next=g.Add(Kind.End,"Finish",new Vector2(295,0)).id;
            AssetDatabase.CreateAsset(g,path);Bind(g);
        }
        float H(Node n)=>77+Extra+22*n.Ports;
        Rect NodeRect(Node n)=>new Rect(pan+n.position*zoom,new Vector2(W,H(n))*zoom);
        Vector2 Port(Node n,int i)=>NodeRect(n).position+new Vector2(W,81+Extra+22*i)*zoom;
        Vector2 In(Node n)=>NodeRect(n).position+new Vector2(0,31)*zoom;
        static void Wire(Vector2 a,Vector2 b,Color c)
        {
            float bend=Mathf.Clamp(Mathf.Abs(a.x-b.x)*.5f,42,135);
            Handles.DrawBezier(a,b,a+Vector2.right*bend,b-Vector2.right*bend,c,null,2.5f);
        }
        void Graph(Rect area)
        {
            GUI.BeginGroup(area);
            var e=Event.current;var pos=e.mousePosition;
            bool inside=new Rect(Vector2.zero,area.size).Contains(pos);
            if(e.type==EventType.Repaint)
            {
                if(thumbnails)BuildFrames();
                Handles.BeginGUI();
                float pitch=28*zoom;
                for(float x=pan.x%pitch;x<area.width;x+=pitch)
                    for(float y=pan.y%pitch;y<area.height;y+=pitch) EditorGUI.DrawRect(new Rect(x,y,1.5f,1.5f),Hex("384052"));
                foreach(var n in story.nodes)for(int i=0;i<n.Ports;i++)
                {
                    var to=story.Find(n.Link(i));
                    if(to!=null)Wire(Port(n,i),In(to),Tone(n.kind)*.85f);
                }
                foreach(var n in story.nodes)
                {
                    Rect r=NodeRect(n);
                    if(!r.Overlaps(new Rect(Vector2.zero,area.size)))continue;
                    Color hue=Tone(n.kind);
                    EditorGUI.DrawRect(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),Marked(n)?gold:Hex("383F51"));
                    EditorGUI.DrawRect(r,card);
                    EditorGUI.DrawRect(new Rect(r.x,r.y,4*zoom,r.height),hue);
                    void Label(float y,string text,Color c,int size,bool bold=false)=>Text(new Rect(r.x+12*zoom,r.y+y*zoom,r.width-20*zoom,20*zoom),text,c,Mathf.Max(8,Mathf.RoundToInt(size*zoom)),bold);
                    Label(5,(story.entry==n.id?"START   /   ":"")+n.kind.ToString().ToUpperInvariant(),hue,10,true);
                    Label(25,n.title,Color.white,14,true);
                    Label(46,n.lines.Count>0?n.lines[FrameIndex(n)].text:n.kind==Kind.End?(n.destination?n.destination.name:string.IsNullOrEmpty(n.outcome)?"Return to Caller":n.outcome):n.kind==Kind.Actions?n.actions.Count+" actions":n.notes,muted,11);
                    if(thumbnails)DrawFrame(n,r);
                    Handles.color=hue;Handles.DrawSolidDisc(In(n),Vector3.forward,5);
                    for(int i=0;i<n.Ports;i++)
                    {
                        Label(70+Extra+22*i,"→  "+n.Port(i),hue,11);
                        Handles.DrawSolidDisc(Port(n,i),Vector3.forward,6);
                    }
                }
                var from=story.Find(linkFrom);
                if(from!=null&&port<from.Ports)Wire(Port(from,port),pos,gold);
                if(boxing)Handles.DrawSolidRectangleWithOutline(marquee,new Color(.96f,.78f,.5f,.14f),gold);
                Handles.EndGUI();
            }
            bool showPreviews=GUI.Toggle(new Rect(10,9,97,22),thumbnails,"Previews",EditorStyles.miniButton);
            if(showPreviews!=thumbnails){EndFieldEdit();thumbnails=showPreviews;}
            if(thumbnails)ratio=EditorGUI.Popup(new Rect(113,11,70,21),ratio,ratios);
            if(GUI.Button(new Rect(area.width-68,10,57,23),"Fit") && story.nodes.Count>0)
            {
                float minX=story.nodes.Min(n=>n.position.x),minY=story.nodes.Min(n=>n.position.y);
                float dx=story.nodes.Max(n=>n.position.x+W)-minX,dy=story.nodes.Max(n=>n.position.y+H(n))-minY;
                zoom=Mathf.Clamp(Mathf.Min((area.width-60)/dx,(area.height-85)/dy),.24f,1.2f);
                pan=(area.size-new Vector2(dx,dy)*zoom)/2-new Vector2(minX,minY)*zoom;
            }
            if(inside&&e.type==EventType.ScrollWheel)
            {
                float z=Mathf.Clamp(zoom*Mathf.Exp(-e.delta.y*.045f),.24f,1.45f);
                pan=pos-(pos-pan)*z/zoom;zoom=z;e.Use();Repaint();
            }
            if(inside&&e.type==EventType.MouseDown)
            {
                var hit=story.nodes.LastOrDefault(n=>NodeRect(n).Contains(pos)||Vector2.Distance(In(n),pos)<12);
                if(thumbnails && hit!=null && e.button==0 && e.clickCount==2 && hit.lines.Count>1 && FrameBox(NodeRect(hit)).Contains(pos))
                {
                    indices[hit.id]=(FrameIndex(hit)+1)%hit.lines.Count;
                    Select(hit);activeLine=FrameIndex(hit);
                }
                else if(e.button==1)
                {
                    var menu=new GenericMenu();
                    if(hit!=null)
                    {
                        menu.AddItem(new GUIContent("Duplicate"),false,()=>Duplicate(hit));
                        menu.AddItem(new GUIContent("Set as start"),false,()=>Edit("Start",()=>story.entry=hit.id));
                        menu.AddItem(new GUIContent("Delete"),false,()=>Remove(hit));
                    }
                    else foreach(Kind kind in Enum.GetValues(typeof(Kind)))menu.AddItem(new GUIContent("Add "+kind),false,()=>Add(kind,(pos-pan)/zoom));
                    menu.ShowAsContext();
                }
                else if(e.button==2 || (e.button==0&&e.alt))panning=true;
                else if(e.button==0)
                {
                    EndFieldEdit();
                    bool extend=e.shift||e.control||e.command;
                    linkFrom=null;
                    foreach(var n in story.nodes)for(int i=0;i<n.Ports;i++)if(Vector2.Distance(Port(n,i),pos)<12){linkFrom=n.id;port=i;}
                    if(linkFrom==null&&hit!=null)
                    {
                        if(extend)
                        {
                            if(Pick!=null)group.Add(selected);
                            if(!group.Add(hit.id)){group.Remove(hit.id);selected=group.FirstOrDefault();}
                            else selected=hit.id;
                        }
                        else if(!Marked(hit))Select(hit);
                        if(Marked(hit))dragged=hit.id;
                    }
                    else if(linkFrom==null)
                    {
                        boxing=true;anchor=pos;marquee=new Rect(pos,Vector2.zero);
                        if(!extend)Select(null);
                        if(Pick!=null)group.Add(selected);
                        baseline=new HashSet<string>(group);
                    }
                }
                e.Use();Repaint();
            }
            if(inside && e.type==EventType.KeyDown && GUIUtility.keyboardControl==0 && !EditorGUIUtility.editingTextField && GUIUtility.hotControl==0 && !boxing && dragged==null && linkFrom==null)
            {
                if(e.keyCode==KeyCode.Delete && Pick!=null){Remove(Pick);e.Use();}
                else if((e.control||e.command)&&e.keyCode==KeyCode.A)
                {
                    group.Clear();foreach(var n in story.nodes)group.Add(n.id);
                    selected=group.FirstOrDefault();e.Use();Repaint();
                }
            }
            if(e.type==EventType.MouseDrag && (boxing||panning||dragged!=null||linkFrom!=null))
            {
                if(boxing)
                {
                    marquee=Rect.MinMaxRect(Mathf.Min(anchor.x,pos.x),Mathf.Min(anchor.y,pos.y),Mathf.Max(anchor.x,pos.x),Mathf.Max(anchor.y,pos.y));
                    group.Clear();group.UnionWith(baseline);
                    foreach(var n in story.nodes)if(marquee.Overlaps(NodeRect(n)))group.Add(n.id);
                    selected=group.FirstOrDefault();
                }
                else if(dragged!=null)
                {
                    if(dragUndo<0){Undo.IncrementCurrentGroup();dragUndo=Undo.GetCurrentGroup();}
                    Undo.RecordObject(story,"Move story nodes");
                    foreach(var n in story.nodes)if(Marked(n))n.position+=e.delta/zoom;
                    EditorUtility.SetDirty(story);
                }
                else if(panning)pan+=e.delta;
                e.Use();Repaint();
            }
            if(e.rawType==EventType.MouseUp)
            {
                var from=story.Find(linkFrom);
                var to=story.nodes.LastOrDefault(n=>NodeRect(n).Contains(pos)||Vector2.Distance(In(n),pos)<16);
                if(from!=null && to!=null && port<from.Ports)Edit("Connect nodes",()=>from.Connect(port,to.id));
                if(dragUndo>=0)Undo.CollapseUndoOperations(dragUndo);
                dragUndo=-1;boxing=panning=false;linkFrom=dragged=null;Repaint();
            }
            Text(new Rect(12,area.height-26,area.width-16,20),"Drag to select   ·   Alt drag to pan   ·   Double-click preview for next line",muted,11);
            GUI.EndGroup();
        }
    }
}
