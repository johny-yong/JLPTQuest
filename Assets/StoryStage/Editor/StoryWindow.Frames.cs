using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace StoryStage.Editor
{
    public sealed partial class StoryWindow
    {
        [SerializeField] bool thumbnails=true;
        static readonly string[] ratios={"9:16","4:3","16:9","21:9"};
        static readonly float[] aspects={9f/16,4f/3,16f/9,21f/9};
        float Extra=>thumbnails?117:0;
        readonly Dictionary<string,int> indices=new Dictionary<string,int>();
        int FrameIndex(Node n)=>indices.TryGetValue(n.id,out int i)?Mathf.Clamp(i,0,Mathf.Max(0,n.lines.Count-1)):0;
        Rect FrameBox(Rect r)=>new Rect(r.x+8*zoom,r.y+68*zoom,(W-16)*zoom,108*zoom);

        struct Figure
        {
            public Vector2 pos;
            public float scale;
            public string pose;
            public bool flip;
        }
        sealed class Frame
        {
            public Texture2D backdrop;
            public ActorProfile focus;
            public Dictionary<ActorProfile,Figure> cast=new Dictionary<ActorProfile,Figure>();
            public Frame Copy()=>new Frame{backdrop=backdrop,focus=focus,cast=new Dictionary<ActorProfile,Figure>(cast)};
            public bool Same(Frame b)=>focus==b.focus && backdrop==b.backdrop && cast.Count==b.cast.Count &&
                cast.All(k=>b.cast.TryGetValue(k.Key,out var v)&&v.Equals(k.Value));
            public void Apply(Cue c)
            {
                if(c.effect==Effect.Background){backdrop=c.background;return;}
                if(!c.actor)return;
                if(c.effect==Effect.Exit){cast.Remove(c.actor);return;}
                if(!cast.TryGetValue(c.actor,out var f)&&c.effect!=Effect.Enter)return;
                switch(c.effect)
                {
                    case Effect.Enter:f.pos=c.position;f.scale=c.amount;break;
                    case Effect.Move:f.pos=c.position;break;
                    case Effect.Scale:f.scale=c.amount;break;
                    case Effect.Flip:f.flip=!f.flip;break;
                    case Effect.Focus:focus=c.actor;break;
                }
                if((c.effect==Effect.Enter||c.effect==Effect.Expression)&&!string.IsNullOrEmpty(c.expression))f.pose=c.expression;
                cast[c.actor]=f;
            }
            public void Line(Beat b)
            {
                foreach(var c in b.cues)if(c.timing==Timing.Before)Apply(c);
                focus=b.actor;
                if(focus)
                {
                    if(!cast.TryGetValue(focus,out var f))
                    {
                        if(cast.Count==1)
                        {
                            var key=cast.Keys.First();var other=cast[key];
                            if(Mathf.Approximately(other.pos.x,.5f)){other.pos.x=.27f;cast[key]=other;}
                        }
                        f=new Figure{pos=new Vector2(cast.Count==0?.5f:.73f,0),scale=1};
                    }
                    if(!string.IsNullOrEmpty(b.expression))f.pose=b.expression;
                    cast[focus]=f;
                }
                foreach(var c in b.cues)if(c.timing==Timing.During)Apply(c);
            }
        }

        readonly Dictionary<Node,Frame> frames=new Dictionary<Node,Frame>();
        readonly HashSet<Node> varied=new HashSet<Node>();
        void BuildFrames()
        {
            frames.Clear();varied.Clear();
            var seen=new Dictionary<Node,Frame>();
            var queue=new Queue<(Node,Frame)>();
            var entry=story.Find(story.entry);
            if(entry!=null)queue.Enqueue((entry,new Frame{backdrop=story.background}));
            foreach(var seed in story.nodes)
            {
                if(queue.Count==0&&!seen.ContainsKey(seed))queue.Enqueue((seed,new Frame{backdrop=story.background}));
                while(queue.Count>0)
                {
                    var (n,input)=queue.Dequeue();
                    bool first=!seen.TryGetValue(n,out var previous);
                    if(!first && (previous.Same(input)||!varied.Add(n)))continue;
                    if(first)seen[n]=input;
                    var f=input.Copy();
                    if(n.kind==Kind.Actions)foreach(var c in n.actions)f.Apply(c);
                    if(first)frames[n]=f.Copy();
                    if(n.kind==Kind.Dialogue||n.kind==Kind.Choice)
                        for(int i=0;i<n.lines.Count;i++)
                        {
                            var b=n.lines[i];f.Line(b);
                            if(first&&i==FrameIndex(n))frames[n]=f.Copy();
                            if(b.actor&&!string.IsNullOrEmpty(b.afterTyping))f.Apply(new Cue{actor=b.actor,effect=Effect.Expression,expression=b.afterTyping});
                            foreach(var c in b.cues)if(c.timing==Timing.After)f.Apply(c);
                        }
                    for(int i=0;i<n.Ports;i++)
                    {
                        var next=story.Find(n.Link(i));
                        if(next!=null)queue.Enqueue((next,f));
                    }
                }
            }
        }

        static Rect FigureRect(ActorProfile actor,Figure f,Sprite sprite,float w,float h)
        {
            float baseY=w/h>1.18f?.205f:.174f;
            float layer=h*(.922f-baseY);
            float full=layer*f.scale;
            float height=full*Mathf.Lerp(.87f,1,Mathf.InverseLerp(.48f,1.04f,w/layer));
            float width=height*sprite.rect.width/sprite.rect.height;
            var position=actor.StagePosition(f.pos);
            return new Rect(w*position.x-width/2,h*(1-baseY)-position.y*layer-(full-height)*.76f-height,width,height);
        }
        void DrawFrame(Node n,Rect cardRect)
        {
            var box=FrameBox(cardRect);
            EditorGUI.DrawRect(box,bg);
            float aspect=aspects[ratio],h=Mathf.Min(box.height,box.width/aspect),w=h*aspect;
            var area=new Rect(box.center.x-w/2,box.center.y-h/2,w,h);
            var f=frames[n];
            // This thumbnail is paint only. BeginGroup allocates a control ID
            // that would be absent on mouse and keyboard events.
            GUI.BeginClip(area);
            if(f.backdrop)GUI.DrawTexture(new Rect(0,0,w,h),f.backdrop,ScaleMode.ScaleAndCrop);
            foreach(var pair in f.cast.OrderBy(p=>p.Key==f.focus))
            {
                var spr=pair.Key.Still(pair.Value.pose);if(!spr)continue;
                var uv=spr.rect;
                uv.x/=spr.texture.width;uv.width/=spr.texture.width;uv.y/=spr.texture.height;uv.height/=spr.texture.height;
                if(pair.Value.flip){uv.x+=uv.width;uv.width=-uv.width;}
                var old=GUI.color;
                if(f.focus && pair.Key!=f.focus)GUI.color=new Color(.62f,.62f,.62f);
                GUI.DrawTextureWithTexCoords(FigureRect(pair.Key,pair.Value,spr,w,h),spr.texture,uv);
                GUI.color=old;
            }
            EditorGUI.DrawRect(PanelRect(n,w,h),new Color(.035f,.05f,.09f,.84f));
            GUI.EndClip();
            if(n.lines.Count>1)Text(new Rect(box.x+2,box.yMax-17,48,17),$"{FrameIndex(n)+1}/{n.lines.Count}",Color.white,10,true);
            if(varied.Contains(n))Text(new Rect(box.x+2,box.y,90,18),"Varies",gold,10,true);
        }
        Rect PanelRect(Node n,float w,float h)
        {
            float aspect=w/h;
            bool wide=aspect>1.18f;
            int count=n.kind==Kind.Choice?Mathf.Max(1,n.choices.Count):1;
            int cols=wide?Mathf.Min(count,3):count<=3?1:2;
            int rows=(count+cols-1)/cols;
            float panel=wide?.211f:Mathf.Clamp(.188f*aspect+.045f,.139f,.232f);
            float bottom=(wide?.038f:.029f)+Mathf.Min(.094f,.24f/rows,aspect*.103f)*rows+.014f;
            float edge=wide?Mathf.Max(.065f,(1-2f/aspect)*.5f):.045f;
            return new Rect(w*edge,h*(1-bottom-panel),w*(1-2*edge),h*panel);
        }
    }
}
