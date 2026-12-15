using System;
using System.Collections.Generic;

namespace JLPTQuest
{
    //One blank in a question. Most formats have one, multi has two or three
    [Serializable]
    public class AnswerSlot
    {
        public List<string> accepted = new List<string>(); //First one is the main answer, the one shown on tiles
        public List<string> wrong = new List<string>();

        public string MainAnswer => accepted.Count > 0 ? accepted[0] : string.Empty;
    }

    //One row from the Questions tab, already checked by the importer
    [Serializable]
    public class QuestionData
    {
        public string id;
        public int lesson;
        public WordClass wordClass;
        public QuestionFormat format;
        public string prompt; //Keeps the {漢字|かんじ} markup and ＿ blanks
        [NonSerialized] public string practiceCue;
        //Realm 0 builds its questions on the fly, these never come from the sheet
        [NonSerialized] public string subject; //Study id this question trains, kana-か or word-いぬ
        [NonSerialized] public bool teaches; //First time: the discovery card comes up before it's asked
        [NonSerialized] public string audioKey; //Pronunciation clip to play, if there is one
        [NonSerialized] public bool playOnShow; //Hear-and-tap questions play the sound as they appear
        [NonSerialized] public int choiceCount; //0 = whatever the difficulty says
        public string instruction;
        public List<AnswerSlot> slots = new List<AnswerSlot>();
        public string rule;
        public string focusChoice, feedback;

        public string Explain(string selected)
        {
            if (!string.IsNullOrEmpty(feedback) && !string.IsNullOrEmpty(selected) &&
                (string.IsNullOrEmpty(focusChoice) || focusChoice == selected))
                return feedback;
            return rule;
        }
        // A teacher's explicit contrast wins. Other choices get a usage cue
        // alongside the sentence rule, without claiming the choice is always invalid.
        public string Diagnose(string selected)
        {
            // Generic feedback may describe a different example in this grammar family.
            var note = !string.IsNullOrEmpty(rule) && string.IsNullOrEmpty(focusChoice) ? rule : Explain(selected);
            if (string.IsNullOrEmpty(selected) || selected == focusChoice && !string.IsNullOrEmpty(feedback)) return note;
            string cue;
            switch (selected)
            {
                case "を": cue = "often marks the object of an action"; break;
                case "で": cue = "can mark where an action happens or how it is done"; break;
                case "に": cue = "can mark a destination, a time or a location of existence"; break;
                case "へ": cue = "points toward a destination"; break;
                case "は": cue = "sets the topic or marks a contrast"; break;
                case "も": cue = "often adds another case meaning “also”"; break;
                case "が": cue = "can identify the subject"; break;
                case "の": cue = "can link nouns or show possession"; break;
                case "と": cue = "can link nouns or mark a companion"; break;
                case "から": cue = "can mark a starting point"; break;
                case "まで": cue = "can mark an endpoint"; break;
                case "か": cue = "can turn a statement into a question"; break;
                case "これ": cue = "means this one near the speaker"; break;
                case "それ": cue = "means that one near the listener or already mentioned"; break;
                case "あれ": cue = "means that one over there"; break;
                case "どれ": cue = "asks which one without a following noun"; break;
                case "この": cue = "means this and goes before a noun"; break;
                case "その": cue = "means that and goes before a noun"; break;
                case "あの": cue = "points to a distant noun that follows"; break;
                case "どの": cue = "asks which and needs a noun after it"; break;
                case "ここ": case "そこ": case "あそこ": cue = "refers to a place"; break;
                case "どこ": cue = "asks where"; break;
                case "いくら": cue = "asks how much"; break;
                case "だれ": case "どなた": cue = "asks who"; break;
                case "いつ": cue = "asks when"; break;
                case "なんじ": case "何時": cue = "asks what time"; break;
                case "なんさい": case "何歳": case "おいくつ": cue = "can ask someone's age"; break;
                case "なん": cue = "asks what"; break;
                case "えん": cue = "counts yen"; break;
                case "さい": cue = "counts years of age"; break;
                case "ましょう": cue = "suggests doing something together"; break;
                case "ます": cue = "is a polite non-past verb ending"; break;
                case "ません": cue = "is a polite negative verb ending"; break;
                case "ました": cue = "marks a polite past action"; break;
                case "ませんでした": cue = "marks a negative past action"; break;
                case "です": cue = "ends a polite non-past statement"; break;
                case "ですか": cue = "asks a polite question"; break;
                case "でした": cue = "is the past of です"; break;
                default: return "You chose " + RubyMarkup.StripReadings(selected) + ". " + note;
            }
            return selected + " " + cue + ". " + note;
        }

        public string english;
        public string grammar; //Id from the Grammar tab, empty for rows that only practise a word
        public List<string> tags = new List<string>();
        public int sheetRow; //So a weird question can be traced back to its row in the sheet

        public List<string> wordIds = new List<string>();

        public int BlankCount => ContentText.CountBlanks(prompt);
    }
}
