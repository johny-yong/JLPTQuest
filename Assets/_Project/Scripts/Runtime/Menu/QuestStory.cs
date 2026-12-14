using System;
using System.Collections;
using System.Linq;
using StoryStage;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JLPTQuest
{
    public static class QuestStory
    {
        const string SceneName="Dialogue";
        static bool loading;
        public static bool Busy => loading || StoryPlayer.Active != null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => loading=false;

        public static string Read(string key)
        {
            if(string.IsNullOrEmpty(key))return null;
            var data=SaveSystem.Data;
            var progress=SaveSystem.Progress;
            if(key=="path")return data.path??"";
            if(key=="mistakes")return data.mistakes.Count.ToString();
            if(key=="hour")return DateTime.Now.Hour.ToString();
            if(key=="stars")return data.stages.Sum(s=>s.stars?.Count(v=>v)??0).ToString();
            if(key=="lastAccuracy")
            {
                var last=data.playLog.AsEnumerable().Reverse().Take(10).ToList();
                return last.Count==0?"0":(last.Count(t=>t.correct)*100/last.Count).ToString();
            }
            if(key.StartsWith("cleared."))return progress.IsCleared(key.Substring(8))?"1":"0";
            if(key.StartsWith("study."))return (data.study.Find(i=>i.id==key.Substring(6))?.level??0).ToString();
            if(key.StartsWith("grammar."))return (progress.ReviewRecord(key.Substring(8))?.box??0).ToString();
            if(key.StartsWith("seal."))return data.seals.Contains(key.Substring(5))?"1":"0";
            return null;
        }
        internal static bool RouteMenu(string result,bool preview)
        {
            if(string.IsNullOrEmpty(result)||!result.StartsWith("menu.",StringComparison.Ordinal)
                ||!Enum.TryParse(result.Substring(5),out MenuScreen panel)
                ||!Enum.IsDefined(typeof(MenuScreen),panel))return false;
            // Intro starts real onboarding. Keep previews isolated from progression.
            if(preview && panel==MenuScreen.Intro)return false;
            var menu=UnityEngine.Object.FindFirstObjectByType<MenuRouter>();
            if(menu)menu.Show(panel);else GameFlow.OpenMenu(panel);
            return true;
        }
        public static void Play(StoryGraph graph,bool overlay=false,Action<string> done=null)
        {
            if(!graph || Busy)return;
            loading=true;
            Motion.Start(Start(graph,overlay,done));
        }
        public static void Preview(StoryGraph graph,Playback preview)
        {
            if(!graph)return;
            Motion.Start(WaitForPreview(graph,preview));
        }
        static IEnumerator WaitForPreview(StoryGraph graph,Playback preview)
        {
            // Let scene startup and any outgoing preview finish before taking the stage.
            yield return null;
            while(loading || ScreenTransition.Busy)yield return null;
            if(StoryPlayer.Active||!graph)yield break;
            loading=true;
            yield return Start(graph,false,null,preview,0,SceneManager.GetActiveScene().name==SceneName);
        }
        internal static IEnumerator PlayStageStory(StoryGraph graph, bool opening, Action<string> done)
        {
            bool held = opening && ScreenTransition.HoldForOpening();
            while (Busy) yield return null;
            loading = true;
            Motion.Start(Start(graph, false, done, returnToBattle: true, opening: opening, incomingWipe: held));
        }

        static IEnumerator Start(StoryGraph graph,bool overlay,Action<string> done,Playback preview=null,int depth=0,bool standalone=false,bool covered=false,bool returnToBattle=false,bool opening=false,bool incomingWipe=false)
        {
            var source=SceneManager.GetActiveScene();
            bool battle=source.name==GameFlow.BattleScene;
            float scale=Time.timeScale;
            if(battle)Time.timeScale=0;
            bool additive=!overlay && Application.CanStreamedLevelBeLoaded(SceneName) && !SceneManager.GetSceneByName(SceneName).isLoaded;
            if (additive && depth == 0 && !incomingWipe)
                yield return ScreenTransition.CoverDialogue(immediate: opening);
            if(additive)yield return SceneManager.LoadSceneAsync(SceneName,LoadSceneMode.Additive);
            bool closed=false;
            string result=null;
            var options=preview??new Playback
            {
                overlay=overlay,memory=SaveSystem.Data.narrative,readGame=Read,
                music=GameSettings.MusicVolume,effects=GameSettings.EffectsVolume,reducedMotion=GameSettings.CalmMode,
                format=text=>text.Contains("|") ? RubyMarkup.ToRichText(text,t=>t.Length,.48f,.93f):text,
                save=memory=>{SaveSystem.Data.narrative=memory; SaveSystem.Save();},
                signal=(key,value)=>{
                    foreach(var receiver in UnityEngine.Object.FindObjectsByType<QuestStoryEvent>(FindObjectsSortMode.None))
                        receiver.Receive(key,value);
                }
            };
            options.keepUntilUnload=additive;
            options.finish=outcome=>{result=outcome;closed=true;};
            options.destination=null;
            var player=StoryPlayer.Play(graph,options);
            var scene=SceneManager.GetSceneByName(SceneName);
            if(player&&additive&&scene.isLoaded)SceneManager.MoveGameObjectToScene(player.gameObject,scene);
            if (incomingWipe)
            {
                ScreenTransition.OpeningReady();
                while (ScreenTransition.Busy) yield return null;
            }
            else if(covered || (additive && depth==0))yield return ScreenTransition.RevealDialogue();
            while(player && !closed && source.isLoaded)yield return null;
            if(player&&!closed)player.Close();
            var exit=options.destination;
            bool allowed=!exit || preview==null || (exit.allowPreview &&
                (exit.type==DestinationType.MenuScreen||exit.type==DestinationType.PlayStory));
            bool chain=!returnToBattle && exit && allowed && exit.type==DestinationType.PlayStory && exit.story;
            bool instant=exit && allowed && exit.transition==ExitStyle.Instant;
            bool wipe=additive&&scene.isLoaded&&source.isLoaded&&!instant;
            if(wipe)yield return ScreenTransition.CoverDialogue(exit&&allowed?exit.Sweep:Vector2.up);
            if(additive&&scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
            if(battle && source.isLoaded)Time.timeScale=scale;
            if(chain && source.isLoaded && depth<32)
            {
                if(preview!=null)preview.start=null;
                yield return Start(exit.story,overlay,done,preview,depth+1,standalone,wipe);
                yield break;
            }
            loading=false;
            try
            {
                if(!source.isLoaded)yield break;
                if (returnToBattle)
                {
                    done(result);
                    yield break;
                }
                if(chain)Debug.LogWarning("Story chain stopped after 32 links. Check End destinations.");
                if(exit && exit.Issue!=null)Debug.LogWarning(exit.name+" · "+exit.Issue);
                if(exit && exit.Issue!=null){if(standalone)GameFlow.OpenMenu(MenuScreen.Home);yield break;}
                if(allowed && RouteMenu(result,preview!=null))yield break;
                if(standalone){GameFlow.OpenMenu(MenuScreen.Home);yield break;}
                if(preview!=null)yield break;
                if(exit && exit.type==DestinationType.LoadScene)
                {
                    if(!Application.CanStreamedLevelBeLoaded(exit.target))
                        Debug.LogWarning("Scene unavailable in Build Profiles: "+exit.target);
                    else if(instant)SceneManager.LoadSceneAsync(exit.target);
                    else ScreenTransition.LoadScene(exit.target,exit.Sweep);
                    yield break;
                }
                if(exit && exit.type==DestinationType.CustomEvent)
                {
                    options.signal?.Invoke(exit.target,"");
                    yield break;
                }
                if(exit && exit.type==DestinationType.StartBattle)
                {
                    GameFlow.PlayStage(exit.target,Difficulty.Normal,instant,exit.Sweep);
                    yield break;
                }
                if(done!=null)done(result);
                else if(result!=null && result.StartsWith("battle."))
                    GameFlow.PlayStage(result.Substring(7));
            }
            finally
            {
                if(wipe)Motion.Start(ScreenTransition.RevealDialogue());
            }
        }
    }
}
