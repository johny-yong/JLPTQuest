using System;
using System.Collections.Generic;
using StoryStage;
using UnityEngine;

namespace JLPTQuest
{
    public sealed class StageStoryManager : ScriptableObject
    {
        public enum Moment { Opening, Victory, Defeat }

        [Serializable]
        public sealed class Slot
        {
            public StoryGraph story;
            public bool playOnce = true;
        }

        [Serializable]
        public sealed class Stage
        {
            public string stageId;
            public Slot opening = new Slot();
            public Slot victory = new Slot();
            public Slot defeat = new Slot { playOnce = false };

            public Slot Get(Moment moment) => moment switch
            {
                Moment.Opening => opening,
                Moment.Victory => victory,
                Moment.Defeat => defeat,
                _ => null
            };
        }

        [Header("Stage stories always return to battle. Leave unused slots empty.")]
        [Tooltip("Use one entry per stage ID, e.g. R0-F1. Play Once is tracked per stage, slot and story.")]
        public List<Stage> stages = new List<Stage>();

        internal static void Play(BattleController owner, string id, Moment moment, Action resume)
        {
            var manager = owner.StageStories;
            var stage = manager ? manager.stages.Find(s => s?.stageId == id) : null;
            var slot = stage?.Get(moment);
            if (slot == null || !slot.story)
            {
                resume();
                return;
            }

            string key = $"stageStory.{id}.{moment}.{slot.story.Key}";
            if (slot.playOnce && SaveSystem.Data.narrative.Read(key) == "1")
            {
                resume();
                return;
            }

            owner.StartCoroutine(QuestStory.PlayStageStory(slot.story, moment == Moment.Opening, result =>
            {
                if (!owner) return;
                // Closing before an End node lets the player try the story again.
                if (slot.playOnce && result != null)
                {
                    SaveSystem.Data.narrative.Set(key, "1");
                    SaveSystem.Save();
                }
                resume();
            }));
        }
    }
}
