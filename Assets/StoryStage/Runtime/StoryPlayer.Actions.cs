using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StoryStage
{
    public sealed partial class StoryPlayer
    {
        sealed class Performer
        {
            public ActorProfile data;
            public Image view;
            public ActorProfile.Pose pose;
            public float start, zoom=1, facing=1, light=1, target=1, angle, alpha=1;
            public Vector2 position,offset;
            public bool visible;
        }
        readonly Dictionary<ActorProfile,Performer> actors=new Dictionary<ActorProfile,Performer>();
        Performer Actor(ActorProfile profile)
        {
            if(actors.TryGetValue(profile,out var a))return a;
            var img=Pic(castLayer,profile.displayName,profile.portrait,Color.white);
            img.preserveAspect=true;
            img.rectTransform.pivot=new Vector2(.5f,0);
            a=new Performer{data=profile,view=img};
            actors.Add(profile,a);
            return a;
        }
        void Show(Performer a,Vector2 pos,float scale)
        {
            a.visible=true;a.position=pos;a.zoom=scale;a.alpha=1;
            a.view.enabled=true;
        }
        void Pose(Performer a,string key)
        {
            if(string.IsNullOrEmpty(key))return;
            var next = a.data.Find(key);
            if (next != null && next == a.pose && next.loop && next.loopStart > 0 && a.visible) return;
            a.pose=next;a.view.sprite=a.data.Still(key);a.start=Time.unscaledTime;
        }
        void Focus(ActorProfile focus)
        {
            foreach(var p in actors.Values)p.target=!focus || p.data==focus?1:.62f;
            if(focus)Actor(focus).view.transform.SetAsLastSibling();
        }
        void TickActors()
        {
            foreach(var a in actors.Values)
            {
                var rect=a.view.rectTransform;
                if(!a.visible){a.view.enabled=false;continue;}
                if(a.pose?.frames!=null && a.pose.frames.Length>0)
                {
                    var frames=a.pose.frames;
                    int i=(int)((Time.unscaledTime-a.start)*a.pose.fps);
                    a.view.sprite=frames[a.pose.FrameAt(i)];
                }
                var sprite=a.view.sprite;
                if(!sprite) { a.view.enabled=false; continue; }
                a.view.enabled=true;
                a.light=Mathf.MoveTowards(a.light,a.target,Time.unscaledDeltaTime*3.5f);
                a.view.color=new Color(a.light,a.light,a.light,a.alpha);
                rect.anchorMin=rect.anchorMax=a.data.StagePosition(a.position);
                float h=castLayer.rect.height*a.zoom;
                // Reduce extreme cropping on tall phones without changing the actor's authored anchor.
                float aspect=castLayer.rect.width/Mathf.Max(1,castLayer.rect.height);
                h*=Mathf.Lerp(.87f,1,Mathf.InverseLerp(.48f,1.04f,aspect));
                rect.sizeDelta=new Vector2(h*sprite.rect.width/sprite.rect.height,h);
                rect.anchoredPosition=a.offset+Vector2.up*((castLayer.rect.height*a.zoom-h)*.76f);
                rect.localScale=new Vector3(a.facing,1,1);
                rect.localRotation=Quaternion.Euler(0,0,a.angle);
            }
        }

        IEnumerator Perform(Cue c,Action done)
        {
            if(c.delay>0)yield return new WaitForSecondsRealtime(c.delay);
            var a=c.actor?Actor(c.actor):null;
            float duration=Mathf.Max(.001f,c.seconds);
            if(host.reducedMotion && c.effect<=Effect.Fade)duration=.001f;
            Action<float> update=null;
            Action end=null;
            string channel=null;
            if(c.effect<=Effect.Scale && a==null){done();yield break;}
            switch(c.effect)
            {
                case Effect.Enter:
                    Show(a,c.position,c.amount);Pose(a,c.expression);
                    update=t=>{a.alpha=t;a.offset=Vector2.down*45*(1-t);};break;
                case Effect.Exit:
                    update=t=>a.alpha=1-t;end=()=>a.visible=false;break;
                case Effect.Move:
                    Vector2 from=a.position;update=t=>a.position=Vector2.Lerp(from,c.position,t);break;
                case Effect.Flip:a.facing*=-1;break;
                case Effect.Focus:Focus(c.actor);break;
                case Effect.Expression:Pose(a,c.expression);break;
                case Effect.Scale:
                    float scale=a.zoom;update=t=>a.zoom=Mathf.Lerp(scale,c.amount,t);break;
                case Effect.Jump:case Effect.Laugh:case Effect.Shake:case Effect.Bow:
                    update=t=>{
                        float wave=Mathf.Sin(t*Mathf.PI);
                        if(c.effect==Effect.Bow)a.angle=-15*wave*c.amount;
                        else if(c.effect==Effect.Shake)a.offset=Vector2.right*Mathf.Sin(t*36)*wave*19*c.amount;
                        else a.offset=Vector2.up*(c.effect==Effect.Laugh?Mathf.Abs(Mathf.Sin(t*9.425f))*28:wave*75)*c.amount;
                    };
                    end=()=>{a.offset=Vector2.zero;a.angle=0;};break;
                case Effect.Background:SetBackground(c.background);backdrop.enabled=c.background;break;
                case Effect.Emote: case Effect.Illustration:
                    var popup=Box(safe,"Pop-up");popup.anchorMin=popup.anchorMax=c.position;
                    popup.sizeDelta=Vector2.one*(c.effect==Effect.Emote?135:480)*c.amount;
                    if(c.sprite) { var image=Pic(popup,"Illustration",c.sprite,c.color);image.preserveAspect=true; }
                    if(c.effect==Effect.Emote)Label(popup,"Emote",c.value,88,c.color);
                    update=t=>popup.localScale=Vector3.one*(Mathf.Min(1,t*5, (1-t)*6)+.14f*Mathf.Sin(Mathf.Min(1,t*4)*Mathf.PI));
                    end=()=>Destroy(popup.gameObject);break;
                case Effect.Particles:
                    if(c.prefab){var vfx=Instantiate(c.prefab,world);Destroy(vfx,c.seconds);break;}
                    var layer=Box(world,"Falling petals");
                    var bits=new List<RectTransform>();
                    for(int i=0;i<24;i++){
                        var petal=Pic(layer,"Petal",c.sprite?c.sprite:skin.particle,c.color);
                        petal.preserveAspect=true;
                        petal.rectTransform.sizeDelta=Vector2.one*(9+(i%7)*4)*c.amount;
                        bits.Add(petal.rectTransform);
                    }
                    update=t=>{for(int i=0;i<bits.Count;i++){
                        var v=bits[i];
                        v.anchorMin=v.anchorMax=new Vector2(Mathf.Repeat(i*.618f+.14f*t+.03f*Mathf.Sin(i+7*t),1),Mathf.Repeat(i*.317f-t*.85f,1));
                        v.localRotation=Quaternion.Euler(0,0,i*21+t*320);
                        v.localScale=Vector3.one*Mathf.Min(1,6*t,(1-t)*6);
                    }};
                    end=()=>Destroy(layer.gameObject);break;
                case Effect.Flash:
                    update=t=>curtain.color=Color.Lerp(c.color,Color.clear,t);break;
                case Effect.Fade:
                    Color old=curtain.color;update=t=>curtain.color=Color.Lerp(old,c.color,t);break;
                case Effect.CameraShake:
                    update=t=>world.anchoredPosition=new Vector2(Mathf.Sin(t*39),Mathf.Cos(t*47))*19*c.amount*(1-t);break;
                case Effect.Zoom:
                    var zoom=world.localScale;update=t=>world.localScale=Vector3.Lerp(zoom,Vector3.one*c.amount,t);break;
                case Effect.Pan:
                    var pan=world.anchoredPosition;update=t=>world.anchoredPosition=Vector2.Lerp(pan,Vector2.Scale(c.position,world.rect.size),t);break;
                case Effect.Wait:yield return new WaitForSecondsRealtime(c.seconds);break;
                case Effect.Sound:if(c.audio)fx.PlayOneShot(c.audio,Mathf.Clamp01(c.amount));break;
                case Effect.Voice:voice.clip=c.audio;if(c.audio)voice.Play();break;
                case Effect.Ambience:
                    ambience.Stop();ambience.clip=c.audio;ambience.volume=host.effects*c.amount;if(c.audio)ambience.Play();break;
                case Effect.Volume:
                    musicGain=c.amount;music.volume=host.music*musicGain;break;
                case Effect.Music:case Effect.StopMusic:
                    channel="music";
                    var outgoing=music;music=spare;spare=outgoing;
                    var incoming=music;
                    float initial=outgoing.volume;
                    incoming.Stop();incoming.volume=0;
                    incoming.clip=c.effect==Effect.Music?c.audio:null;
                    if(incoming.clip) incoming.Play();
                    update=t=>{outgoing.volume=initial*(1-t);incoming.volume=host.music*musicGain*c.amount*t;};
                    end=()=>outgoing.Stop();break;
                case Effect.Set:memory.Set(c.key,c.value);break;
                case Effect.Increment:memory.Change(c.key,c.value);break;
                case Effect.RewardOnce:
                    if(!string.IsNullOrWhiteSpace(c.rewardId)) memory.Change(c.key,c.value,Story.Key+"."+c.rewardId);
                    break;
                case Effect.Signal:
                    if(!host.preview)host.signal?.Invoke(c.key,c.value);break;
            }
            if(update!=null)
            {
                int token=0;
                if(channel!=null){tokens.TryGetValue(channel,out token);tokens[channel]=++token;}
                float elapsed=0;
                while(elapsed<duration)
                {
                    if(channel!=null && tokens[channel]!=token){done();yield break;}
                    elapsed+=Time.unscaledDeltaTime;
                    float t=Mathf.Clamp01(elapsed/duration);
                    update(Mathf.SmoothStep(0,1,t));
                    if(t<1)yield return null;
                }
                end?.Invoke();
            }
            done();
        }
    }
}
