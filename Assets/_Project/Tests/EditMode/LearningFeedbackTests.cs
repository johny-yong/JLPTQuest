using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JLPTQuest.Tests
{
    public class LearningFeedbackTests
    {
        private static ContentDatabase Database() => AssetDatabase.LoadAssetAtPath<ContentDatabase>(
            "Assets/_Project/Data/Generated/ContentDatabase.asset");

        [Test]
        public void LegacyMissFeedsAHeartAndHealsAfterReload()
        {
            var data = new SaveData {version = 3};
            data.grammarReview.Add(new GrammarReviewRecord {grammarId="G01-wa",lastQuestionId="L01-001",needsReview=true});
            var progress = new Progress(SaveJson.Read(SaveJson.Write(data)));
            CollectionAssert.Contains(progress.Data.mistakes, "L01-001");
            var plan = StagePlan.Build(Database(), "R1-F1", out _);
            var enemy = new EnemyData {hits=10000,attackCd=1000};
            var battle = new BattleSession(new[]{enemy}, plan.questions,new BattleRules(),42,null,null,
                new LearningDeck(plan,Database(),progress));
            battle.Start();
            battle.Player.TakeDamage(battle.Player.MaxHp / 2);
            for (int i=0; i<20; i++)
            {
                battle.NextRound();
                bool heart = battle.Round.isHeart;
                int before = battle.Player.Hp;
                battle.Answer(battle.Round.correctIndex);
                if (!heart) continue;
                Assert.AreEqual(before + battle.Player.MaxHp / 5,battle.Player.Hp);
                return;
            }
            Assert.Fail("A pending mistake should receive a heart slot within a full mix.");
        }

        [Test]
        public void ReviewMixUsesEarlierLessonsAndAvoidsConsecutiveHearts()
        {
            var db = Database();
            var plan = StagePlan.Build(db,"R1-F2",out _);
            var progress = new Progress(new SaveData());
            progress.Data.mistakes.Add("L01-001");
            progress.Data.grammarReview.Add(new GrammarReviewRecord {grammarId="G01-wa",box=1});
            var deck = new LearningDeck(plan,db,progress);
            var random = new System.Random(41);
            int hearts=0, due=0;
            bool lastHeart=false;
            for(int i=0;i<100;i++)
            {
                var q=deck.Draw(random,out string source,out _);
                if(source=="due") {due++; Assert.Less(q.lesson,2);}
                if(source=="mistake") {hearts++; Assert.IsFalse(lastHeart);}
                lastHeart=source=="mistake";
            }
            Assert.AreEqual(25,due);
            Assert.That(hearts,Is.InRange(13,15));
        }

        [Test]
        public void FamiliarHighBoxHoldsAndFreshSentenceAdvances()
        {
            var progress=new Progress(new SaveData());
            var q=new QuestionData {grammar="g",id="a",prompt="first"};
            progress.Data.grammarReview.Add(new GrammarReviewRecord {grammarId="g",box=2});
            var now=DateTime.UtcNow;
            progress.Data.playLog.Add(new AnswerHistory {grammar="g",prompt="first",utcTicks=now.AddDays(-1).Ticks});
            Assert.IsFalse(progress.RecordGrammarAnswer(q,true,false,now));
            q.prompt="second";
            Assert.IsTrue(progress.RecordGrammarAnswer(q,true,false,now));
            Assert.AreEqual(3,progress.ReviewRecord("g").box);
        }

        [Test]
        public void EveryFeedbackEventHasAudioAndTransitionsFitTheBudget()
        {
            foreach(BattleCue cue in Enum.GetValues(typeof(BattleCue)))
                Assert.IsNotNull(Resources.Load<AudioClip>("BattleCues/"+cue),cue.ToString());
            foreach(float transition in new[]{0f,0.5f,0.65f,0.8f})
                Assert.LessOrEqual(BattleFeedback.RevealBudget(2f,transition)+transition,1.2f);
        }
    }
}
