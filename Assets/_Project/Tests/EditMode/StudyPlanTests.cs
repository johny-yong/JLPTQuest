using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace JLPTQuest.Tests
{
    public class StudyPlanTests
    {
        static readonly DateTime Now = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

        static List<WordData> Words() => new List<WordData>
        {
            new WordData { id = "w1", word = "先生" }, new WordData { id = "w2", word = "学生" }, new WordData { id = "w3", word = "本" }
        };

        [Test]
        public void OnlyMetWordsThatAreDueCount()
        {
            var save = new SaveData();
            save.study.Add(new StudyItem { id = "w1", met = true, dueUtcTicks = Now.AddHours(-1).Ticks });
            save.study.Add(new StudyItem { id = "w2", met = true, dueUtcTicks = Now.AddDays(2).Ticks });
            save.study.Add(new StudyItem { id = "w3", dueUtcTicks = 0 }); //never met, never surprise the player with it
            var due = StudyPlan.DueWords(save, Words(), Now.Ticks);
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual("w1", due[0].id);
        }

        [Test]
        public void DueGrammarIsOldestFirst()
        {
            var save = new SaveData();
            save.grammarReview.Add(new GrammarReviewRecord { grammarId = "late", dueUtcTicks = Now.AddMinutes(-5).Ticks });
            save.grammarReview.Add(new GrammarReviewRecord { grammarId = "early", dueUtcTicks = Now.AddDays(-2).Ticks });
            save.grammarReview.Add(new GrammarReviewRecord { grammarId = "future", dueUtcTicks = Now.AddDays(1).Ticks });
            var due = StudyPlan.DueGrammar(save, Now.Ticks);
            CollectionAssert.AreEqual(new[] { "early", "late" }, due.ConvertAll(r => r.grammarId));
        }

        [Test]
        public void NextDueIsTheSoonestFutureReview()
        {
            var save = new SaveData();
            Assert.AreEqual(0, StudyPlan.NextDue(save, Now.Ticks));
            save.grammarReview.Add(new GrammarReviewRecord { grammarId = "g", dueUtcTicks = Now.AddDays(3).Ticks });
            save.study.Add(new StudyItem { id = "w1", met = true, dueUtcTicks = Now.AddHours(5).Ticks });
            Assert.AreEqual(Now.AddHours(5).Ticks, StudyPlan.NextDue(save, Now.Ticks));
        }

        [Test]
        public void UntilReadsNaturally()
        {
            Assert.AreEqual("in 25 min", StudyPlan.Until(TimeSpan.FromMinutes(24.2)));
            Assert.AreEqual("in 3 h", StudyPlan.Until(TimeSpan.FromHours(3.1)));
            Assert.AreEqual("tomorrow", StudyPlan.Until(TimeSpan.FromHours(23)));
            Assert.AreEqual("in 4 days", StudyPlan.Until(TimeSpan.FromDays(4)));
        }

        [Test]
        public void RecoveryNeedsDifferentPromptsAndUnaidedAnswers()
        {
            var save = new SaveData();
            for (int i = 0; i < 5; i++)
                save.playLog.Add(new AnswerHistory { grammar = "wa", prompt = "A", correct = i >= 2 });
            Assert.AreEqual(1, StudyPlan.WeakGrammar(save).Count);
            save.playLog.Add(new AnswerHistory { grammar = "wa", correct = true, hinted = true, prompt = "B" });
            Assert.AreEqual(1, StudyPlan.WeakGrammar(save).Count);
            save.playLog.Add(new AnswerHistory { grammar = "wa", correct = true, prompt = "B" });
            Assert.IsEmpty(StudyPlan.WeakGrammar(save));
        }

        [Test]
        public void FreshExamplesBeatRepeatedPrompts()
        {
            var save = new SaveData();
            save.playLog.Add(new AnswerHistory { prompt = "A" });
            var pool = new[] { new QuestionData { prompt = "A" }, new QuestionData { prompt = "B" }, new QuestionData { prompt = "B" } };
            var cards = StudyPlan.Sentences(pool, save, new System.Random(7));
            Assert.AreEqual(2, cards.Count);
            Assert.AreEqual("B", cards[0].prompt);
        }

        [Test]
        public void DiagnosisRespectsTeacherFeedback()
        {
            var q = new QuestionData { focusChoice = "を", feedback = "Teacher note", rule = "Use the topic." };
            Assert.AreEqual("Teacher note", q.Diagnose("を"));
            StringAssert.Contains("destination", q.Diagnose("に"));
            Assert.AreEqual(q.rule, q.Diagnose(null));
        }

        [Test]
        public void WeakGrammarNeedsTwoMisses()
        {
            var save = new SaveData();
            save.playLog.Add(new AnswerHistory { grammar = "wa", correct = false });
            save.playLog.Add(new AnswerHistory { grammar = "wa", correct = false });
            save.playLog.Add(new AnswerHistory { grammar = "ga", correct = false });
            save.playLog.Add(new AnswerHistory { grammar = "ga", correct = true });
            var weak = StudyPlan.WeakGrammar(save);
            Assert.AreEqual(1, weak.Count);
            Assert.AreEqual("wa", weak[0].grammar);
            Assert.AreEqual(2, weak[0].misses);
        }

        [Test]
        public void NewDecksGetFreshNamesAndNoDuplicateCards()
        {
            var save = new SaveData();
            var first = StudyPlan.NewDeck(save, new[] { "w1", "w2", "w1" }, Now);
            save.decks.Add(new CustomDeck { name = "Deck 3" });
            var second = StudyPlan.NewDeck(save, new[] { "w3" }, Now);
            Assert.AreEqual("Deck 1", first.name);
            CollectionAssert.AreEqual(new[] { "w1", "w2" }, first.cards);
            Assert.AreEqual("Deck 4", second.name); //Deck 3 is taken
            Assert.AreNotEqual(first.id, second.id);
        }

        [Test]
        public void DecksSurviveASaveRoundTrip()
        {
            var save = new SaveData();
            StudyPlan.NewDeck(save, new[] { "w1" }, Now);
            var back = SaveJson.Read(SaveJson.Write(save));
            Assert.AreEqual(1, back.decks.Count);
            Assert.AreEqual("Deck 1", back.decks[0].name);
            Assert.AreEqual("w1", back.decks[0].cards[0]);
        }
    }
}
