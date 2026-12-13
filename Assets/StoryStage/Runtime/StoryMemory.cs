using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoryStage
{
    [Serializable] public sealed class StoryMemory
    {
        public List<Fact> facts = new List<Fact>();
        public string Read(string key, string fallback = "0") => facts.Find(f=>f.key==key)?.value ?? fallback;
        public void Set(string key,string value)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            var f=facts.Find(x=>x.key==key);
            if(f==null) facts.Add(new Fact{key=key,value=value}); else f.value=value;
        }
        public void Change(string key,string amount,string once=null)
        {
            if(!string.IsNullOrEmpty(once) && Read("claimed."+once)=="1") return;
            if(!int.TryParse(amount,out int add) || string.IsNullOrWhiteSpace(key)) return;
            int.TryParse(Read(key),out int current);
            Set(key,(current+add).ToString());
            if(!string.IsNullOrEmpty(once)) Set("claimed."+once,"1");
        }
        public StoryMemory Copy() => JsonUtility.FromJson<StoryMemory>(JsonUtility.ToJson(this));
    }

    public sealed class Playback
    {
        public StoryMemory memory = new StoryMemory();
        public Func<string,string> readGame;
        public Action<StoryMemory> save;
        public Action<string,string> signal;
        public Action<string> finish;
        public Func<string,string> format;
        public float music=1, effects=1;
        public StoryDestination destination;
        public bool keepUntilUnload;
        public bool reducedMotion, overlay, preview;
        public string start;
    }
}
