using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace StoryStage
{
    public sealed partial class StoryPlayer : MonoBehaviour
    {
        public static StoryPlayer Active { get; private set; }
        public StoryGraph Story {get;private set;}
        public Node Current {get;private set;}
        public int LineIndex {get;private set;}
        public bool Waiting {get;private set;}
        public string VisibleText => body ? body.text : "";
        public int Options => replies.Count;
        public bool IsPreview => host.preview;
        Playback host;
        StoryMemory memory;
        StageSkin skin;
        bool ownsSkin, finished, typing;
        int selection=-1;
        string resumeKey;
        readonly List<string> captions = new List<string>();
        AudioSource voice, music, spare, fx, ambience;
        readonly Dictionary<string,int> tokens = new Dictionary<string,int>();
        float musicGain=1;
        GameObject priorSelection;
        public static StoryPlayer Play(StoryGraph story,Playback settings=null)
        {
            if (!story || Active) return null;
            var root=new GameObject("Story Stage",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var player=root.AddComponent<StoryPlayer>();
            Active=player;
            player.Story=story;
            player.host=settings??new Playback();
            player.memory=player.host.memory.Copy();
            player.resumeKey="checkpoint."+story.Key;
            foreach(var f in story.defaults) if(player.memory.Read(f.key,null)==null) player.memory.Set(f.key,f.value);
            player.ownsSkin=!story.skin;
            player.skin=story.skin?story.skin:ScriptableObject.CreateInstance<StageSkin>();
            var events=UnityEngine.EventSystems.EventSystem.current;
            if(events){player.priorSelection=events.currentSelectedGameObject; events.SetSelectedGameObject(null);}
            player.Build();
            player.StartCoroutine(player.Safely(player.Run()));
            return player;
        }

        IEnumerator Safely(IEnumerator sequence)
        {
            // Walk nested enumerators so authoring errors release the modal overlay.
            var stack=new Stack<IEnumerator>();
            stack.Push(sequence);
            while(stack.Count>0 && !finished)
            {
                object value;
                try
                {
                    var step=stack.Peek();
                    if(!step.MoveNext()){stack.Pop();continue;}
                    value=step.Current;
                }
                catch(Exception ex){Debug.LogException(ex); Close(); yield break;}
                if(value is IEnumerator sub) stack.Push(sub);
                else yield return value;
            }
        }

        string Read(string key) => host.readGame?.Invoke(key) ?? memory.Read(key);
        string Format(string text)
        {
            string value=host.format?.Invoke(text??"")??text??"";
            return System.Text.RegularExpressions.Regex.Replace(value,@"\{\{([\w.\-]+)\}\}",m=>Read(m.Groups[1].Value));
        }
        void Save()
        {
            if(!host.preview) host.save?.Invoke(memory.Copy());
        }
        public void Close(string outcome=null)
        {
            if(finished) return;
            finished=true;
            if(Active==this) Active=null;
            var callback=host.finish;
            if(!host.keepUntilUnload)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
            else GetComponent<GraphicRaycaster>().enabled=false;
            var events=UnityEngine.EventSystems.EventSystem.current;
            if(events && priorSelection && priorSelection.activeInHierarchy) events.SetSelectedGameObject(priorSelection);
            callback?.Invoke(outcome);
        }
        void OnDestroy()
        {
            if(Active==this) Active=null;
            if(ownsSkin && skin) Destroy(skin);
            if(gradient) Destroy(gradient);
        }
        public void Choose(int i)
        {
            if(typing){typing=false;return;}
            if(Waiting && selection<0 && i>=0 && i<captions.Count) selection=i;
        }
        IEnumerator Run()
        {
            yield return null;
            var node=Story.Find(host.start)??Story.Find(memory.Read(resumeKey,""))??Story.Find(Story.entry);
            int automatic=0;
            while(node!=null)
            {
                Current=node;
                string next=node.next;
                if(++automatic>128){Debug.LogError("Story Stage stopped an automatic loop at "+node.title);Close();yield break;}
                switch(node.kind)
                {
                    case Kind.End:
                        memory.Set(resumeKey,"");
                        memory.Set("seen."+Story.Key,"1");
                        Save();
                        host.destination=node.destination;
                        host.memory=memory.Copy();
                        Close(node.destination?node.destination.Outcome:node.outcome??"");
                        yield break;
                    case Kind.Checkpoint:
                        memory.Set(resumeKey,next);
                        Save();
                        break;
                    case Kind.Condition:
                        next=node.Branch(Read);
                        break;
                    case Kind.Actions:
                        yield return Group(node.actions);
                        break;
                    case Kind.Dialogue:
                    case Kind.Choice:
                        var choices=node.kind==Kind.Choice ? node.choices.Where(o=>o.requires.TrueForAll(r=>r.Matches(Read(r.key)))).ToList() : null;
                        if(choices!=null && choices.Count==0){Debug.LogWarning("No available replies at "+node.title); Close();yield break;}
                        int count=Mathf.Max(node.lines.Count,choices!=null?1:0);
                        for(int i=0;i<count;i++)
                        {
                            automatic=0;
                            LineIndex=i;
                            var beat=node.lines.Count>0?node.lines[i]:new Beat{text=node.title};
                            var options=i==count-1?choices:null;
                            yield return Present(beat,options);
                            if(options!=null)
                            {
                                var selected=options[selection];
                                memory.Set(selected.key,selected.value);
                                next=selected.target;
                            }
                        }
                        break;
                }
                node=Story.Find(next);
            }
            Debug.LogWarning("Story Stage reached an unconnected exit.");
            Close();
        }

        IEnumerator Present(Beat line,List<Option> options)
        {
            Waiting=false;
            selection=-1;
            ClearButtons();
            yield return Group(line.cues.Where(c=>c.timing==Timing.Before).ToList());
            if(line.actor)
            {
                var actor=Actor(line.actor);
                if(!actor.visible)
                {
                    var visible=actors.Values.Where(x=>x.visible).ToList();
                    if(visible.Count==1 && Mathf.Approximately(visible[0].position.x,.5f))visible[0].position.x=.27f;
                    Show(actor,new Vector2(visible.Count==0?.5f:.73f,0),1);
                }
                Pose(actor,line.expression);
                Focus(line.actor);
            }
            else Focus(null);
            captions.Clear();
            if(options==null) captions.Add(string.IsNullOrWhiteSpace(line.reply)?"Continue   ›":Format(line.reply));
            else captions.AddRange(options.Select(o=>Format(o.label)));
            Display(line,Format(line.text),Format(line.translation));
            if(line.voice){voice.Stop();voice.clip=line.voice;voice.Play();}
            bool duringDone=false;
            StartCoroutine(Safely(During(line,()=>duringDone=true)));
            float speed=line.speed>0?line.speed:skin.lettersPerSecond;
            typing=speed>0&&!host.reducedMotion;
            float progress=0;
            int length=body.textInfo.characterCount;
            while(typing && progress<length)
            {
                int previous=(int)progress;
                progress+=Time.unscaledDeltaTime*speed;
                body.maxVisibleCharacters=(int)progress;
                if(line.actor && line.actor.voiceBlip && !line.voice && previous/3!=(int)progress/3)
                {voice.pitch=line.actor.pitch;voice.PlayOneShot(line.actor.voiceBlip,.35f);}
                yield return null;
            }
            typing=false;
            body.maxVisibleCharacters=int.MaxValue;
            if(line.actor&&!string.IsNullOrEmpty(line.afterTyping))Pose(Actor(line.actor),line.afterTyping);
            while(!duringDone) yield return null;
            Waiting=true;
            buttons.alpha=1;
            buttons.interactable=buttons.blocksRaycasts=true;
            if(replies.Count>0 && UnityEngine.EventSystems.EventSystem.current) replies[0].Select();
            while(selection<0) yield return null;
            Waiting=false;
            buttons.interactable=buttons.blocksRaycasts=false;
            voice.Stop(); voice.pitch=1;
            yield return Group(line.cues.Where(c=>c.timing==Timing.After).ToList());
        }
        IEnumerator During(Beat beat,Action done)
        {
            yield return Group(beat.cues.Where(c=>c.timing==Timing.During).ToList());
            done();
        }
        IEnumerator Group(List<Cue> cues)
        {
            for(int i=0;i<cues.Count;)
            {
                int pending=0;
                do {
                    pending++;
                    StartCoroutine(Safely(Perform(cues[i++],()=>pending--)));
                } while(i<cues.Count && cues[i].parallel);
                while(pending>0) yield return null;
            }
        }
    }
}
