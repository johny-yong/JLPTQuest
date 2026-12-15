using System.Collections.Generic;
using NUnit.Framework;

namespace JLPTQuest.Tests
{
    public class WordLinksTests
    {
        static List<WordData> Words(params string[] words)
        {
            var list = new List<WordData>();
            foreach (var w in words) list.Add(new WordData { word = w });
            return list;
        }

        [Test]
        public void PlainWordGetsALinkAroundIt()
        {
            string marked = WordLinks.Mark("わたしは ＿ です。", Words("わたし"));
            StringAssert.StartsWith("<link=\"w0\"><u color=", marked);
            StringAssert.Contains("わたし</mark></u></link>は", marked);
        }

        [Test]
        public void FuriganaGroupIsWrappedWhole()
        {
            string marked = WordLinks.Mark("{先生|せんせい}は ＿ です。", Words("{先生|せんせい}"));
            StringAssert.Contains("<link=\"w0\">", marked);
            StringAssert.Contains("{先生|せんせい}</mark></u></link>は", marked);
            Assert.AreEqual("先生は ＿ です。", RubyMarkup.StripReadings(StripTags(marked)));
        }

        [Test]
        public void NeverCutsThroughFurigana()
        {
            //生 alone sits in the middle of {学生|がくせい}, so it can't get its own highlight
            Assert.AreEqual("{学生|がくせい}です", WordLinks.Mark("{学生|がくせい}です", Words("生")));
        }

        [Test]
        public void LongerWordWinsAndLinkKeepsItsIndex()
        {
            string marked = WordLinks.Mark("にほんごのほん", Words("ほん", "にほんご"));
            StringAssert.StartsWith("<link=\"w1\">", marked); //にほんご is index 1 and takes the front
            StringAssert.Contains("の<link=\"w0\">", marked); //ほん still gets the later one
        }

        [Test]
        public void NeighbouringWordsGetAGap()
        {
            string marked = WordLinks.Mark("{学生|がくせい}です", Words("{学生|がくせい}", "です"));
            StringAssert.Contains("</link><size=35%> </size><link=\"w1\">", marked);
        }

        [Test]
        public void NoMatchLeavesThePromptAlone()
        {
            Assert.AreEqual("あいう", WordLinks.Mark("あいう", Words("かき")));
        }

        static string StripTags(string text) => System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "");
    }
}
