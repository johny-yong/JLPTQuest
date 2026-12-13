using System;
using System.Collections.Generic;
using System.Linq;

namespace JLPTQuest
{
    //Anything that can hand the battle its next offense question. LearningDeck for the main realms, KanaCourseDeck for Realm 0
    public interface IQuestionSource
    {
        QuestionData Draw(Random random, out string source, out string mistakeId);
        bool AlsoParries { get; } //Draws the enemy's attack questions too when the stage has none of its own
    }

    //What the discovery card shows the first time something turns up
    public class Discovery
    {
        public string glyph; //Markup allowed, {学生|がくせい}
        public string sound; //Romaji, or the reading for words
        public string meaning; //Words only
        public string tip;
        public string line; //Ryū's line
        public string audioKey;
        public bool word;
        public bool grammar;
    }

    /*
        Realm 0's question order.
        First every new kana on the floor gets discovered and asked once with just two tiles, with a quick check
        after every second one. Then the floor's words come in, each one spelled with kana you've just met.
        After that it's a mix: mostly this floor, some review from the floors below, the weakest items more often.
        Romaji help fades per item: you see it until you've got it right a few times, then it's gone.
        Mastery lives in SaveData.study so it carries across floors and launches.
    */
    public sealed class KanaCourseDeck : IQuestionSource
    {
        public bool AlsoParries => true; //Enemy attacks in Realm 0 are kana questions too
        public const int HelpUntilLevel = 3; //Romaji shows until an item has been answered right this many times
        private enum Kind { Read, Hear, Duel, Word, WordBack, Sentence }

        private struct Card
        {
            public string kana;
            public CourseWord word;
            public Kind kind;
            public bool teach;
        }

        private readonly CourseFloor floor;
        private readonly SaveData save;
        private readonly Queue<Card> intro = new Queue<Card>();
        private readonly List<string> floorKana;
        private readonly List<CourseWord> floorWords;
        private readonly List<string> knownKana; //Earlier floors, review pool
        private readonly List<CourseWord> knownWords;
        private readonly List<Card> trial = new List<Card>();
        private int trialIndex;
        private int wave;
        private string lastSubject;

        public KanaCourseDeck(CourseFloor floor, SaveData save, Random random = null)
        {
            this.floor = floor;
            this.save = save;
            random = random ?? new Random();

            if (floor.trial)
            {
                //Two quick reads per row floor for the basics, one for the later ones. No teaching, no help, four tiles
                foreach (CourseFloor kanaFloor in KanaCourse.KanaFloors)
                {
                    var pick = kanaFloor.kana.OrderBy(_ => random.Next()).Take(kanaFloor.floor <= 8 ? 2 : 1);
                    foreach (string kana in pick) trial.Add(new Card { kana = kana, kind = Kind.Read });
                }
                floorKana = KanaCourse.KanaUpTo(12);
                floorWords = new List<CourseWord>();
                knownKana = new List<string>();
                knownWords = new List<CourseWord>();
                return;
            }

            bool everything = floor.boss || floor.sentence;
            floorKana = everything ? KanaCourse.KanaUpTo(12) : floor.kana.ToList();
            floorWords = everything ? KanaCourse.WordsUpTo(13) : floor.words.ToList();
            knownKana = KanaCourse.KanaUpTo(floor.floor - 1).Where(k => !floorKana.Contains(k)).ToList();
            knownWords = KanaCourse.WordsUpTo(floor.floor - 1).Where(w => !floorWords.Contains(w)).ToList();
            if (everything) return;

            for (int i = 0; i < floor.kana.Length; i++)
            {
                intro.Enqueue(new Card { kana = floor.kana[i], kind = Kind.Read, teach = true });
                if (i % 2 == 1) intro.Enqueue(new Card { kana = floor.kana[i - 1], kind = i < 3 ? Kind.Read : Kind.Hear });
            }
            foreach (CourseWord word in floor.words) intro.Enqueue(new Card { word = word, kind = Kind.Word, teach = true });
        }

        public int TrialLength => trial.Count;
        public bool IsTrial => floor.trial;

        //The keeper wave asks with more tiles
        public void SetWave(int index)
        {
            wave = index;
        }

