using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        First launch only. Ryū says hello, then one question: how much Japanese do you know?
        Never studied goes straight into Realm 0's first fight, some kana takes the quick kana check,
        and a kana reader gets the how-a-battle-works page and Realm 1. No menus in between.
        Skipping counts as seen too and lands on Home.
    */
    public class IntroScreen : MenuPanel
    {
        private enum Page { Meet, Path, How }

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
            nextButton.onClick.AddListener(() => Go(pathPage != null ? Page.Path : Page.How));
            backButton.onClick.AddListener(() => Go(pathPage != null ? Page.Path : Page.Meet));
            skipButton.onClick.AddListener(() =>
            {
                MarkSeen();
                Router.Show(MenuScreen.Home);
            });
            startButton.onClick.AddListener(StartRealmOne);
            if (beginnerButton != null) beginnerButton.onClick.AddListener(() => Choose("beginner"));
            if (someButton != null) someButton.onClick.AddListener(() => Choose("some"));
            if (readerButton != null) readerButton.onClick.AddListener(() => Choose("reader"));
            if (pathBackButton != null) pathBackButton.onClick.AddListener(() => Go(Page.Meet));
        }

        public override void Open()
        {
            base.Open();
            ShowCompanion();
            Show(Page.Meet);
        }

        //Whoever is equipped introduces themselves, words and art from their CompanionData
        private void ShowCompanion()
        {
            CompanionData companion = Router.Companion;
            if (companion == null) return;
            int seed = CompanionTalk.DaySeed(DateTime.Now);
            if (art != null && companion.portrait != null) art.sprite = companion.portrait;
            if (meetLine != null) meetLine.text = CompanionTalk.Say(companion.lines.introMeet, meetLine.text, seed, companion.displayName);
            if (howLine != null) howLine.text = CompanionTalk.Say(companion.lines.introHow, howLine.text, seed, companion.displayName);
            if (nameLabel != null) nameLabel.text = companion.displayName;
        }

        //Pages slide sideways: forward comes in from the right, back from the left
        private void Go(Page next)
        {
            Vector2 from = next > page ? Vector2.right : Vector2.left;
            ScreenTransition.Swap(() =>
            {
                Show(next);
                GameObject shown = Active();
                PanelStreak.In((RectTransform)shown.transform, from);
                Motion.Stagger(shown.transform, 0.14f, 0.05f);
            }, -from);
        }

        private void Show(Page next)
        {
            page = next;
            meetPage.SetActive(next == Page.Meet);
            if (pathPage != null) pathPage.SetActive(next == Page.Path);
            howPage.SetActive(next == Page.How);
            PressSquash.AddTo(transform);
        }

        private GameObject Active() => page == Page.Meet ? meetPage : page == Page.Path && pathPage != null ? pathPage : howPage;

        private void Choose(string path)
        {
            SaveSystem.Data.path = path;
            switch (path)
            {
                case "beginner":
                    StartCourse(KanaCourse.Course[0].Id);
                    break;
                case "some":
                    StartCourse(KanaCourse.TrialId);
                    break;
                default:
                    SaveSystem.Data.beginnerTower = false;
                    SaveSystem.Data.guided = true;
                    SaveSystem.Save();
                    Go(Page.How);
                    break;
            }
        }

        //Realm 0 starts with a fight, not a menu: the first stolen sounds, or the kana check
        private static void StartCourse(string stageId)
        {
            SaveSystem.Data.beginnerTower = true;
            SaveSystem.Data.guided = true;
            MarkSeen();
            GameFlow.PlayStage(stageId);
        }

        private void StartRealmOne()
        {
            MarkSeen();
            List<StageData> floors = Router.Floors();
            if (floors.Count > 0) Router.StartFloor(floors[0]); //Floor 1's scroll comes first
            else Router.Show(MenuScreen.Home);
        }

        private static void MarkSeen()
        {
            SaveSystem.Data.introSeen = true;
            SaveSystem.Save();
        }
    }
}
