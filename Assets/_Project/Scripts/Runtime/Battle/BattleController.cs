using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        [SerializeField] private StageStoryManager stageStories;
        internal StageStoryManager StageStories => stageStories;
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
        [SerializeField] private DiscoveryCardView discovery; //Realm 0's first-sight card for each kana and word
        [SerializeField] private float worriedSeconds = 3f; //Companion looks worried on the last seconds of the clock
        [SerializeField, Range(0f, 1f)] private float worriedHp = 0.3f; //...or below this much HP

        private BattleFeedback feedback;
        private int lastTimerBeat;
        private BattleSession session;
        private StagePlan plan;
        private readonly List<QuestionData> missed = new List<QuestionData>();
        private readonly System.Random reviewRandom = new System.Random();
        private readonly List<AnswerHistory> battleHistory = new List<AnswerHistory>();
        private int reviewIndex;
        private QuestionRound reviewRound;
        private bool paused;
        private bool introducing; //A new-grammar card is up, the clock waits for it
        private string lastMissedGrammar; //Read the scroll after a defeat opens on this one
        private KanaCourseDeck course; //Set on Realm 0 floors, it picks every question there
        private readonly List<KeyValuePair<string, bool>> trialAnswers = new List<KeyValuePair<string, bool>>();
        private AudioSource voice;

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
            if (!stageStories)
                Debug.LogWarning("BattleController has no Stage Story Manager assigned. Stage stories will be skipped.", this);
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
            if (session == null || session.Phase == BattlePhase.NotStarted || QuestStory.Busy) return;
            if (!introducing && !StudyPanel.Visible) session.Tick(Time.deltaTime);
            if (!paused && !introducing && !StudyPanel.Visible && !session.Calm && session.Phase == BattlePhase.Asking)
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
            battleHistory.Clear();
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

            CourseFloor courseFloor = KanaCourse.Find(plan.stage.id);
            course = courseFloor != null ? new KanaCourseDeck(courseFloor, SaveSystem.Data) : null;
            trialAnswers.Clear();
            IQuestionSource source = course != null ? (IQuestionSource)course : new LearningDeck(plan, database, SaveSystem.Progress, Guided);
            session = new BattleSession(plan.waves, plan.questions, config.rules, Environment.TickCount, plan.parryQuestions, null, source);
            session.Guided = Guided;
            session.Calm = GameSettings.CalmMode || Guided;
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
            if (discovery != null) discovery.Hide();
            introducing = false;
            cutIn.Hide();
            companion.ResetPose();
            combo.Hide();
            playerHud.Refresh(session.Player);
            hintBar.Refresh(session);
            StageStoryManager.Play(this, plan.stage.id, StageStoryManager.Moment.Opening, session.Start);
        }

        private void OnPicked(int index)
        {
            if (StudyPanel.Visible || QuestStory.Busy) return;
            feedback.Play(BattleCue.Tap);
            if (reviewRound == null)
            {
                session?.Answer(index);
                return;
            }

            QuestionRound round = reviewRound;
            reviewRound = null;
            var result = new RoundResult { round = round, chosenIndex = index, correct = index == round.correctIndex };
            if (course != null) course.Record(result.round.question, result.correct);
            else SaveSystem.Progress.RecordTurn(stageId, result);
            SaveSystem.Save();
            answerTiles.ShowResult(result);
            teachCard.Show(result, config.teachMinSeconds, 0f, ShowReviewQuestion, result.correct ? "Correct" : "Review the rule");
        }

        private void OnHintPicked(HintKind kind)
        {
            if (StudyPanel.Visible || QuestStory.Busy) return;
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
            if (course != null)
            {
                course.SetWave(index);
                if (course.IsTrial) title = "Kana check";
                else if (session.CurrentEnemy.kind == EnemyKind.Boss) title = "Break the final seal";
                else title = index == 0 ? "Win back the stolen sounds" : "The keeper of the floor";
            }
            waveBanner.Play(title, EnemyView.NameLine(session.CurrentEnemy), config.waveIntroSeconds);
            StartCoroutine(AfterDelay(config.waveIntroSeconds, session.NextRound));
        }

        private bool Beginner => plan != null && plan.stage.realm == KanaCourse.Realm;
        private bool Guided => Beginner || SaveSystem.Data.guided && difficulty == Difficulty.Normal && stageId == "R1-F1" &&
            !SaveSystem.Progress.IsCleared(stageId);

        private void OnRoundStarted(QuestionRound round)
        {
            if (TryDiscover(round)) return;
            if (TryIntroduce(round)) return;
            ShowRound(round);
        }

        static string ParticleLabel(string option)
        {
            switch (option)
            {
                case "は": return "は  wa";
                case "へ": return "へ  e";
                case "を": return "を  o";
                case "に": return "に  ni";
                case "で": return "で  de";
                case "も": return "も  mo";
                case "の": return "の  no";
                case "か": return "か  ka";
                case "から": return "から  kara";
                case "と": return "と  to";
                default: return option;
            }
        }

        private void ShowRound(QuestionRound round)
        {
            lastTimerBeat = -1;
            if (course != null && round.question.playOnShow) Speak(round.question.audioKey);
            questionCard.Show(round);
            questionCard.EnableGlossary(database);
            var labels = session.Guided && !SaveSystem.Data.hideRomaji && round.question.wordClass == WordClass.Particle
                ? round.options.ConvertAll(ParticleLabel) : round.options;
            answerTiles.Show(labels, round.isParry || round.question.format == QuestionFormat.Parry);
            Motion.Stagger(answerTiles.transform, 0.02f, 0.045f, 8);
            hintBar.Refresh(session);
        }

        //Realm 0: the first time a kana or word turns up, Ryū shows it before it's asked. The clock and enemy wait
        private bool TryDiscover(QuestionRound round)
        {
            if (course == null || discovery == null || !round.question.teaches) return false;
            Discovery card = KanaCourseDeck.DiscoveryFor(round.question);
            if (card == null) return false;

            introducing = true;
            questionCard.Clear();
            answerTiles.Clear();
            Speak(card.audioKey);
            discovery.Show(card, () => Speak(card.audioKey), () =>
            {
                KanaCourse.Study(SaveSystem.Data, round.question.subject).met = true;
                SaveSystem.Save();
                introducing = false;
                ShowRound(round);
            });
            return true;
        }

        private void Speak(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            AudioClip clip = Resources.Load<AudioClip>("Pronunciation/" + key);
            if (clip == null) return;
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.Stop();
            voice.PlayOneShot(clip, GameSettings.EffectsVolume);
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
            if (course != null) course.Record(result.round.question, result.correct);
            else
            {
                SaveSystem.Progress.RecordTurn(stageId, result);
                var log = SaveSystem.Data.playLog;
                battleHistory.Add(log[log.Count - 1]);
            }
            SaveSystem.Save();
            answerTiles.ShowResult(result);
            if (course != null && !result.round.question.playOnShow) Speak(result.round.question.audioKey); //Hear it again with the answer showing

            //The kana check never ends in a win or a loss, it just counts up and then says where to start
            if (course != null && course.IsTrial)
            {
                string subject = result.round.question.subject ?? string.Empty;
                trialAnswers.Add(new KeyValuePair<string, bool>(subject.StartsWith("kana-") ? subject.Substring(5) : subject, result.correct));
                questionCard.Reveal(result.round.CorrectOption);
                if (result.correct) companion.Attack();
                bool done = trialAnswers.Count >= course.TrialLength;
                StartCoroutine(AfterDelay(config.revealSeconds, done ? (Action)ShowPlacement : session.NextRound));
                return;
            }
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
            waveBanner.Play("Enemy attack!", "Answer correctly to counter", duration);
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
            if (course != null)
            {
                //Up the tower, and after Rakugaki straight on into Realm 1
                string nextFloor = KanaCourse.NextId(plan.stage.id);
                if (nextFloor != null) onNext = () => GameFlow.PlayStage(nextFloor);
                else onNext = () =>
                {
                    SaveSystem.Data.beginnerTower = false;
                    SaveSystem.Save();
                    GameFlow.OpenMenu(MenuScreen.Tower);
                };
            }
            else if (next != null) onNext = () => PlayStage(next);
            string heading = plan.stage.title + (difficulty == Difficulty.Normal ? " cleared!" : " cleared on " + DifficultyText.Name(difficulty) + "!");
            ClearBoard();
            StageStoryManager.Play(this, plan.stage.id, StageStoryManager.Moment.Victory, () =>
                victory.Show(heading, stars, StatsLine(), WordSeals(), StartStage, onNext, BackToTower, ReviewAction()));
        }

        //After the kana check: everything below the first missed row counts as done, and the next fight starts there
        private void ShowPlacement()
        {
            int start = KanaCourse.PlacementFloor(trialAnswers);
            KanaCourse.ApplyPlacement(SaveSystem.Data, SaveSystem.Progress, start);
            SaveSystem.Data.beginnerTower = true;
            SaveSystem.Save();
            int right = trialAnswers.FindAll(a => a.Value).Count;
            CourseFloor first = KanaCourse.Course[Mathf.Clamp(start - 1, 0, KanaCourse.Course.Length - 1)];
            string heading = start > 12 ? "You can read hiragana!" : start == 1 ? "Let’s start with the vowels" : "Start on Floor " + start;
            string detail = right + "/" + trialAnswers.Count + " correct  ·  Next up, " + first.title;
            ClearBoard();
            StageStoryManager.Play(this, plan.stage.id, StageStoryManager.Moment.Victory, () =>
                victory.Show(heading, new bool[0], detail, new List<string>(), StartStage, () => GameFlow.PlayStage(first.Id), BackToTower, null, "Start Floor " + first.floor));
        }

        //The last question stays readable through the result dim otherwise, so wipe the board first
        private void ClearBoard()
        {
            answerTiles.Clear();
            questionCard.Clear();
        }

        private void ShowDefeat()
        {
            string detail = "Wave " + (session.WaveIndex + 1) + "/" + session.WaveCount + "  ·  " + session.CurrentEnemy.displayName + " won\n" + StatsLine();
            ClearBoard();
            StageStoryManager.Play(this, plan.stage.id, StageStoryManager.Moment.Defeat, () =>
                defeat.Show("Out of HP", detail, StartStage, BackToTower, ReadScroll, ReviewAction()));
        }

        //Time scale 0 stops the question clock and every WaitForSeconds in here and the views in one go
        private void Pause()
        {
            if (session == null || paused || QuestStory.Busy || session.Phase == BattlePhase.NotStarted ||
                session.Phase == BattlePhase.StageCleared || session.Phase == BattlePhase.Defeated) return;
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
            session.Calm = GameSettings.CalmMode || Guided;
            questionCard.SetCalm(session.Calm);
            hintBar.Refresh(session);
        }

        private Action ReviewAction()
        {
            if (course != null || battleHistory.Count == 0) return RetryAction();
            return () => StudyPanel.BattleReview(waveLabel.transform, waveLabel.font, database, battleHistory, RetryAction());
        }

        private Action RetryAction()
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
            var practice = original;
            if (course == null && !string.IsNullOrEmpty(original.grammar))
            {
                var alternatives = database.AllQuestions().Where(q => q.grammar == original.grammar &&
                    q.format == QuestionFormat.Strike && q.prompt != original.prompt &&
                    !q.tags.Contains("boss-only") && q.slots.Count == 1 && q.slots[0].wrong.Count > 0);
                practice = StudyPlan.Sentences(alternatives, SaveSystem.Data, reviewRandom).FirstOrDefault() ?? original;
            }
            reviewRound = ChoiceBuilder.Build(practice, reviewRandom, config.rules.normal.choices, 0f, reviewIndex);
            reviewRound.source = "post-battle review";
            reviewRound.isHeart = true;
            reviewRound.mistakeId = original.id;
            waveLabel.text = "Review " + reviewIndex + "/" + missed.Count;
            questionCard.Show(reviewRound);
            answerTiles.Show(reviewRound.options, practice.format == QuestionFormat.Parry);
        }

        private void ReadScroll()
        {
            Time.timeScale = 1f;
            if (Beginner) BackToTower();
            else GameFlow.OpenScroll(plan.stage.id, lastMissedGrammar);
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