        public QuestionData Draw(Random random, out string source, out string mistakeId)
        {
            source = "floor";
            mistakeId = null;
            Card card;
            if (floor.trial) card = trial[trialIndex++ % trial.Count];
            else if (floor.sentence && intro.Count == 0 && SentenceTurn(random)) return Sentence(random);
            else if (intro.Count > 0) card = intro.Dequeue();
            else
            {
                card = Mix(random);
                if (knownKana.Contains(card.kana) || knownWords.Contains(card.word)) source = "review";
            }
            QuestionData question = Build(card, random);
            lastSubject = question.subject;
            return question;
        }

        //About one in two turns on the sentence floor is a sentence, the rest keep the kana and words warm
        private bool SentenceTurn(Random random) => random.NextDouble() < 0.55;

        private Card Mix(Random random)
        {
            bool review = (knownKana.Count > 0 || knownWords.Count > 0) && random.NextDouble() < 0.3;
            List<string> kanaPool = review ? knownKana : floorKana;
            List<CourseWord> wordPool = review ? knownWords : floorWords;
            //Words only once every kana in them has been met
            wordPool = wordPool.Where(w => Met(w.Id) || Spelled(w)).ToList();
            if (kanaPool.Count == 0 && wordPool.Count == 0)
            {
                kanaPool = floorKana.Count > 0 ? floorKana : knownKana.Count > 0 ? knownKana : KanaCourse.KanaUpTo(1);
                wordPool = floorWords.Where(w => Met(w.Id) || Spelled(w)).ToList();
            }

            bool pickWord = wordPool.Count > 0 && (kanaPool.Count == 0 || random.NextDouble() < 0.35);
            if (pickWord)
            {
                CourseWord word = Weakest(wordPool, w => w.Id, random);
                int level = Level(word.Id);
                return new Card { word = word, kind = level >= 2 && random.NextDouble() < 0.5 ? Kind.WordBack : Kind.Word, teach = !Met(word.Id) };
            }

            string kana = Weakest(kanaPool, KanaCourse.StudyId, random);
            int kanaLevel = Level(KanaCourse.StudyId(kana));
            Kind kind = Kind.Read;
            if (kanaLevel >= 2)
            {
                double roll = random.NextDouble();
                kind = roll < 0.4 ? Kind.Read : roll < 0.75 ? Kind.Hear : Kind.Duel;
            }
            return new Card { kana = kana, kind = kind, teach = !Met(KanaCourse.StudyId(kana)) };
        }

        //Lower levels come up more, and never the same thing twice in a row if there's a choice
        private T Weakest<T>(List<T> pool, Func<T, string> id, Random random)
        {
            var candidates = pool.Count > 1 ? pool.Where(item => id(item) != lastSubject).ToList() : pool;
            double total = 0;
            var weights = new List<double>();
            foreach (T item in candidates)
            {
                double weight = 1.0 / (1 + Level(id(item)));
                weights.Add(weight);
                total += weight;
            }
            double roll = random.NextDouble() * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }

        private bool Spelled(CourseWord word)
        {
            foreach (string kana in Split(word.kana))
                if (KanaCourse.FloorOf(kana) > 0 && !Met(KanaCourse.StudyId(kana))) return false;
            return true;
        }

        //Splits a kana word into chart squares, combos like しゃ stay together
        public static List<string> Split(string kana)
        {
            var parts = new List<string>();
            for (int i = 0; i < kana.Length; i++)
            {
                if (i + 1 < kana.Length && "ゃゅょ".IndexOf(kana[i + 1]) >= 0)
                {
                    parts.Add(kana.Substring(i, 2));
                    i++;
                }
                else parts.Add(kana.Substring(i, 1));
            }
            return parts;
        }

        private int Choices(Card card)
        {
            if (floor.trial) return 4;
            if (card.teach) return 2;
            if (intro.Count > 0) return 2; //Still meeting this floor's kana
            int level = card.word != null ? Level(card.word.Id) : Level(KanaCourse.StudyId(card.kana));
            int choices = wave == 0 ? 3 : 4;
            return level < 1 ? Math.Min(choices, 3) : choices;
        }

