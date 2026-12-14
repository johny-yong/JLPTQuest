using System;
using System.Linq;
using JLPTQuest.EditorTools;
using NUnit.Framework;
using UnityEditor;

namespace JLPTQuest.Tests
{
    public class StudyReviewTests
    {
        [Test]
        public void VocabularySurvivesUpgradeAndEarlyPractice()
        {
            var save = SaveJson.Read("{\"version\":4,\"study\":[{\"id\":\"W01-01\",\"saved\":true}]}");
            var item = save.study.Single();
            var now = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);
            item.Review(true, now);
            item.Review(true, now.AddHours(1));
            Assert.AreEqual(1, item.level);
            Assert.AreEqual(now.AddDays(1).Ticks, item.dueUtcTicks);
            item.Review(false, now.AddHours(2));
            var restored = SaveJson.Read(SaveJson.Write(save)).study.Single();
            Assert.IsTrue(restored.saved && restored.met && restored.missed);
            Assert.AreEqual(0, restored.level);
            Assert.AreEqual(now.AddHours(2).Ticks, restored.dueUtcTicks);
        }

        [Test]
        public void FutureSchemaBlocksPublication()
        {
            string raw = "Assets/_Project/Data/Raw/";
            string Tab(string name) => System.IO.File.ReadAllText(raw + name + ".csv");
            var report = new ImportReport();
            ContentImporter.Build(Tab("Questions").Replace(",2\n", ",99\n").Replace(",2\r\n", ",99\r\n"),
                Tab("Enemies"), Tab("Stages"), Tab("Grammar"), Tab("Words"), report);
            Assert.IsTrue(report.aborted);
        }

        [Test]
        public void ImportedGrammarHasReviewMaterialAndTargetedFeedback()
        {
            var db = AssetDatabase.LoadAssetAtPath<ContentDatabase>("Assets/_Project/Data/Generated/ContentDatabase.asset");
            var questions = db.AllQuestions().ToList();
            foreach (var point in db.grammar)
                Assert.IsTrue(questions.Any(q => q.grammar == point.id && q.format == QuestionFormat.Strike &&
                    !q.tags.Contains("boss-only")), point.id);
            var first = db.GetQuestion("L01-001");
            Assert.AreEqual(first.feedback, first.Explain("を"));
            Assert.AreEqual(first.rule, first.Explain("に"));
            Assert.IsNotEmpty(db.GetGrammar("G01-wa").example);
        }
    }
}
