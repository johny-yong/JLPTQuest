using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace JLPTQuest.EditorTools
{
    //Everything read out of the CSVs that passed the checks, before it becomes assets
    public class ContentBundle
    {
        public readonly List<QuestionData> questions = new List<QuestionData>();
        public readonly List<EnemyData> enemies = new List<EnemyData>();
        public readonly List<StageData> stages = new List<StageData>();
        public readonly List<GrammarData> grammar = new List<GrammarData>();
        public readonly List<WordData> words = new List<WordData>();
    }

    /*
        Raw CSVs in, generated assets out.
        Build collects row errors. Publishing requires a clean validation pass.
        A missing tab or a missing column stops the whole import so a broken sync can never wipe content.
    */
    public static class ContentImporter
    {
        public static ImportReport ImportFromRaw(ContentSyncSettings settings)
        {
            var report = new ImportReport();
            string questions = ReadRaw(settings, ContentKind.Questions, report);
            string enemies = ReadRaw(settings, ContentKind.Enemies, report);
            string stages = ReadRaw(settings, ContentKind.Stages, report);
            string grammar = ReadRaw(settings, ContentKind.Grammar, report);
            string words = ReadRaw(settings, ContentKind.Words, report);
            if (report.aborted) return report;

            ContentBundle bundle = Build(questions, enemies, stages, grammar, words, report);
            if (report.ErrorCount > 0) report.aborted = true;
            if (!report.aborted) WriteAssets(bundle, settings, report);
            return report;
        }

        public static ContentBundle Build(string questionsCsv, string enemiesCsv, string stagesCsv, ImportReport report)
        {
            return Build(questionsCsv, enemiesCsv, stagesCsv, null, null, report);
        }

        //The pure part, no assets touched, so tests can feed it plain strings. Null grammar or words means that tab is left out
        public static ContentBundle Build(string questionsCsv, string enemiesCsv, string stagesCsv, string grammarCsv, string wordsCsv, ImportReport report)
        {
            var bundle = new ContentBundle();
            CsvTable questionTable = LoadTable(QuestionRowParser.Tab, questionsCsv, QuestionRowParser.requiredColumns, report);
            CsvTable enemyTable = LoadTable(EnemyRowParser.Tab, enemiesCsv, EnemyRowParser.requiredColumns, report);
            CsvTable stageTable = LoadTable(StageRowParser.Tab, stagesCsv, StageRowParser.requiredColumns, report);
            CsvTable grammarTable = grammarCsv == null ? null : LoadTable(GrammarRowParser.Tab, grammarCsv, GrammarRowParser.requiredColumns, report);
            CsvTable wordTable = wordsCsv == null ? null : LoadTable(WordRowParser.Tab, wordsCsv, WordRowParser.requiredColumns, report);
            if (report.aborted) return bundle;

            ReadRows(questionTable, QuestionRowParser.Tab, report, row => QuestionRowParser.Parse(row, report), bundle.questions);
            ReadRows(enemyTable, EnemyRowParser.Tab, report, row => EnemyRowParser.Parse(row, report), bundle.enemies);
            ReadRows(stageTable, StageRowParser.Tab, report, row => StageRowParser.Parse(row, report), bundle.stages);
            if (grammarTable != null) ReadRows(grammarTable, GrammarRowParser.Tab, report, row => GrammarRowParser.Parse(row, report), bundle.grammar);
            if (wordTable != null) ReadRows(wordTable, WordRowParser.Tab, report, row => WordRowParser.Parse(row, report), bundle.words);
            ExpandTemplates(bundle, report);
            var wordIds = new HashSet<string>(bundle.words.Select(w => w.id));
            foreach (var question in bundle.questions)
                foreach (string id in question.wordIds)
                    if (!wordIds.Contains(id)) report.Error("Questions", question.sheetRow, "wordIds", "Unknown word " + id);
            CheckStages(bundle, report);
            if (grammarTable != null) CheckGrammar(bundle, report);
            foreach (var point in bundle.grammar)
            {
                if (!string.IsNullOrEmpty(point.prerequisite) &&
                    (point.prerequisite == point.id || !bundle.grammar.Exists(g => g.id == point.prerequisite)))
                    report.Error("Grammar", point.sheetRow, "prerequisite", "Select another ready grammar ID.");
                if (!grammarTable.HasColumn("schemaVersion")) continue;
                int count = bundle.questions.Where(q => q.grammar == point.id &&
                    q.format == QuestionFormat.Strike && !q.tags.Contains("boss-only"))
                    .Select(q => q.prompt).Distinct().Count();
                if (count < 5) report.Warn("Grammar", point.sheetRow, "id", $"Distinct review sentences: {count}. Aim for at least five.");
            }

            report.questionsImported = bundle.questions.Count;
            report.enemiesImported = bundle.enemies.Count;
            report.stagesImported = bundle.stages.Count;
            report.grammarImported = bundle.grammar.Count;
            report.wordsImported = bundle.words.Count;
            return bundle;
        }

        // @job in the Japanese prompt and English gloss refers to the same Words row.
        private static void ExpandTemplates(ContentBundle bundle, ImportReport report)
        {
            var tokens = new System.Text.RegularExpressions.Regex(@"@[a-z][a-z0-9_]*");
            var ids = new HashSet<string>(bundle.questions.Select(q => q.id));
            foreach (var template in bundle.questions.ToArray())
            {
                var slots = tokens.Matches(template.prompt).Cast<System.Text.RegularExpressions.Match>()
                    .Select(m => m.Value).Distinct().ToArray();
                if (slots.Length == 0) continue;
                bundle.questions.Remove(template);
                var variants = new List<QuestionData> { template };
                foreach (string token in slots)
                {
                    var words = bundle.words.Where(w => w.lesson <= template.lesson && w.category == token.Substring(1))
                        .OrderBy(w => w.id, StringComparer.Ordinal).ToList();
                    if (words.Count < 2 || variants.Count * (long)words.Count > 256)
                    {
                        report.Error("Questions", template.sheetRow, "prompt", token + " needs at least two eligible words and at most 256 combinations per row");
                        variants.Clear();
                        break;
                    }
                    var next = new List<QuestionData>();
                    foreach (var variant in variants)
                    foreach (var word in words)
                    {
                        var copy = JsonUtility.FromJson<QuestionData>(JsonUtility.ToJson(variant));
                        copy.id += "-" + word.id;
                        copy.prompt = tokens.Replace(copy.prompt, m => m.Value == token ? word.word : m.Value);
                        copy.english = tokens.Replace(copy.english, m => m.Value == token ? word.meaning : m.Value);
                        if (!copy.wordIds.Contains(word.id)) copy.wordIds.Add(word.id);
                        next.Add(copy);
                    }
                    variants = next;
                }
                foreach (var variant in variants)
                {
                    if (!ids.Add(variant.id) || tokens.IsMatch(variant.english))
                        report.Error("Questions", template.sheetRow, "prompt", "Duplicate generated ID or unmatched English slot: " + variant.id);
                    else bundle.questions.Add(variant);
                }
            }
        }

        public static void WriteAssets(ContentBundle bundle, ContentSyncSettings settings, ImportReport report)
        {
            string questionFolder = settings.generatedFolder + "/Questions";
            EditorFolders.Ensure(questionFolder);

            var sets = new List<QuestionSet>();
            var keptPaths = new HashSet<string>();
            foreach (IGrouping<int, QuestionData> lesson in bundle.questions.GroupBy(q => q.lesson).OrderBy(g => g.Key))
            {
                string path = questionFolder + "/Lesson" + lesson.Key.ToString("00") + ".asset";
                QuestionSet set = LoadOrCreate<QuestionSet>(path);
                set.lesson = lesson.Key;
                set.questions = lesson.OrderBy(q => q.id, StringComparer.Ordinal).ToList();
                EditorUtility.SetDirty(set);
                sets.Add(set);
                keptPaths.Add(path);
            }

            //A lesson with no ready questions left loses its asset, it only ever holds importer output
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(QuestionSet), new[] { questionFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!keptPaths.Contains(path)) AssetDatabase.DeleteAsset(path);
            }

            ContentDatabase database = LoadOrCreate<ContentDatabase>(settings.DatabasePath);
            database.lessons = sets;
            database.enemies = bundle.enemies;
            database.stages = bundle.stages;
            database.grammar = bundle.grammar;
            database.words = bundle.words;
            database.lastImport = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            database.RebuildLookups();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();

            report.lessonsImported = sets.Count;
        }

        private static void ReadRows<T>(CsvTable table, string tab, ImportReport report, Func<CsvRow, T> parse, List<T> output) where T : class
        {
            var seenIds = new Dictionary<string, int>();
            foreach (CsvRow row in table.rows)
            {
                if (row.IsEmpty) continue;

                string id = row.Get("id");
                if (id.Length == 0)
                {
                    report.Error(tab, row.sheetRow, "id", "empty, every row needs one");
                    continue;
                }
                if (!RowHelpers.IsValidId(id))
                {
                    report.Error(tab, row.sheetRow, "id", "'" + id + "' can only use letters, numbers, - and _");
                    continue;
                }

                //Drafts and retired rows still own their id, so nobody reuses it by accident
                if (seenIds.TryGetValue(id, out int firstRow))
                {
                    report.Error(tab, row.sheetRow, "id", "'" + id + "' is already used on row " + firstRow);
                    continue;
                }
                seenIds[id] = row.sheetRow;

                RowStatus status = RowHelpers.ReadStatus(row, tab, report);
                string schema = row.Get("schemaVersion");
                if (schema != "" && schema != "1" && schema != "2")
                {
                    report.Error(tab, row.sheetRow, "schemaVersion", "Unsupported format. Use version 1 or 2.");
                    report.aborted = true;
                    continue;
                }
                if (status == RowStatus.Draft)
                {
                    report.draftsSkipped++;
                    continue;
                }
                if (status == RowStatus.Retired)
                {
                    report.retiredSkipped++;
                    continue;
                }

                T item = parse(row);
                if (item != null) output.Add(item);
            }
        }

        //Stages point at enemies and lessons, so they get checked once everything else is in
        private static void CheckStages(ContentBundle bundle, ImportReport report)
        {
            var enemyIds = new HashSet<string>(bundle.enemies.Select(e => e.id));
            var lessons = new HashSet<int>(bundle.questions.Select(q => q.lesson));
            var kept = new List<StageData>();

            foreach (StageData stage in bundle.stages)
            {
                bool ok = true;
                foreach (string enemy in stage.waves)
                {
                    if (enemyIds.Contains(enemy)) continue;
                    report.Error(StageRowParser.Tab, stage.sheetRow, "waves", "'" + enemy + "' isn't a ready enemy id on the Enemies tab");
                    ok = false;
                }

                foreach (int lesson in stage.lessons)
                    if (!lessons.Contains(lesson))
                        report.Warn(StageRowParser.Tab, stage.sheetRow, "lessons", "lesson " + lesson + " has no ready questions yet");

                if (ok) kept.Add(stage);
            }

            bundle.stages.Clear();
            bundle.stages.AddRange(kept);
        }

        //A question tagged with a grammar id that doesn't exist still plays, it just won't show up on the scroll
        private static void CheckGrammar(ContentBundle bundle, ImportReport report)
        {
            var ids = new HashSet<string>(bundle.grammar.Select(point => point.id));
            foreach (QuestionData question in bundle.questions)
            {
                if (string.IsNullOrEmpty(question.grammar) || ids.Contains(question.grammar)) continue;
                report.Warn(QuestionRowParser.Tab, question.sheetRow, "grammar", "'" + question.grammar + "' isn't a ready id on the Grammar tab");
                question.grammar = string.Empty;
            }
        }

        private static CsvTable LoadTable(string tab, string csv, string[] required, ImportReport report)
        {
            if (csv == null)
            {
                report.Abort(tab, "no CSV was given");
                return null;
            }

            var table = new CsvTable(tab, csv);
            if (table.headers.Count == 0)
            {
                report.Abort(tab, "the CSV is empty");
                return table;
            }

            foreach (string column in table.MissingColumns(required))
                report.Abort(tab, "the header row is missing the '" + column + "' column");
            if (table.rows.Any(row => row.Get("schemaVersion") == "2"))
            {
                string[] extra = tab == "Questions" ? new[] { "focusChoice", "feedback" } :
                    tab == "Grammar" ? new[] { "example", "exampleEnglish", "comparison", "commonMistake", "register", "prerequisite" } :
                    Array.Empty<string>();
                foreach (string column in table.MissingColumns(extra))
                    report.Abort(tab, "Version 2 needs the '" + column + "' column. Its cells can be blank.");
            }
            return table;
        }

        private static string ReadRaw(ContentSyncSettings settings, ContentKind kind, ImportReport report)
        {
            SheetTab tab = settings.TabFor(kind);
            if (tab == null)
            {
                report.Abort(kind.ToString(), "no tab is set up for it in ContentSyncSettings");
                return null;
            }

            string path = settings.RawPath(tab);
            if (!File.Exists(path))
            {
                report.Abort(tab.name, "no CSV at " + path + ", run Sync From Google Sheet first");
                return null;
            }
            return File.ReadAllText(path, Encoding.UTF8);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
