using System;
using System.Collections.Generic;
using System.Linq;

namespace JLPTQuest
{
    //A word Realm 0 teaches. Written can carry {漢字|かな} markup, kana is what it's spelled with
    public class CourseWord
    {
        public readonly string written, kana, romaji, meaning;

        public CourseWord(string written, string kana, string romaji, string meaning)
        {
            this.written = written;
            this.kana = kana;
            this.romaji = romaji;
            this.meaning = meaning;
        }

        public string Id => "word-" + kana;
    }

    //One floor of Realm 0: the new kana it teaches, the words they unlock, and who guards it
    public class CourseFloor
    {
        public int floor;
        public string title;
        public string[] kana = new string[0]; //New kana, in the order they get discovered
        public CourseWord[] words = new CourseWord[0];
        public bool sentence; //The は and です floor
        public bool boss;
        public bool trial; //The placement check, not on the tower

        public string Id => trial ? KanaCourse.TrialId : "R0-F" + floor;
    }

    /*
        Realm 0, the Awakening: hiragana from zero to the first full sentence, one chart row at a time.
        Every floor also hands out real words spelled only with kana you've met, so meaning shows up from floor 1
        instead of after a wall of bare characters. The same battle runs it, the content just comes from here.
        Plain C#: the battle asks for a StagePlan, the deck asks for questions, both tested in EditMode.
    */
    public static class KanaCourse
    {
        public const string TrialId = "R0-TRIAL";
        public const int Realm = 0;

        private static CourseWord W(string written, string kana, string romaji, string meaning) => new CourseWord(written, kana, romaji, meaning);

        public static readonly CourseFloor[] Course =
        {
            new CourseFloor { floor = 1, title = "Stolen sounds", kana = new[] { "あ", "い", "う", "え", "お" },
                words = new[] { W("あい", "あい", "ai", "love"), W("いえ", "いえ", "ie", "house"), W("あお", "あお", "ao", "blue") } },
            new CourseFloor { floor = 2, title = "Echo gate", kana = new[] { "か", "き", "く", "け", "こ" },
                words = new[] { W("かお", "かお", "kao", "face"), W("いけ", "いけ", "ike", "pond"), W("こえ", "こえ", "koe", "voice"), W("あき", "あき", "aki", "autumn") } },
            new CourseFloor { floor = 3, title = "Hissing reeds", kana = new[] { "さ", "し", "す", "せ", "そ" },
                words = new[] { W("すし", "すし", "sushi", "sushi"), W("いす", "いす", "isu", "chair"), W("あさ", "あさ", "asa", "morning"), W("かさ", "かさ", "kasa", "umbrella") } },
            new CourseFloor { floor = 4, title = "Tide stones", kana = new[] { "た", "ち", "つ", "て", "と" },
                words = new[] { W("くち", "くち", "kuchi", "mouth"), W("つくえ", "つくえ", "tsukue", "desk"), W("そと", "そと", "soto", "outside"), W("たこ", "たこ", "tako", "octopus") } },
            new CourseFloor { floor = 5, title = "Night market", kana = new[] { "な", "に", "ぬ", "ね", "の" },
                words = new[] { W("いぬ", "いぬ", "inu", "dog"), W("ねこ", "ねこ", "neko", "cat"), W("なつ", "なつ", "natsu", "summer"), W("おかね", "おかね", "okane", "money") } },
            new CourseFloor { floor = 6, title = "Breath of wind", kana = new[] { "は", "ひ", "ふ", "へ", "ほ" },
                words = new[] { W("はな", "はな", "hana", "flower"), W("ひと", "ひと", "hito", "person"), W("ふね", "ふね", "fune", "boat"), W("ほし", "ほし", "hoshi", "star") } },
            new CourseFloor { floor = 7, title = "Moon hollow", kana = new[] { "ま", "み", "む", "め", "も" },
                words = new[] { W("みみ", "みみ", "mimi", "ear"), W("あめ", "あめ", "ame", "rain"), W("くも", "くも", "kumo", "cloud"), W("むし", "むし", "mushi", "bug") } },
            new CourseFloor { floor = 8, title = "Mountain path", kana = new[] { "や", "ゆ", "よ", "わ", "を", "ん" },
                words = new[] { W("やま", "やま", "yama", "mountain"), W("ゆき", "ゆき", "yuki", "snow"), W("ほん", "ほん", "hon", "book"), W("わたし", "わたし", "watashi", "I, me") } },
            new CourseFloor { floor = 9, title = "River song", kana = new[] { "ら", "り", "る", "れ", "ろ" },
                words = new[] { W("はる", "はる", "haru", "spring"), W("さくら", "さくら", "sakura", "cherry blossom"), W("よる", "よる", "yoru", "night"), W("くるま", "くるま", "kuruma", "car") } },
            new CourseFloor { floor = 10, title = "Muddied ink", kana = new[] { "が", "ぎ", "ぐ", "げ", "ご", "ざ", "じ", "ず", "ぜ", "ぞ", "だ", "で", "ど" },
                words = new[] { W("かぎ", "かぎ", "kagi", "key"), W("かぜ", "かぜ", "kaze", "wind"), W("でんわ", "でんわ", "denwa", "telephone"), W("ごはん", "ごはん", "gohan", "rice, a meal") } },
            new CourseFloor { floor = 11, title = "Bubbling ink", kana = new[] { "ば", "び", "ぶ", "べ", "ぼ", "ぱ", "ぴ", "ぷ", "ぺ", "ぽ" },
                words = new[] { W("ぶた", "ぶた", "buta", "pig"), W("えんぴつ", "えんぴつ", "enpitsu", "pencil"), W("さんぽ", "さんぽ", "sanpo", "a walk"), W("かばん", "かばん", "kaban", "bag") } },
            new CourseFloor { floor = 12, title = "Small sounds", kana = new[] { "きゃ", "きゅ", "きょ", "しゃ", "しゅ", "しょ", "ちゃ", "ちゅ", "ちょ" },
                words = new[] { W("おちゃ", "おちゃ", "ocha", "green tea"), W("しゃしん", "しゃしん", "shashin", "photo"), W("きって", "きって", "kitte", "stamp"), W("がっこう", "がっこう", "gakkou", "school") } },
            new CourseFloor { floor = 13, title = "Lost names",
                words = new[] { W("{学生|がくせい}", "がくせい", "gakusei", "student"), W("{先生|せんせい}", "せんせい", "sensei", "teacher"),
                    W("{日本|にほん}", "にほん", "nihon", "Japan"), W("{名前|なまえ}", "なまえ", "namae", "name") } },
            new CourseFloor { floor = 14, title = "Broken sentence", sentence = true },
            new CourseFloor { floor = 15, title = "Rakugaki", boss = true },
        };

