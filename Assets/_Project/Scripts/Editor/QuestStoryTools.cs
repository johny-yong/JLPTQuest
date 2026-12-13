using System;
using System.Linq;
using System.Collections.Generic;
using StoryStage;
using StoryStage.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace JLPTQuest.EditorTools
{
    public static class QuestStoryTools
    {
        [InitializeOnLoadMethod]
        static void RegisterPreview()=>StoryPreview.LaunchPreview=QuestStory.Preview;
        const string Root="Assets/_Project/";
        const string Data=Root+"Data/Narrative/";
        const string Folder=Root+"Art/Resources/Stories/";
        const string Demo=Folder+"The Missing Stroke.asset";
        static T Load<T>(string path) where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(Root+path);
        static T Make<T>(string path,Action<T> fill) where T:ScriptableObject
        {
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(existing)return existing;
            var asset=ScriptableObject.CreateInstance<T>();fill(asset);AssetDatabase.CreateAsset(asset,path);return asset;
        }
        [MenuItem("Tools/JLPT Quest/Story Stage/Open showcase")]
        public static void Open()=>StoryWindow.Open(AssetDatabase.LoadAssetAtPath<StoryGraph>(Demo));
        [MenuItem("Tools/JLPT Quest/Story Stage/Play showcase")]
        public static void Preview()=>StoryPreview.Request(AssetDatabase.LoadAssetAtPath<StoryGraph>(Demo),null,new List<Fact>());
        [MenuItem("Assets/Story Stage/Convert dialogue sequence",true)]
        public static bool CanConvert()=>Selection.activeObject is DialogueSequence;
        [MenuItem("Assets/Story Stage/Convert dialogue sequence")]
        public static void ConvertSelected()
        {
            var seq=Selection.activeObject as DialogueSequence;
            var path=AssetDatabase.GenerateUniqueAssetPath(Folder+seq.name+".asset");
            var g=Convert(seq,path,AssetDatabase.LoadAssetAtPath<ActorProfile>(Data+"Ryu.asset"),AssetDatabase.LoadAssetAtPath<StageSkin>(Data+"Night Ink.asset"));
            StoryWindow.Open(g);
        }
        static StoryGraph Convert(DialogueSequence seq,string path,ActorProfile actor,StageSkin skin)
        {
            return Make<StoryGraph>(path,g=>{
                g.storyId=Guid.NewGuid().ToString("N");g.title=seq.name;g.skin=skin;
                g.cast.Add(actor);g.background=Load<Texture2D>("Art/Resources/RiverValley.png");
                var tails=new List<Node>();
                float x=0;
                void Join(Node n){foreach(var t in tails)t.next=n.id;tails.Clear();}
                int index=0;
                foreach(var l in seq.lines)
                {
                    if(string.IsNullOrWhiteSpace(l.text))continue;
                    bool choice=!string.IsNullOrWhiteSpace(l.other);
                    var n=g.Add(choice?Kind.Choice:Kind.Dialogue,"Turn "+(++index),new Vector2(x,140));
                    Join(n);
                    var beat=new Beat{actor=actor,text=l.text.Replace("{name}",actor.displayName),expression="Talking",reply=l.reply};
                    n.lines.Add(beat);
                    x+=285;
                    if(choice)
                    {
                        for(int i=0;i<2;i++)
                        {
                            var reaction=i==0?l.response:l.otherResponse;
                            var response=g.Add(Kind.Dialogue,"Reply "+(i+1),new Vector2(x,i*240));
                            n.choices.Add(new Option{label=i==0?l.reply:l.other,target=response.id});
                            if(!string.IsNullOrWhiteSpace(reaction))response.lines.Add(new Beat{actor=actor,text=reaction,reply=l.continueLabel,expression="Talking"});
                            else response.kind=Kind.Actions;
                            tails.Add(response);
                        }
                        x+=285;
                    }
                    else
                    {
                        if(!string.IsNullOrWhiteSpace(l.response))n.lines.Add(new Beat{actor=actor,text=l.response,reply=l.continueLabel});
                        tails.Add(n);
                    }
                }
                Join(g.Add(Kind.End,"Continue",new Vector2(x,140)));
            });
        }

        // Idempotent installation. Never overwrite a writer's edits or an existing scene.
        [MenuItem("Tools/JLPT Quest/Story Stage/Install missing sample assets")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)return;
            if(!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))AssetDatabase.CreateFolder(Root+"Art/Resources","Stories");
            var data=Load<CompanionData>("Data/Companions/Ryu.asset");
            var ryu=Make<ActorProfile>(Data+"Ryu.asset",a=>{
                a.displayName=data.displayName;a.portrait=data.portrait;
                void Pose(string name,Sprite[] frames,float fps,bool loop=true)
                {
                    if(frames!=null&&frames.Length>0)a.expressions.Add(new ActorProfile.Pose{name=name,frames=frames,fps=fps,loop=loop});
                }
                Pose("Idle",data.homeFrames,data.animationSpeeds.homeIdle);
                Pose("Talking",data.homeTalkFrames,data.animationSpeeds.homeTalk);
                Pose("Cheer",data.cheerFrames,15,false);Pose("Startled",data.hurtFrames,14,false);
                Pose("Guard",data.blockFrames,15,false);
            });
            var spirit=Make<ActorProfile>(Data+"Nora.asset",a=>{
                a.displayName="Nora";a.portrait=Load<Sprite>("Art/Resources/Enemies/nora-kana.png");
                a.accent=new Color32(153,215,205,255);
                a.expressions.Add(new ActorProfile.Pose{name="Idle",frames=new[]{a.portrait}});
            });
            var skin=Make<StageSkin>(Data+"Night Ink.asset",a=>{
                a.body=Load<TMP_FontAsset>("Fonts/MPlusRounded/MPLUSRounded1c-Medium SDF.asset");
                a.title=Load<TMP_FontAsset>("Fonts/KleeOne/KleeOne-SemiBold SDF.asset");
                a.button=Load<Sprite>("Art/UI/Rounded.png");a.panel=Load<Sprite>("Art/UI/Ink/LacquerFlat.png");
                a.particle=Load<Sprite>("Art/UI/Ink/Petal.png");a.emblem="物";a.icon=Load<Sprite>("Art/UI/Ink/Hanko.png");
            });
            foreach(var seq in new[]{data.firstMeeting,data.beginnerChat,data.kanaCheckChat,data.readerChat})
                if(seq)Convert(seq,Folder+seq.name+".asset",ryu,skin);
            var demo=Make<StoryGraph>(Demo,g=>Fill(g,ryu,spirit,skin));
            const string scenePath=Root+"Scenes/Dialogue.unity";
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath))
            {
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                var root=new GameObject("Dialogue Stage");
                SceneManager.MoveGameObjectToScene(root,scene);
                root.AddComponent<DialogueScene>().showcase=demo;
                EditorSceneManager.SaveScene(scene,scenePath);
                EditorSceneManager.CloseScene(scene,true);
            }
            if(!EditorBuildSettings.scenes.Any(s=>s.path==scenePath))
                EditorBuildSettings.scenes=EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(scenePath,true)).ToArray();
        }

        static void Fill(StoryGraph g,ActorProfile ryu,ActorProfile nora,StageSkin skin)
        {
            g.title="The Missing Stroke";g.storyId="missing-stroke";g.skin=skin;g.cast.AddRange(new[]{ryu,nora});
            g.background=Load<Texture2D>("Art/Resources/MoonGate.png");
            Node Add(Kind kind,string title,int x,int y)=>g.Add(kind,title,new Vector2(285*x,186*y));
            Beat Say(Node n,ActorProfile a,string text,string next="",string pose="")
            {
                var b=new Beat{actor=a,text=text,reply=next,expression=pose};n.lines.Add(b);return b;
            }
            Cue Sound(string clip)=>new Cue{effect=Effect.Sound,audio=Load<AudioClip>("Art/Resources/BattleCues/"+clip+".wav"),amount=.45f};
            var gate=Add(Kind.Condition,"Have we met?",0,1);
            gate.rules.Add(new Rule{key="seen.missing-stroke",test=Compare.Equal,value="1"});
            var again=Add(Kind.Dialogue,"Familiar face",1,0);
            gate.next=again.id;
            var greeting=Say(again,nora,"You came back! I kept my paws off the sign this time.","This time?");
            greeting.cues.Add(new Cue{effect=Effect.Exit,actor=nora,timing=Timing.After,seconds=.25f});
            var arrive=Add(Kind.Dialogue,"At the gate",1,1);
            gate.otherwise=arrive.id;again.next=arrive.id;
            var opening=Say(arrive,ryu,"Hold on. That sign said ぬ when we walked past it.","What does it say now?","Talking");
            opening.cues.Add(new Cue{effect=Effect.Music,audio=Load<AudioClip>("Data/Narrative/Still Water.wav"),seconds=.8f,timing=Timing.During,amount=.65f});
            opening.cues.Add(new Cue{effect=Effect.Enter,actor=ryu,expression="Talking",seconds=.32f,position=new Vector2(.39f,0),amount=1.02f});
            opening.cues.Add(new Cue{effect=Effect.Particles,parallel=true,timing=Timing.During,seconds=1.55f,color=new Color32(255,170,93,195)});
            var entrance=Say(arrive,nora,"め. Much tidier, don’t you think?","Where’s the loop?");
            entrance.cues.Add(new Cue{effect=Effect.Move,actor=ryu,position=new Vector2(.26f,0)});
            entrance.cues.Add(new Cue{effect=Effect.Enter,actor=nora,amount=.55f,position=new Vector2(.76f,.18f),parallel=true});
            entrance.cues.Add(Sound("Tap"));
            entrance.cues.Add(new Cue{effect=Effect.Jump,actor=nora,timing=Timing.During});
            var ask=Add(Kind.Choice,"The little loop",2,1);arrive.next=ask.id;
            var b=Say(ask,nora,"I only borrowed it. My kite needed a tail.");
            b.cues.Add(new Cue{effect=Effect.Emote,value="!",position=new Vector2(.78f,.78f),timing=Timing.During,seconds=.65f,color=skin.accent});
            var help=Add(Kind.Dialogue,"A trade",3,0);var tease=Add(Kind.Dialogue,"A tiny thief",3,2);
            ask.choices.Add(new Option{label="Use my ribbon instead.",target=help.id,key="kite",value="ribbon"});
            ask.choices.Add(new Option{label="Does the gate know?",target=tease.id,key="kite",value="gate"});
            var h=Say(help,nora,"For me? Oh! It even matches my kite.","Now put the loop back.");
            h.cues.Add(new Cue{effect=Effect.Laugh,actor=nora,timing=Timing.During});
            h.cues.Add(new Cue{effect=Effect.RewardOnce,key="bond.nora",value="1",rewardId="ribbon",timing=Timing.After});
            var t=Say(tease,nora,"The gate? It can’t talk. Can it?","I wouldn’t risk it.");
            t.cues.Add(new Cue{effect=Effect.Shake,actor=nora,timing=Timing.During});
            var test=Add(Kind.Condition,"Knows ぬ?",4,1);help.next=tease.next=test.id;
            test.rules.Add(new Rule{key="study.kana-ぬ",test=Compare.AtLeast,value="3"});
            var known=Add(Kind.Dialogue,"Sharp eyes",5,0);test.next=known.id;
            Say(known,ryu,"You spotted that missing loop before I did.","Only just.","Idle");
            var learn=Add(Kind.Dialogue,"Ink lesson",5,2);test.otherwise=learn.id;
            Say(learn,ryu,"Watch the last stroke. Add a loop to め (me) and you get ぬ (nu).","Let me try.","Talking");
            var restore=Add(Kind.Actions,"Restore the sign",6,1);known.next=learn.next=restore.id;
            restore.actions.Add(Sound("Perfect"));
            restore.actions.Add(new Cue{effect=Effect.Music,audio=Load<AudioClip>("Data/Narrative/Under the Eaves.wav"),seconds=.85f,amount=.54f});
            restore.actions.Add(new Cue{effect=Effect.Emote,value="ぬ",color=skin.accent,position=new Vector2(.5f,.63f),amount=1.6f,seconds=.9f,parallel=true});
            restore.actions.Add(new Cue{effect=Effect.Flash,color=new Color(1,.79f,.35f,.44f),parallel=true,seconds=.25f});
            var final=Add(Kind.Dialogue,"Back in place",7,1);restore.next=final.id;
            Say(final,nora,"ぬ！","See you next time.").translation="Nu! The loop’s back.";
            var end=Add(Kind.End,"Return",8,1);final.next=end.id;
        }
    }
}
