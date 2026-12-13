using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoryStage
{
    [CreateAssetMenu(menuName="Story Stage/Actor")]
    public sealed class ActorProfile : ScriptableObject
    {
        [Serializable] public class Pose
        {
            public string name;
            public Sprite[] frames;
            [Min(1)] public float fps = 8;
            public bool loop = true;
        }
        public string displayName;
        public Color accent = new Color32(240,194,115,255);
        public Sprite portrait;
        public AudioClip voiceBlip;
        [Range(.4f,2)] public float pitch = 1;
        public List<Pose> expressions = new List<Pose>();
        public Pose Find(string key) => expressions.Find(x => x.name == key);
        public Sprite Still(string key)
        {
            var pose = Find(key);
            return pose?.frames != null && pose.frames.Length > 0 && pose.frames[0] ? pose.frames[0] : portrait;
        }
    }
}
