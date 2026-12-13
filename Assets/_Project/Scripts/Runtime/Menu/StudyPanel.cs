using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    public class StudyPanel : MonoBehaviour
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
            root.GetComponent<Image>().color = new Color32(19, 30, 51, 253);
            current = root.AddComponent<StudyPanel>();
            current.font = font;
            current.voice = root.GetComponent<AudioSource>();
            return current;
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

        public static void Glossary(Transform host, TMP_FontAsset font, List<WordData> words)
        {
            if (Visible || words.Count == 0) return;
            var panel = Create(host, font);
            panel.cards = words;
            panel.Definition(0);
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

        RectTransform Box(string title, float bottom, float top)
        {
            var rect = (RectTransform)new GameObject(title, typeof(RectTransform)).transform;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(.09f, bottom);
            rect.anchorMax = new Vector2(.91f, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        TMP_Text TextAt(RectTransform rect, string content, float size)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.color = new Color32(251, 241, 216, 255);
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = 22;
            label.fontSizeMax = size;
            label.text = content;
            return label;
        }

        void Page(string title, string main, string hint)
        {
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            voice.Stop();
            slot = 0;
            TextAt(Box("Lesson", .85f, .93f), title, 42).color = new Color32(245, 194, 117, 255);
            TextAt(Box("Prompt", .68f, .84f), main, 88);
            TextAt(Box("Guide", .55f, .68f), hint, 40);
        }

        void Choice(string caption, Action action)
        {
            float top = .535f - slot++ * .079f;
            var rect = Box(caption, top - .066f, top);
            var bg = rect.gameObject.AddComponent<Image>();
            bg.color = slot == 1 ? new Color32(167, 58, 43, 255) : new Color32(43, 67, 89, 255);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => action());
            var label = Box("Caption", .08f, .92f);
            label.SetParent(rect, false);
            label.offsetMin = label.offsetMax = Vector2.zero;
            TextAt(label, caption, 40);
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
            Page("REALM 0   /   THE AWAKENING", "Where shall we start?", "Climb five floors with Ryū. Recover stolen sounds and defeat the Keeper of Words.");
            Choice("Complete beginner  ·  Climb Realm 0", () =>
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
            Page("RYŪ'S FIRST LESSON", "あ   ア   雨", "Hiragana and katakana write sounds. あ and ア both say “a”. Kanji carry meaning. 雨 means rain.");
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
            item.level = right ? Mathf.Min(5, item.level + 1) : 0;
            if (right) score++;
            if (!placement && !practice && right) Save.dojoStep = i + 1;
            SaveSystem.Save();
            if (placement)
            {
                if (i + 1 < cards.Count) { Quiz(i + 1); return; }
                Page("VOWEL CHECK", score + " / " + cards.Count, score >= 8 ? "Try the first sentence with Ryū." : "Practise the five vowels with Ryū.");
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
            Page("PRACTICE", "Pick a collection", "Listen, bookmark or test yourself. Your lesson progress stays where you left it.");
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
                    Page("BOOKMARKS", "No bookmarks yet", "Tap Bookmark on a word or sound to keep it here.");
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
            Page((kana ? "KANA" : "WORDS") + "   /   " + (i + 1) + " of " + cards.Count,
                RubyMarkup.StripReadings(w.word), (kana ? w.romaji : reading + "\n" + w.meaning) +
                (database == null || string.IsNullOrEmpty(w.example) ? "" : "\n" + w.example + "   " + w.exampleEnglish));
            if (Resources.Load<AudioClip>("Pronunciation/" + w.audioKey))
                Choice("Listen", () => Speak(w.audioKey));
            if (cards.Count > 1)
            {
                Choice("Next", () => Definition((i + 1) % cards.Count));
                if (database == null) Choice("Previous", () => Definition((i + cards.Count - 1) % cards.Count));
            }
            Choice(progress.saved ? "Remove bookmark" : "Bookmark", () => { progress.saved = !progress.saved; Definition(i); });
            if (!kana) Choice(Save.hideRomaji ? "Show romaji" : "Hide romaji", () => { Save.hideRomaji = !Save.hideRomaji; Definition(i); });
            if (database != null)
            {
                Choice("Test me", () => { placement = false; practice = true; Quiz(i); });
                Choice("Back to collections", Library);
            }
            else Choice("Resume battle", Close);
        }
    }
}
