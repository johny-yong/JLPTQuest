using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace StoryStage
{
    // Optional drop-in host. Wire signals to scene objects, Animator triggers or Feel players.
    public sealed class StoryTrigger : MonoBehaviour
    {
        [Serializable] public class Binding { public string key; public UnityEvent action = new UnityEvent(); }
        public StoryGraph story;
        public bool playOnStart, overlay;
        public string saveKey;
        public List<Binding> signals = new List<Binding>();
        public UnityEvent<string> completed = new UnityEvent<string>();
        public UnityEvent cancelled = new UnityEvent();
        void Start(){if(playOnStart && !StoryPlayer.Active)Play();}
        public void Play()
        {
            if(!story||StoryPlayer.Active)return;
            var memory=new StoryMemory();
            if(!string.IsNullOrEmpty(saveKey)&&PlayerPrefs.HasKey(saveKey))
            {
                try{memory=JsonUtility.FromJson<StoryMemory>(PlayerPrefs.GetString(saveKey))??memory;}
                catch(ArgumentException){Debug.LogWarning("Cannot read story save.");}
            }
            Run(story,memory,0);
        }
        void Run(StoryGraph graph,StoryMemory memory,int depth)
        {
            var settings=new Playback{
                overlay=overlay,memory=memory,
                save=m=>{if(!string.IsNullOrEmpty(saveKey)){PlayerPrefs.SetString(saveKey,JsonUtility.ToJson(m));PlayerPrefs.Save();}},
                signal=(key,value)=>signals.Find(b=>b.key==key)?.action.Invoke(),
            };
            settings.finish=id=>{
                if(id==null){cancelled.Invoke();return;}
                var exit=settings.destination;
                if(exit && exit.type==DestinationType.PlayStory && exit.story && depth<32)
                {
                    Run(exit.story,settings.memory,depth+1);
                    return;
                }
                if(exit && exit.type==DestinationType.CustomEvent)settings.signal(exit.target,"");
                if(exit && exit.type==DestinationType.LoadScene && Application.CanStreamedLevelBeLoaded(exit.target))
                    UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(exit.target);
                completed.Invoke(id);
            };
            StoryPlayer.Play(graph,settings);
        }
    }
}
