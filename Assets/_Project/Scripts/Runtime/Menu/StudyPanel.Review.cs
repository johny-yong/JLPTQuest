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
        CustomDeck returnDeck;
        readonly List<AnswerHistory> history = new List<AnswerHistory>();
        readonly List<Action> retries = new List<Action>();
        readonly List<string> wordChanges = new List<string>();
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
            var (grammar, words, mistakes) = DailyCards(db);
            summary.grammar = grammar.Count;
            summary.words = words.Count;
            summary.mistakes = mistakes.Count;
            return summary;
        }

        static (List<QuestionData> grammar, List<WordData> words, List<QuestionData> mistakes) DailyCards(ContentDatabase db)
        {
            long now = DateTime.UtcNow.Ticks;
            // Use the same tie breaker for the Home count and the actual round.
            var random = new System.Random(Save.playLog.Count);
            var grammar = StudyPlan.DueGrammar(Save, now).Select(r => Pool(db, r.grammarId, random).FirstOrDefault()).Where(q => q != null).ToList();
            var words = StudyPlan.DueWords(Save, db.words, now);
            var mistakes = Mistakes(db).Where(q => !grammar.Contains(q)).Take(StudyPlan.MistakesPerReview).ToList();
            return (grammar, words, mistakes);
        }

        static IEnumerable<QuestionData> Mistakes(ContentDatabase db) => Save.mistakes.Select(db.GetQuestion).Where(q => q != null);

        //Single-blank Strike questions are the ones that work as a four-choice card
        static List<QuestionData> Pool(ContentDatabase db, string grammar, System.Random random)
        {
            return StudyPlan.Sentences(db.AllQuestions().Where(q => q.grammar == grammar &&
                q.format == QuestionFormat.Strike && !q.tags.Contains("boss-only") &&
                q.slots.Count == 1 && q.slots[0].wrong.Count > 0), Save, random);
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
            var (grammar, words, mistakes) = DailyCards(database);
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
            history.Clear();
            retries.Clear();
            wordChanges.Clear();
            score = asked = 0;
            practiceQueue.Clear();
        }

        void NextReview()
        {
            if (practiceQueue.Count > 0) { practiceQueue.Dequeue()(); return; }
            End();
        }

        void PauseLink()
        {
            var label = Line("Pause round", "Pause review", kit ? kit.body : font, 34, InkColors.InkSoft);
            label.raycastTarget = true;
            label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 80;
            var button = label.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = label;
            button.onClick.AddListener(Stop);
        }

        void Stop() => Results(practiceQueue.Count + 1);
        void End() => Results(0);

        string Schedule()
        {
            int due = Summary(database).Total;
            return due > 0 ? due + (due == 1 ? " card still due" : " cards still due") + " in Daily Review." : NextLine();
        }

        void Results(int left)
        {
            string status = left > 0 ? "PAUSED" : "COMPLETE";
            string main = asked == 0 ? (left > 0 ? "Paused" : "No scored cards") : score + " / " + asked;
            Page(roundTitle + "   ·   " + status, main,
                (left > 0 ? left + " unanswered in this round.\n" : "") + Schedule());
            LearningNotes(history, wordChanges);
            if (left > 0 && resume != null)
            {
                back = resume;
                Choice("Continue round", resume);
            }
            if (left == 0 && retries.Count > 0) Choice("Retry missed cards  ·  " + retries.Count, () =>
            {
                var again = retries.ToArray();
                Begin("SECOND TRY");
                foreach (var ask in again) practiceQueue.Enqueue(ask);
                NextReview();
            });
            Choice(left > 0 ? "Leave round" : "Done", Close);
        }

        Action resume;
        void LearningNotes(List<AnswerHistory> turns, List<string> words)
        {
            var notes = new List<string>();
            foreach (var g in turns.Where(e => !string.IsNullOrEmpty(e.grammar)).GroupBy(e => e.grammar)
                .OrderByDescending(g => g.Count(e => !e.correct)))
            {
                int before = g.First().boxBefore, after = g.Last().boxAfter;
                int misses = g.Count(e => !e.correct);
                if (before == after && misses == 0) continue;
                var point = database.GetGrammar(g.Key);
                if (point == null) continue;
                string change = before == after ? "" : MasteryName(before) + " → " + MasteryName(after);
                if (misses > 0) change += (change.Length > 0 ? "  ·  " : "") + misses + " missed";
                notes.Add(RubyMarkup.StripReadings(point.name) + "\n" + change);
            }
            notes.AddRange(words);
            if (notes.Count == 0) return;
            Line("Learning", "STUDY NOTES", kit ? kit.bold : font, 29, InkColors.Vermilion, 6);
            foreach (var note in notes) Line("Change", note, kit ? kit.body : font, 34, InkColors.Ink);
        }

        public static void BattleReview(Transform host, TMP_FontAsset face, ContentDatabase db,
            List<AnswerHistory> turns, Action retry)
        {
            if (Visible || !db) return;
            var panel = Create(host, face, db, null);
            int right = turns.Count(e => e.correct);
            int points = turns.Select(e => e.grammar).Where(id => !string.IsNullOrEmpty(id)).Distinct().Count();
            panel.Page("BATTLE REVIEW", right + " / " + turns.Count,
                points + (points == 1 ? " grammar point practised" : " grammar points practised"));
            panel.LearningNotes(turns, new List<string>());
            if (retry != null) panel.Choice("Practise mistakes", () => { panel.Close(); retry(); });
            panel.Choice("Back to results", panel.Close);
        }

        string Left => roundTitle + "   ·   " + (practiceQueue.Count + 1) + " left";

        void Detail(GrammarData point, Action previous = null)
        {
            var record = SaveSystem.Progress.ReviewRecord(point.id);
            string status = record == null ? "NEW" : MasteryName(record.box).ToUpperInvariant() + "   ·   " +
                (record.dueUtcTicks <= DateTime.UtcNow.Ticks ? "DUE NOW" :
                "NEXT " + new DateTime(record.dueUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm"));
            Page(status, RubyMarkup.StripReadings(point.pattern), RubyMarkup.StripReadings(point.explanation));
            back = previous;
            var pool = PracticePool(point.id);
            if (pool.Count > 0 && !(previous != null && practiceQueue.Count > 0)) Choice("Practise this point", () =>
            {
                Begin(RubyMarkup.StripReadings(point.name).ToUpperInvariant());
                foreach (var q in pool.Take(5)) practiceQueue.Enqueue(() => Ask(q));
                NextReview();
            });
            if (!string.IsNullOrEmpty(point.example) || pool.Count > 0) Choice("Examples", () => Examples(point, pool, 0, previous));
            if (!string.IsNullOrEmpty(point.comparison) || !string.IsNullOrEmpty(point.commonMistake) || !string.IsNullOrEmpty(point.register))
                Choice("Usage and common mistakes", () =>
                {
                    Page(string.IsNullOrEmpty(point.register) ? "USAGE" : point.register.ToUpperInvariant(), point.comparison ?? point.name, point.commonMistake);
                    back = () => Detail(point, previous);
                    Choice("Back", back);
                });
            var prior = string.IsNullOrEmpty(point.prerequisite) ? null : database.GetGrammar(point.prerequisite);
            if (prior != null) Choice("Review first   ·   " + RubyMarkup.StripReadings(prior.name), () => Detail(prior, () => Detail(point, previous)));
            if (previous == null && readScroll != null) Choice("Read the floor scroll", () =>
            {
                var open = readScroll;
                Close();
                open();
            });
            Choice(previous == null ? "Done" : "Back", previous ?? Close);
        }

        void Examples(GrammarData point, List<QuestionData> pool, int index, Action previous)
        {
            var lines = pool.Select(q => (jp: q.prompt.Replace("＿", q.slots[0].MainAnswer), en: q.english)).ToList();
            if (!string.IsNullOrEmpty(point.example)) lines.Insert(0, (point.example, point.exampleEnglish));
            lines = lines.GroupBy(l => l.jp).Select(g => g.First()).ToList();
            Page("EXAMPLE   " + (index + 1) + " / " + lines.Count, RubyMarkup.StripReadings(lines[index].jp), lines[index].en);
            if (lines.Count > 1) Choice("Next example", () => Examples(point, pool, (index + 1) % lines.Count, previous));
            back = () => Detail(point, previous);
            Choice("Back", back);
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
                q.Diagnose(last?.selected));
            if (q.slots.Count == 1 && q.slots[0].wrong.Count > 0) Choice("Try it again", () => Ask(q));
            var point = string.IsNullOrEmpty(q.grammar) ? null : database.GetGrammar(q.grammar);
            if (point != null) Choice("Read the grammar note", () => Detail(point, () => Notebook(q, inRound)));
            if (inRound) { back = NextReview; Choice("Next", NextReview); }
            else Choice("Done", Close);
        }

        void Ask(QuestionData q)
        {
            var slot = q.slots[0];
            Page(Left, RubyMarkup.StripReadings(q.prompt), q.instruction);
            resume = () => Ask(q);
            Answers();
            var options = slot.wrong.OrderBy(x => random.Next()).Take(3).ToList();
            options.Add(slot.MainAnswer);
            ListShuffle.Shuffle(options, random);
            foreach (var answer in options) Choice(RubyMarkup.StripReadings(answer), () =>
            {
                bool right = answer == slot.MainAnswer;
                var round = new QuestionRound { question = q, options = options, correctIndex = options.IndexOf(slot.MainAnswer),
                    source = "review", isHeart = true, mistakeId = q.id };
                SaveSystem.Progress.RecordTurn("review", new RoundResult { round = round, correct = right, chosenIndex = options.IndexOf(answer) });
                history.Add(Save.playLog.Last());
                if (!right) retries.Add(() => Ask(q));
                Feedback(right, RubyMarkup.StripReadings(PromptDisplay.Filled(q.prompt, slot.MainAnswer)),
                    q.english + "\n" + q.Diagnose(right ? null : answer));
            });
            PauseLink();
        }

        void AskWord(WordData word)
        {
            var record = Save.study.Find(item => item.id == word.id);
            string level = record == null ? "New" : MasteryName(record.level);
            Page(Left, RubyMarkup.StripReadings(word.word), level + "   ·   Choose the meaning");
            resume = () => AskWord(word);
            Answers();
            var choices = database.words.Where(w => w.word != word.word && w.meaning != word.meaning)
                .OrderByDescending(w => w.category == word.category).ThenBy(w => random.Next())
                .Select(w => w.meaning).Distinct().Take(3).ToList();
            choices.Add(word.meaning);
            ListShuffle.Shuffle(choices, random);
            foreach (var answer in choices) Choice(answer, () =>
            {
                bool right = answer == word.meaning;
                var item = Record(word.id);
                int before = item.level;
                item.Review(right, DateTime.UtcNow);
                if (!right) retries.Add(() => AskWord(word));
                if (item.level != before || !right)
                    wordChanges.Add(RubyMarkup.StripReadings(word.word) + "  ·  " +
                        (right ? level + " → " + MasteryName(item.level) : "Revisit  ·  " + word.meaning));
                Feedback(right, word.reading + "   ·   " + word.meaning, (right ? "" : "You chose “" + answer + "”.\n") + word.example + "\n" + word.exampleEnglish);
            });
            PauseLink();
        }

        void Feedback(bool right, string answer, string explanation)
        {
            asked++;
            if (right) score++;
            SaveSystem.Save();
            Page(right ? "CORRECT" : "NOT QUITE", answer, explanation);
            back = NextReview;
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
                Choice("Look through the cards", () => { returnDeck = deck; cards = words; Definition(0); });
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
