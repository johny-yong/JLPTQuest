using System.Collections.Generic;
using NUnit.Framework;

namespace JLPTQuest.Tests
{
    public class BattleSessionTests
    {
        private static QuestionData Strike(string id, string answer)
        {
            var question = new QuestionData { id = id, lesson = 1, format = QuestionFormat.Strike, prompt = "わたし＿ がくせいです。", rule = "test" };
            question.slots.Add(new AnswerSlot
            {
                accepted = new List<string> { answer },
                wrong = new List<string> { "を", "に", "で", "へ" }
            });
            return question;
        }

        private static BattleSession Grunt(int seed = 1)
        {
            var enemy = new EnemyData { id = "kuchi-he", displayName = "Kuchi-he", hits = 3, attack = 20, attackCd = 3 };
            var questions = new List<QuestionData> { Strike("a", "は"), Strike("b", "も"), Strike("c", "の") };
            var session = new BattleSession(new List<EnemyData> { enemy }, questions, new BattleRules(), seed);
            session.Start();
            session.NextRound(); //Skip the wave intro, these tests are about single rounds
            return session;
        }

        [Test]
        public void GuidedOpeningUsesTwoChoicesThenRestoresNormalGrid()
        {
            var enemy = new EnemyData { hits = 20, attackCd = 10 };
            var session = new BattleSession(new List<EnemyData> { enemy },
                new List<QuestionData> { Strike("a", "は") }, new BattleRules(), 1)
                { Guided = true, Calm = true };
            session.Start();
            for (int i = 1; i <= 4; i++)
            {
                session.NextRound();
                session.Tick(100f);
                Assert.AreEqual(BattlePhase.Asking, session.Phase);
                Assert.AreEqual(i <= 3 ? 2 : 4, session.Round.options.Count);
                session.Answer(session.Round.correctIndex);
            }
        }

        private static int WrongIndex(BattleSession session)
        {
            return (session.Round.correctIndex + 1) % session.Round.options.Count;
        }

        [Test]
        public void GruntGoesDownOnTheThirdRightAnswer()
        {
            BattleSession session = Grunt();
            var hits = new List<int>();
            session.RoundResolved += result => hits.Add(result.damage.total);

            //Answering instantly: speed 1.5, combo 1.1 / 1.2 / 1.3
            session.Answer(session.Round.correctIndex);
            session.NextRound();
            session.Answer(session.Round.correctIndex);
            Assert.AreEqual(450 - 165 - 180, session.Enemy.Hp);
            Assert.AreEqual(BattlePhase.Resolved, session.Phase);

            session.NextRound();
            session.Answer(session.Round.correctIndex);

            CollectionAssert.AreEqual(new[] { 165, 180, 195 }, hits);
            Assert.IsTrue(session.Enemy.IsDefeated);
            Assert.AreEqual(BattlePhase.StageCleared, session.Phase);
        }

        [Test]
        public void MissResetsTheStreakAndBringsTheAttackCloser()
        {
            BattleSession session = Grunt();
            session.Answer(session.Round.correctIndex);
            Assert.AreEqual(1, session.Streak);
            Assert.AreEqual(2, session.Enemy.CooldownLeft);

            RoundResult miss = null;
            session.RoundResolved += result => miss = result;
            session.NextRound();
            session.Answer(WrongIndex(session));

            Assert.IsFalse(miss.correct);
            Assert.AreEqual(0, miss.damage.total);
            Assert.AreEqual(0, session.Streak);
            Assert.IsTrue(miss.parryNext); //2 - 2 hits zero
            Assert.AreEqual(0, session.Enemy.CooldownLeft, "The attack waits at 0 for the parry turn");
        }

        [Test]
        public void TwoMissesInARowTriggerAParry()
        {
            BattleSession session = Grunt();
            int attacks = 0;
            session.ParryIncoming += () => attacks++;

            session.Answer(WrongIndex(session));
            Assert.AreEqual(0, attacks);
            Assert.AreEqual(1, session.Enemy.CooldownLeft);

            session.NextRound();
            session.Answer(WrongIndex(session));
            Assert.AreEqual(1, attacks);
            Assert.AreEqual(0, session.Enemy.CooldownLeft);
            Assert.IsTrue(session.ParryPending);
        }

        [Test]
        public void RunningOutOfTimeCountsAsAMiss()
        {
            BattleSession session = Grunt();
            RoundResult result = null;
            session.RoundResolved += r => result = r;

            float limit = session.Round.timeLimit;
            session.Tick(limit * 0.4f);
            Assert.AreEqual(BattlePhase.Asking, session.Phase);
            session.Tick(limit * 0.7f);

            Assert.IsNotNull(result);
            Assert.IsTrue(result.timedOut);
            Assert.IsFalse(result.correct);
            Assert.AreEqual(-1, result.chosenIndex);
            Assert.AreEqual(0f, session.Round.timeLeft);
        }

        [Test]
        public void AnswersAfterTheRoundEndsAreIgnored()
        {
            BattleSession session = Grunt();
            int resolved = 0;
            session.RoundResolved += r => resolved++;

            session.Answer(session.Round.correctIndex);
            int hp = session.Enemy.Hp;
            session.Answer(session.Round.correctIndex);
            session.Tick(20f);

            Assert.AreEqual(1, resolved);
            Assert.AreEqual(hp, session.Enemy.Hp);
        }

        [Test]
        public void SlowerAnswersHitSofter()
        {
            BattleSession session = Grunt();
            RoundResult result = null;
            session.RoundResolved += r => result = r;

            session.Tick(session.Round.timeLimit * 0.5f); //Half the clock gone
            session.Answer(session.Round.correctIndex);
            Assert.AreEqual(138, result.damage.total); //100 x 1.25 x 1.1 = 137.5, rounds up
        }
    }
}
