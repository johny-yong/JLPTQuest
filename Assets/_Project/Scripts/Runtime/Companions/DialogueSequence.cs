using System;
using System.Collections.Generic;
using UnityEngine;

namespace JLPTQuest
{
    [CreateAssetMenu(menuName = "JLPT Quest/Dialogue", fileName = "New Conversation")]
    public sealed class DialogueSequence : ScriptableObject
    {
        [Serializable]
        public sealed class Line
        {
            [TextArea(2, 6)] public string text;
            public string reply;
            public string other;
            [TextArea(2, 6)] public string response;
            [TextArea(2, 6)] public string otherResponse;
            public string continueLabel;
        }

        public List<Line> lines = new List<Line>();

        public struct Turn
        {
            public string text, reply, other;

            public Turn(string text, string reply, string other = null)
            {
                this.text = text;
                this.reply = string.IsNullOrWhiteSpace(reply) ? "Continue" : reply;
                this.other = string.IsNullOrWhiteSpace(other) ? null : other;
            }

            public Turn For(string name)
            {
                return new Turn(text.Replace("{name}", name), reply.Replace("{name}", name),
                    other?.Replace("{name}", name));
            }
        }

        // One reader per conversation. Assets never store player state.
        public sealed class Reader
        {
            private readonly DialogueSequence source;
            private readonly Stack<(int index, Turn turn, bool reaction)> history = new Stack<(int, Turn, bool)>();
            private int index = -1;
            private bool response;
            public bool CanBack => history.Count > 0;
            public Turn Current { get; private set; }
            public bool HasLine => index >= 0;

            public Reader(DialogueSequence source)
            {
                this.source = source;
                MoveNext();
            }

            private bool MoveNext()
            {
                if (!source) return false;
                for (int i = index + 1; i < source.lines.Count; i++)
                {
                    var line = source.lines[i];
                    if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;
                    index = i;
                    response = false;
                    Current = new Turn(line.text, line.reply, line.other);
                    return true;
                }
                return false;
            }

            // At the end, keep the last turn visible so Back from a menu restores it.
            public bool Advance(bool alternate = false)
            {
                if (!HasLine || !source || index >= source.lines.Count) return false;
                if (alternate && Current.other == null) return false;
                var old = (index, Current, response);
                var line = source.lines[index];
                string reaction = alternate ? line.otherResponse : line.response;
                if (!response && !string.IsNullOrWhiteSpace(reaction))
                {
                    response = true;
                    Current = new Turn(reaction, line.continueLabel);
                }
                else if (!MoveNext()) return false;
                history.Push(old);
                return true;
            }

            public bool Back()
            {
                if (!CanBack) return false;
                var previous = history.Pop();
                response = previous.reaction;
                index = previous.index;
                Current = previous.turn;
                return true;
            }
        }
    }
}
