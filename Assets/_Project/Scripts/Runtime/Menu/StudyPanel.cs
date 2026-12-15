using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    public partial class StudyPanel : MonoBehaviour
    {
        static StudyPanel current;
        public static bool Visible => current != null;
        TMP_FontAsset font;
        ContentDatabase database;
        Action finish, climb;
        AudioSource voice;
        int slot;
        List<WordData> cards;
        bool placement, practice;
        int score;
        InkKit kit;
        RectTransform card;
        bool entered, settle;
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

        static StudyPanel Create(Transform host, TMP_FontAsset font)
        {
            var root = new GameObject("Ryū • Study", typeof(RectTransform), typeof(Image), typeof(AudioSource));
            var rect = (RectTransform)root.transform;
            rect.SetParent(host.GetComponentInParent<Canvas>().rootCanvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            root.GetComponent<Image>().color = InkColors.WithAlpha(InkColors.NightDeep, 0.9f);
            current = root.AddComponent<StudyPanel>();
            current.font = font;
            current.kit = InkKit.Get();
            current.voice = root.GetComponent<AudioSource>();
            current.BuildCard();
            return current;
        }

        //One washi card in the middle, the same as the new kana card in battle. Every page is drawn inside it
        void BuildCard()
        {
            card = (RectTransform)new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).transform;
            card.SetParent(transform, false);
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
            PressSquash.AddTo(card);
            if (!entered)
            {
                entered = true;
                PanelStreak.In(card, Vector2.down);
                Motion.Stagger(card, 0.16f, 0.03f, 10);
            }
            else Motion.Stagger(card, 0f, 0.025f, 10);
        }

        public static void Open(Transform host, TMP_FontAsset font, ContentDatabase db, Action then, Action tower)
        {
            if (Visible) return;
            var panel = Create(host, font);
            panel.database = db;
            panel.finish = then;
            panel.climb = tower;
            panel.Menu();
        }

        public static void Glossary(Transform host, TMP_FontAsset font, List<WordData> words, int start = 0)
        {
            if (Visible || words.Count == 0) return;
            var panel = Create(host, font);
            panel.cards = words;
            //Tapping the dim around the card goes back to the battle
            var outside = panel.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(panel.Close);
            panel.Definition(Mathf.Clamp(start, 0, words.Count - 1));
        }

        void Close()
        {
            SaveSystem.Save();
            current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Enter(bool guided)
        {
            Save.beginnerTower = false;
            Save.guided = guided;
            Close();
            finish();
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
            Line("Kicker", title, kit ? kit.bold : null, 30f, InkColors.Vermilion, 8f);
            Line("Main", main, kit ? kit.study : null, MainSize(main), InkColors.Ink);
            if (!string.IsNullOrEmpty(hint)) Line("Guide", hint, kit ? kit.body : null, 36f, InkColors.InkSoft);
            var gap = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            gap.transform.SetParent(card, false);
            gap.GetComponent<LayoutElement>().preferredHeight = 8f;
            settle = true;
        }

        //The first choice on a page is the vermilion one, the rest are lacquer tiles, the same pair as Seal it / Listen again
        void Choice(string caption, Action action)
        {
            bool primary = slot++ == 0;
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
            button.onClick.AddListener(() => action());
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

        void Menu()
        {
            Page("REALM 0   /   THE AWAKENING", "Where shall we start?", "Learn hiragana with Ryū and face Rakugaki on Floor 15.");
            Choice("I’m new to Japanese", () =>
            {
                Save.beginnerTower = true;
                Save.guided = true;
                Close();
                climb();
            });
            Choice("Study cards", () => StartCourse(false));
            Choice("Check my kana", () => StartCourse(true));
            Choice("Practice and bookmarks", Library);
            Choice("Start Floor 1 with guidance", () => Enter(true));
            Choice("I’m ready for normal battles", () => Enter(false));
        }

        static List<WordData> Kana(bool katakana)
        {
            var list = new List<WordData>();
            foreach (var section in KanaChart.Sections.Take(3))
            foreach (var entry in section.entries)
            {
                if (entry.IsBlank) continue;
                string glyph = katakana ? entry.Katakana : entry.kana;
                list.Add(new WordData { id = "kana-" + glyph, word = glyph, reading = glyph,
                    romaji = entry.romaji, meaning = entry.romaji, audioKey = "kana-" + entry.kana });
            }
            return list;
        }

        void StartCourse(bool check)
        {
            practice = false;
            placement = check;
            score = 0;
            cards = Kana(false).Take(5).ToList();
            if (check)
            {
                cards.AddRange(Kana(true).Take(5));
                Quiz(0);
                return;
            }
            cards.AddRange(database.words.Where(w => w.dojoOrder > 0).OrderBy(w => w.dojoOrder));
            if (Save.dojoStep >= cards.Count) { Sentence(); return; }
            Page("RYŪ'S FIRST LESSON", "あ   ア   雨", "あ and ア both sound like “a”. The kanji 雨 means “rain”.");
            Choice("Learn five vowel sounds", () => Teach(Save.dojoStep));
            Choice("Back", Menu);
        }

        void Teach(int i)
        {
            if (i >= cards.Count) { Sentence(); return; }
            var w = cards[i];
            Page("THE AWAKENING   /   " + (i + 1) + " of " + cards.Count,
                RubyMarkup.StripReadings(w.word), w.id.StartsWith("kana-") ? "This sound is “" + w.romaji + "”." :
                w.reading + "   ·   " + w.romaji + "\n" + w.meaning);
            Speak(w.audioKey);
            Choice("Try it", () => Quiz(i));
            Choice("Listen again", () => Speak(w.audioKey));
            Choice("Back to lessons", Menu);
        }

        void Quiz(int i)
        {
            var w = cards[i];
            bool kana = w.id.StartsWith("kana-");
            var pool = cards.Where(x => x.id.StartsWith("kana-") == kana && x.meaning != w.meaning).ToList();
            if (practice && pool.Count == 0)
                pool = (kana ? Kana(false) : database.words).Where(x => x.meaning != w.meaning).ToList();
            if (pool.Count == 0) { Menu(); return; }
            var other = pool[UnityEngine.Random.Range(0, pool.Count)];
            Page(placement ? "KANA CHECK" : "RECOVER THE SEAL", RubyMarkup.StripReadings(w.word),
                kana ? "Which sound does this make?" : "What does this mean?");
            var pair = new[] { w, other };
            if (UnityEngine.Random.value < .5f) Array.Reverse(pair);
            foreach (var answer in pair) Choice(answer.meaning, () => Resolve(i, answer == w));
            Choice("Back to lessons", Menu);
        }

        void Resolve(int i, bool right)
        {
            var word = cards[i];
            var item = Record(word.id);
            if (database && database.words.Exists(w => w.id == word.id)) item.Review(right, DateTime.UtcNow);
            else item.level = right ? Mathf.Min(5, item.level + 1) : 0;
            if (right) score++;
            if (!placement && !practice && right) Save.dojoStep = i + 1;
            SaveSystem.Save();
            if (placement)
            {
                if (i + 1 < cards.Count) { Quiz(i + 1); return; }
                Page("VOWEL CHECK", score + " / " + cards.Count, score >= 8 ? "Try the first sentence with Ryū." : "Try the five vowels with Ryū.");
                Choice(score >= 8 ? "First sentence" : "Start learning", () => { if (score >= 8) Sentence(); else StartCourse(false); });
                Choice("Back", Menu);
                return;
            }
            Page(right ? "SEAL RECOVERED" : "TRY AGAIN", RubyMarkup.StripReadings(word.word), word.romaji + "   ·   " + word.meaning);
            Speak(word.audioKey);
            if (practice)
            {
                Choice(right ? "Next challenge" : "Try again", () => Quiz(right ? (i + 1) % cards.Count : i));
                Choice("View card", () => Definition(i));
                Choice("Back", Library);
                return;
            }
            Choice(right ? "Continue" : "Try again", () => { if (right) Teach(i + 1); else Quiz(i); });
            Choice("Back to lessons", Menu);
        }

        void Sentence()
        {
            Page("YOUR FIRST SENTENCE", "わたし は 学生 です。", "watashi wa gakusei desu\nI am a student. Here は sounds like wa and marks the topic.");
            Speak("first");
            Choice("Change one word", () => SentenceTrial(false));
            Choice("Listen again", () => Speak("first"));
            Choice("Replay the lessons", () => { Save.dojoStep = 0; StartCourse(false); });
            Choice("Back", Menu);
        }

        void SentenceTrial(bool retry)
        {
            Page("RYŪ'S CHALLENGE", "わたし は ＿ です。", retry ? "学生 means student. Find the teacher." : "Tell Ryū “I am a teacher.”");
            Choice("学生   gakusei", () => SentenceTrial(true));
            Choice("先生   sensei", () =>
            {
                Page("FIRST SENTENCE COMPLETE", "わたし は 先生 です。", "watashi wa sensei desu\nI am a teacher. Try your first battle without a timer.");
                Speak("second");
                Choice("Enter Floor 1", () => Enter(true));
                Choice("Back to lessons", Menu);
            });
            Choice("Back", Menu);
        }

        void Library()
        {
            Page("PRACTICE", "Pick a collection", "Practice here without losing your place.");
            Choice("Hiragana", () => { cards = Kana(false); Definition(0); });
            Choice("Katakana", () => { cards = Kana(true); Definition(0); });
            Choice("Vocabulary", () => WordBank(0));
            Choice("Bookmarks", () =>
            {
                cards = Kana(false).Concat(Kana(true)).Concat(database.words)
                    .Where(w => Save.study.Exists(x => x.id == w.id && x.saved)).ToList();
                if (cards.Count > 0) Definition(0);
                else
                {
                    Page("BOOKMARKS", "No bookmarks yet", "Bookmark a word or sound to save it here.");
                    Choice("Back", Library);
                }
            });
            Choice("Back to lessons", Menu);
        }

        void WordBank(int offset)
        {
            cards = database.words.Where(w => w.lesson <= 1 || database.stages.Any(stage =>
                stage.lessons.Contains(w.lesson) && SaveSystem.Progress.IsUnlocked(stage, database.stages))).ToList();
            if (cards.Count > 0) Definition(offset);
        }

        void Definition(int i)
        {
            var w = cards[i];
            var progress = Record(w.id);
            progress.lookups++;
            bool kana = w.id.StartsWith("kana-");
            string reading = Save.hideRomaji || progress.level >= 3 ? w.reading : w.reading + "   ·   " + w.romaji;
            string meaning = "<size=125%><color=" + InkColors.ToTag(InkColors.Ink) + ">" + w.meaning + "</color></size>";
            Page((kana ? "KANA" : "WORD") + "   ·   " + (i + 1) + " of " + cards.Count,
                RubyMarkup.StripReadings(w.word), (kana ? w.romaji : reading + "\n" + meaning) +
                (database == null || string.IsNullOrEmpty(w.example) ? "" : "\n" + w.example + "   " + w.exampleEnglish));
            if (database == null) Choice("Back to battle", Close);
            if (Resources.Load<AudioClip>("Pronunciation/" + w.audioKey))
                Choice("♪  Listen", () => Speak(w.audioKey));
            if (cards.Count > 1)
            {
                Choice(database == null ? "Next word" : "Next", () => Definition((i + 1) % cards.Count));
                if (database == null) Choice("Previous", () => Definition((i + cards.Count - 1) % cards.Count));
            }
            Choice(progress.saved ? "Remove bookmark" : "Bookmark", () => { progress.saved = !progress.saved; Definition(i); });
            if (!kana) Choice(Save.hideRomaji ? "Show romaji" : "Hide romaji", () => { Save.hideRomaji = !Save.hideRomaji; Definition(i); });
            if (database != null)
            {
                Choice("Test me", () => { placement = false; practice = true; Quiz(i); });
                Choice("Back to collections", Library);
            }
        }
    }
}
