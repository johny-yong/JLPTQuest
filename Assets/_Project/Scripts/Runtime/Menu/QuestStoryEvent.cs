using StoryStage;
using UnityEngine;
using UnityEngine.Events;

namespace JLPTQuest
{
    public sealed class QuestStoryEvent : MonoBehaviour
    {
        public StoryGraph story;
        public bool overlay;
        [Tooltip("Bind a Signal key to a UnityEvent, for example an MMF_Player.PlayFeedbacks call.")]
        public string signal;
        public UnityEvent onSignal;
        public UnityEvent<string> onValue;
        public void Play()=>QuestStory.Play(story,overlay);
        public void Receive(string key,string value)
        {
            if(string.IsNullOrEmpty(key)||signal!=key)return;
            onSignal?.Invoke();onValue?.Invoke(value);
        }
    }
}
