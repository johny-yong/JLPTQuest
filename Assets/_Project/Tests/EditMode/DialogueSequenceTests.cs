using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JLPTQuest.Tests
{
    public class DialogueSequenceTests
    {
        DialogueSequence story;

        [SetUp]
        public void Create() => story = ScriptableObject.CreateInstance<DialogueSequence>();

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(story);

        [Test]
        public void BlankRowsSkipAndPlainLinesPlayInOrder()
        {
            Assert.IsFalse(new DialogueSequence.Reader(story).HasLine);
            story.lines.Add(new DialogueSequence.Line { text = "I'm {name}." });
            story.lines.Add(new DialogueSequence.Line { text = "  " });
            story.lines.Add(new DialogueSequence.Line { text = "Ready?" });
            var reader = new DialogueSequence.Reader(story);
            Assert.AreEqual("I'm Ryū.", reader.Current.For("Ryū").text);
            Assert.AreEqual("Continue", reader.Current.reply);
            Assert.IsTrue(reader.Advance());
            Assert.AreEqual("Ready?", reader.Current.text);
            Assert.IsFalse(reader.Advance());
            Assert.IsTrue(reader.Back());
            Assert.IsFalse(reader.CanBack);
        }

        [Test]
        public void ChoiceRejoinsNextLineAndBackCanChangeReply()
        {
            story.lines.Add(new DialogueSequence.Line { text = "Ready?", reply = "Yes", other = "No",
                response = "Let's go.", otherResponse = "Take your time.", continueLabel = "OK" });
            story.lines.Add(new DialogueSequence.Line { text = "Look!" });
            var reader = new DialogueSequence.Reader(story);
            Assert.IsTrue(reader.Advance(true));
            Assert.AreEqual("Take your time.", reader.Current.text);
            Assert.AreEqual("OK", reader.Current.reply);
            Assert.IsNull(reader.Current.other);
            Assert.IsTrue(reader.Advance());
            Assert.AreEqual("Look!", reader.Current.text);
            Assert.IsTrue(reader.Back());
            Assert.IsTrue(reader.Advance());
            Assert.AreEqual("Look!", reader.Current.text);
            reader.Back();
            reader.Back();
            Assert.AreEqual("No", reader.Current.other);
            reader.Advance();
            Assert.AreEqual("Let's go.", reader.Current.text);
        }

        [Test]
        public void RyuHasOpeningAndThreePlayableConversations()
        {
            var ryu = AssetDatabase.LoadAssetAtPath<CompanionData>("Assets/_Project/Data/Companions/Ryu.asset");
            foreach (var asset in new[] { ryu.firstMeeting, ryu.beginnerChat, ryu.kanaCheckChat, ryu.readerChat })
            {
                Assert.IsNotNull(asset);
                var reader = new DialogueSequence.Reader(asset);
                Assert.IsTrue(reader.HasLine, asset.name);
                int turns = 1;
                while (reader.Advance()) Assert.LessOrEqual(++turns, asset.lines.Count * 2);
            }
        }
    }
}