        //Twelve kana floors' worth of quick reads, so someone who already reads kana can skip what they know
        public static readonly CourseFloor Trial = new CourseFloor { floor = 0, title = "Kana check", trial = true };

        public static IEnumerable<CourseFloor> KanaFloors => Course.Where(f => f.kana.Length > 0);

        //The tower's floors, floor 1 first. The trial isn't one of them
        public static List<StageData> Floors()
        {
            var floors = new List<StageData>();
            foreach (CourseFloor floor in Course) floors.Add(Stage(floor));
            return floors;
        }

        /*
            The fight for one floor. The stray guards the new kana, so its HP is sized to outlast their introductions,
            then the keeper asks with more tiles and brings the words. Damage is light, Realm 0 is for learning.
            The kana check is one practice post that never attacks and never falls, the deck decides when it's over.
        */
        public static StagePlan BuildPlan(CourseFloor floor)
        {
            var plan = new StagePlan { stage = Stage(floor) };
            if (floor.trial)
            {
                plan.waves.Add(Enemy("r0-post", "Practice post", "れんしゅう", EnemyKind.Grunt, "sumi-dama", 999, 0, 999, "かな", "の", "ー"));
            }
            else
            {
                string[] kana = floor.kana.Length > 0 ? floor.kana : new[] { "あ", "い", "う" };
                int teaching = floor.kana.Length + floor.kana.Length / 2;
                string eyes = kana[0] + kana[0];
                plan.waves.Add(Enemy("r0-stray-" + floor.floor, "Nora-kana", "のらかな", EnemyKind.Grunt, "nora-kana",
                    Math.Max(4, teaching), 6, 4, eyes, kana[kana.Length / 2], kana[kana.Length - 1]));
                string keeper = Keepers[(floor.floor - 1) % Keepers.Length];
                plan.waves.Add(Enemy("r0-keeper-" + floor.floor, KeeperNames[(floor.floor - 1) % Keepers.Length], KeeperKana[(floor.floor - 1) % Keepers.Length],
                    EnemyKind.Elite, keeper, Math.Max(5, floor.words.Length + 3), 8, 3, eyes, "ー", kana[0]));
                if (floor.boss)
                    plan.waves.Add(Enemy("r0-rakugaki", "Rakugaki", "らくがき", EnemyKind.Boss, "kazoe-oni", 12, 10, 3, "落落", "書", "き"));
            }

            //The deck writes the real questions as it goes, these only keep the plan valid and stand in for parries
            var sample = new KanaCourseDeck(floor, new SaveData(), new Random(floor.floor));
            var random = new Random(floor.floor);
            for (int i = 0; i < 3; i++) plan.questions.Add(sample.Draw(random, out _, out _));
            return plan;
        }

