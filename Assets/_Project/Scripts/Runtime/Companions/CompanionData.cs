using System;
using System.Collections.Generic;
using UnityEngine;

namespace JLPTQuest
{
    /*
        Everything about one companion in one asset: who they are, their art, their skill and everything they say.
        Edit the lines straight in the Inspector, no code needed. Lines can use {floor}, {title} and {name}.
        One line is picked from each list, and it stays the same for the whole day so Home doesn't flicker.
    */
    [Serializable]
    public class CompanionAnimationSpeeds
    {
        [Min(1f)] public float homeIdle = 4f;
        [Min(1f)] public float homeTalk = 16f;
        [Min(1f)] public float companionPageIdle = 4f;
        [Min(1f)] public float battleIdle = 4f;
        [Min(1f)] public float attack = 16f;
        [Min(1f)] public float block = 16f;
        [Min(1f)] public float hurt = 16f;
        [Min(1f)] public float cheer = 16f;
    }

    [CreateAssetMenu(menuName = "JLPT Quest/Companion", fileName = "Companion")]
    public class CompanionData : ScriptableObject
    {
        [Header("Who")]
        public string id = "ryu";
        public string displayName = "Ryū";
        public string kana = "りゅう";
        public string glyph = "龍"; //Stands in for art on small badges
        public string role = "Dragon scribe";
        [TextArea(2, 5)] public string blurb;

        [Header("Art")]
        public Sprite[] risingFrames, sealFrames;
        public Sprite[] idleFrames, attackFrames, blockFrames, hurtFrames, cheerFrames, homeFrames;
        [Tooltip("Home talking loop, played once each time the companion says a line (Home opening, or a tap). Starts and ends on the same pose as Home Frames. Empty = no talking animation.")]
        public Sprite[] homeTalkFrames;

        [Tooltip("Zero-based hit frames for the brush strike, rising strike and seal slam.")]
        public Vector3Int attackContactFrames = new Vector3Int(3, 3, 3);

        [Header("Animation Speeds (Frames Per Second)")]
        public CompanionAnimationSpeeds animationSpeeds = new CompanionAnimationSpeeds();

        [Tooltip("Fade each idle frame into the next on Home, the Companions page and in battle, so small differences between frames don't flicker. Action clips always cut.")]
        public bool blendIdleFrames = true;

        [Header("Story Stage · leave unassigned to use legacy conversations")]
        public StoryStage.StoryGraph meetingStory, beginnerStory, kanaStory, readerStory, homeStory;
        [Header("Legacy conversations")]
        public DialogueSequence firstMeeting;
        public DialogueSequence beginnerChat;
        public DialogueSequence kanaCheckChat;
        public DialogueSequence readerChat;

        [Header("Everyday Conversation")]
        [TextArea(1, 3)] public List<string> everydayConversation = new List<string>();

        public string NextConversation(ref int index)
        {
            if (everydayConversation == null || everydayConversation.Count == 0) return null;
            index %= everydayConversation.Count;
            return everydayConversation[index++];
        }

        public Sprite portrait; //Full body on a transparent background
        public bool artFacesLeft; //Ticked flips the art so they face right, toward the enemy
        public Sprite avatar; //Head and shoulders for speech rows. Empty crops the portrait
        public Vector2 homeOffset; //Nudge on Home if the art sits oddly, in canvas units
        public float homeScale = 1f;

        [Header("Skill")]
        public string skillName = "Dragon's Breath";
        public string skillGlyph = "龍";
        [TextArea(2, 4)] public string skillText = "Your next correct answer hits twice as hard.";
        public int skillCharge = 4; //Correct answers to fill it

        [Header("Lines")]
        public CompanionLines lines = new CompanionLines();

