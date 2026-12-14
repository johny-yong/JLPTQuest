using System.Collections.Generic;

namespace JLPTQuest
{
    /*
        What the save means for the tower: which floors are open, the stars on each, where Continue goes,
        and which Word Seals have been found. Plain C# on top of SaveData so it's all testable.
        Every floor has its own record per difficulty. Leaving the difficulty out means Normal,
        and Normal is what unlocks floors, counts toward the realm's stars and decides where Continue goes.
    */
    public class Progress
    {
        private readonly SaveData data;

        public Progress(SaveData data)
        {
            this.data = data;
        }

        public SaveData Data => data;
        public int SealCount => data.seals.Count;

        public StageRecord Record(string stageId, Difficulty difficulty = Difficulty.Normal)
        {
            return data.stages.Find(record => record.id == stageId && record.difficulty == difficulty);
        }

        public bool IsCleared(string stageId, Difficulty difficulty = Difficulty.Normal)
        {
            StageRecord record = Record(stageId, difficulty);
            return record != null && record.clears > 0;
        }

        public bool[] Stars(string stageId, Difficulty difficulty = Difficulty.Normal)
        {
            StageRecord record = Record(stageId, difficulty);
            return record == null ? new bool[3] : (bool[])record.stars.Clone();
        }

        public int StarCount(string stageId, Difficulty difficulty = Difficulty.Normal)
        {
            int count = 0;
            foreach (bool star in Stars(stageId, difficulty))
                if (star) count++;
            return count;
        }

        //Normal stars only, so the realm's "★ X / 21" doesn't move when you replay on Hard
        public int TotalStars(IEnumerable<StageData> floors)
        {
            int total = 0;
            foreach (StageData floor in floors) total += StarCount(floor.id);
            return total;
        }

        //Floor 1 is always open, every other floor opens once the floor right below it is cleared
        public bool IsUnlocked(StageData stage, IEnumerable<StageData> floors)
        {
            StageData below = null;
            foreach (StageData floor in floors)
            {
                if (floor.realm != stage.realm || floor.floor >= stage.floor) continue;
                if (below == null || floor.floor > below.floor) below = floor;
            }
            return below == null || IsCleared(below.id);
        }

        //Normal is open whenever the floor is, Hard and Very hard both need a Normal clear of this floor
        public bool IsOpen(StageData stage, Difficulty difficulty, IEnumerable<StageData> floors)
        {
            if (!IsUnlocked(stage, floors)) return false;
            return difficulty == Difficulty.Normal || IsCleared(stage.id);
        }

        //The hardest difficulty this floor has been cleared on, null if it hasn't been cleared at all
        public Difficulty? HardestCleared(string stageId)
        {
            if (IsCleared(stageId, Difficulty.VeryHard)) return Difficulty.VeryHard;
            if (IsCleared(stageId, Difficulty.Hard)) return Difficulty.Hard;
            if (IsCleared(stageId)) return Difficulty.Normal;
            return null;
        }

        //The lowest floor that isn't cleared yet, or the top one once they all are. Floors go floor 1 first
        public StageData NextFloor(IList<StageData> floors)
        {
            foreach (StageData floor in floors)
                if (!IsCleared(floor.id)) return floor;
            return floors.Count > 0 ? floors[floors.Count - 1] : null;
        }

        public bool AllCleared(IEnumerable<StageData> floors)
        {
            foreach (StageData floor in floors)
                if (!IsCleared(floor.id)) return false;
            return true;
        }

        public bool ShouldIntroduceFloor(string id, Difficulty difficulty)
        {
            return difficulty == Difficulty.Normal && !HasReadScroll(id);
        }

        public bool HasReadScroll(string stageId)
        {
            return data.scrollsRead.Contains(stageId);
        }

        public void MarkScrollRead(string stageId)
        {
            if (!string.IsNullOrEmpty(stageId) && !data.scrollsRead.Contains(stageId)) data.scrollsRead.Add(stageId);
        }

        public GrammarReviewRecord ReviewRecord(string grammarId)
        {
            return data.grammarReview.Find(record => record.grammarId == grammarId);
        }

        private static readonly double[] ReviewHoursByBox = { 24, 72, 168, 336, 720 };

