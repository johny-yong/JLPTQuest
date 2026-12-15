using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace JLPTQuest
{
    /*
        Rounds of questions on the study card. Home's review card starts today's round in one tap,
        the Codex starts the rest (a grammar point, words, mistakes, a custom deck). Every round ends on a result card.
    */
    public partial class StudyPanel
    {
        readonly System.Random random = new System.Random();
        readonly Queue<Action> practiceQueue = new Queue<Action>();
        static readonly string[] Mastery = { "Learning", "Familiar", "Practising", "Confident", "Proficient", "Mastered" };
        string roundTitle = "REVIEW";
        int score, asked;
        Action readScroll; //Grammar card only: open the floor scroll this point came from

        public static string MasteryName(int box) => Mastery[Mathf.Clamp(box, 0, Mastery.Length - 1)];

        //What Home's review card shows. Built from the same lists Daily asks, so the count always matches
        public struct DailySummary
        {
            public int grammar, words, mistakes;
            public long nextDue;
            public int Total => grammar + words + mistakes;
        }

        public static DailySummary Summary(ContentDatabase db)
        {
            var summary = new DailySummary { nextDue = StudyPlan.NextDue(Save, DateTime.UtcNow.Ticks) };
            if (!db) return summary;
            var (grammar, words, mistakes) = DailyCards(db, new System.Random(0));
            summary.grammar = grammar.Count;
            summary.words = words.Count;
            summary.mistakes = mistakes.Count;
            return summary;
        }

        static (List<QuestionData> grammar, List<WordData> words, List<QuestionData> mistakes) DailyCards(ContentDatabase db, System.Random random)
        {
            long now = DateTime.UtcNow.Ticks;
            var grammar = StudyPlan.DueGrammar(Save, now).Select(r => Pool(db, r.grammarId, random).FirstOrDefault()).Where(q => q != null).ToList();
            var words = StudyPlan.DueWords(Save, db.words, now);
            var mistakes = Mistakes(db).Where(q => !grammar.Contains(q)).Take(StudyPlan.MistakesPerReview).ToList();
            return (grammar, words, mistakes);
        }

        static IEnumerable<QuestionData> Mistakes(ContentDatabase db) => Save.mistakes.Select(db.GetQuestion).Where(q => q != null);

        //Single-blank Strike questions are the ones that work as a four-choice card
        static List<QuestionData> Pool(ContentDatabase db, string grammar, System.Random random)
        {
            return db.AllQuestions().Where(q => q.grammar == grammar && q.format == QuestionFormat.Strike &&
                !q.tags.Contains("boss-only") && q.slots.Count == 1 && q.slots[0].wrong.Count > 0)
                .OrderBy(q => Save.playLog.FindLastIndex(e => e.prompt == q.prompt))
                .ThenBy(q => random.Next()).ToList();
        }

        List<QuestionData> PracticePool(string grammar) => Pool(database, grammar, random);

        //Home's review card: straight into today's cards, no menu in between
        public static void StartDaily(Transform host, TMP_FontAsset font, ContentDatabase db, Action closed)
        {
            if (Visible || !db) return;
            Create(host, font, db, closed).Daily();
        }

        void Daily()
        {
            var (grammar, words, mistakes) = DailyCards(database, random);
            if (grammar.Count + words.Count + mistakes.Count == 0) { CaughtUp(); return; }
            Begin("DAILY REVIEW");
            foreach (var q in grammar) practiceQueue.Enqueue(() => Ask(q));
            foreach (var w in words) practiceQueue.Enqueue(() => AskWord(w));
            foreach (var q in mistakes) practiceQueue.Enqueue(() => AskOrNote(q));
            NextReview();
        }

        void CaughtUp()
        {
            Page("DAILY REVIEW", "All caught up", NextLine());
            var weak = Weakest(5);
            if (weak.Count > 0) Choice("Practise your weakest", () =>
            {
                Begin("PRACTICE");
                foreach (var question in weak) practiceQueue.Enqueue(question);
                NextReview();
            });
            Choice("Done", Close);
        }

        string NextLine()
        {
            long next = StudyPlan.NextDue(Save, DateTime.UtcNow.Ticks);
            return next == 0 ? "Win battles and your reviews start here." :
                "Next review " + StudyPlan.Until(new TimeSpan(next - DateTime.UtcNow.Ticks)) + ".";
        }

        //Most-missed grammar first, then the shakiest words the player has met
        List<Action> Weakest(int count)
        {
            var list = new List<Action>();
            foreach (var (grammar, _) in StudyPlan.WeakGrammar(Save).Take(2))
            {
                var q = PracticePool(grammar).FirstOrDefault();
                if (q != null) list.Add(() => Ask(q));
            }
            var words = database.words.Select(w => (w, item: Save.study.Find(i => i.id == w.id)))
                .Where(x => x.item != null && StudyPlan.Known(x.item))
                .OrderBy(x => x.item.missed ? 0 : 1).ThenBy(x => x.item.level).ThenBy(x => random.Next())
                .Take(Mathf.Max(0, count - list.Count)).Select(x => x.w).ToList();
            foreach (var w in words) list.Add(() => AskWord(w));
            return list;
        }

        //Codex: practise a set of words (Word Seals, bookmarks)
        public static void PractiseWords(Transform host, TMP_FontAsset font, ContentDatabase db, List<WordData> words, string title, Action closed)
        {
            if (Visible || !db || words.Count == 0) return;
            var panel = Create(host, font, db, closed);
            panel.Begin(title);
            foreach (var w in words.OrderBy(_ => panel.random.Next()).Take(10)) panel.practiceQueue.Enqueue(() => panel.AskWord(w));
            panel.NextReview();
        }

        //Codex: one round over the notebook and the missed words
        public static void PractiseMistakes(Transform host, TMP_FontAsset font, ContentDatabase db, Action closed)
        {
            if (Visible || !db) return;
            var panel = Create(host, font, db, closed);
            panel.Begin("MISTAKES");
            foreach (var q in Mistakes(db).Take(10)) panel.practiceQueue.Enqueue(() => panel.AskOrNote(q));
            foreach (var w in StudyPlan.MissedWords(Save, db.words).Take(5)) panel.practiceQueue.Enqueue(() => panel.AskWord(w));
            panel.NextReview();
        }

        //Codex: a few questions on each of these grammar points
        public static void PractiseGrammar(Transform host, TMP_FontAsset font, ContentDatabase db, IEnumerable<string> grammar, string title, Action closed)
        {
            if (Visible || !db) return;
            var panel = Create(host, font, db, closed);
            panel.Begin(title);
            foreach (string id in grammar)
                foreach (var q in panel.PracticePool(id).Take(3)) panel.practiceQueue.Enqueue(() => panel.Ask(q));
            panel.NextReview();
        }

        public static void GrammarCard(Transform host, TMP_FontAsset font, ContentDatabase db, GrammarData point, Action scroll, Action closed)
        {
            if (Visible || !db || point == null) return;
            var panel = Create(host, font, db, closed);
            panel.readScroll = scroll;
            panel.Detail(point);
        }

        public static void MistakeCard(Transform host, TMP_FontAsset font, ContentDatabase db, QuestionData q, Action closed)
        {
            if (Visible || !db || q == null) return;
            var panel = Create(host, font, db, closed);
            panel.Begin("MISTAKE");
            panel.Notebook(q, false);
        }

        public static void DeckCard(Transform host, TMP_FontAsset font, ContentDatabase db, CustomDeck deck, Action closed)
        {
            if (Visible || !db || deck == null) return;
            Create(host, font, db, closed).Deck(deck);
        }

        void Begin(string title)
        {
            roundTitle = title;
            score = asked = 0;
            practiceQueue.Clear();
        }

        void NextReview()
        {
            if (practiceQueue.Count > 0) { practiceQueue.Dequeue()(); return; }
            End();
        }

        //Every round finishes here: how it went and when the next one is
        void End()
        {
            practiceQueue.Clear();
            Page(roundTitle + "   ·   DONE", asked == 0 ? "Nothing to practise" : score + " / " + asked, NextLine() + "\nYour progress is saved after each answer.");
            Choice("Done", Close);
        }

        string Left => roundTitle + "   ·   " + (practiceQueue.Count + 1) + " left";

        void Detail(GrammarData point)
        {
            var record = SaveSystem.Progress.ReviewRecord(point.id);
            string status = record == null ? "NEW" : MasteryName(record.box).ToUpperInvariant() + "   ·   " +
                (record.dueUtcTicks <= DateTime.UtcNow.Ticks ? "DUE NOW" :
                "NEXT " + new DateTime(record.dueUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm"));
            Page(status, RubyMarkup.StripReadings(point.pattern), RubyMarkup.StripReadings(point.explanation));
            var pool = PracticePool(point.id);
            if (pool.Count > 0) Choice("Practise this point", () =>
            {
                Begin(RubyMarkup.StripReadings(point.name).ToUpperInvariant());
                foreach (var q in pool.Take(5)) practiceQueue.Enqueue(() => Ask(q));
                NextReview();
            });
            if (!string.IsNullOrEmpty(point.example) || pool.Count > 0) Choice("Examples", () => Examples(point, pool, 0));
            if (!string.IsNullOrEmpty(point.comparison) || !string.IsNullOrEmpty(point.commonMistake) || !string.IsNullOrEmpty(point.register))
                Choice("Usage and common mistakes", () =>
                {
                    Page(string.IsNullOrEmpty(point.register) ? "USAGE" : point.register.ToUpperInvariant(), point.comparison ?? point.name, point.commonMistake);
                    Choice("Back", () => Detail(point));
                });
            var prior = string.IsNullOrEmpty(point.prerequisite) ? null : database.GetGrammar(point.prerequisite);
            if (prior != null) Choice("Review first   ·   " + RubyMarkup.StripReadings(prior.name), () => Detail(prior));
            if (readScroll != null) Choice("Read the floor scroll", () =>
            {
                var open = readScroll;
                Close();
                open();
            });
            Choice("Done", Close);
        }

        void Examples(GrammarData point, List<QuestionData> pool, int index)
        {
            var lines = pool.Select(q => (jp: q.prompt.Replace("＿", q.slots[0].MainAnswer), en: q.english)).ToList();
            if (!string.IsNullOrEmpty(point.example)) lines.Insert(0, (point.example, point.exampleEnglish));
            lines = lines.GroupBy(l => l.jp).Select(g => g.First()).ToList();
            Page("EXAMPLE   " + (index + 1) + " / " + lines.Count, RubyMarkup.StripReadings(lines[index].jp), lines[index].en);
            if (lines.Count > 1) Choice("Next example", () => Examples(point, pool, (index + 1) % lines.Count));
            Choice("Back", () => Detail(point));
        }

        void AskOrNote(QuestionData q)
        {
            if (q.slots.Count == 1 && q.slots[0].wrong.Count > 0) Ask(q);
            else Notebook(q, true);
        }

        void Notebook(QuestionData q, bool inRound)
        {
            var last = Save.playLog.LastOrDefault(e => e.question == q.id && !e.correct);
            Page("MISTAKE", RubyMarkup.StripReadings(q.prompt),
                (string.IsNullOrEmpty(last?.selected) ? "" : "You chose " + RubyMarkup.StripReadings(last.selected) + "\n") + q.Explain(last?.selected));
            if (q.slots.Count == 1 && q.slots[0].wrong.Count > 0) Choice("Try it again", () => Ask(q));
            var point = string.IsNullOrEmpty(q.grammar) ? null : database.GetGrammar(q.grammar);
            if (point != null) Choice("Read the grammar note", () => Detail(point));
            if (inRound) Choice("Next", NextReview);
            else Choice("Done", Close);
        }

        void Ask(QuestionData q)
        {
            var slot = q.slots[0];
            Page(Left, RubyMarkup.StripReadings(q.prompt), q.instruction);
            var options = slot.wrong.OrderBy(x => random.Next()).Take(3).ToList();
            options.Add(slot.MainAnswer);
            ListShuffle.Shuffle(options, random);
            foreach (var answer in options) Choice(RubyMarkup.StripReadings(answer), () =>
            {
                bool right = answer == slot.MainAnswer;
                var round = new QuestionRound { question = q, options = options, correctIndex = options.IndexOf(slot.MainAnswer),
                    source = "review", isHeart = true, mistakeId = q.id };
                SaveSystem.Progress.RecordTurn("review", new RoundResult { round = round, correct = right, chosenIndex = options.IndexOf(answer) });
                Feedback(right, RubyMarkup.StripReadings(PromptDisplay.Filled(q.prompt, slot.MainAnswer)),
                    q.english + "\n" + q.Explain(right ? null : answer));
            });
            Choice("Stop here", End);
        }

        void AskWord(WordData word)
        {
            var record = Save.study.Find(item => item.id == word.id);
            string level = record == null ? "New" : MasteryName(record.level);
            Page(Left, RubyMarkup.StripReadings(word.word), level + "   ·   Choose the meaning");
            var choices = database.words.Where(w => w.word != word.word && w.meaning != word.meaning)
                .OrderByDescending(w => w.category == word.category).ThenBy(w => random.Next())
                .Select(w => w.meaning).Distinct().Take(3).ToList();
            choices.Add(word.meaning);
            ListShuffle.Shuffle(choices, random);
            foreach (var answer in choices) Choice(answer, () =>
            {
                bool right = answer == word.meaning;
                Record(word.id).Review(right, DateTime.UtcNow);
                Feedback(right, word.reading + "   ·   " + word.meaning, word.example + "\n" + word.exampleEnglish);
            });
            Choice("Stop here", End);
        }

        void Feedback(bool right, string answer, string explanation)
        {
            asked++;
            if (right) score++;
            SaveSystem.Save();
            Page(right ? "CORRECT" : "NOT QUITE", answer, explanation);
            Choice(practiceQueue.Count > 0 ? "Next" : "See results", NextReview);
        }

        //A deck the player made: practise it, flip through it, or let it go
        void Deck(CustomDeck deck)
        {
            var words = deck.cards.Select(id => database.words.Find(w => w.id == id)).Where(w => w != null).ToList();
            Page("CUSTOM DECK", deck.name, words.Count + (words.Count == 1 ? " card" : " cards") + "   ·   made " +
                new DateTime(deck.createdUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMM"));
            if (words.Count > 0)
            {
                Choice("Practise", () =>
                {
                    Begin(deck.name.ToUpperInvariant());
                    foreach (var w in words.OrderBy(_ => random.Next())) practiceQueue.Enqueue(() => AskWord(w));
                    NextReview();
                });
                Choice("Look through the cards", () => { cards = words; Definition(0); });
            }
            Choice("Delete deck", () =>
            {
                Page("DELETE DECK", deck.name, "Only the deck goes. Your bookmarks and progress stay.");
                Choice("Keep it", () => Deck(deck));
                Choice("Delete", () =>
                {
                    Save.decks.Remove(deck);
                    Close();
                });
            });
            Choice("Done", Close);
        }
    }
}