        /*
            Every animation clip this companion has, in one list: frames, speed, whether it loops, its hit frame
            and which clip plays after it. The Animation Test scene reads this, so a new clip only needs a line here.
        */
        public List<CompanionClip> Clips()
        {
            var s = animationSpeeds;
            return new List<CompanionClip>
            {
                new CompanionClip("Battle Idle", idleFrames, s.battleIdle, true, -1, null),
                new CompanionClip("Attack", attackFrames, s.attack, false, attackContactFrames.x, "Battle Idle"),
                new CompanionClip("Rising", risingFrames != null && risingFrames.Length > 0 ? risingFrames : attackFrames, s.attack, false, attackContactFrames.y, "Battle Idle"),
                new CompanionClip("Seal", sealFrames != null && sealFrames.Length > 0 ? sealFrames : attackFrames, s.attack, false, attackContactFrames.z, "Battle Idle"),
                new CompanionClip("Block", blockFrames, s.block, false, -1, "Battle Idle"),
                new CompanionClip("Hurt", hurtFrames, s.hurt, false, -1, "Battle Idle"),
                new CompanionClip("Cheer", cheerFrames, s.cheer, false, -1, "Battle Idle"),
                new CompanionClip("Home Idle", homeFrames, s.homeIdle, true, -1, null),
                new CompanionClip("Home Talk", homeTalkFrames, s.homeTalk, false, -1, "Home Idle"),
                new CompanionClip("Companion Page Idle", idleFrames, s.companionPageIdle, true, -1, null),
            };
        }

        //Writes a speed back by clip name (the Animation Test scene's Save button).
        public void SetClipSpeed(string clip, float fps)
        {
            var s = animationSpeeds;
            switch (clip)
            {
                case "Battle Idle": s.battleIdle = fps; break;
                case "Attack": case "Rising": case "Seal": s.attack = fps; break;
                case "Block": s.block = fps; break;
                case "Hurt": s.hurt = fps; break;
                case "Cheer": s.cheer = fps; break;
                case "Home Idle": s.homeIdle = fps; break;
                case "Home Talk": s.homeTalk = fps; break;
                case "Companion Page Idle": s.companionPageIdle = fps; break;
            }
        }
    }

    public struct CompanionClip
    {
        public readonly string name;
        public readonly Sprite[] frames;
        public readonly float fps;
        public readonly bool loops;
        public readonly int contactFrame; //-1 for none
        public readonly string next; //Clip that plays when a one-shot ends, null for loops

        public CompanionClip(string name, Sprite[] frames, float fps, bool loops, int contactFrame, string next)
        {
            this.name = name; this.frames = frames; this.fps = fps; this.loops = loops; this.contactFrame = contactFrame; this.next = next;
        }

        public bool HasFrames => frames != null && frames.Length > 0;
    }

    [Serializable]
    public class CompanionLines
    {
        [Header("Home, by time of day")]
        [TextArea(1, 3)] public List<string> dawn = new List<string>();
        [TextArea(1, 3)] public List<string> day = new List<string>();
        [TextArea(1, 3)] public List<string> dusk = new List<string>();
        [TextArea(1, 3)] public List<string> night = new List<string>();

        [Header("Home, special moments win over the time of day")]
        [TextArea(1, 3)] public List<string> firstFloor = new List<string>();
        [TextArea(1, 3)] public List<string> bossNext = new List<string>();
        [TextArea(1, 3)] public List<string> realmCleared = new List<string>();
        [TextArea(1, 3)] public List<string> noFloors = new List<string>();

        [Header("First launch")]
        [HideInInspector] public List<string> introMeet = new List<string>();
        [TextArea(2, 4)] public List<string> introHow = new List<string>();

        [Header("Floor scrolls")]
        [TextArea(1, 3)] public List<string> scrollFirst = new List<string>();
        [TextArea(1, 3)] public List<string> scrollNext = new List<string>();
        [TextArea(1, 3)] public List<string> scrollWords = new List<string>();
        [TextArea(1, 3)] public List<string> scrollReview = new List<string>();

        [Header("Battle")]
        [TextArea(1, 3)] public List<string> victory = new List<string>();
        [TextArea(1, 3)] public List<string> defeat = new List<string>();
        [TextArea(1, 3)] public List<string> perfect = new List<string>();
        [TextArea(1, 3)] public List<string> hurt = new List<string>();
    }
}
