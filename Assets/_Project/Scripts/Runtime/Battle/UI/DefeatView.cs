using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //Out of HP. Try again, read the scroll on whatever tripped you up, or head back to the tower
    public class DefeatView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button towerButton;
        [SerializeField] private Button scrollButton;

        private Action onRetry;
        private Action onTower;
        private Action onScroll;

        private Button reviewButton;

        void Awake()
        {
            retryButton.onClick.AddListener(() =>
            {
                Hide();
                onRetry?.Invoke();
            });
            reviewButton = TeachCardView.CreateReviewButton(towerButton);
            towerButton.onClick.AddListener(() => onTower?.Invoke());
            scrollButton.onClick.AddListener(() => onScroll?.Invoke());
        }

        public void Show(string heading, string detail, Action onRetry, Action onTower, Action onScroll, Action onReview = null)
        {
            this.onRetry = onRetry;
            this.onTower = onTower;
            reviewButton.onClick.RemoveAllListeners();
            reviewButton.gameObject.SetActive(onReview != null);
            if (onReview != null) reviewButton.onClick.AddListener(() => onReview());
            this.onScroll = onScroll;
            title.text = heading;
            subtitle.text = detail;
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
