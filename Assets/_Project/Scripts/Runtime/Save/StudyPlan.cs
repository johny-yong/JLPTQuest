using System;
using System.Collections.Generic;
using System.Linq;

namespace JLPTQuest
{
    /*
        What the daily review is made of, kept apart from the UI so it can be tested.
        Due grammar comes from the review boxes, due words from the study items the player has actually met.
        Mistakes ride along (a few at a time) so there's one review a day instead of a menu of them.
    */
    public static class StudyPlan
    {
        public const int MistakesPerReview = 3;
        public const float SecondsPerCard = 15f;

        public static List<GrammarReviewRecord> DueGrammar(SaveData save, long nowTicks)
        {
            return save.grammarReview.Where(r => r.dueUtcTicks <= nowTicks).OrderBy(r => r.dueUtcTicks).ToList();
        }

        //Only words the player has met, saved, looked up or levelled: never surprise them with a word from a later lesson
        public static bool Known(StudyItem item) => item.met || item.saved || item.lookups > 0 || item.level > 0;

        public static List<WordData> DueWords(SaveData save, IEnumerable<WordData> words, long nowTicks)
        {
            var due = new HashSet<string>(save.study.Where(i => Known(i) && i.dueUtcTicks <= nowTicks).Select(i => i.id));
            return words.Where(w => due.Contains(w.id)).ToList();
        }

        public static List<WordData> MissedWords(SaveData save, IEnumerable<WordData> words)
        {
            var missed = new HashSet<string>(save.study.Where(i => i.missed).Select(i => i.id));
            return words.Where(w => missed.Contains(w.id)).ToList();
        }

        public static List<WordData> Bookmarked(SaveData save, IEnumerable<WordData> words)
        {
            var saved = new HashSet<string>(save.study.Where(i => i.saved).Select(i => i.id));
            return words.Where(w => saved.Contains(w.id)).ToList();
        }

        // Compare a recent window per point. Repeating a memorised prompt
        // or taking a hint cannot by itself demonstrate recovery.
        public static List<(string grammar, int misses)> WeakGrammar(SaveData save)
        {
            var ranks = new List<(string key, int misses, double risk)>();
            foreach (var group in save.playLog.Where(e => !string.IsNullOrEmpty(e.grammar) &&
                (!e.correct || !e.hinted)).GroupBy(e => e.grammar))
            {
                var recent = group.Reverse().Take(10).ToList();
                int misses = recent.Count(e => !e.correct);
                if (misses < 2) continue;
                int streak = recent.TakeWhile(e => !e.correct).Count();
                var recovered = recent.TakeWhile(e => e.correct).ToList();
                if (recovered.Count >= 3 && recovered.Any(e => !e.familiar) &&
                    recovered.Select(e => e.prompt ?? e.question).Distinct().Count() >= 2) continue;
                int box = save.grammarReview.Find(r => r.grammarId == group.Key)?.box ?? 0;
                double risk = (double)misses / recent.Count + .12 * streak
                    + .05 * recent.Count(e => !e.correct && !e.familiar) - .04 * box;
                ranks.Add((group.Key, misses, risk));
            }
            return ranks.OrderByDescending(r => r.risk).ThenBy(r => r.key, StringComparer.Ordinal)
                .Select(r => (r.key, r.misses)).ToList();
        }

        // Unseen sentences first. Avoid the previous error when another example is available.
        public static List<QuestionData> Sentences(IEnumerable<QuestionData> pool, SaveData save, Random random)
        {
            var last = new Dictionary<string, int>();
            for (int i = 0; i < save.playLog.Count; i++)
                last[save.playLog[i].prompt ?? ""] = i;
            return pool.GroupBy(q => q.prompt).Select(g => g.First())
                .OrderBy(q => last.TryGetValue(q.prompt ?? "", out int index) ? index : -1)
                .ThenBy(q => random.Next()).ToList();
        }

        //The soonest review after now, 0 when nothing is scheduled at all
        public static long NextDue(SaveData save, long nowTicks)
        {
            long next = long.MaxValue;
            foreach (var r in save.grammarReview) if (r.dueUtcTicks > nowTicks) next = Math.Min(next, r.dueUtcTicks);
            foreach (var i in save.study) if (Known(i) && i.dueUtcTicks > nowTicks) next = Math.Min(next, i.dueUtcTicks);
            return next == long.MaxValue ? 0 : next;
        }

        //"in 25 min", "in 3 h", "tomorrow", "in 4 days"
        public static string Until(TimeSpan wait)
        {
            if (wait.TotalMinutes < 1) return "now";
            if (wait.TotalHours < 1) return "in " + Math.Ceiling(wait.TotalMinutes) + " min";
            if (wait.TotalHours < 20) return "in " + Math.Round(wait.TotalHours) + " h";
            if (wait.TotalDays < 1.5) return "tomorrow";
            return "in " + Math.Round(wait.TotalDays) + " days";
        }

        public static string Minutes(int cards)
        {
            int minutes = Math.Max(1, (int)Math.Round(cards * SecondsPerCard / 60f));
            return "about " + minutes + " min";
        }

        //A deck the player makes themselves. Named "Deck 1", "Deck 2"... and never two with the same name
        public static CustomDeck NewDeck(SaveData save, IEnumerable<string> cards, DateTime now)
        {
            int n = save.decks.Count + 1;
            while (save.decks.Exists(d => d.name == "Deck " + n)) n++;
            var deck = new CustomDeck
            {
                id = Guid.NewGuid().ToString("N"),
                name = "Deck " + n,
                cards = cards.Distinct().ToList(),
                createdUtcTicks = now.Ticks
            };
            save.decks.Add(deck);
            return deck;
        }
    }
}
