using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    // Keep the chosen path provisional until the player agrees to start.
    public class IntroScreen : MenuPanel
    {
        private enum Page { Meet, Path, Chat, How }
        private string pendingPath;
        private DialogueSequence.Reader opening, branch;
        private DialogueSequence.Reader ActiveReader => page == Page.Chat ? branch : opening;
        private Action returnToMenu;
        private string speaker;
        private string fallbackGreeting;
        private Button secondReply;
        private TMP_Text replyLabel, otherLabel, cornerLabel;
        private bool leaving;
        private Vector2 buttonMin, buttonMax;

        [SerializeField] private GameObject meetPage;
        [SerializeField] private GameObject pathPage;
        [SerializeField] private GameObject howPage;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button skipButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Button startButton;
        [SerializeField] private Button beginnerButton; //Never studied: Realm 0, Floor 1
        [SerializeField] private Button someButton; //Know some kana: the kana check
        [SerializeField] private Button readerButton; //Read kana fine: Realm 1
        [SerializeField] private Button pathBackButton;
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text meetLine;
        [SerializeField] private TMP_Text howLine;
        [SerializeField] private TMP_Text nameLabel;

        private Page page;

        public override void Init(MenuRouter router)
        {
            base.Init(router);
            fallbackGreeting = meetLine.text;
            var rect = (RectTransform)nextButton.transform;
            buttonMin = rect.anchorMin;
            buttonMax = rect.anchorMax;
            secondReply = Instantiate(nextButton, nextButton.transform.parent);
            secondReply.name = "Other reply";
            replyLabel = nextButton.GetComponentInChildren<TMP_Text>(true);
            otherLabel = secondReply.GetComponentInChildren<TMP_Text>(true);
            cornerLabel = skipButton.GetComponentInChildren<TMP_Text>(true);
            foreach (var label in new[] { replyLabel, otherLabel, meetLine })
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Min(30f, label.fontSize);
                label.enableAutoSizing = true;
            }
            nextButton.onClick.AddListener(() => Reply(false));
            secondReply.onClick.AddListener(() => Reply(true));
            backButton.onClick.AddListener(() => Go(branch != null && branch.HasLine ? Page.Chat : Page.Path));
            skipButton.onClick.AddListener(BackOrSkip);
            startButton.onClick.AddListener(StartPath);
            if (beginnerButton != null) beginnerButton.onClick.AddListener(() => Choose("beginner"));
            if (someButton != null) someButton.onClick.AddListener(() => Choose("some"));
            if (readerButton != null) readerButton.onClick.AddListener(() => Choose("reader"));
            if (pathBackButton != null) pathBackButton.onClick.AddListener(BeginMeeting);
        }

        public override void Open()
        {
            base.Open();
            leaving = false;
            pendingPath = "reader";
            branch = null;
            returnToMenu = null;
            var companion = Router.Companion;
            speaker = companion != null ? companion.displayName : "Ryū";
            opening = new DialogueSequence.Reader(companion != null ? companion.firstMeeting : null);
            ShowCompanion();
            Show(Page.Meet);
        }

        // Normal onboarding can use a full story. The old reader remains available
        // for companions without graphs and standalone DialogueSequence buttons.
        public void ShowProficiencySelection()
        {
            leaving = false;
            branch = null;
            returnToMenu = null;
            Go(pathPage ? Page.Path : Page.How);
        }

        public void BeginMeeting()
        {
            var graph=Router.Companion?.meetingStory;
            if (!graph || !pathPage) { Go(Page.Meet); return; }
            if (QuestStory.Busy) return;
            meetPage.SetActive(false);
            pathPage.SetActive(false);
            howPage.SetActive(false);
            QuestStory.Play(graph, false, result =>
            {
                if (!this || !IsOpen) return;
                if (result == null) { MarkSeen(); Router.Show(MenuScreen.Home); }
                else Go(Page.Path);
            });
        }

        // Standalone conversations use the same portrait UI without changing onboarding progress.
        public void Play(DialogueSequence story, Action onDone)
        {
            opening = new DialogueSequence.Reader(story);
            returnToMenu = onDone;
            if (opening.HasLine) Go(Page.Meet);
            else FinishConversation();
        }

        private void FinishConversation()
        {
            var done = returnToMenu;
            returnToMenu = null;
            done?.Invoke();
        }

        private void ShowCompanion()
        {
            CompanionData companion = Router.Companion;
            if (companion == null) return;
            int seed = CompanionTalk.DaySeed(DateTime.Now);
            if (art != null && companion.portrait != null) art.sprite = companion.portrait;
            if (howLine != null) howLine.text = CompanionTalk.Say(companion.lines.introHow, howLine.text, seed, companion.displayName);
            if (nameLabel != null) nameLabel.text = companion.displayName;
        }

        private void Go(Page next)
        {
            if (leaving) return;
            bool samePortrait = meetPage.activeSelf && Portrait(next);
            Show(next);
            // Keep Ryū in place between lines. Only the speech and responses change.
            var target = samePortrait ? meetLine.transform : Active().transform;
            var fade = target.GetComponent<CanvasGroup>();
            if (!fade) fade = target.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            Motion.Tween(fade, .18f, t => fade.alpha = Motion.OutCubic(t));
            if (Portrait(next))
            {
                Motion.PopIn(nextButton.transform, .05f, .95f, .22f);
                if (secondReply.gameObject.activeSelf) Motion.PopIn(secondReply.transform, .08f, .95f, .22f);
            }
            else Motion.Stagger(target, .03f, .03f);
        }

        private static bool Portrait(Page value) => value == Page.Meet || value == Page.Chat;

        private void Show(Page next)
        {
            page = next;
            bool portrait = Portrait(next);
            meetPage.SetActive(portrait);
            if (portrait)
            {
                var reader = ActiveReader;
                cornerLabel.text = reader.CanBack || next == Page.Chat ? "Back" : returnToMenu != null ? "Close" : "Skip";
                var turn = reader.HasLine ? reader.Current.For(speaker)
                    : new DialogueSequence.Turn(fallbackGreeting, "Continue");
                Say(turn.text, turn.reply, turn.other);
            }
            if (pathPage != null) pathPage.SetActive(next == Page.Path);
            howPage.SetActive(next == Page.How);
            PressSquash.AddTo(transform);
        }

        private GameObject Active() => page == Page.How ? howPage : page == Page.Path ? pathPage : meetPage;

        private void Say(string line, string reply, string other = null)
        {
            meetLine.text = line;
            replyLabel.text = reply;
            secondReply.gameObject.SetActive(other != null);
            var first = (RectTransform)nextButton.transform;
            first.anchorMax = other == null ? buttonMax : new Vector2(.49f, buttonMax.y);
            if (other == null) return;
            otherLabel.text = other;
            ((RectTransform)secondReply.transform).anchorMin = new Vector2(.51f, buttonMin.y);
        }

        private void Choose(string path)
        {
            if (QuestStory.Busy) return;
            pendingPath = path;
            var companion = Router.Companion;
            var graph = !companion ? null : path == "beginner" ? companion.beginnerStory :
                path == "some" ? companion.kanaStory : companion.readerStory;
            if (graph)
            {
                branch = null;
                QuestStory.Play(graph, false, result =>
                {
                    if (!this || !IsOpen || result == null) return;
                    if (path == "reader") Go(Page.How);
                    else StartPath();
                });
                return;
            }
            var story = companion == null ? null : path == "beginner" ? companion.beginnerChat :
                path == "some" ? companion.kanaCheckChat : companion.readerChat;
            branch = new DialogueSequence.Reader(story);
            if (branch.HasLine) Go(Page.Chat);
            else Go(Page.How);
        }

        private void BackOrSkip()
        {
            if (leaving || !IsOpen || !Portrait(page)) return;
            if (ActiveReader.Back()) { Go(page); return; }
            if (returnToMenu != null) { FinishConversation(); return; }
            if (page == Page.Chat) { Go(Page.Path); return; }
            MarkSeen();
            Router.Show(MenuScreen.Home);
        }

        private void Reply(bool other)
        {
            if (leaving || !IsOpen || !Portrait(page) || !nextButton.IsInteractable()) return;
            if (other && ActiveReader.Current.other == null) return;
            if (ActiveReader.Advance(other)) { Go(page); return; }
            if (returnToMenu != null) { FinishConversation(); return; }
            if (page == Page.Meet) Go(pathPage != null ? Page.Path : Page.How);
            else if (pendingPath == "reader") Go(Page.How);
            else StartPath();
        }

        private void StartPath()
        {
            if (leaving) return;
            leaving = true;
            SaveSystem.Data.path = pendingPath;
            SaveSystem.Data.beginnerTower = pendingPath != "reader";
            SaveSystem.Data.guided = true;
            MarkSeen();
            if (pendingPath != "reader")
            {
                GameFlow.PlayStage(pendingPath == "some" ? KanaCourse.TrialId : KanaCourse.Course[0].Id);
                return;
            }
            List<StageData> floors = Router.Floors();
            leaving = false;
            if (floors.Count > 0) Router.StartFloor(floors[0]);
            else Router.Show(MenuScreen.Home);
        }

        private static void MarkSeen()
        {
            SaveSystem.Data.introSeen = true;
            SaveSystem.Save();
        }
    }
}
