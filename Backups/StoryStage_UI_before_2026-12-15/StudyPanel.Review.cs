using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace JLPTQuest
{
    public partial class StudyPanel
    {
        readonly System.Random random = new System.Random();
        readonly Queue<Action> practiceQueue = new Queue<Action>();
        static readonly string[] Mastery = { "Learning", "Familiar", "Practising", "Confident", "Proficient", "Mastered" };

        public static void OpenReview(Transform host, TMP_FontAsset font, ContentDatabase db)
        {
            if (Visible || !db) return;
            var panel = Create(host, font);
            panel.database = db;
            panel.ReviewHome();
        }

        List<QuestionData> PracticePool(string grammar)
        {
            return database.AllQuestions().Where(q => q.grammar == grammar && q.format == QuestionFormat.Strike &&
                !q.tags.Contains("boss-only") && q.slots.Count == 1 && q.slots[0].wrong.Count > 0)
                .OrderBy(q => Save.playLog.FindLastIndex(e => e.prompt == q.prompt))
                .ThenBy(q => random.Next()).ToList();
        }

        void ReviewHome()
        {
            practiceQueue.Clear();
            score = 0;
            long now = DateTime.UtcNow.Ticks;
            var due = Save.grammarReview.Where(r => r.dueUtcTicks <= now)
                .OrderBy(r => r.dueUtcTicks).Select(r => PracticePool(r.grammarId).FirstOrDefault())
                .Where(q => q != null).ToList();
            var words = database.words.Where(w => Save.study.Exists(i => i.id == w.id &&
                (i.met || i.saved || i.lookups > 0 || i.level > 0) && i.dueUtcTicks <= now)).ToList();
            var mistakes = Save.mistakes.Select(database.GetQuestion).Where(q => q != null).ToList();
            var missedWords = database.words.Where(w => Save.study.Exists(i => i.id == w.id && i.missed)).ToList();
            var weak = Save.playLog.Where(e => !e.correct && !string.IsNullOrEmpty(e.grammar))
                .GroupBy(e => e.grammar).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count())
                .Select(g => database.GetGrammar(g.Key)).Where(g => g != null).ToList();

            Page("DAILY REVIEW", due.Count + " grammar   ·   " + words.Count + " words",
                due.Count + words.Count == 0 ? "All caught up. Pick a point below to practise." : "Due now   ·   No timer or HP cost");
            if (due.Count + words.Count > 0) Choice("Begin review", () =>
            {
                foreach (var q in due) practiceQueue.Enqueue(() => Ask(q));
                foreach (var w in words) practiceQueue.Enqueue(() => AskWord(w));
                NextReview();
            });
            Choice("Mistake notebook   ·   " + (mistakes.Count + missedWords.Count), () =>
            {
                foreach (var q in mistakes) practiceQueue.Enqueue(() => Notebook(q));
                foreach (var w in missedWords) practiceQueue.Enqueue(() => AskWord(w));
                NextReview();
            });
            if (weak.Count > 0) Choice("Frequent mistakes   ·   " + weak.Count, () => Browse(weak, 0));
            Choice("Grammar mastery", () => Browse(database.grammar, 0));
            Choice("Vocabulary practice", () =>
            {
                foreach (var w in database.words.OrderBy(w => w.lesson).ThenBy(w => w.dojoOrder))
                    practiceQueue.Enqueue(() => AskWord(w));
                NextReview();
            });
            Choice("Return home", Close);
        }

        void Browse(List<GrammarData> points, int start)
        {
            Page("GRAMMAR", "Choose a point", "Mastery grows with spaced practice on new sentences.");
            foreach (var point in points.Skip(start).Take(4))
            {
                int box = SaveSystem.Progress.ReviewRecord(point.id)?.box ?? 0;
                int misses = Save.playLog.Count(e => e.grammar == point.id && !e.correct);
                Choice(RubyMarkup.StripReadings(point.name) + "   ·   " + Mastery[box] +
                    (misses > 0 ? "   ·   " + misses + " missed" : ""), () => Detail(point, () => Browse(points, start)));
            }
            if (points.Count > 4) Choice(start + 4 < points.Count ? "Next points" : "First points",
                () => Browse(points, start + 4 < points.Count ? start + 4 : 0));
            Choice("Review menu", ReviewHome);
        }

        void Detail(GrammarData point, Action back)
        {
            var record = SaveSystem.Progress.ReviewRecord(point.id);
            string status = record == null ? "New" : Mastery[record.box] + "   ·   " +
                (record.dueUtcTicks <= DateTime.UtcNow.Ticks ? "Due now" :
                new DateTime(record.dueUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm"));
            Page(status, RubyMarkup.StripReadings(point.pattern), RubyMarkup.StripReadings(point.explanation));
            var pool = PracticePool(point.id);
            if (pool.Count > 0) Choice("Practise this point", () =>
            {
                foreach (var q in pool.Take(5)) practiceQueue.Enqueue(() => Ask(q));
                NextReview();
            });
            if (!string.IsNullOrEmpty(point.example) || pool.Count > 0) Choice("Examples", () => Examples(point, pool, 0, back));
            if (!string.IsNullOrEmpty(point.comparison) || !string.IsNullOrEmpty(point.commonMistake) || !string.IsNullOrEmpty(point.register))
                Choice("Usage and common mistakes", () =>
                {
                    Page(point.register ?? "Usage", point.comparison ?? point.name, point.commonMistake);
                    Choice("Back", () => Detail(point, back));
                });
            var prior = string.IsNullOrEmpty(point.prerequisite) ? null : database.GetGrammar(point.prerequisite);
            if (prior != null) Choice("Review first   ·   " + prior.name, () => Detail(prior, back));
            Choice("Back", back);
            Choice("Review menu", ReviewHome);
        }

        void Examples(GrammarData point, List<QuestionData> pool, int index, Action back)
        {
            var lines = pool.Select(q => (jp: q.prompt.Replace("＿", q.slots[0].MainAnswer), en: q.english)).ToList();
            if (!string.IsNullOrEmpty(point.example)) lines.Insert(0, (point.example, point.exampleEnglish));
            lines = lines.GroupBy(l => l.jp).Select(g => g.First()).ToList();
            Page("EXAMPLE   " + (index + 1) + " / " + lines.Count, RubyMarkup.StripReadings(lines[index].jp), lines[index].en);
            if (lines.Count > 1) Choice("Next example", () => Examples(point, pool, (index + 1) % lines.Count, back));
            Choice("Back", () => Detail(point, back));
        }

        void NextReview()
        {
            if (practiceQueue.Count > 0) { practiceQueue.Dequeue()(); return; }
            Page("REVIEW", score == 0 ? "No more cards" : score + " correct", "Your progress is saved after each answer.");
            Choice("Review menu", ReviewHome);
            Choice("Return home", Close);
        }

        void Notebook(QuestionData q)
        {
            var last = Save.playLog.LastOrDefault(e => e.question == q.id && !e.correct);
            Page("MISTAKE NOTEBOOK", RubyMarkup.StripReadings(q.prompt),
                (string.IsNullOrEmpty(last?.selected) ? "" : "You chose " + RubyMarkup.StripReadings(last.selected) + "\n") + q.Explain(last?.selected));
            if (q.slots.Count == 1 && q.slots[0].wrong.Count > 0) Choice("Retry", () => Ask(q));
            var point = string.IsNullOrEmpty(q.grammar) ? null : database.GetGrammar(q.grammar);
            if (point != null) Choice("Read the grammar note", () => Detail(point, () => Notebook(q)));
            Choice("Next", NextReview);
            Choice("Review menu", ReviewHome);
        }

        void Ask(QuestionData q)
        {
            var slot = q.slots[0];
            Page("GRAMMAR   ·   " + (practiceQueue.Count + 1) + " left", RubyMarkup.StripReadings(q.prompt), q.instruction);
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
            Choice("Review menu", ReviewHome);
        }

        void AskWord(WordData word)
        {
            var record = Save.study.Find(item => item.id == word.id);
            string level = record == null ? "New" : Mastery[Mathf.Clamp(record.level, 0, 5)];
            Page("VOCABULARY   ·   " + (practiceQueue.Count + 1) + " left", RubyMarkup.StripReadings(word.word), level + "   ·   Choose the meaning");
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
            Choice("Review menu", ReviewHome);
        }

        void Feedback(bool right, string answer, string explanation)
        {
            if (right) score++;
            SaveSystem.Save();
            Page(right ? "CORRECT" : "REVIEW", answer, explanation);
            Choice("Continue", NextReview);
            Choice("Review menu", ReviewHome);
        }
    }
}
