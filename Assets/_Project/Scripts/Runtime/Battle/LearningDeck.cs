using System;
using System.Collections.Generic;
using System.Linq;

namespace JLPTQuest
{
    // Only previously encountered points can introduce material from earlier floors.
    public sealed class LearningDeck : IQuestionSource
    {
        private readonly List<QuestionData> floor;
        private readonly List<QuestionData> eligible;
        private readonly Progress progress;
        private readonly int firstLesson;
        private bool lastWasHeart;
        private readonly List<int> mix = new List<int>();
        private readonly bool boss;

        readonly bool guided;
        public bool AlsoParries => false;
        public LearningDeck(StagePlan plan, ContentDatabase database, Progress progress, bool guided = false)
        {
            this.guided = guided;
            this.progress = progress;
            boss = plan.waves.Exists(w => w.kind == EnemyKind.Boss);
            floor = plan.questions;
            firstLesson = plan.stage.lessons.Min();
            eligible = database.lessons.Where(set => set.lesson <= plan.stage.lessons.Max())
                .SelectMany(set => set.questions).Where(q => (q.format == QuestionFormat.Strike || q.format == QuestionFormat.Parry) && (boss || !q.tags.Contains("boss-only"))).ToList();
        }

        public QuestionData Draw(Random random, out string source, out string mistakeId)
        {
            if (mix.Count == 0)
            {
                for (int i = 0; i < 20; i++) mix.Add(i < 12 ? 0 : i < 17 ? 1 : 2);
                ListShuffle.Shuffle(mix, random);
            }
            int indexInMix = mix.Count - 1;
            if (lastWasHeart && mix[indexInMix] == 2)
            {
                int other = mix.FindLastIndex(value => value != 2);
                if (other >= 0) indexInMix = other;
            }
            int lane = mix[indexInMix];
            mix.RemoveAt(indexInMix);
            source = "floor";
            mistakeId = null;
            List<QuestionData> pool = floor;
            if (lane == 2 && !lastWasHeart)
            {
                var missed = eligible.Where(q => progress.Data.mistakes.Contains(q.id)).ToList();
                if (missed.Count > 0)
                {
                    var target = missed[random.Next(missed.Count)];
                    mistakeId = target.id;
                    source = "mistake";
                    pool = string.IsNullOrEmpty(target.grammar) ? new List<QuestionData> {target} :
                        eligible.Where(q => q.grammar == target.grammar && q.format == target.format).ToList();
                }
            }
            else if (lane == 1)
            {
                long now = DateTime.UtcNow.Ticks;
                var due = eligible.Where(q => q.format == QuestionFormat.Strike && q.lesson < firstLesson && (boss || progress.ReviewRecord(q.grammar)?.box < 5) && progress.ReviewRecord(q.grammar)?.dueUtcTicks <= now).ToList();
                if (due.Count > 0) { pool = due; source = "due"; }
            }

            if (!boss && source == "floor")
            {
                var practising = floor.Where(q => (progress.ReviewRecord(q.grammar)?.box ?? 0) < GrammarReviewRecord.MaxBox).ToList();
                if (practising.Count > 0) pool = practising;
            }
            // Pick the least recently seen sentence. Randomize ties so first visits vary.
            var log = progress.Data.playLog;
            int oldest = int.MaxValue;
            var choices = new List<QuestionData>();
            foreach (var q in pool)
            {
                int index = log.FindLastIndex(entry => entry.prompt == q.prompt);
                if (index < oldest) { choices.Clear(); oldest = index; }
                if (index == oldest) choices.Add(q);
            }
            lastWasHeart = mistakeId != null;
            if (guided && source == "floor")
            {
                foreach (string id in new[] { "L01-001", "L01-003" })
                {
                    var intro = choices.Find(q => q.id == id && !log.Exists(entry => entry.prompt == q.prompt));
                    if (intro != null) return intro;
                }
            }
            return choices[random.Next(choices.Count)];
        }
    }
}
