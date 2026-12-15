using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Where the app lands: the companion standing in tonight's scene, their line for the moment,
        the stars and seals so far, and one big Continue into the next floor.
        Everything the companion says comes from their CompanionData, so it's all editable in the Inspector.
    */
    public class HomeScreen : MenuPanel
    {
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueLabel; //Continue, or Rematch once the realm is done
        [SerializeField] private TMP_Text continueDetail; //"Floor 3  ·  Where is it?"
        [SerializeField] private Button sealsButton;
        [SerializeField] private TMP_Text sealsCount;
        [SerializeField] private TMP_Text starsCount;
        [SerializeField] private TMP_Text kicker; //"REALM 1  ·  LESSONS 1–6"
        [SerializeField] private TMP_Text speech;
        [SerializeField] private Image companionArt;
        [SerializeField] private Image companionGlow; //Rim light from the scene behind them
        [SerializeField] private SceneryView scenery;

        [SerializeField] private RectTransform companionLayer;
        [SerializeField] private RectTransform speechLayer;
        [SerializeField] private RectTransform reviewLayer;

        private void OnRectTransformDimensionsChange()
        {
            if (!companionLayer || !speechLayer || !reviewLayer) return;
            float height = ((RectTransform)transform).rect.height;
            if (height <= 0f) return;
            // Home has 1670 units available inside the 1080 x 1920 reference layout.
            float shortage = Mathf.Clamp(1670f - height, 0f, 580f);
            ShiftAnchor(companionLayer, shortage * 0.78f / height);
            float compact = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 470f, shortage));
            float bubbleX = -0.49f * compact;
            float bubbleY = 1f - 165f * compact / height;
            speechLayer.anchorMin = speechLayer.anchorMax = new Vector2(bubbleX, bubbleY);
            speechLayer.localScale = Vector3.one * Mathf.Lerp(1f, 0.78f, compact);
            ShiftAnchor(reviewLayer, (shortage * 1.05f + Mathf.Clamp(1790f - height, 0f, 120f) * (1f - compact)) / height);
            reviewLayer.localScale = Vector3.one * Mathf.Lerp(1f, 0.72f, shortage / 480f);
        }

        private static void ShiftAnchor(RectTransform layer, float offset)
        {
            // Parallax owns anchoredPosition, so adjust its reference point.
            layer.anchorMin = new Vector2(layer.anchorMin.x, 1f + offset);
            layer.anchorMax = new Vector2(layer.anchorMax.x, 1f + offset);
        }

        private StageData next;
        private Vector2 artRest;
        private bool artRestKnown;

        public override void Init(MenuRouter router)
        {
            base.Init(router);
            OnRectTransformDimensionsChange();
            if (speech)
            {
                speech.raycastTarget = true;
                var talk = speech.GetComponent<Button>();
                if (!talk) talk = speech.gameObject.AddComponent<Button>();
                talk.transition = Selectable.Transition.None;
                talk.onClick.AddListener(() => QuestStory.Play(Router.Companion?.homeStory));
            }
            if (companionArt != null)
            {
                companionArt.raycastTarget = true;
                var button = companionArt.GetComponent<Button>();
                if (button == null) button = companionArt.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    string line = Router.Companion?.NextConversation(ref conversationIndex);
                    if (line != null) { speech.text = line; StartTalking(); }
                });
            }
            continueButton.onClick.AddListener(() => Router.PreviewFloor(next));
            sealsButton.onClick.AddListener(() => Router.Show(MenuScreen.Codex));
            if (reviewLayer)
            {
                var image = reviewLayer.GetComponent<Image>();
                if (!image) image = reviewLayer.gameObject.AddComponent<Image>();
                image.raycastTarget = true;
                foreach (var label in reviewLayer.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label.name == "Label") reviewLabel = label;
                    if (label.name == "Note") reviewNote = label;
                }
                var review = reviewLayer.GetComponent<Button>();
                if (review == null) review = reviewLayer.gameObject.AddComponent<Button>(); //Not ??, Unity's fake null slips past it
                review.targetGraphic = image;
                //One tap and you're reviewing. Browsing grammar, mistakes and decks lives in the Codex
                review.onClick.AddListener(() => StudyPanel.StartDaily(transform, speech.font, Router.Database, RefreshReview));
            }
        }

        private TMP_Text reviewLabel, reviewNote;

        //The card says what's waiting, so the tap is never a surprise
        float nextReviewCheck;
        private void RefreshReview()
        {
            if (reviewLabel == null || Router == null) return;
            nextReviewCheck = Time.unscaledTime + 30f;
            var due = StudyPanel.Summary(Router.Database);
            if (due.Total > 0)
            {
                reviewLabel.text = "Review  ·  " + due.Total + " due";
                var parts = new List<string>();
                if (due.grammar > 0) parts.Add(due.grammar + " grammar");
                if (due.words > 0) parts.Add(due.words + (due.words == 1 ? " word" : " words"));
                if (due.mistakes > 0) parts.Add(due.mistakes + (due.mistakes == 1 ? " mistake" : " mistakes"));
                parts.Add(StudyPlan.Minutes(due.Total));
                if (reviewNote) reviewNote.text = string.Join("  ·  ", parts);
            }
            else
            {
                reviewLabel.text = "All caught up";
                if (reviewNote) reviewNote.text = due.nextDue == 0 ? "Win battles and your reviews start here." :
                    "Next review " + StudyPlan.Until(new System.TimeSpan(due.nextDue - System.DateTime.UtcNow.Ticks)) + ".";
            }
        }

        private int conversationIndex;
        private float idleTime;
        private FrameBlend blend;
        private bool talking;
        private float talkTime;

        //Plays the talking loop once, then Update drops back to the idle loop
        private void StartTalking()
        {
            talking = true;
            talkTime = 0f;
        }
        void Update()
        {
            if (!IsOpen) return;
            if (!StudyPanel.Visible && Time.unscaledTime >= nextReviewCheck) RefreshReview();
            var frames = Router?.Companion?.homeFrames;
            if (companionArt == null || frames == null || frames.Length == 0) return;
            if (talking)
            {
                var talk = Router.Companion.homeTalkFrames;
                if (talk != null && talk.Length > 0)
                {
                    talkTime += Time.deltaTime * Mathf.Max(1f, Router.Companion.animationSpeeds.homeTalk);
                    if (talkTime < talk.Length)
                    {
                        int t = (int)talkTime;
                        if (blend == null) blend = new FrameBlend(companionArt);
                        blend.Show(talk[t], Router.Companion.blendIdleFrames && t + 1 < talk.Length ? talk[t + 1] : null, talkTime - t);
                        return;
                    }
                }
                talking = false;
                idleTime = 0f;
            }
            var data = Router.Companion;
            var pose = data.Animation(data.slots.homeIdle);
            idleTime += Time.deltaTime * Mathf.Max(1f, data.animationSpeeds.homeIdle);
            int index = pose.FrameAt((int)idleTime);
            if (blend == null) blend = new FrameBlend(companionArt);
            blend.Show(frames[index], Router.Companion.blendIdleFrames && frames.Length > 1 ? frames[pose.FrameAt((int)idleTime + 1)] : null, idleTime - Mathf.Floor(idleTime));
        }

        public override void Open()
        {
            base.Open();

            //Continue points at the lowest floor not cleared yet, and sits on the boss once the realm is done
            List<StageData> floors = Router.Floors();
            Progress progress = Router.Progress;
            next = progress.NextFloor(floors);
            continueButton.interactable = next != null;
            bool allCleared = next != null && progress.AllCleared(floors);

            RefreshReview();
            continueLabel.text = allCleared ? "Rematch" : "Continue";
            if (next == null) continueDetail.text = "Sync the content first";
            else if (allCleared) continueDetail.text = "Realm " + Router.Realm + " cleared  ·  chase the missing stars";
            else continueDetail.text = (Router.IsBoss(next) ? "Boss floor" : "Floor " + next.floor) + "  ·  " + next.title;

            kicker.text = Router.Realm == KanaCourse.Realm ? "REALM 0  ·  THE AWAKENING  ·  HIRAGANA" : "REALM " + Router.Realm + Lessons(floors);
            starsCount.text = "<color=" + InkColors.ToTag(InkColors.GoldLight) + ">★</color> " + progress.TotalStars(floors) + " / " + floors.Count * 3;

            int found = 0;
            foreach (string seal in Router.Seals())
                if (progress.HasSeal(seal)) found++;
            sealsCount.text = "<color=" + InkColors.ToTag(InkColors.VermilionGlow) + ">封</color> " + found + (found == 1 ? " seal" : " seals");

            ShowCompanion(Moment(progress, floors, allCleared));
        }

        private void ShowCompanion(HomeMoment moment)
        {
            CompanionData companion = Router.Companion;
            if (companion == null)
            {
                speech.text = string.Empty;
                return;
            }

            if (companionArt != null)
            {
                RectTransform rect = companionArt.rectTransform;
                if (!artRestKnown) { artRest = rect.anchoredPosition; artRestKnown = true; }
                idleTime = 0f;
                companionArt.sprite = companion.homeFrames != null && companion.homeFrames.Length > 0
                    ? companion.homeFrames[0] : companion.portrait;
                companionArt.enabled = companionArt.sprite != null;
                blend?.Hide();
                companionArt.preserveAspect = true;
                rect.localScale = new Vector3(companion.artFacesLeft ? -companion.homeScale : companion.homeScale, companion.homeScale, 1f);
                rect.anchoredPosition = artRest + companion.homeOffset;
            }
            if (companionGlow != null && scenery != null && scenery.Tint != null) companionGlow.color = scenery.Tint.companionGlow;

            int floor = next != null ? next.floor : 1;
            string title = next != null ? next.title : string.Empty;
            StartTalking();
            speech.text = CompanionTalk.Home(companion.lines, moment, TimeOfDayClock.Now, floor, title, companion.displayName, CompanionTalk.DaySeed(DateTime.Now));
        }

        private HomeMoment Moment(Progress progress, List<StageData> floors, bool allCleared)
        {
            if (next == null) return HomeMoment.NoFloors;
            if (allCleared) return HomeMoment.RealmCleared;
            if (Router.IsBoss(next)) return HomeMoment.BossNext;
            if (next.floor == 1 && !progress.IsCleared(next.id)) return HomeMoment.FirstFloor;
            return HomeMoment.Floor;
        }

        //"  ·  LESSONS 1–6" from the lessons this realm's floors cover
        private static string Lessons(List<StageData> floors)
        {
            int low = int.MaxValue, high = int.MinValue;
            foreach (StageData floor in floors)
                foreach (int lesson in floor.lessons)
                {
                    low = Mathf.Min(low, lesson);
                    high = Mathf.Max(high, lesson);
                }
            if (low == int.MaxValue) return string.Empty;
            return low == high ? "  ·  LESSON " + low : "  ·  LESSONS " + low + "–" + high;
        }
    }
}
