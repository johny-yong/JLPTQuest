using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        The study card: one washi card over a night dim, built from code with the Ink kit so it matches the prefabs.
        Daily review, practice rounds, word cards, grammar cards and custom decks all draw through Page and Choice.
        Battle opens it for word lookups, Home for the daily review, the Codex for everything else.
    */
    public partial class StudyPanel : MonoBehaviour
    {
        static StudyPanel current;
        public static bool Visible => current != null;
        TMP_FontAsset font;
        ContentDatabase database;
        Action closed; //Lets the screen underneath refresh its counts once the card goes away
        AudioSource voice;
        int slot;
        ScrollRect scroll;
        bool choosingAnswer;
        Action back;
        void Back()
        {
            if (back != null) back();
            else Close();
        }
        List<WordData> cards;
        InkKit kit;
        RectTransform card;
        bool entered, settle;
        string doneCaption = "Done"; //"Back to battle" when a battle opened it
        static SaveData Save => SaveSystem.Data;

        public static StudyItem Record(string id)
        {
            var item = Save.study.Find(x => x.id == id);
            if (item == null)
            {
                item = new StudyItem { id = id };
                Save.study.Add(item);
            }
            return item;
        }

        static StudyPanel Create(Transform host, TMP_FontAsset font, ContentDatabase db, Action closed)
        {
            var root = new GameObject("Ryū • Study", typeof(RectTransform), typeof(Image), typeof(AudioSource), typeof(Button));
            var rect = (RectTransform)root.transform;
            rect.SetParent(host.GetComponentInParent<Canvas>().rootCanvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = InkColors.WithAlpha(InkColors.NightDeep, 0.9f);
            current = root.AddComponent<StudyPanel>();
            current.font = font;
            current.database = db;
            current.closed = closed;
            current.kit = InkKit.Get();
            current.voice = root.GetComponent<AudioSource>();
            //Tapping the dim around the card closes it, the card itself blocks the tap
            var outside = root.GetComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(current.Back);
            current.BuildCard();
            return current;
        }

        //Battle: the player tapped a marked word in the sentence
        public static void Glossary(Transform host, TMP_FontAsset font, List<WordData> words, int start = 0)
        {
            if (Visible || words.Count == 0) return;
            var panel = Create(host, font, null, null);
            panel.doneCaption = "Back to battle";
            panel.cards = words;
            panel.Definition(Mathf.Clamp(start, 0, words.Count - 1));
        }

        //Codex: a found Word Seal, a missed word or a bookmark
        public static void WordCards(Transform host, TMP_FontAsset font, ContentDatabase db, List<WordData> words, int start, Action closed)
        {
            if (Visible || words.Count == 0) return;
            var panel = Create(host, font, db, closed);
            panel.cards = words;
            panel.Definition(Mathf.Clamp(start, 0, words.Count - 1));
        }

        void Close()
        {
            if (current != this) return;
            SaveSystem.Save();
            current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            closed?.Invoke();
        }

        //One washi card in the middle, the same as the new kana card in battle. Every page is drawn inside it
        void BuildCard()
        {
            card = (RectTransform)new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).transform;
            var window = new GameObject("Paper viewport", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
            var area = (RectTransform)window.transform;
            area.SetParent(transform, false);
            area.anchorMin = new Vector2(0f, .065f);
            area.anchorMax = new Vector2(1f, .935f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            scroll = window.GetComponent<ScrollRect>();
            scroll.viewport = area;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 44;
            card.SetParent(area, false);
            scroll.content = card;
            card.anchorMin = new Vector2(0.06f, 0.5f);
            card.anchorMax = new Vector2(0.94f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = Vector2.zero;
            var paper = card.GetComponent<Image>();
            if (kit != null && kit.card != null)
            {
                paper.sprite = kit.card;
                paper.type = Image.Type.Sliced;
                paper.pixelsPerUnitMultiplier = 3.5f;
            }
            else paper.color = InkColors.Washi;
            var layout = card.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(64, 64, 60, 56);
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            card.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        //Pages are built in one go (title, then choices), so the motion waits until the whole page exists
        void LateUpdate()
        {
            if (!settle) return;
            settle = false;
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            FitPaper();
            PressSquash.AddTo(card);
            if (!entered)
            {
                entered = true;
                PanelStreak.In(scroll.viewport, Vector2.down);
                Motion.Stagger(card, 0.16f, 0.03f, 10);
            }
            else Motion.Stagger(card, 0f, 0.025f, 10);
        }

        Vector2 lastSize;
        void OnRectTransformDimensionsChange()
        {
            if (scroll && card && scroll.viewport.rect.size != lastSize) settle = true;
        }

        void FitPaper()
        {
            lastSize = scroll.viewport.rect.size;
            scroll.StopMovement();
            scroll.vertical = card.rect.height > lastSize.y;
            card.anchoredPosition = Vector2.up * Mathf.Max(0, (card.rect.height - lastSize.y) * .5f);
        }

        TMP_Text Line(string name, string content, TMP_FontAsset face, float size, Color color, float spacing = 0f)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(card, false);
            label.font = face != null ? face : font;
            label.fontSize = size;
            label.color = color;
            label.characterSpacing = spacing;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = content;
            return label;
        }

        //Single kana get the big Discovery-card size, sentences come down so they still fit on two lines
        static float MainSize(string main)
        {
            int length = string.IsNullOrEmpty(main) ? 0 : main.Length;
            return length <= 2 ? 150f : length <= 4 ? 118f : length <= 10 ? 80f : length <= 22 ? 62f : 50f;
        }

        void Page(string title, string main, string hint)
        {
            foreach (Transform child in card)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            voice.Stop();
            slot = 0;
            choosingAnswer = false;
            back = null;
            Line("Kicker", title, kit ? kit.bold : null, 30f, InkColors.Vermilion, 8f);
            Line("Main", main, kit ? kit.study : null, MainSize(main), InkColors.Ink);
            if (!string.IsNullOrEmpty(hint)) Line("Guide", hint, kit ? kit.body : null, 36f, InkColors.InkSoft);
            var gap = new GameObject("Brush divider", typeof(RectTransform), typeof(LayoutElement));
            if (kit && kit.underline)
            {
                var mark = gap.AddComponent<Image>();
                mark.sprite = kit.underline;
                mark.preserveAspect = true;
                mark.color = InkColors.WithAlpha(InkColors.VermilionDeep, .56f);
                mark.raycastTarget = false;
            }
            gap.transform.SetParent(card, false);
            gap.GetComponent<LayoutElement>().preferredHeight = 18f;
            settle = true;
        }

        void Answers()
        {
            choosingAnswer = true;
            back = Stop;
        }

        // Only navigation gets a primary action. Every possible answer uses the same lacquer tile.
        void Choice(string caption, Action action)
        {
            bool primary = slot++ == 0 && !choosingAnswer;
            var row = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(card, false);
            row.GetComponent<LayoutElement>().preferredHeight = primary ? 104f : 92f;
            var bg = row.GetComponent<Image>();
            Sprite sprite = kit == null ? null : primary ? kit.button : kit.tile;
            if (sprite != null)
            {
                bg.sprite = sprite;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 0.7777778f;
                bg.color = primary ? Color.white : InkColors.Lacquer;
            }
            else bg.color = primary ? InkColors.Vermilion : InkColors.Lacquer;
            var button = row.GetComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() =>
            {
                if (!row.activeInHierarchy || !button.interactable) return;
                button.interactable = false;
                action();
            });
            var label = Line("Caption", caption, kit ? kit.bold : null, primary ? 44f : 38f, primary ? InkColors.OnVermilion : InkColors.Moon);
            label.transform.SetParent(row.transform, false);
            var area = (RectTransform)label.transform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(28f, 0f);
            area.offsetMax = new Vector2(-28f, 0f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 24f;
            label.fontSizeMax = label.fontSize;
            settle = true;
        }

        void Speak(string key)
        {
            voice.Stop();
            if (string.IsNullOrEmpty(key)) return;
            voice.clip = Resources.Load<AudioClip>("Pronunciation/" + key);
            voice.volume = GameSettings.EffectsVolume;
            if (voice.clip) voice.Play();
        }

        //One word: reading, meaning, example, and the things you can do with it
        void Definition(int i)
        {
            var w = cards[i];
            var progress = Record(w.id);
            progress.lookups++;
            bool kana = w.id.StartsWith("kana-");
            string reading = Save.hideRomaji || progress.level >= 3 ? w.reading : w.reading + "   ·   " + w.romaji;
            string meaning = "<size=125%><color=" + InkColors.ToTag(InkColors.Ink) + ">" + w.meaning + "</color></size>";
            bool example = database != null && !string.IsNullOrEmpty(w.example);
            Page((kana ? "KANA" : "WORD") + "   ·   " + (i + 1) + " of " + cards.Count,
                RubyMarkup.StripReadings(w.word), (kana ? w.romaji : reading + "\n" + meaning) +
                (example ? "\n" + w.example + "   " + w.exampleEnglish : ""));
            if (returnDeck != null)
            {
                back = () => Deck(returnDeck);
                Choice("Back to deck", back);
            }
            else Choice(doneCaption, Close);
            if (Resources.Load<AudioClip>("Pronunciation/" + w.audioKey))
                Choice("♪  Listen", () => Speak(w.audioKey));
            if (cards.Count > 1) Choice("Next word", () => Definition((i + 1) % cards.Count));
            Choice(progress.saved ? "Remove bookmark" : "Bookmark", () => { progress.saved = !progress.saved; Definition(i); });
            if (!kana) Choice(Save.hideRomaji ? "Show romaji" : "Hide romaji", () => { Save.hideRomaji = !Save.hideRomaji; Definition(i); });
        }
    }
}
