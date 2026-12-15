using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace JLPTQuest
{
    //Marks the words you can look up inside a prompt: a soft vermilion highlight that is also a TMP link
    public static class WordLinks
    {
        //A vermilion underline plus a light wash, readable on washi without looking like the red answer fill
        private static readonly string Highlight = "<u color=" + InkColors.ToTag(InkColors.Vermilion) + "><mark=#" +
            ColorUtility.ToHtmlStringRGBA(InkColors.WithAlpha(InkColors.Vermilion, 0.2f)) + " padding=\"3,3,2,6\">";
        private const string Close = "</mark></u></link>";
        private const string Gap = "<size=35%> </size>"; //Two marked words side by side (学生です) still read as two

        //Works on the {漢字|かんじ} markup, so a word never gets cut through the middle of its furigana
        public static string Mark(string markup, IList<WordData> words)
        {
            var segments = RubyMarkup.Parse(markup);
            var flat = new StringBuilder();
            var segmentOf = new List<int>();
            var offset = new List<int>();
            for (int s = 0; s < segments.Count; s++)
                for (int k = 0; k < segments[s].text.Length; k++)
                {
                    flat.Append(segments[s].text[k]);
                    segmentOf.Add(s);
                    offset.Add(k);
                }

            string sentence = flat.ToString();
            var taken = new bool[sentence.Length];
            var opens = new Dictionary<int, int>();
            var closes = new HashSet<int>();

            bool Clean(int start, int end)
            {
                for (int i = start; i < end; i++) if (taken[i]) return false;
                var first = segments[segmentOf[start]];
                var last = segments[segmentOf[end - 1]];
                if (first.HasReading && offset[start] != 0) return false;
                if (last.HasReading && offset[end - 1] != last.text.Length - 1) return false;
                return true;
            }

            //Longer words first, so 先生 wins over 生 when both can be looked up
            foreach (int w in Enumerable.Range(0, words.Count).OrderByDescending(i => RubyMarkup.StripReadings(words[i].word).Length))
            {
                string target = RubyMarkup.StripReadings(words[w].word);
                if (target.Length == 0) continue;
                for (int from = 0; from < sentence.Length;)
                {
                    int start = sentence.IndexOf(target, from, StringComparison.Ordinal);
                    if (start < 0) break;
                    int end = start + target.Length;
                    if (Clean(start, end))
                    {
                        for (int i = start; i < end; i++) taken[i] = true;
                        opens[start] = w;
                        closes.Add(end);
                        break;
                    }
                    from = start + 1;
                }
            }
            if (opens.Count == 0) return markup;

            var output = new StringBuilder();
            int at = 0;
            foreach (var segment in segments)
            {
                if (segment.HasReading)
                {
                    if (opens.TryGetValue(at, out int w)) output.Append(closes.Contains(at) ? Gap : "").Append(Open(w));
                    output.Append('{').Append(segment.text).Append('|').Append(segment.reading).Append('}');
                    at += segment.text.Length;
                    if (closes.Contains(at)) output.Append(Close);
                    continue;
                }
                foreach (char c in segment.text)
                {
                    if (opens.TryGetValue(at, out int w)) output.Append(closes.Contains(at) ? Gap : "").Append(Open(w));
                    output.Append(c);
                    at++;
                    if (closes.Contains(at)) output.Append(Close);
                }
            }
            return output.ToString();
        }

        private static string Open(int word) => "<link=\"w" + word + "\">" + Highlight;
    }
}
