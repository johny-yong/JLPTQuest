using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace JLPTQuest
{
    /*
        Glue between the BattleSession rules and the views.
        Runs one stage from the Stages tab: its waves in order, strike questions from its lessons,
        and parry questions from the same lessons whenever an enemy's countdown hits 0.
        Ends on the results screen with stars, which can go straight on to the next floor.
    */
    public class BattleController : MonoBehaviour
    {
        [SerializeField] private ContentDatabase database;
        [SerializeField] private BattleConfig config;
        [SerializeField] private string stageId = "R1-F1";
        [SerializeField] private Difficulty difficulty; //Like stageId, only used when the scene is opened straight in the editor

        [SerializeField] private TMP_Text topLabel;
        [SerializeField] private TMP_Text waveLabel;
        [SerializeField] private EnemyView enemyView;
        [SerializeField] private WaveBanner waveBanner;
        [SerializeField] private CompanionView companion;
        [SerializeField] private CutInView cutIn;
        [SerializeField] private PlayerHud playerHud;
        [SerializeField] private HintBarView hintBar;
        [SerializeField] private ComboView combo;
        [SerializeField] private QuestionCardView questionCard;
        [SerializeField] private AnswerTilesView answerTiles;
        [SerializeField] private TeachCardView teachCard;
        [SerializeField] private VictoryView victory;
        [SerializeField] private DefeatView defeat;
        [SerializeField] private PauseView pauseView;
        [SerializeField] private NewGrammarView newGrammar;
        [SerializeField] private float worriedSeconds = 3f; //Companion looks worried on the last seconds of the clock
        [SerializeField, Range(0f, 1f)] private float worriedHp = 0.3f; //...or below this much HP

        private BattleFeedback feedback;
        private int lastTimerBeat;
        private BattleSession session;
        private StagePlan plan;
        private readonly List<QuestionData> missed = new List<QuestionData>();
        private readonly System.Random reviewRandom = new System.Random();
        private int reviewIndex;
        private QuestionRound reviewRound;
        private bool paused;
        private bool introducing; //A new-grammar card is up, the clock waits for it
        private string lastMissedGrammar; //Read the scroll after a defeat opens on this one

        void Start()
        {
            //Came from the menu? Play the floor it picked, otherwise whatever's set in the inspector
            string picked = GameFlow.TakeStage(out Difficulty pickedDifficulty);
            if (!string.IsNullOrEmpty(picked))
            {
                stageId = picked;
                difficulty = pickedDifficulty;
            }

            feedback = gameObject.AddComponent<BattleFeedback>();
            answerTiles.Picked += OnPicked;
            hintBar.Picked += OnHintPicked;
            pauseView.PauseRequested += Pause;
            pauseView.ResumeRequested += Resume;
            pauseView.QuitRequested += BackToTower;
            GameSettings.Changed += OnSettingsChanged;
            StartStage();
        }

        void OnDestroy()
        {
            answerTiles.Picked -= OnPicked;
            hintBar.Picked -= OnHintPicked;
            pauseView.PauseRequested -= Pause;
            pauseView.ResumeRequested -= Resume;
            pauseView.QuitRequested -= BackToTower;
            GameSettings.Changed -= OnSettingsChanged;
            Unhook();
            Time.timeScale = 1f; //Never leave the next scene frozen
        }

        //Phone went to the background mid question, don't let the clock run out behind the player's back
        void OnApplicationPause(bool away)
        {
            if (away) Pause();
        }

        void Update()
        {
            if (session == null) return;
            if (!introducing) session.Tick(Time.deltaTime);
            if (!paused && !introducing && !session.Calm && session.Phase == BattlePhase.Asking)
            {
                int beat = Mathf.CeilToInt(session.Round.timeLeft);
                if (beat > 0 && beat <= 3 && beat != lastTimerBeat) feedback.Play(BattleCue.Timer);
                lastTimerBeat = beat;
            }

            bool timeRunningOut = session.Phase == BattlePhase.Asking && session.Round.timeLeft <= worriedSeconds;
            companion.SetWorried(timeRunningOut || session.Player.HpFraction <= worriedHp);
        }

        public void StartStage()
        {
            StopAllCoroutines();
            Unhook();
            paused = false;
            missed.Clear();
            reviewRound = null;
            lastMissedGrammar = null;
            Time.timeScale = 1f;
            pauseView.Hide();

            plan = StagePlan.Build(database, stageId, out string problem);
            if (config == null || plan == null)
            {
                Debug.LogError("[Battle] Can't start: " + (config == null ? "there's no BattleConfig on the BattleController." : problem + " Sync the content first."));
                enabled = false;
                return;
            }

            session = new BattleSession(plan.waves, plan.questions, config.rules, Environment.TickCount, plan.parryQuestions,
                null, new LearningDeck(plan, database, SaveSystem.Progress));
            session.Calm = GameSettings.CalmMode;
            session.Difficulty = difficulty;
            questionCard.SetCalm(session.Calm);
            session.WaveStarted += OnWaveStarted;
            session.RoundStarted += OnRoundStarted;
            session.RoundResolved += OnRoundResolved;

            topLabel.text = "Floor " + plan.stage.floor + "  ·  " + plan.stage.title;
            //Just the 難 or 極 stamp, the full name doesn't fit beside the wave count
            if (difficulty != Difficulty.Normal) topLabel.text += "  <color=" + InkColors.ToTag(InkColors.VermilionGlow) + ">" + DifficultyText.Badge(difficulty) + "</color>";
            teachCard.Hide();
            victory.Hide();
            defeat.Hide();
            waveBanner.Hide();
            newGrammar.Hide();
            introducing = false;
            cutIn.Hide();
            companion.ResetPose();
            combo.Hide();
            playerHud.Refresh(session.Player);
            hintBar.Refresh(session);
            session.Start();
        }

        private void OnPicked(int index)
        {
            feedback.Play(BattleCue.Tap);
            if (reviewRound == null)
            {
                session?.Answer(index);
                return;
            }

            QuestionRound round = reviewRound;
            reviewRound = null;
            var result = new RoundResult { round = round, chosenIndex = index, correct = index == round.correctIndex };
            SaveSystem.Progress.RecordTurn(stageId, result);
            SaveSystem.Save();
            answerTiles.ShowResult(result);
            teachCard.Show(result, config.teachMinSeconds, 0f, ShowReviewQuestion, result.correct ? "Correct" : "Review the rule");
        }

        private void OnHintPicked(HintKind kind)
        {
            if (session == null || !session.UseHint(kind)) return;

            if (kind == HintKind.Translate) questionCard.ShowTranslation();
            if (kind == HintKind.FiftyFifty) answerTiles.Remove(session.Round.removedOptions);
            //+5 seconds shows on the timer bar by itself, first kana waits for Trace and Build
            hintBar.Refresh(session);
        }

        private void OnWaveStarted(int index)
        {
            int count = session.WaveCount;
            waveLabel.text = "Wave " + (index + 1) + "/" + count;
            questionCard.Clear();
            answerTiles.Clear();
            enemyView.Show(session.CurrentEnemy, session.Enemy);
            hintBar.Refresh(session);

            string title = count > 1 && session.IsLastWave ? "Final wave" : "Wave " + (index + 1) + "/" + count;
            waveBanner.Play(title, EnemyView.NameLine(session.CurrentEnemy), config.waveIntroSeconds);
            StartCoroutine(AfterDelay(config.waveIntroSeconds, session.NextRound));
        }

        private void OnRoundStarted(QuestionRound round)
        {
            if (TryIntroduce(round)) return;
            ShowRound(round);
        }

        private void ShowRound(QuestionRound round)
        {
            lastTimerBeat = -1;
            questionCard.Show(round);
            answerTiles.Show(round.options, round.isParry || round.question.format == QuestionFormat.Parry);
            hintBar.Refresh(session);
        }

        //The first time a grammar point turns up, it gets taught with a worked example before it gets asked
        private bool TryIntroduce(QuestionRound round)
        {
            string id = round.question.grammar;
            if (string.IsNullOrEmpty(id) || SaveSystem.Progress.HasSeenGrammar(id)) return false;
            GrammarData point = database.GetGrammar(id);
            if (point == null) return false;

            SaveSystem.Progress.MarkGrammarSeen(id);
            SaveSystem.Save();
            introducing = true;
            questionCard.Clear();
            answerTiles.Clear();
            newGrammar.Show(point, ScrollPlan.ExampleFor(database, id, round.question.id), () =>
            {
                introducing = false;
                ShowRound(round);
            });
            return true;
        }

        private void OnRoundResolved(RoundResult result)
        {
            feedback.Answer(result);
            SaveSystem.Progress.RecordTurn(stageId, result);
            SaveSystem.Save();
            answerTiles.ShowResult(result);
            if (!result.correct)
            {
                QuestionData question = result.round.question;
                if (!string.IsNullOrEmpty(question.grammar)) lastMissedGrammar = question.grammar;
                if (!missed.Exists(previous => previous == question ||
                    (!string.IsNullOrEmpty(question.grammar) && previous.grammar == question.grammar)))
                    missed.Add(question);
            }
            questionCard.Reveal(result.round.CorrectOption);
            if (!result.correct || result.round.isParry) enemyView.Refresh(session.Enemy);
            playerHud.Refresh(session.Player);
            combo.Show(result.streak);
            hintBar.Refresh(session);
            if (result.hintRefilled) hintBar.ShowRefill();

            float wait = config.revealSeconds;
            float transition = result.enemyDefeated ? config.defeatSeconds : session.ParryPending ? Mathf.Min(config.parryIntroSeconds, 0.65f) : 0f;
            float cutDuration = BattleFeedback.RevealBudget(config.cutInSeconds, transition);
            if (TryCutIn(result, cutDuration)) wait = Mathf.Max(wait, cutDuration);

            if (result.round.isParry)
            {
                if (result.blocked)
                {
                    companion.Block();
                    enemyView.ShowHit(result.damage, true);
                }
                else
                {
                    companion.Hurt(result.playerDamage);
                    playerHud.ShowHit();
                }
            }
            else if (result.correct)
            {
                int variant = companion.Attack();
                float contact = companion.ContactDelay;
                enemyView.ShowHit(result.damage, false, variant, contact);
                StartCoroutine(AfterDelay(contact, () => enemyView.Refresh(session.Enemy)));
            }

            if (result.round.isHeart && result.correct)
            {
                companion.ShowHeart(result.healed);
                playerHud.ShowHeal(session.Player, result.healed);
            }
            if (!result.round.isParry && !result.enemyDefeated && session.Enemy.CooldownLeft == 1)
                feedback.Play(BattleCue.Countdown);
            if (result.correct) wait = BattleFeedback.RevealBudget(wait, transition);
            if (result.enemyDefeated)
                StartCoroutine(DefeatThen(wait, result.stageCleared ? (Action)ShowStageCleared : session.NextWave));
            else if (result.correct)
                StartCoroutine(AfterDelay(wait, Continue));
            else
                teachCard.Show(result, config.teachMinSeconds, config.teachAutoSeconds, result.playerDefeated ? (Action)ShowDefeat : Continue); //Even the last miss gets taught
        }

        //Counters always get the cut-in, Perfects only on every few combos so it stays special
        private bool TryCutIn(RoundResult result, float duration)
        {
            string title = null;
            if (result.blocked && config.cutInOnCounter) title = "Counter!";
            else if (result.correct && result.damage.perfect && config.cutInEveryCombo > 0 && result.streak % config.cutInEveryCombo == 0) title = "Perfect!";
            if (title == null) return false;

            //The band covers the floating damage number, so the damage rides along in the subtitle
            cutIn.Play(companion.Art, companion.Glyph, title, result.damage.total + " damage  ·  " + result.streak + " combo", duration);
            return true;
        }

        //Next turn, with a short warning first when it's the enemy's attack
        private void Continue()
        {
            if (session.ParryPending) StartCoroutine(ParryIntroThenAsk());
            else session.NextRound();
        }

        private IEnumerator ParryIntroThenAsk()
        {
            questionCard.Clear();
            answerTiles.Clear();
            feedback.Play(BattleCue.Parry);
            float duration = Mathf.Clamp(config.parryIntroSeconds, 0f, 0.65f);
            waveBanner.Play("Enemy attack!", "Pick the reply that blocks it", duration);
            yield return new WaitForSeconds(duration);
            session.NextRound();
        }

        private void ShowStageCleared()
        {
            bool[] stars = StageStars.Earned(true, session.Stats, config.rules);
            SaveSystem.Progress.RecordClear(plan.stage.id, difficulty, stars, WordSeals()); //Stars, the floor above unlocking, and the seals
            SaveSystem.Save();
            string next = StagePlan.NextStageId(database, plan.stage);
            Action onNext = null;
            if (next != null) onNext = () => PlayStage(next);
            string heading = plan.stage.title + (difficulty == Difficulty.Normal ? " cleared!" : " cleared on " + DifficultyText.Name(difficulty) + "!");
            victory.Show(heading, stars, StatsLine(), WordSeals(), StartStage, onNext, BackToTower, ReviewAction());
        }

        private void ShowDefeat()
        {
            string detail = "Wave " + (session.WaveIndex + 1) + "/" + session.WaveCount + "  ·  " + session.CurrentEnemy.displayName + " won this time\n" + StatsLine();
            defeat.Show("Out of HP", detail, StartStage, BackToTower, ReadScroll, ReviewAction());
        }

        //Time scale 0 stops the question clock and every WaitForSeconds in here and the views in one go
        private void Pause()
        {
            if (session == null || paused || session.Phase == BattlePhase.StageCleared || session.Phase == BattlePhase.Defeated) return;
            paused = true;
            Time.timeScale = 0f;
            pauseView.Show();
        }

        private void Resume()
        {
            if (!paused) return;
            paused = false;
            Time.timeScale = 1f;
            pauseView.Hide();
        }

        //Calm mode can be flipped from Settings in the pause menu, so it applies straight away
        private void OnSettingsChanged()
        {
            if (session == null) return;
            session.Calm = GameSettings.CalmMode;
            questionCard.SetCalm(session.Calm);
            hintBar.Refresh(session);
        }

        private Action ReviewAction()
        {
            if (missed.Count == 0) return null;
            return () =>
            {
                victory.Hide();
                defeat.Hide();
                reviewIndex = 0;
                questionCard.SetCalm(true);
                ShowReviewQuestion();
            };
        }

        private void ShowReviewQuestion()
        {
            if (reviewIndex == missed.Count)
            {
                answerTiles.Clear();
                questionCard.Clear();
                victory.SetVisible(session.Phase == BattlePhase.StageCleared);
                defeat.SetVisible(session.Phase == BattlePhase.Defeated);
                return;
            }

            QuestionData original = missed[reviewIndex++];
            QuestionData practice = ScrollPlan.ExampleFor(database, original.grammar, original.id) ?? original;
            reviewRound = ChoiceBuilder.Build(practice, reviewRandom, config.rules.normal.choices, 0f, reviewIndex);
            reviewRound.source = "post-battle review";
            waveLabel.text = "Review " + reviewIndex + "/" + missed.Count;
            questionCard.Show(reviewRound);
            answerTiles.Show(reviewRound.options, practice.format == QuestionFormat.Parry);
        }

        private void ReadScroll()
        {
            Time.timeScale = 1f;
            GameFlow.OpenScroll(plan.stage.id, lastMissedGrammar);
        }

        private void BackToTower()
        {
            Time.timeScale = 1f;
            GameFlow.OpenMenu(MenuScreen.Tower);
        }

        public void PlayStage(string id)
        {
            if (SaveSystem.Progress.ShouldIntroduceFloor(id, Difficulty.Normal))
            {
                GameFlow.OpenScroll(id, null);
                return;
            }

            stageId = id;
            difficulty = Difficulty.Normal; //The floor above hasn't been cleared yet, so Normal is all it has
            StartStage();
        }

        //"11/13 right  ·  85%  ·  best combo 7"
        private string StatsLine()
        {
            StageStats stats = session.Stats;
            string line = stats.correct + "/" + stats.answered + " right  ·  " + Mathf.RoundToInt(stats.Accuracy * 100f) + "%  ·  best combo " + stats.bestStreak;
            if (stats.hintsUsed > 0) line += "  ·  " + stats.hintsUsed + (stats.hintsUsed == 1 ? " hint" : " hints");
            return line;
        }

        //One of each, in the order the enemies were beaten
        private List<string> WordSeals()
        {
            var seals = new List<string>();
            foreach (EnemyData enemy in plan.waves)
                if (!string.IsNullOrEmpty(enemy.wordSeal) && !seals.Contains(enemy.wordSeal)) seals.Add(enemy.wordSeal);
            return seals;
        }

        //Let the last hit land, fade the enemy out, then move on
        private IEnumerator DefeatThen(float wait, Action then)
        {
            yield return new WaitForSeconds(wait);
            float duration = Mathf.Clamp(config.defeatSeconds, 0f, 0.8f);
            feedback.Play(BattleCue.DefeatEnemy);
            enemyView.ShowDefeated(duration);
            companion.Cheer();
            yield return new WaitForSeconds(duration);
            then();
        }

        private IEnumerator AfterDelay(float seconds, Action then)
        {
            yield return new WaitForSeconds(seconds);
            then();
        }

        private void Unhook()
        {
            if (session == null) return;
            session.WaveStarted -= OnWaveStarted;
            session.RoundStarted -= OnRoundStarted;
            session.RoundResolved -= OnRoundResolved;
            session = null;
        }
    }
}
