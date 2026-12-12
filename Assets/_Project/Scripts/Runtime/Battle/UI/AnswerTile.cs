using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    public enum TileState { Idle, Locked, Right, Wrong, Missed, Removed }

    //One of the answer tiles, lacquer on night. The ○ and × are how Japanese teachers mark work
    public class AnswerTile : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private RubyText label;
        [SerializeField] private TMP_Text mark;
        [SerializeField] private float maxFontSize = 72f;
        [SerializeField] private float heightShare = 0.6f; //Font can't go past this much of the label's height, matters on the short Very hard tiles

        private TMP_Text labelText;

        public Button Button => button;
        private TMP_Text LabelText => labelText != null ? labelText : labelText = label.GetComponent<TMP_Text>();

        public void SetOption(string markup)
        {
            SetOption(markup, maxFontSize);
        }

        public void SetOption(string markup, float maxSize)
        {
            //Long answers like じゃありません shrink to stay on one line. Kana and kanji are about 1 em wide
            int length = Mathf.Max(1, RubyMarkup.StripReadings(markup).Length);
            Rect area = ((RectTransform)LabelText.transform).rect;
            float size = area.width > 0f ? Mathf.Min(maxSize, area.width / (length + 0.5f)) : maxSize;
            if (area.height > 0f) size = Mathf.Min(size, area.height * heightShare); //Leaves room for furigana on short tiles
            LabelText.fontSize = size;

            label.Markup = markup; //After the size, the furigana is measured at the new size
            SetState(TileState.Idle);
        }

        public void SetState(TileState state)
        {
            StopAllCoroutines();
            ResetAccent();
            if (isActiveAndEnabled && !GameSettings.CalmMode && (state == TileState.Right || state == TileState.Wrong))
                StartCoroutine(Accent(state == TileState.Right));
            button.interactable = state == TileState.Idle;
            Color text = state == TileState.Locked ? InkColors.MoonDim : InkColors.Moon;
            if (state == TileState.Removed) text.a = 0.2f; //50/50 took it, nearly gone
            LabelText.color = text;

            switch (state)
            {
                case TileState.Right:
                    background.color = InkColors.TileRight;
                    ShowMark("○");
                    break;
                case TileState.Missed: //The right answer the player didn't pick
                    background.color = InkColors.TileRight;
                    ShowMark("○");
                    break;
                case TileState.Wrong:
                    background.color = InkColors.TileWrong;
                    ShowMark("×");
                    break;
                case TileState.Removed:
                case TileState.Locked: //Tiles nobody picked fade back
                    background.color = InkColors.LacquerLow;
                    ShowMark(string.Empty);
                    break;
                default:
                    background.color = InkColors.Lacquer;
                    ShowMark(string.Empty);
                    break;
            }
        }

        private System.Collections.IEnumerator Accent(bool correct)
        {
            for (float t = 0; t < 0.16f; t += Time.deltaTime)
            {
                float beat = Mathf.Sin(Mathf.PI * t / 0.16f);
                transform.localScale = new Vector3(1f + 0.045f * beat, 1f - 0.035f * beat, 1f);
                if (!correct) transform.localRotation = Quaternion.Euler(0, 0, 1.5f * Mathf.Sin(3f * Mathf.PI * t / 0.16f) * beat);
                yield return null;
            }
            ResetAccent();
        }

        private void ResetAccent()
        {
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }

        void OnDisable() => ResetAccent();

        private void ShowMark(string text)
        {
            mark.text = text;
            mark.enabled = text.Length > 0;
        }
    }
}