        private static readonly string[] Keepers = { "sumi-dama", "kuchi-he", "dare-kamen" };
        private static readonly string[] KeeperNames = { "Sumi-dama", "Kuchi-he", "Dare-kamen" };
        private static readonly string[] KeeperKana = { "すみだま", "くちへ", "だれかめん" };

        private static EnemyData Enemy(string id, string name, string jp, EnemyKind kind, string sprite, int hits, int attack, int cd, string eyes, string nose, string mouth)
        {
            return new EnemyData { id = id, displayName = name, nameJp = jp, kind = kind, spriteKey = sprite, hits = hits, attack = attack,
                attackCd = cd, skill = EnemySkill.None, faceEyes = eyes, faceNose = nose, faceMouth = mouth };
        }

        public static StageData Stage(CourseFloor floor)
        {
            return new StageData { id = floor.Id, realm = Realm, floor = floor.floor, title = floor.title };
        }

        public static CourseFloor Find(string id)
        {
            if (id == TrialId) return Trial;
            return Course.FirstOrDefault(f => f.Id == id);
        }

        public static bool IsCourse(string id) => Find(id) != null;
        public static bool IsBoss(StageData stage) => stage != null && Find(stage.id)?.boss == true;

        public static string NextId(string id)
        {
            CourseFloor floor = Find(id);
            if (floor == null || floor.trial) return null;
            CourseFloor next = Course.FirstOrDefault(f => f.floor == floor.floor + 1);
            return next?.Id;
        }

        //Every kana this floor and the ones below it teach
        public static List<string> KanaUpTo(int floor)
        {
            return Course.Where(f => f.floor <= floor).SelectMany(f => f.kana).ToList();
        }

        public static List<CourseWord> WordsUpTo(int floor)
        {
            return Course.Where(f => f.floor <= floor).SelectMany(f => f.words).ToList();
        }

        public static int FloorOf(string kana)
        {
            CourseFloor floor = Course.FirstOrDefault(f => f.kana.Contains(kana));
            return floor?.floor ?? 0;
        }

        //Romaji for anything on the chart, combos included
        private static Dictionary<string, string> romaji;
        public static string Romaji(string kana)
        {
            if (romaji == null)
            {
                romaji = new Dictionary<string, string>();
                foreach (KanaSection section in KanaChart.Sections.Take(3))
                    foreach (KanaEntry entry in section.entries)
                        if (!entry.IsBlank && !romaji.ContainsKey(entry.kana)) romaji[entry.kana] = entry.romaji;
                romaji["を"] = "o"; //Said o, the chart's wo only helps when typing
            }
            return romaji.TryGetValue(kana, out string value) ? value : kana;
        }

        public static string StudyId(string kana) => "kana-" + kana;

        //The save's record for one kana or word, made on first use
        public static StudyItem Study(SaveData save, string id)
        {
            StudyItem item = save.study.Find(x => x.id == id);
            if (item == null)
            {
                item = new StudyItem { id = id };
                save.study.Add(item);
            }
            return item;
        }

