using System;
using System.Collections.Generic;

namespace JLPTQuest
{
    /*
        Everything the game remembers between launches, stored as one JSON string.
        Lists instead of dictionaries because JsonUtility can't do dictionaries.
        Bump CurrentVersion when a change needs old saves converted in SaveJson.Read.
    */
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 5;

        public int version = CurrentVersion;
        public StoryStage.StoryMemory narrative = new StoryStage.StoryMemory();
        public bool beginnerTower; //The tower and Home show Realm 0
        public bool guided;
        public string path; //What the player picked on first launch: beginner, some or reader
        public bool hideRomaji;
        public int dojoStep;
        public List<StudyItem> study = new List<StudyItem>();
        public bool introSeen; //Meet Ryū and How battles work only show on the very first launch
        public List<StageRecord> stages = new List<StageRecord>();
        public List<string> seals = new List<string>(); //Word Seals found, in the order they were found
        public List<string> scrollsRead = new List<string>(); //Floors whose scroll has been shown, so it only pops up by itself once
        public List<string> grammarSeen = new List<string>(); //Grammar points shown on a scroll card or a new-grammar card
        public List<GrammarReviewRecord> grammarReview = new List<GrammarReviewRecord>();
        public List<AnswerHistory> playLog = new List<AnswerHistory>();
        public List<string> mistakes = new List<string>();
        public List<CustomDeck> decks = new List<CustomDeck>(); //The player's own study decks, the Codex's Custom tab
        public SettingsData settings = new SettingsData();
    }

    //A study deck the player put together. Cards are word ids for now, the list can hold grammar ids later
    [Serializable]
    public class CustomDeck
    {
        public string id, name;
        public List<string> cards = new List<string>();
        public long createdUtcTicks;
    }

    [Serializable]
    public class GrammarReviewRecord
    {
        public const int MaxBox = 5;
        public string grammarId;
        public int box;
        public bool needsReview;
        public long dueUtcTicks;
        public string lastQuestionId;
    }

    [Serializable]
    public class StudyItem
    {
        public string id;
        public int level, lookups;
        public long dueUtcTicks;
        public bool missed;
        static readonly int[] Intervals = { 1, 3, 7, 14, 30 };

        public void Review(bool correct, System.DateTime now)
        {
            met = true;
            if (correct && dueUtcTicks > now.Ticks) return;
            missed = !correct;
            level = correct ? System.Math.Min(Intervals.Length, System.Math.Max(0, level) + 1) : 0;
            dueUtcTicks = correct ? now.AddDays(Intervals[level - 1]).Ticks : now.Ticks;
        }
        public bool saved;
        public bool met; //Its discovery card has been shown
    }

    [Serializable]
    public class AnswerHistory
    {
        public string stage, question, grammar, prompt, source;
        public string selected;
        public long utcTicks;
        public int boxBefore, boxAfter;
        public float seconds;
        public bool correct, hinted, timedOut, familiar;
    }

    [Serializable]
    public class SettingsData
    {
        public float musicVolume = 0.8f;
        public float effectsVolume = 0.8f;
        public bool calmMode;
        public bool alwaysNight; //Keeps the night scene whatever the clock says
    }

    //How one floor has gone so far on one difficulty
    [Serializable]
    public class StageRecord
    {
        public string id;
        public Difficulty difficulty; //One record per floor and difficulty, saves from before difficulties load as Normal
        public int clears;
        public bool[] stars = new bool[3]; //Each star stays once it's earned, they don't all have to come from one run
    }
}
