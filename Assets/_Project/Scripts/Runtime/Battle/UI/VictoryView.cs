using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //Stage cleared: stars, how it went, the words the enemies turned back into, then retry or move on
    public class VictoryView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text stars;
        [SerializeField] private TMP_Text starNotes;
        [SerializeField] private TMP_Text statsLine;
        [SerializeField] private RubyText seals;
        [SerializeField] private Button againButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button towerButton;

        private static readonly string[] starNames = { "Clear", "80%+ right", "No hints" };

        private Action onAgain;
        private Action onNext;
        private Action onTower;

        private Button reviewButton;

        void Awake()
        {
            againButton.onClick.AddListener(() =>
            {
                Hide();
                onAgain?.Invoke();
            });
            nextButton.onClick.AddListener(() =>
            {
                Hide();
                onNext?.Invoke();
            });
            reviewButton = TeachCardView.CreateReviewButton(towerButton);
            nextLabel = nextButton.GetComponentInChildren<TMP_Text>();
            if (nextLabel != null) nextText = nextLabel.text;
            towerButton.onClick.AddListener(() => onTower?.Invoke());
        }

        private TMP_Text nextLabel;
        private string nextText;

        //onNext null hides the Next button, there's no floor after this one. nextCaption swaps its words for one screen (the kana check's "Start Floor 5")
        public void Show(string heading, bool[] earned, string stats, IList<string> wordSeals, Action onAgain, Action onNext, Action onTower, Action onReview = null, string nextCaption = null)
        {
            if (nextLabel != null) nextLabel.text = nextCaption ?? nextText;
            this.onAgain = onAgain;
            this.onNext = onNext;
            this.onTower = onTower;
            reviewButton.onClick.RemoveAllListeners();
            reviewButton.gameObject.SetActive(onReview != null);
            if (onReview != null) reviewButton.onClick.AddListener(() => onReview());
            title.text = heading;

            //Earned stars in gold, missed ones faint, and the note under each says what it was for
            string on = InkColors.ToTag(InkColors.GoldLight);
            string off = InkColors.ToTag(InkColors.MoonDim);
            string starText = string.Empty;
            string notes = string.Empty;
            for (int i = 0; i < earned.Length; i++)
            {
                starText += "<color=" + (earned[i] ? on : off) + ">" + (earned[i] ? "★" : "☆") + "</color>";
                notes += (i > 0 ? "   ·   " : string.Empty) + "<color=" + (earned[i] ? InkColors.ToTag(InkColors.Moon) : off) + ">" + starNames[Mathf.Min(i, starNames.Length - 1)] + "</color>";
            }
            stars.text = starText;
            starNotes.text = notes;
            statsLine.text = stats;

            seals.Markup = wordSeals.Count == 0 ? string.Empty : "Word Seals:  " + string.Join("  ", wordSeals);
            nextButton.gameObject.SetActive(onNext != null);
            SetVisible(true);
            PressSquash.AddTo(transform);
            PanelStreak.In((RectTransform)transform, Vector2.down);
            Motion.Stagger(transform, 0.2f, 0.06f);
        }

        public void Hide()
        {
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }
}
