using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using StoryStage;

namespace JLPTQuest.Tests
{
    public class StoryStageTests
    {
        [Test]
        public void InstalledStoriesHaveConnectedExits()
        {
            var guids=AssetDatabase.FindAssets("t:StoryGraph",new[]{"Assets/_Project/Art/Resources/Stories"});
            Assert.GreaterOrEqual(guids.Length,5);
            foreach(var id in guids)
            {
                var g=AssetDatabase.LoadAssetAtPath<StoryGraph>(AssetDatabase.GUIDToAssetPath(id));
                Assert.IsEmpty(g.Validate(),g.title);
                Assert.IsNotNull(g.skin.body);
                Assert.IsTrue(g.nodes.Any(n=>n.kind==Kind.End));
            }
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s=>s.enabled&&s.path.EndsWith("/Dialogue.unity")));
        }
        [Test]
        public void AllAndAnyConditionsUseTextAndNumbers()
        {
            var n=new Node{kind=Kind.Condition,any=false,next="yes",otherwise="no"};
            n.rules.Add(new Rule{key="bond",test=Compare.AtLeast,value="10"});
            n.rules.Add(new Rule{key="pet",test=Compare.Equal,value="cat"});
            var m=new StoryMemory();
            m.Set("bond","9");m.Set("pet","cat");
            Assert.AreEqual("no",n.Branch(k=>m.Read(k)));
            n.any=true;
            Assert.AreEqual("yes",n.Branch(k=>m.Read(k)));
            m.Set("bond","10");n.any=false;
            Assert.AreEqual("yes",n.Branch(k=>m.Read(k)));
            m.Set("bond","nine");Assert.AreEqual("no",n.Branch(k=>m.Read(k)));
        }
        [Test]
        public void RewardsRemainUniqueAcrossSavesAndRollbackIsIsolated()
        {
            var data=SaveJson.Read("{}");
            var copy=data.narrative.Copy();
            copy.Change("bond.nora","3","kite");
            Assert.AreEqual("0",data.narrative.Read("bond.nora"));
            data.narrative=copy;
            var loaded=SaveJson.Read(SaveJson.Write(data));
            loaded.narrative.Change("bond.nora","3","kite");
            Assert.AreEqual("3",loaded.narrative.Read("bond.nora"));
        }
        [Test]
        public void ValidatorFindsDisconnectedNodesAndLoops()
        {
            var g=ScriptableObject.CreateInstance<StoryGraph>();
            try
            {
                var start=g.Add(Kind.Actions,"Loop",Vector2.zero);
                start.next=start.id;
                g.Add(Kind.Actions,"Lost",Vector2.one);
                var report=string.Join(" ",g.Validate());
                StringAssert.Contains("Cycle",report);
                StringAssert.Contains("Unreachable",report);
                StringAssert.Contains("Connect",report);
            }
            finally{Object.DestroyImmediate(g);}
        }
        [Test]
        public void EditorCanInsertFreshLineAndAction()
        {
            var graph=ScriptableObject.CreateInstance<StoryGraph>();
            try
            {
                var node=graph.Add(Kind.Dialogue,"First",Vector2.zero);
                node.lines.Add(new Beat{text="Original"});
                var data=new SerializedObject(graph);
                var lines=data.FindProperty("nodes").GetArrayElementAtIndex(0).FindPropertyRelative("lines");
                var line=lines.GetArrayElementAtIndex(lines.arraySize++);
                line.boxedValue=new Beat{text="New"};
                var cues=line.FindPropertyRelative("cues");
                cues.GetArrayElementAtIndex(cues.arraySize++).boxedValue=new Cue{effect=Effect.Move};
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual("Original",graph.nodes[0].lines[0].text);
                Assert.AreEqual(Effect.Move,graph.nodes[0].lines[1].cues[0].effect);
            }
            finally{Object.DestroyImmediate(graph);}
        }
    }
}
