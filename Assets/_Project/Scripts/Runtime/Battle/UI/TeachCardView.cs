using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Shows up after a miss: the sentence with the right answer filled in, what it means in English,
        and the one line rule.
        Can't be tapped away straight away, so the player actually reads it.
    */
    public class TeachCardView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Button tapArea;
        [SerializeField] private TMP_Text header;
        [SerializeField] private RubyText sentence;
        [SerializeField] private TMP_Text translation; //What the whole sentence means, for when the Japanese didn't land at all
        [SerializeField] private TMP_Text cue; //The same cue the question had, so the miss makes sense
        [SerializeField] private TMP_Text rule;
        [SerializeField] private TMP_Text tapHint;

        private Action onClosed;
        private float shownAt;
        private float minSeconds;
        private float autoSeconds;
        private bool open;

        void Awake()
        {
            tapArea.onClick.AddListener(TryClose);
        }

        public static Button CreateReviewButton(Button template)
        {
            Button button = Instantiate(template, template.transform.parent);
            button.name = "Review mistakes";
            button.onClick = new Button.ButtonClickedEvent();
            button.GetComponentInChildren<TMP_Text>().text = "Review mistakes";
            var rect = (RectTransform)button.transform;
            float height = rect.anchorMax.y - rect.anchorMin.y;
            var offset = new Vector2(0f, height + 0.015f);
            rect.anchorMin -= offset;
            rect.anchorMax -= offset;
            return button;
        }

        public void Show(RoundResult result, float minSeconds, float autoSeconds, Action onClosed, string heading = null)
        {
            this.minSeconds = minSeconds;
            this.autoSeconds = autoSeconds;
            this.onClosed = onClosed;

            QuestionData question = result.round.question;
            header.text = heading ?? (result.timedOut ? "Time's up" : "Not quite") + (result.playerDamage > 0 ? "   -" + result.playerDamage + " HP" : string.Empty);
            sentence.Markup = PromptDisplay.Filled(question.prompt, result.round.CorrectOption);
            translation.text = question.english;
            translation.gameObject.SetActive(!string.IsNullOrWhiteSpace(question.english));
            cue.text = PromptDisplay.Cue(question.instruction);
            cue.gameObject.SetActive(cue.text.Length > 0);
            rule.text = question.Explain(!result.correct && result.chosenIndex >= 0 &&
                result.chosenIndex < result.round.options.Count ? result.round.options[result.chosenIndex] : null);
            tapHint.enabled = false;

            shownAt = Time.unscaledTime;
            open = true;
            SetVisible(true);
        }

        public void Hide()
        {
            open = false;
            SetVisible(false);
        }

        void Update()
        {
            if (!open) return;

            float elapsed = Time.unscaledTime - shownAt;
            tapHint.enabled = elapsed >= minSeconds;
            if (autoSeconds > 0f && elapsed >= autoSeconds) Close();
        }

        private void TryClose()
        {
            if (open && Time.unscaledTime - shownAt >= minSeconds) Close();
        }

        private void Close()
        {
            Hide();
            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        private void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }
}
