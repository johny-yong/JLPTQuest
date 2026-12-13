using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Realm 0's teaching beat: the first time a kana or a word turns up, Ryū shows it big on washi, says it,
        and you tap to seal it before it's asked. Nothing to get wrong here, the clock and the enemy both wait.
    */
    public class DiscoveryCardView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform card;
        [SerializeField] private TMP_Text kicker;
        [SerializeField] private RubyText glyph;
        [SerializeField] private TMP_Text sound;
        [SerializeField] private TMP_Text meaning;
        [SerializeField] private TMP_Text tip;
        [SerializeField] private TMP_Text line;
        [SerializeField] private Button listenButton;
        [SerializeField] private Button sealButton;
        [SerializeField] private TMP_Text sealLabel;

        private Action onListen;
        private Action onDone;

        void Awake()
        {
            sealButton.onClick.AddListener(() =>
            {
                Hide();
                onDone?.Invoke();
            });
            if (listenButton != null) listenButton.onClick.AddListener(() => onListen?.Invoke());
            Hide();
        }

        public void Show(Discovery discovery, Action listen, Action done)
        {
            onListen = listen;
            onDone = done;
            kicker.text = discovery.grammar ? "NEW GRAMMAR" : discovery.word ? "NEW WORD" : discovery.glyph.Length > 1 && !discovery.glyph.StartsWith("{") ? "NEW SOUND" : "NEW KANA";
            glyph.Markup = discovery.glyph;
            sound.text = discovery.sound;
            meaning.gameObject.SetActive(!string.IsNullOrEmpty(discovery.meaning));
            meaning.text = string.IsNullOrEmpty(discovery.meaning) ? string.Empty : "“" + discovery.meaning + "”";
            tip.text = discovery.tip;
            line.text = discovery.line;
            line.enabled = !string.IsNullOrWhiteSpace(discovery.line);
            if (listenButton != null) listenButton.gameObject.SetActive(!string.IsNullOrEmpty(discovery.audioKey));
            sealLabel.text = discovery.word || discovery.grammar ? "Got it" : "Seal it";
            SetVisible(true);

            //The card streaks up into place, then the glyph lands with a brushy punch
            PanelStreak.In(card, Vector2.down);
            Transform mark = glyph.transform;
            mark.localScale = Vector3.one * 1.5f;
            Motion.Tween(mark, 0.45f, t => mark.localScale = Vector3.LerpUnclamped(Vector3.one * 1.5f, Vector3.one, Motion.OutBack(t, 1.6f)), null, 0.18f);
            Motion.PopIn(sealButton.transform, 0.45f);
        }

        public void Hide()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }
}