        /*
            Where the kana check drops you: the first floor with a kana you missed.
            All right means the hiragana floors are done and you start on the words.
        */
        public static int PlacementFloor(IEnumerable<KeyValuePair<string, bool>> answers)
        {
            int first = 13;
            foreach (var answer in answers)
            {
                if (answer.Value) continue;
                int floor = FloorOf(answer.Key);
                if (floor > 0 && floor < first) first = floor;
            }
            return first;
        }

        //Everything below the placement floor counts as cleared (no stars) and its kana as met, so the deck reviews instead of teaching
        public static void ApplyPlacement(SaveData save, Progress progress, int startFloor)
        {
            foreach (CourseFloor floor in Course)
            {
                if (floor.floor >= startFloor) break;
                if (!progress.IsCleared(floor.Id)) progress.RecordClear(floor.Id, new bool[3], null);
                foreach (string kana in floor.kana)
                {
                    StudyItem item = Study(save, StudyId(kana));
                    item.met = true;
                    item.level = Math.Max(item.level, 2);
                }
                foreach (CourseWord word in floor.words) Study(save, word.Id).met = true;
            }
        }

        //Kana that get mixed up with each other, the look-alike duel picks its decoy from here
        private static readonly string[][] LookAlikes =
        {
            new[] { "あ", "お", "め", "ぬ" }, new[] { "い", "り", "こ" }, new[] { "う", "つ", "ら" }, new[] { "き", "さ", "ち" },
            new[] { "く", "へ", "し" }, new[] { "け", "は", "ほ", "に" }, new[] { "そ", "ろ", "る" }, new[] { "た", "な", "に" },
            new[] { "ね", "れ", "わ", "ぬ" }, new[] { "ま", "も", "よ" }, new[] { "す", "む", "お" }, new[] { "て", "と", "そ" },
            new[] { "ゆ", "や", "か" }, new[] { "を", "ち", "と" }, new[] { "ん", "そ", "ろ" }, new[] { "ひ", "い", "し" }, new[] { "ふ", "み", "う" },
        };

        public static List<string> LookAlikesOf(string kana)
        {
            var found = new List<string>();
            foreach (string[] group in LookAlikes)
                if (group.Contains(kana))
                    foreach (string other in group)
                        if (other != kana && !found.Contains(other)) found.Add(other);
            return found;
        }

        //What Ryū says on the discovery card. Plain words, no phonetics jargon
        public static string Tip(string kana)
        {
            switch (kana)
            {
                case "あ": return "Like the “a” in “father”.";
                case "い": return "A short “ee”, as in “see”.";
                case "う": return "Say “oo” with relaxed lips.";
                case "え": return "Like the “e” in “get”.";
                case "お": return "Start to say “oh”. Keep it short.";
                case "し": return "Like the start of “sheep”.";
                case "ち": return "Like the start of “cheese”.";
                case "つ": return "Say the “ts” in “cats”, then add a short “u”.";
                case "ふ": return "A soft breath between f and h.";
                case "は": return "Usually ha. Say wa when は marks the topic.";
                case "へ": return "Usually he. Say e when へ marks direction.";
                case "を": return "Say o when を marks the object.";
                case "ん": return "Hum an “n” for one beat.";
                case "ら": case "り": case "る": case "れ": case "ろ": return "A light tap, halfway between r and l.";
                case "じ": return "Like the start of “jeep”.";
                case "ず": return "Start with a buzzing “z”.";
            }
            if (kana.Length == 2) return "Read " + kana[0] + " and small " + kana[1] + " in one beat.";
            if (Voiced(kana)) return "The two dots ゛ make the sound buzz.";
            if (HalfVoiced(kana)) return "The little circle ゜ turns h into p.";
            var floor = Course.FirstOrDefault(f => f.kana.Contains(kana));
            var example = floor?.words.FirstOrDefault(w => w.kana.Contains(kana));
            if (example != null) return "Find " + kana + " in " + example.kana + " (“" + example.meaning + "”).";
            string sound = Romaji(kana);
            return sound.Length > 1 ? "Blend " + sound[0] + " and " + sound.Substring(1) + " in one beat." : "Try saying it aloud.";
        }

        private static bool Voiced(string kana) => "がぎぐげござじずぜぞだぢづでどばびぶべぼ".Contains(kana);
        private static bool HalfVoiced(string kana) => "ぱぴぷぺぽ".Contains(kana);
    }
}
