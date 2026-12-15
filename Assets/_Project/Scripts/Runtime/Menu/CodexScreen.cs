using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        The study place. Word Seals: every seal in the realm, found ones open their word card. Grammar: every point by lesson
        with its mastery, tap for the grammar card (practise, examples, the floor scroll). Kana: the charts, always open.
        Mistakes: most-missed grammar, the mistake notebook and missed words. Custom: decks the player puts together.
        The row of buttons under the count belongs to whichever tab is showing (Practise words, New deck...).
        The daily review itself is one tap on Home, not in here.
    */
    public class CodexScreen : MenuPanel
    {
        private enum CodexTab { Seals, Grammar, Kana, Mistakes, Custom }

        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private Button sealsTab;
        [SerializeField] private Button grammarTab;
        [SerializeField] private Button kanaTab;
        [SerializeField] private Button mistakesTab;
        [SerializeField] private Button customTab;
        [SerializeField] private Button actionOne; //Under the count, the current tab decides what it does
        [SerializeField] private Button actionTwo;
        [SerializeField] private GameObject sealsView;
        [SerializeField] private GameObject grammarView; //Also the list for Mistakes and Custom
        [SerializeField] private KanaView kanaView;

        [SerializeField] private RectTransform grid;
        [SerializeField] private GameObject sealTemplate; //Kept switched off, needs a RubyText somewhere inside

        [SerializeField] private RectTransform grammarList;
        [SerializeField] private TMP_Text lessonTemplate; //Kept switched off
        [SerializeField] private GrammarRow rowTemplate; //Kept switched off

        private readonly List<GameObject> built = new List<GameObject>();
        private CodexTab tab;

        private ContentDatabase Database => Router.Database;
        private SaveData Save => SaveSystem.Data;
        private TMP_FontAsset Font => countLabel.font;

        public override void Init(MenuRouter router)
        {
            base.Init(router);
            sealTemplate.SetActive(false);
            lessonTemplate.gameObject.SetActive(false);
            rowTemplate.gameObject.SetActive(false);
            kanaView.Init(summary => countLabel.text = summary);
            sealsTab.onClick.AddListener(() => ShowTab(CodexTab.Seals));
            grammarTab.onClick.AddListener(() => ShowTab(CodexTab.Grammar));
            kanaTab.onClick.AddListener(() => ShowTab(CodexTab.Kana));
            if (mistakesTab) mistakesTab.onClick.AddListener(() => ShowTab(CodexTab.Mistakes));
            if (customTab) customTab.onClick.AddListener(() => ShowTab(CodexTab.Custom));
        }

        public override void Open()
        {
            base.Open();
            ShowTab(tab);
        }

        //Study cards call this when they close, so counts and mastery are fresh
        private void Refresh()
        {
            if (IsOpen) ShowTab(tab);
        }

        private void ShowTab(CodexTab next)
        {
            tab = next;
            Paint(sealsTab, tab == CodexTab.Seals);
            Paint(grammarTab, tab == CodexTab.Grammar);
            Paint(kanaTab, tab == CodexTab.Kana);
            if (mistakesTab) Paint(mistakesTab, tab == CodexTab.Mistakes);
            if (customTab) Paint(customTab, tab == CodexTab.Custom);
            sealsView.SetActive(tab == CodexTab.Seals);
            grammarView.SetActive(tab == CodexTab.Grammar || tab == CodexTab.Mistakes || tab == CodexTab.Custom);
            kanaView.gameObject.SetActive(tab == CodexTab.Kana);
            SetAction(actionOne, null, null);
            SetAction(actionTwo, null, null);

            foreach (GameObject item in built) Destroy(item);
            built.Clear();
            switch (tab)
            {
                case CodexTab.Grammar: BuildGrammar(); break;
                case CodexTab.Kana: kanaView.Show(); break;
                case CodexTab.Mistakes: BuildMistakes(); break;
                case CodexTab.Custom: BuildCustom(); break;
                default: BuildSeals(); break;
            }
            UpdateActionRow();
        }

        // A disabled button still leaves the row's LayoutElement in the Codex stack.
        // Use activeSelf so returning from Kana can reactivate the hidden row.
        private void UpdateActionRow()
        {
            if (!actionOne || !actionTwo) return;
            var row = actionOne.transform.parent;
            if (row && row != transform && row == actionTwo.transform.parent)
                row.gameObject.SetActive(actionOne.gameObject.activeSelf || actionTwo.gameObject.activeSelf);
        }

        //caption null hides the button. A button with no action shows as a dim note
        private void SetAction(Button button, string caption, Action onClick)
        {
            if (button == null) return;
            button.gameObject.SetActive(caption != null);
            if (caption == null) return;
            button.onClick.RemoveAllListeners();
            if (onClick != null) button.onClick.AddListener(() => onClick());
            button.interactable = onClick != null;
            button.GetComponent<Image>().color = onClick != null ? InkColors.Lacquer : InkColors.LacquerLow;
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = caption;
            label.color = onClick != null ? InkColors.Moon : InkColors.MoonFaint;
        }

        private TMP_Text Heading(string text)
        {
            TMP_Text heading = Instantiate(lessonTemplate, grammarList);
            heading.gameObject.SetActive(true);
            heading.text = text;
            built.Add(heading.gameObject);
            return heading;
        }

        private GrammarRow Row()
        {
            GrammarRow row = Instantiate(rowTemplate, grammarList);
            row.gameObject.SetActive(true);
            built.Add(row.gameObject);
            return row;
        }

        private WordData WordFor(string seal) => Database.words.Find(w => w.word == seal);

        private void BuildSeals()
        {
            Progress progress = Router.Progress;
            List<string> seals = Router.Seals();
            var found = seals.Where(progress.HasSeal).Select(WordFor).Where(w => w != null).ToList();
            foreach (string seal in seals)
            {
                bool have = progress.HasSeal(seal);
                GameObject tile = Instantiate(sealTemplate, grid);
                tile.SetActive(true);
                tile.GetComponent<Image>().color = have ? InkColors.Lacquer : InkColors.LacquerLow;
                RubyText word = tile.GetComponentInChildren<RubyText>();
                word.Markup = have ? seal : "？";
                word.GetComponent<TMP_Text>().color = have ? InkColors.Moon : InkColors.MoonDim;
                built.Add(tile);

                //Found seals open their word card: reading, meaning, listen, bookmark
                WordData data = have ? WordFor(seal) : null;
                if (data == null) continue;
                var button = tile.GetComponent<Button>();
                if (button == null) button = tile.AddComponent<Button>();
                button.targetGraphic = tile.GetComponent<Image>();
                button.onClick.AddListener(() => StudyPanel.WordCards(transform, Font, Database, found, found.IndexOf(data), Refresh));
            }
            countLabel.text = found.Count + " / " + seals.Count + " Word Seals found";

            if (found.Count > 0)
                SetAction(actionOne, "Practise words", () => StudyPanel.PractiseWords(transform, Font, Database, found, "WORD SEALS", Refresh));
            var bookmarks = StudyPlan.Bookmarked(Save, Database.words);
            SetAction(actionTwo, bookmarks.Count > 0 ? "Bookmarks  ·  " + bookmarks.Count : "No bookmarks yet",
                bookmarks.Count > 0 ? () => StudyPanel.WordCards(transform, Font, Database, bookmarks, 0, Refresh) : (Action)null);
        }

        private void BuildGrammar()
        {
            Progress progress = Router.Progress;
            var lessons = new List<int>();
            foreach (StageData floor in Router.Floors())
                foreach (int lesson in floor.lessons)
                    if (!lessons.Contains(lesson)) lessons.Add(lesson);
            lessons.Sort();

            int met = 0, mastered = 0;
            int total = 0;
            foreach (int lesson in lessons)
            {
                List<GrammarData> points = Database.GrammarFor(lesson);
                if (points.Count == 0) continue;
                Heading("LESSON " + lesson);

                foreach (GrammarData point in points)
                {
                    bool seen = progress.HasSeenGrammar(point.id);
                    if (seen) met++;
                    total++;
                    var record = progress.ReviewRecord(point.id);
                    if (record?.box == GrammarReviewRecord.MaxBox) mastered++;
                    string mastery = seen && record != null ? StudyPanel.MasteryName(record.box) : null;
                    Row().Show(point, seen, () => StudyPanel.GrammarCard(transform, Font, Database, point, () => Router.OpenScrollAt(point), Refresh), mastery);
                }
            }
            countLabel.text = "N5 course  ·  " + met + "/" + total + " seen  ·  " + mastered + " mastered";

            var weak = StudyPlan.WeakGrammar(Save).Select(w => w.grammar).Take(4).ToList();
            if (weak.Count > 0)
                SetAction(actionOne, "Practise weak points  ·  " + weak.Count, () => StudyPanel.PractiseGrammar(transform, Font, Database, weak, "WEAK POINTS", Refresh));
        }

        private void BuildMistakes()
        {
            var weak = StudyPlan.WeakGrammar(Save).Select(w => (point: Database.GetGrammar(w.grammar), w.misses)).Where(w => w.point != null).ToList();
            var notebook = Save.mistakes.Select(Database.GetQuestion).Where(q => q != null).ToList();
            var words = StudyPlan.MissedWords(Save, Database.words);
            int total = notebook.Count + words.Count;
            countLabel.text = total == 0 ? (weak.Count > 0 ? "Keep practising" : "Nothing to fix") : total + (total == 1 ? " mistake to fix" : " mistakes to fix");

            if (total + weak.Count == 0)
            {
                Row().Show("No mistakes yet", "Wrong answers from battles land here, ready to fix.", false, null);
                return;
            }
            if (total > 0) SetAction(actionOne, "Practise  ·  " + (Mathf.Min(10, notebook.Count) + Mathf.Min(5, words.Count)), () => StudyPanel.PractiseMistakes(transform, Font, Database, Refresh));

            if (weak.Count > 0)
            {
                Heading("GRAMMAR TO REVISIT");
                foreach (var (point, misses) in weak)
                    Row().Show(point.name, point.pattern, true, () => StudyPanel.GrammarCard(transform, Font, Database, point, () => Router.OpenScrollAt(point), Refresh), "missed " + misses + "×");
            }
            if (notebook.Count > 0)
            {
                Heading("MISTAKE NOTEBOOK");
                foreach (var q in notebook.Take(40))
                {
                    var last = Save.playLog.LastOrDefault(e => e.question == q.id && !e.correct);
                    string chose = string.IsNullOrEmpty(last?.selected) ? null : "You chose " + RubyMarkup.StripReadings(last.selected);
                    Row().Show(q.prompt, chose, true, () => StudyPanel.MistakeCard(transform, Font, Database, q, Refresh));
                }
            }
            if (words.Count > 0)
            {
                Heading("MISSED WORDS");
                for (int i = 0; i < words.Count; i++)
                {
                    int index = i;
                    Row().Show(words[i].word, words[i].meaning, true, () => StudyPanel.WordCards(transform, Font, Database, words, index, Refresh));
                }
            }
        }

        //The player's own decks. Today a deck is made from bookmarks; the save keeps plain card ids so other ways can come later
        private void BuildCustom()
        {
            var bookmarks = StudyPlan.Bookmarked(Save, Database.words);
            countLabel.text = Save.decks.Count == 0 ? "Your own decks" : Save.decks.Count + (Save.decks.Count == 1 ? " custom deck" : " custom decks");
            SetAction(actionOne, bookmarks.Count > 0 ? "＋  New deck from bookmarks" : "Bookmark words to make a deck",
                bookmarks.Count > 0 ? () =>
                {
                    var deck = StudyPlan.NewDeck(Save, bookmarks.Select(w => w.id), DateTime.UtcNow);
                    SaveSystem.Save();
                    Refresh();
                    StudyPanel.DeckCard(transform, Font, Database, deck, Refresh);
                } : (Action)null);

            if (Save.decks.Count == 0)
            {
                Row().Show("No custom decks yet", "Bookmark words on their cards, then make a deck from them here.", false, null);
                return;
            }
            foreach (var deck in Save.decks)
            {
                int count = deck.cards.Count(id => Database.words.Exists(w => w.id == id));
                Row().Show(deck.name, count + (count == 1 ? " card" : " cards"), true, () => StudyPanel.DeckCard(transform, Font, Database, deck, Refresh),
                    new DateTime(deck.createdUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMM"));
            }
        }

        //Also used by the Kana tab's script switch so the pills look the same
        internal static void Paint(Button tab, bool on)
        {
            tab.GetComponent<Image>().color = on ? InkColors.GoldChip : InkColors.LacquerLow;
            tab.GetComponentInChildren<TMP_Text>().color = on ? InkColors.GoldLight : InkColors.MoonSoft;
        }
    }
}