        private QuestionData Build(Card card, Random random)
        {
            var q = new QuestionData { format = QuestionFormat.Strike, wordClass = WordClass.Kana, lesson = 0 };
            q.choiceCount = Choices(card);
            q.teaches = card.teach;
            bool help = !floor.trial;

            if (card.word != null)
            {
                CourseWord w = card.word;
                q.subject = w.Id;
                q.id = floor.Id + "/" + card.kind + "/" + w.kana;
                bool showRomaji = help && Level(w.Id) < HelpUntilLevel;
                var others = Others(w, random);
                if (card.kind == Kind.WordBack)
                {
                    q.prompt = w.meaning;
                    q.instruction = "Which word matches?";
                    Slot(q, w.written, others.Select(o => o.written));
                }
                else
                {
                    q.prompt = w.written;
                    q.instruction = showRomaji ? w.romaji + "   ·   What does it mean?" : "What does it mean?";
                    Slot(q, w.meaning, others.Select(o => o.meaning));
                }
                q.rule = RubyMarkup.StripReadings(w.written) + " (" + w.romaji + ") means “" + w.meaning + "”.";
                q.english = w.meaning;
                q.audioKey = AudioFor(w);
                return q;
            }

            string kana = card.kana;
            string sound = KanaCourse.Romaji(kana);
            q.subject = KanaCourse.StudyId(kana);
            q.id = floor.Id + "/" + card.kind + "/" + kana;
            q.audioKey = KanaCourse.StudyId(kana);
            q.rule = kana + " says " + sound + ". " + KanaCourse.Tip(kana);
            q.english = sound;
            bool soundHelp = help && Level(q.subject) < 2;
            switch (card.kind)
            {
                case Kind.Hear:
                    q.prompt = Big("♪");
                    q.instruction = soundHelp ? "Tap the kana you heard   ·   " + sound : "Tap the kana you heard";
                    q.playOnShow = true;
                    Slot(q, kana, SoundDecoys(kana, random));
                    break;
                case Kind.Duel:
                    q.prompt = Big(sound);
                    q.instruction = "Which kana sounds like " + sound + "?";
                    Slot(q, kana, ShapeDecoys(kana, random));
                    break;
                default:
                    q.prompt = Big(kana);
                    q.instruction = floor.trial ? "Which sound?" : "What sound does this make?";
                    Slot(q, sound, SoundDecoys(kana, random).Select(KanaCourse.Romaji));
                    break;
            }
            return q;
        }

        //One kana or one sound on its own reads better big
        private static string Big(string text) => "<size=160%>" + text + "</size>";

        private static void Slot(QuestionData q, string answer, IEnumerable<string> wrong)
        {
            var slot = new AnswerSlot();
            slot.accepted.Add(answer);
            foreach (string option in wrong)
                if (option != answer && !slot.wrong.Contains(option)) slot.wrong.Add(option);
            q.slots.Add(slot);
        }

        //Decoys from this floor first, then the floors below, then anywhere on the chart. Never one that sounds the same
        private List<string> SoundDecoys(string kana, Random random)
        {
            string sound = KanaCourse.Romaji(kana);
            IEnumerable<string> pools = Shuffled(floorKana, random).Concat(Shuffled(knownKana, random)).Concat(Shuffled(KanaCourse.KanaUpTo(12), random));
            var decoys = new List<string>();
            foreach (string other in pools)
            {
                if (other == kana || decoys.Contains(other) || KanaCourse.Romaji(other) == sound) continue;
                if (decoys.Exists(d => KanaCourse.Romaji(d) == KanaCourse.Romaji(other))) continue;
                decoys.Add(other);
                if (decoys.Count >= 5) break;
            }
            return decoys;
        }

        //The look-alike duel: shapes you'd mix up first, sounds second
        private List<string> ShapeDecoys(string kana, Random random)
        {
            var known = new HashSet<string>(floorKana.Concat(knownKana));
            var decoys = Shuffled(KanaCourse.LookAlikesOf(kana).Where(known.Contains).ToList(), random);
            foreach (string other in SoundDecoys(kana, random))
                if (!decoys.Contains(other)) decoys.Add(other);
            return decoys;
        }

        private List<CourseWord> Others(CourseWord word, Random random)
        {
            var pool = floorWords.Concat(knownWords).Concat(KanaCourse.WordsUpTo(13)).Where(w => w != word && w.meaning != word.meaning).Distinct();
            return Shuffled(pool.ToList(), random).Take(5).ToList();
        }

