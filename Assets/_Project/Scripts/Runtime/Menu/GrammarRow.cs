using System;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //One row in the Codex lists. Grammar points show name and pattern (unseen ones stay hidden), other lists use the plain Show
    public class GrammarRow : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private RubyText title;
        [SerializeField] private RubyText pattern;

        private Action onPicked;
        private Color? patternColor; //The prefab's pattern colour, remembered before a dim row greys it out

        void Awake()
        {
            button.onClick.AddListener(() => onPicked?.Invoke());
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white; //The hidden look is done by hand
            button.colors = colors;
        }

        //note goes after the pattern in gold, like "Familiar" or "missed 3×"
        public void Show(GrammarData point, bool met, Action onPicked, string note = null)
        {
            Show(met ? point.name : "？  Not seen yet", met ? point.pattern : null, met, onPicked, note);
        }

        //Any row in the Codex lists: mistakes, missed words, custom decks. Dim rows are notes you can't tap
        public void Show(string heading, string detail, bool active, Action onPicked, string note = null)
        {
            this.onPicked = onPicked;
            button.interactable = active;
            background.color = active ? InkColors.Lacquer : InkColors.LacquerLow;
            title.Markup = heading;
            title.GetComponent<TMPro.TMP_Text>().color = active ? InkColors.Moon : InkColors.MoonFaint;
            string tail = string.IsNullOrEmpty(note) ? "" : "   <color=" + InkColors.ToTag(InkColors.GoldLight) + "><size=85%>" + note + "</size></color>";
            bool any = !string.IsNullOrEmpty(detail) || tail.Length > 0;
            var patternText = pattern.GetComponent<TMPro.TMP_Text>();
            if (patternColor == null) patternColor = patternText.color;
            patternText.color = active ? patternColor.Value : InkColors.MoonFaint;
            pattern.gameObject.SetActive(any);
            if (any) pattern.Markup = (detail ?? "") + tail;
        }
    }
}
