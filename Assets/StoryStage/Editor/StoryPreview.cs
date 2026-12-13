using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StoryStage.Editor
{
    [InitializeOnLoad]
    public static class StoryPreview
    {
        public static System.Action<StoryGraph,Playback> LaunchPreview;
        const string Path="StoryStage.preview";
        static StoryPreview()
        {
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetString(Path,"")!="")
                    EditorApplication.delayCall+=Launch;
                if(state==PlayModeStateChange.EnteredEditMode)SessionState.EraseString(Path);
            };
        }
        public static void Request(StoryGraph graph,string start,List<Fact> facts)
        {
            if(StoryPlayer.Active&&!StoryPlayer.Active.IsPreview){Debug.LogWarning("Close the current conversation first.");return;}
            SessionState.SetString(Path,AssetDatabase.GetAssetPath(graph));
            SessionState.SetString(Path+".node",start??"");
            SessionState.SetString(Path+".facts",JsonUtility.ToJson(new StoryMemory{facts=facts}));
            if(EditorApplication.isPlaying) Launch(); else EditorApplication.isPlaying=true;
        }
        static void Launch()
        {
            if(!EditorApplication.isPlaying)return;
            var graph=AssetDatabase.LoadAssetAtPath<StoryGraph>(SessionState.GetString(Path,""));
            SessionState.EraseString(Path);
            if(!graph)return;
            if(StoryPlayer.Active && StoryPlayer.Active.IsPreview) StoryPlayer.Active.Close();
            if(StoryPlayer.Active)return;
            var settings=new Playback{preview=true,start=SessionState.GetString(Path+".node",""),
                memory=JsonUtility.FromJson<StoryMemory>(SessionState.GetString(Path+".facts","{}"))};
            if(LaunchPreview!=null){LaunchPreview(graph,settings);return;}
            var player=StoryPlayer.Play(graph,settings);
            if(player)Object.DontDestroyOnLoad(player.gameObject);
        }
    }
}