        private static List<T> Shuffled<T>(List<T> list, Random random)
        {
            var copy = new List<T>(list);
            ListShuffle.Shuffle(copy, random);
            return copy;
        }

        //Words with their own recording use it, the rest have none yet
        private static string AudioFor(CourseWord word)
        {
            switch (word.kana)
            {
                case "わたし": return "W00-01";
                case "がくせい": return "W01-01";
                case "せんせい": return "W01-02";
                default: return null;
            }
        }

        private static readonly (string prompt, string answer, string[] wrong, string rule, string english, string cue)[] Sentences =
        {
            ("わたし ＿ {学生|がくせい} です。", "は", new[] { "です", "の", "か" }, "は (wa) marks わたし as the topic.", "I am a student.", "Mark the topic"),
            ("わたし は {先生|せんせい} ＿。", "です", new[] { "は", "の", "を" }, "です makes this sentence polite.", "I am a teacher.", "Finish politely"),
            ("わたし は ＿ です。", "{学生|がくせい}", new[] { "{先生|せんせい}", "{日本|にほん}", "{名前|なまえ}" }, "{学生|がくせい} (gakusei) means “student”.", "I am a student.", "I am a student."),
            ("わたし は ＿ です。", "{先生|せんせい}", new[] { "{学生|がくせい}", "ねこ", "いぬ" }, "{先生|せんせい} (sensei) means “teacher”.", "I am a teacher.", "I am a teacher."),
            ("＿ は {先生|せんせい} です。", "わたし", new[] { "ねこ", "さくら", "やま" }, "わたし (watashi) means “I”.", "I am a teacher.", "I am a teacher."),
            ("あれ ＿ ねこ です か？", "は", new[] { "です", "を", "の" }, "は marks what the question is about.", "Is that a cat?", "Mark the topic"),
        };

        private int sentenceIndex;
        private QuestionData Sentence(Random random)
        {
            var s = Sentences[sentenceIndex++ % Sentences.Length];
            var q = new QuestionData { format = QuestionFormat.Strike, wordClass = WordClass.Particle, prompt = s.prompt, instruction = s.cue, rule = s.rule, english = s.english };
            q.id = floor.Id + "/Sentence/" + (sentenceIndex - 1);
            q.subject = s.answer == "は" ? "grammar-wa" : s.answer == "です" ? "grammar-desu" : "sentence";
            q.teaches = (q.subject == "grammar-wa" || q.subject == "grammar-desu") && !Met(q.subject);
            q.choiceCount = q.teaches ? 2 : wave == 0 ? 3 : 4;
            q.audioKey = sentenceIndex == 1 ? "first" : sentenceIndex == 2 ? "second" : null;
            Slot(q, s.answer, s.wrong);
            lastSubject = q.subject;
            return q;
        }

