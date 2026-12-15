using System;
using System.Collections.Generic;
using UnityEngine;

namespace StoryStage
{
    // The host game supplies poses without a dependency on its runtime assembly.
    public abstract class StoryPoseSource : ScriptableObject
    {
        public abstract List<ActorProfile.Pose> StoryPoses { get; }
    }

    [CreateAssetMenu(menuName="Story Stage/Actor")]
    public sealed class ActorProfile : ScriptableObject
    {
        [Serializable] public class Pose
        {
            public string name;
            public Sprite[] frames;
            [Min(1)] public float fps = 8;
            public bool loop = true;
            [Min(0), Tooltip("Zero-based first frame of the repeating section. Earlier frames play once.")]
            public int loopStart;
            [Tooltip("Reverse the repeating section at each end without duplicating endpoint frames.")]
            public bool pingPong;
            // Companion libraries can append another clip as the repeating section.
            [HideInInspector] public string loopClip;

            public int FrameAt(int tick)
            {
                int count = frames?.Length ?? 0;
                if (count < 2 || tick <= 0) return 0;
                if (!loop || tick < count) return Mathf.Min(tick, count - 1);

                int start = Mathf.Clamp(loopStart, 0, count - 1);
                int length = count - start;
                if (length == 1) return start;
                if (!pingPong) return start + (tick - start) % length;

                int last = length - 1;
                int phase = (tick - start) % (2 * last);
                return start + last - Mathf.Abs(last - phase);
            }
        }
        public string displayName;
        public Color accent = new Color32(240,194,115,255);
        public Sprite portrait;
        [Range(-50f, 50f), Tooltip("Vertical shift in percent of the story cast area. Negative lowers this actor in every story. Zero keeps authored positions.")]
        public float storyOffsetYPercent;

        public Vector2 StagePosition(Vector2 authored) =>
            authored + Vector2.up * (storyOffsetYPercent * .01f);
        public AudioClip voiceBlip;
        [Range(.4f,2)] public float pitch = 1;
        public List<Pose> expressions = new List<Pose>();
        [Tooltip("Optional companion. When assigned, edit expressions there. Clear to use local expressions.")]
        public StoryPoseSource animationSource;
        public List<Pose> Expressions => animationSource ? animationSource.StoryPoses : expressions;
        public Pose Find(string key) => string.IsNullOrEmpty(key) ? null :
            Expressions?.Find(x => x != null && x.name == key);
        public Sprite Still(string key)
        {
            var pose = Find(key);
            return pose?.frames != null && pose.frames.Length > 0 && pose.frames[0] ? pose.frames[0] : portrait;
        }
    }
}
