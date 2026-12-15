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
            Assert.AreEqual("I'm RyÅ«.", reader.Current.For("RyÅ«").text);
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
        public void CompanionPosesAreScopedAndCanBeUnlinked()
        {
            var actor = ScriptableObject.CreateInstance<StoryStage.ActorProfile>();
            var first = ScriptableObject.CreateInstance<CompanionData>();
            var second = ScriptableObject.CreateInstance<CompanionData>();
            try
            {
                actor.expressions.Add(new StoryStage.ActorProfile.Pose { name = "Wave", fps = 6 });
                first.animations.Add(new StoryStage.ActorProfile.Pose { name = "Wave", fps = 12 });
                second.animations.Add(new StoryStage.ActorProfile.Pose { name = "Wave", fps = 18 });
                actor.animationSource = first;
                first.SetClipSpeed("Library / Wave", 24);
                Assert.AreEqual(24, actor.Find("Wave").fps);
                Assert.AreSame(actor.Find("Wave"), first.Clips().Find(c => c.name == "Library / Wave").storyPose);
                actor.animationSource = second;
                Assert.AreEqual(18, actor.Find("Wave").fps);
                actor.animationSource = null;
                Assert.AreEqual(6, actor.Find("Wave").fps);
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void AssignmentsShareFramesAndFollowTheSelectedClip()
        {
            var data = ScriptableObject.CreateInstance<CompanionData>();
            try
            {
                var wave = new StoryStage.ActorProfile.Pose { name = "Wave", frames = new Sprite[3] };
                data.animations.Add(wave);
                data.slots.homeIdle = data.slots.pageIdle = data.slots.attack = "Wave";
                Assert.AreSame(wave.frames, data.homeFrames);
                Assert.AreSame(data.homeFrames, data.pageFrames);
                Assert.AreSame(data.pageFrames, data.attackFrames);
                data.slots.attack = "Missing";
                Assert.IsEmpty(data.attackFrames);
                Assert.AreSame(wave.frames, data.homeFrames);
            }
            finally { Object.DestroyImmediate(data); }
        }

        [TestCase("Frustrated")]
        [TestCase("Confusion")]
        public void RyuReactionLoopsOnlyItsIdle(string key)
        {
            var actor = AssetDatabase.LoadAssetAtPath<StoryStage.ActorProfile>("Assets/_Project/Data/Narrative/Ryu.asset");
            var data = AssetDatabase.LoadAssetAtPath<CompanionData>("Assets/_Project/Data/Companions/Ryu.asset");
            Assert.AreSame(data, actor.animationSource);
            var pose = actor.Find(key);
            var idle = actor.Find(key + "Idle");
            Assert.IsTrue(pose.loop && pose.loopStart > 0);
            Assert.AreEqual(idle.frames.Length, pose.frames.Length - pose.loopStart);
            for (int i = 0; i < idle.frames.Length * 4; i++)
            {
                int index = pose.FrameAt(pose.loopStart + i);
                Assert.GreaterOrEqual(index, pose.loopStart);
                Assert.IsTrue(pose.frames[index] != null);
                Assert.AreSame(idle.frames[idle.FrameAt(i)], pose.frames[index]);
            }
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