        private static string WordLine(string kana)
        {
            switch (kana)
            {
                case "あい": return "Two sounds. One big feeling.";
                case "いえ": return "Mine has a roof just like the tower’s.";
                case "あお": return "The sky’s that color after the rain.";
                case "かお": return "I keep getting ink on mine.";
                case "いけ": return "I spotted a frog by the water.";
                case "こえ": return "I know that voice!";
                case "あき": return "My favorite season. Look at those leaves!";
                case "すし": return "Now I’m hungry.";
                case "いす": return "Save me a seat?";
                case "あさ": return "I’m up with the sparrows.";
                case "かさ": return "Room for two under there?";
                case "くち": return "Try saying it with a big grin.";
                case "つくえ": return "Mine’s covered in ink.";
                case "そと": return "Let’s get some air.";
                case "たこ": return "Eight arms. Imagine the brushwork!";
                case "いぬ": return "I hear barking!";
                case "ねこ": return "That purr gave you away.";
                case "なつ": return "Too hot for a dragon.";
                case "おかね": return "I think I dropped a coin.";
                case "はな": return "I’ll sketch one for you.";
                case "ひと": return "Just one person? Where’s everyone else?";
                case "ふね": return "Think we can row across?";
                case "ほし": return "Make a wish!";
                case "みみ": return "Hear the same sound twice?";
                case "あめ": return "There goes my dry sleeve.";
                case "くも": return "That one looks like a dragon.";
                case "むし": return "Hey, get off my brush!";
                case "やま": return "See the peak through the mist?";
                case "ゆき": return "Catch a flake on your tongue.";
                case "ほん": return "What are you reading?";
                case "わたし": return "That’s how I talk about myself.";
                case "はる": return "Here come the blossoms.";
                case "さくら": return "My favorite shade of pink.";
                case "よる": return "Time to light the lanterns.";
                case "くるま": return "Faster than climbing all those stairs!";
                case "かぎ": return "Now we just need the lock.";
                case "かぜ": return "Hold on to your scroll!";
                case "でんわ": return "Who’s calling?";
                case "ごはん": return "Did someone say dinner?";
                case "ぶた": return "That little snout’s hard to draw.";
                case "えんぴつ": return "I’ll stick with my brush.";
                case "さんぽ": return "Let’s take the long way.";
                case "かばん": return "Is there room for my ink?";
                case "おちゃ": return "I’ll pour you a cup.";
                case "しゃしん": return "Should I smile?";
                case "きって": return "This one goes on a letter.";
                case "がっこう": return "Hear that little pause in the middle?";
                case "がくせい": return "That’s you today.";
                case "せんせい": return "I guess that makes me the teacher.";
                case "にほん": return "Spot the 日? It means sun.";
                case "なまえ": return "Mine’s Ryū. What’s yours?";
                default: return "Try reading it aloud.";
            }
        }

        private static string SoundLine(string kana)
        {
            switch (kana)
            {
                case "あ": return "Let’s get that sound back!";
                case "い": return "See the two strokes?";
                case "う": return "Look for the little stroke on top.";
                case "え": return "Follow that long tail.";
                case "お": return "That’s our last vowel!";
                case "ん": return "Hum this one with me.";
                case "を": return "You’ll see this one between words.";
            }
            if (kana == "きゃ") return "Two characters, one sound. Try it with me.";
            return "";
        }

        //What the card says the first time something shows up
        public static Discovery DiscoveryFor(QuestionData q)
        {
            if (q == null || string.IsNullOrEmpty(q.subject)) return null;
            if (q.subject == "grammar-wa")
                return new Discovery { grammar = true, glyph = "は", sound = "wa", tip = "Here, は sounds like wa. It marks the topic.", line = "Talking about yourself? Start with わたしは.", audioKey = "W00-02" };
            if (q.subject == "grammar-desu")
                return new Discovery { grammar = true, glyph = "です", sound = "desu", tip = "Use です to end this sentence politely.", line = "Try it with 学生. 学生です means “I’m a student.”", audioKey = "W00-03" };
            if (q.subject.StartsWith("word-"))
            {
                CourseWord w = KanaCourse.Course.SelectMany(f => f.words).FirstOrDefault(x => x.Id == q.subject);
                if (w == null) return null;
                bool kanji = w.written.Contains("{");
                return new Discovery { word = true, glyph = w.written, sound = w.kana + "   ·   " + w.romaji, meaning = w.meaning, audioKey = AudioFor(w),
                    tip = kanji ? "The small kana above the kanji show how to read them." : "Read it one sound at a time.",
                    line = WordLine(w.kana) };
            }
            if (q.subject.StartsWith("kana-"))
            {
                string kana = q.subject.Substring(5);
                return new Discovery { glyph = kana, sound = KanaCourse.Romaji(kana), tip = KanaCourse.Tip(kana), audioKey = q.subject,
                    line = SoundLine(kana) };
            }
            return null;
        }

        //A right answer moves an item up one, a miss knocks it down two. Met sticks once the card's been seen
        public void Record(QuestionData question, bool correct)
        {
            if (question == null || string.IsNullOrEmpty(question.subject) || question.subject == "sentence") return;
            StudyItem item = KanaCourse.Study(save, question.subject);
            item.met = true;
            item.level = correct ? Math.Min(5, item.level + 1) : Math.Max(0, item.level - 2);
        }

        private bool Met(string id) => save.study.Exists(s => s.id == id && s.met);
        private int Level(string id) => save.study.Find(s => s.id == id)?.level ?? 0;
    }
}