        public bool RecordGrammarAnswer(QuestionData question, bool correct, bool usedHint, System.DateTime? nowUtc = null)
        {
            if (question == null || string.IsNullOrWhiteSpace(question.grammar)) return false;
            if (correct && usedHint) return false;
            GrammarReviewRecord record = ReviewRecord(question.grammar);
            if (record == null)
            {
                record = new GrammarReviewRecord { grammarId = question.grammar };
                data.grammarReview.Add(record);
            }

            System.DateTime now = nowUtc ?? System.DateTime.UtcNow;
            if (correct && now.Ticks < record.dueUtcTicks) return false;

            if (!correct)
            {
                record.dueUtcTicks = now.Ticks;
                record.box = 0;
                record.needsReview = true;
            }
            else
            {
                if (record.box >= 2 && Familiar(question, now)) return false;
                record.box = System.Math.Min(GrammarReviewRecord.MaxBox, record.box + 1);
                record.needsReview = false;
                record.dueUtcTicks = now.AddHours(ReviewHoursByBox[record.box - 1]).Ticks;
            }
            record.lastQuestionId = question.id;
            return true;
        }

        private bool Familiar(QuestionData q, System.DateTime now)
        {
            long since = now.AddDays(-7).Ticks;
            return data.playLog.Exists(e => e.utcTicks >= since && e.grammar == q.grammar && e.prompt == q.prompt);
        }

        public void RecordTurn(string stage, RoundResult result)
        {
            QuestionRound round = result.round;
            QuestionData q = round.question;
            bool hinted = round.hintsUsed.Count > 0;
            if (q.wordIds != null)
                foreach (string id in q.wordIds)
                    KanaCourse.Study(data, id).met = true;
            var now = System.DateTime.UtcNow;
            bool familiar = Familiar(q, now);
            int before = ReviewRecord(q.grammar)?.box ?? 0;
            RecordGrammarAnswer(q, result.correct, hinted, now);
            if (!result.correct && !data.mistakes.Contains(q.id)) data.mistakes.Add(q.id);
            if (round.isHeart && result.correct && !hinted) data.mistakes.Remove(round.mistakeId);
            data.playLog.Add(new AnswerHistory { stage = stage, question = q.id, grammar = q.grammar,
                prompt = q.prompt, source = round.isParry ? "parry" : round.source,
                selected = result.chosenIndex >= 0 && result.chosenIndex < round.options.Count ? round.options[result.chosenIndex] : null,
                correct = result.correct, hinted = hinted, timedOut = result.timedOut,
                boxBefore = before, boxAfter = ReviewRecord(q.grammar)?.box ?? 0,
                seconds = System.Math.Max(0f, round.timeLimit - round.timeLeft), familiar = familiar, utcTicks = now.Ticks });
            data.playLog.RemoveAll(e => e.utcTicks < now.AddDays(-30).Ticks);
            // Evaluate in batches to avoid demoting the same point on every turn.
            var samples = data.playLog.FindAll(e => e.grammar == q.grammar && !e.hinted);
            if (!hinted && samples.Count >= 12 && samples.Count % 12 == 0)
            {
                var recent = samples.GetRange(samples.Count - 12, 12);
                var known = recent.FindAll(e => e.familiar);
                var novel = recent.FindAll(e => !e.familiar);
                var record = ReviewRecord(q.grammar);
                if (record != null && record.box > 1 && known.Count >= 4 && novel.Count >= 4 &&
                    (double)known.FindAll(e => e.correct).Count / known.Count -
                    (double)novel.FindAll(e => e.correct).Count / novel.Count >= 0.30)
                {
                    record.box--;
                    data.playLog[data.playLog.Count - 1].boxAfter = record.box;
                    record.dueUtcTicks = now.Ticks;
                }
            }
        }

        public bool HasSeenGrammar(string grammarId)
        {
            return data.grammarSeen.Contains(grammarId);
        }

        //True when it's the first time, so callers know to save
        public bool MarkGrammarSeen(string grammarId)
        {
            if (string.IsNullOrEmpty(grammarId) || data.grammarSeen.Contains(grammarId)) return false;
            data.grammarSeen.Add(grammarId);
            return true;
        }

        public bool HasSeal(string seal)
        {
            return data.seals.Contains(seal);
        }

        public List<string> RecordClear(string stageId, bool[] stars, IEnumerable<string> seals)
        {
            return RecordClear(stageId, Difficulty.Normal, stars, seals);
        }

        //Adds a clear on that difficulty, keeps any new stars, and hands back the seals found for the first time
        public List<string> RecordClear(string stageId, Difficulty difficulty, bool[] stars, IEnumerable<string> seals)
        {
            StageRecord record = Record(stageId, difficulty);
            if (record == null)
            {
                record = new StageRecord { id = stageId, difficulty = difficulty };
                data.stages.Add(record);
            }

            record.clears++;
            for (int i = 0; i < record.stars.Length && stars != null && i < stars.Length; i++)
                record.stars[i] |= stars[i];

            var found = new List<string>();
            if (seals == null) return found;
            foreach (string seal in seals)
            {
                if (string.IsNullOrEmpty(seal) || data.seals.Contains(seal)) continue;
                data.seals.Add(seal);
                found.Add(seal);
            }
            return found;
        }
    }
}
