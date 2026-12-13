using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //The sentence with its blank, the little English hint, and the timer bar along the top
    public class QuestionCardView : MonoBehaviour
    {
        [SerializeField] private RubyText prompt;
        [SerializeField] private TMP_Text instruction;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text parryTag; //"Enemy attack", only on parry turns
        [SerializeField] private BarFill timerBar;
        [SerializeField] private Image timerFill;
        [SerializeField] private float warnSeconds = 3f;

        private QuestionRound round;

        Button dictionary;

        void DisableGlossary()
        {
            if (dictionary != null) dictionary.enabled = false;
        }

        public void EnableGlossary(ContentDatabase database)
        {
            var question = round.question;
            var sentence = RubyMarkup.StripReadings(question.prompt);
            var answers = question.slots.SelectMany(slot => slot.accepted).Select(ContentText.Comparable).ToList();
            var words = database.words.Where(w => question.wordIds.Contains(w.id) &&
                sentence.Contains(RubyMarkup.StripReadings(w.word)) &&
                !answers.Contains(ContentText.Comparable(w.word))).ToList();
            if (words.Count == 0) return;
            var label = prompt.GetComponent<TMP_Text>();
            label.raycastTarget = true;
            if (dictionary == null) dictionary = prompt.gameObject.AddComponent<Button>();
            dictionary.enabled = true;
            dictionary.transition = Selectable.Transition.None;
            dictionary.onClick.RemoveAllListeners();
            dictionary.onClick.AddListener(() => StudyPanel.Glossary(transform, label.font, words));
            SetCue(false);
        }

        public void Show(QuestionRound round)
        {
            DisableGlossary();
            this.round = round;
            prompt.Markup = PromptDisplay.WithBlanks(round.question.prompt);
            background.color = round.isHeart ? new Color(1f, 0.86f, 0.9f) : round.isParry ? InkColors.ParryTint : Color.white; //The washi sprite carries its own colour
            parryTag.gameObject.SetActive(round.isParry);
            SetCue(false);
        }

        //Between waves, nothing to answer
        public void Clear()
        {
            DisableGlossary();
            round = null;
            prompt.Markup = string.Empty;
            background.color = Color.white;
            parryTag.gameObject.SetActive(false);
            instruction.gameObject.SetActive(false);
            timerBar.Value = 1f;
            timerFill.color = InkColors.InkSoft;
        }

        //The translate hint: the English meaning goes above the cue
        public void ShowTranslation()
        {
            if (round != null) SetCue(true);
        }

        private void SetCue(bool withTranslation)
        {
            string cue = PromptDisplay.Cue(round.question.instruction);
            if (round.isHeart) cue = "Heart turn · Answer correctly to recover HP" + (cue.Length > 0 ? "\n" + cue : "");
            string english = withTranslation ? round.question.english : string.Empty;
            if (!string.IsNullOrWhiteSpace(english))
                cue = "<i><color=" + InkColors.ToTag(InkColors.Ink) + ">" + english + "</color></i>" + (cue.Length > 0 ? "\n" + cue : string.Empty);

            if (dictionary != null && dictionary.enabled && !withTranslation && !round.isHeart)
                cue += (cue.Length > 0 ? "   ·   " : "") + "Tap sentence for words";
            instruction.text = cue;
            instruction.gameObject.SetActive(cue.Length > 0);
        }

        //Calm mode has no clock, so no timer bar either
        public void SetCalm(bool calm)
        {
            timerBar.gameObject.SetActive(!calm);
        }

        public void Reveal(string answer)
        {
            if (round == null) return;
            DisableGlossary();
            prompt.Markup = PromptDisplay.Filled(round.question.prompt, answer);
        }

        void Update()
        {
            if (round == null) return;
            timerBar.Value = round.TimeFraction;
            timerFill.color = round.timeLeft <= warnSeconds && !GameSettings.CalmMode
                ? Color.Lerp(InkColors.Vermilion, InkColors.VermilionGlow, Mathf.PingPong(round.timeLeft * 2f, 1f))
                : round.isParry ? InkColors.Vermilion : InkColors.InkSoft;
        }
    }
}
