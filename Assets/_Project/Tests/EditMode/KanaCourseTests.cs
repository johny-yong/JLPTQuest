using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace JLPTQuest.Tests
{
    public class KanaCourseTests
    {
        private static ContentDatabase Database => AssetDatabase.LoadAssetAtPath<ContentDatabase>("Assets/_Project/Data/Generated/ContentDatabase.asset");

        [Test]
        public void TheRowFloorsTeachEveryBasicHiraganaOnce()
        {
            var basics = KanaChart.Sections[0].entries.Where(e => !e.IsBlank).Select(e => e.kana).ToList();
            var taught = KanaCourse.KanaUpTo(9);
            CollectionAssert.AreEquivalent(basics, taught);
            var all = KanaCourse.KanaUpTo(15);
            Assert.AreEqual(all.Count, all.Distinct().Count(), "A kana is taught twice");
        }

        [Test]
        public void EveryWordIsSpelledWithKanaAlreadyTaught()
        {
            foreach (CourseFloor floor in KanaCourse.Course)
            {
                var known = KanaCourse.KanaUpTo(floor.floor);
                foreach (CourseWord word in floor.words)
                    foreach (string part in KanaCourseDeck.Split(word.kana))
                        Assert.IsTrue(known.Contains(part) || part == "っ", word.kana + " on floor " + floor.floor + " uses " + part + " before it's taught");
            }
        }

        [Test]
        public void EveryFloorBuildsAndCanBeClearedByAnsweringRight()
        {
            foreach (CourseFloor floor in KanaCourse.Course)
            {
                StagePlan plan = StagePlan.Build(Database, floor.Id, out string problem);
                Assert.IsNotNull(plan, problem);
                Assert.AreEqual(floor.boss ? 3 : 2, plan.waves.Count, floor.Id);
                var save = new SaveData();
                var deck = new KanaCourseDeck(floor, save, new System.Random(3));
                var session = new BattleSession(plan.waves, plan.questions, new BattleRules(), 3, null, null, deck) { Calm = true, Guided = true };
                session.Start();
                int turns = 0;
                while (session.Phase != BattlePhase.StageCleared && turns++ < 200)
                {
                    if (session.Phase == BattlePhase.WaveCleared) { session.NextWave(); deck.SetWave(session.WaveIndex); }
                    session.NextRound();
                    QuestionRound round = session.Round;
                    Assert.AreEqual(round.options.Count, round.options.Distinct().Count(), round.question.id + " has a repeated tile");
                    Assert.LessOrEqual(round.options.Count, round.question.choiceCount);
                    Assert.GreaterOrEqual(round.options.Count, 2, round.question.id);
                    deck.Record(round.question, true);
                    session.Answer(round.correctIndex);
                }
                Assert.AreEqual(BattlePhase.StageCleared, session.Phase, floor.Id + " never ended");
            }
        }

        [Test]
        public void NewKanaAreDiscoveredInOrderWithTwoTiles()
        {
            var save = new SaveData();
            var deck = new KanaCourseDeck(KanaCourse.Course[1], save, new System.Random(1));
            var random = new System.Random(1);
            QuestionData first = deck.Draw(random, out _, out _);
            Assert.AreEqual("kana-か", first.subject);
            Assert.IsTrue(first.teaches);
            Assert.AreEqual(2, first.choiceCount);
            Assert.IsNotNull(KanaCourseDeck.DiscoveryFor(first));
            deck.Record(first, true);
            QuestionData second = deck.Draw(random, out _, out _);
            Assert.AreEqual("kana-き", second.subject);
            Assert.IsTrue(save.study.Single(s => s.id == "kana-か").met);
        }

        [Test]
        public void RomajiHelpFadesAfterThreeRightAnswers()
        {
            var save = new SaveData();
            CourseFloor floor = KanaCourse.Course[4]; //いぬ, ねこ...
            foreach (string kana in KanaCourse.KanaUpTo(5)) KanaCourse.Study(save, KanaCourse.StudyId(kana)).met = true;
            CourseWord inu = floor.words[0];
            KanaCourse.Study(save, inu.Id).met = true;
            var deck = new KanaCourseDeck(floor, save, new System.Random(2));
            var random = new System.Random(2);
            QuestionData word = null;
            for (int i = 0; i < 200 && word == null; i++)
            {
                QuestionData q = deck.Draw(random, out _, out _);
                if (q.subject == inu.Id && q.prompt == inu.written) word = q;
            }
            Assert.IsNotNull(word);
            StringAssert.Contains(inu.romaji, word.instruction);

            KanaCourse.Study(save, inu.Id).level = KanaCourseDeck.HelpUntilLevel;
            word = null;
            for (int i = 0; i < 400 && word == null; i++)
            {
                QuestionData q = deck.Draw(random, out _, out _);
                if (q.subject == inu.Id && q.prompt == inu.written) word = q;
            }
            Assert.IsNotNull(word);
            StringAssert.DoesNotContain(inu.romaji, word.instruction);
        }

        [Test]
        public void TheKanaCheckAsksTwentyFourTileReadsAndNeverAttacks()
        {
            var deck = new KanaCourseDeck(KanaCourse.Trial, new SaveData(), new System.Random(5));
            Assert.AreEqual(20, deck.TrialLength);
            var random = new System.Random(5);
            for (int i = 0; i < deck.TrialLength; i++)
            {
                QuestionData q = deck.Draw(random, out _, out _);
                Assert.AreEqual(4, q.choiceCount);
                Assert.IsFalse(q.teaches);
                Assert.GreaterOrEqual(q.slots[0].wrong.Count, 3, q.id);
            }
            StagePlan plan = KanaCourse.BuildPlan(KanaCourse.Trial);
            Assert.AreEqual(0, plan.waves.Single().attack);
        }

        [Test]
        public void PlacementStartsOnTheFirstRowWithAMiss()
        {
            var answers = new List<KeyValuePair<string, bool>>
            {
                new KeyValuePair<string, bool>("あ", true), new KeyValuePair<string, bool>("さ", false), new KeyValuePair<string, bool>("か", false),
            };
            Assert.AreEqual(2, KanaCourse.PlacementFloor(answers));
            Assert.AreEqual(13, KanaCourse.PlacementFloor(new[] { new KeyValuePair<string, bool>("あ", true) }));

            var save = new SaveData();
            var progress = new Progress(save);
            KanaCourse.ApplyPlacement(save, progress, 3);
            Assert.IsTrue(progress.IsCleared("R0-F1"));
            Assert.IsTrue(progress.IsCleared("R0-F2"));
            Assert.IsFalse(progress.IsCleared("R0-F3"));
            Assert.AreEqual(0, progress.TotalStars(KanaCourse.Floors()));
            Assert.IsTrue(save.study.Single(s => s.id == "kana-か").met);
            Assert.IsTrue(progress.IsUnlocked(KanaCourse.Floors()[2], KanaCourse.Floors()));
        }

        [Test]
        public void RealmZeroStaysOutOfTheMainRealm()
        {
            var progress = new Progress(new SaveData());
            foreach (StageData floor in KanaCourse.Floors()) progress.RecordClear(floor.id, new[] { true, true, true }, new string[0]);
            Assert.AreEqual(45, progress.TotalStars(KanaCourse.Floors()));
            Assert.IsFalse(progress.IsCleared("R1-F1"));
            Assert.IsNull(KanaCourse.NextId("R0-F15"));
            Assert.AreEqual("R0-F2", KanaCourse.NextId("R0-F1"));
            Assert.IsTrue(KanaCourse.IsBoss(KanaCourse.Floors().Last()));
        }

        [Test]
        public void PathAndDiscoveriesSurviveAReload()
        {
            var data = SaveJson.Read("{}");
            data.path = "beginner";
            data.study.Add(new StudyItem { id = "kana-あ", level = 2, met = true });
            var copy = SaveJson.Read(SaveJson.Write(data));
            Assert.AreEqual("beginner", copy.path);
            Assert.IsTrue(copy.study.Single().met);
            Assert.AreEqual(2, copy.study.Single().level);
        }

        [Test]
        public void EveryKanaHasItsRecording()
        {
            foreach (string kana in KanaCourse.KanaUpTo(12))
                Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.AudioClip>("Pronunciation/" + KanaCourse.StudyId(kana)), kana);
        }

        [Test]
        public void FirstGuidedDrawUsesTheSentenceFromTheDojo()
        {
            var plan = StagePlan.Build(Database, "R1-F1", out var problem);
            Assert.IsNotNull(plan, problem);
            var deck = new LearningDeck(plan, Database, new Progress(new SaveData()), true);
            var first = deck.Draw(new System.Random(7), out _, out _);
            Assert.AreEqual("L01-001", first.id);
        }
    }
}
