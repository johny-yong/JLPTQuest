using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace StoryStage
{
    public enum Kind { Dialogue, Choice, Condition, Actions, Checkpoint, End }
    public enum Effect { Enter, Exit, Move, Expression, Flip, Focus, Jump, Shake, Bow, Laugh, Scale,
        Background, Illustration, Emote, Particles, Flash, CameraShake, Zoom, Pan, Fade, Wait,
        Music, StopMusic, Ambience, Sound, Voice, Volume, Set, Increment, RewardOnce, Signal }
    public enum Compare { Equal, NotEqual, Greater, AtLeast, Less, AtMost }
    public enum Timing { Before, During, After }
    [Serializable] public class Fact { public string key, value; }
    [Serializable] public class Rule
    {
        public string key;
        public Compare test;
        public string value = "1";
        public bool Matches(string actual)
        {
            if (test == Compare.Equal) return actual == value;
            if (test == Compare.NotEqual) return actual != value;
            if (!int.TryParse(actual, out int n) || !int.TryParse(value, out int limit)) return false;
            switch (test) {
                case Compare.Greater: return n > limit;
                case Compare.AtLeast: return n >= limit;
                case Compare.Less: return n < limit;
                default: return n <= limit;
            }
        }
    }
    [Serializable] public class Cue
    {
        public Effect effect;
        public Timing timing;
        [Tooltip("Start alongside the previous action in this group.")] public bool parallel;
        [Min(0)] public float seconds = .35f, delay;
        public ActorProfile actor;
        public string expression;
        public Vector2 position = new Vector2(.5f,0);
        [Range(.05f,3f)] public float amount = 1;
        public Sprite sprite;
        public Texture2D background;
        public AudioClip audio;
        public GameObject prefab;
        public string key, value, rewardId;
        public Color color = Color.white;
    }
    [Serializable] public class Beat
    {
        public ActorProfile actor;
        public string expression, afterTyping;
        [TextArea(2,6)] public string text;
        public string translation, reply;
        public AudioClip voice;
        [Min(0)] public float speed;
        public List<Cue> cues = new List<Cue>();
    }
    [Serializable] public class Option
    {
        public string label = "Reply";
        public string target;
        public string key, value;
        public List<Rule> requires = new List<Rule>();
    }
    [Serializable] public class Node
    {
        public string id = Guid.NewGuid().ToString("N");
        public string title = "Conversation";
        public Kind kind;
        public Vector2 position;
        [TextArea] public string notes;
        public string chapter;
        public List<Beat> lines = new List<Beat>();
        public List<Option> choices = new List<Option>();
        public List<Cue> actions = new List<Cue>();
        public List<Rule> rules = new List<Rule>();
        public bool any;
        public string next, otherwise;
        public string outcome;
        public StoryDestination destination;
        public int Ports => kind == Kind.End ? 0 : kind == Kind.Condition ? 2 : kind == Kind.Choice ? choices.Count : 1;
        public string Port(int i) => kind == Kind.Choice ? choices[i].label : kind == Kind.Condition ? (i==0?"Yes":"No") : "Next";
        public string Link(int i) => kind == Kind.Choice ? choices[i].target : i == 0 ? next : otherwise;
        public void Connect(int i, string to)
        {
            if (kind == Kind.Choice) choices[i].target = to;
            else if (i == 0) next = to;
            else otherwise = to;
        }
        public string Branch(Func<string,string> read)
        {
            bool Match(Rule r) => r.Matches(read(r.key));
            return (any ? rules.Exists(Match) : rules.TrueForAll(Match)) ? next : otherwise;
        }
    }

    [CreateAssetMenu(menuName="Story Stage/Story")]
    public sealed class StoryGraph : ScriptableObject
    {
        public string storyId, title, entry;
        public StageSkin skin;
        public Texture2D background;
        public List<ActorProfile> cast = new List<ActorProfile>();
        public List<Fact> defaults = new List<Fact>();
        public List<Node> nodes = new List<Node>();
        public Node Find(string id) => nodes.Find(n=>n.id == id);
        public string Key => string.IsNullOrWhiteSpace(storyId) ? name : storyId;
        public Node Add(Kind kind, string label, Vector2 position)
        {
            var n = new Node { kind=kind, title=label, position=position };
            if (nodes.Count == 0) entry = n.id;
            nodes.Add(n);
            return n;
        }

        public List<string> Validate()
        {
            var issues = new List<string>();
            var visited = new HashSet<string>();
            var path = new HashSet<string>();
            var rewards = new HashSet<string>();
            void Visit(Node n)
            {
                if (n == null) return;
                if (path.Contains(n.id)) { issues.Add("Cycle at " + n.title + " · check exit"); return; }
                if (!visited.Add(n.id)) return;
                path.Add(n.id);
                for (int i=0;i<n.Ports;i++) Visit(Find(n.Link(i)));
                path.Remove(n.id);
            }
            if (Find(entry)==null) issues.Add("Choose a start node");
            Visit(Find(entry));
            if (nodes.Select(n=>n.id).Distinct().Count()!=nodes.Count) issues.Add("Duplicate node IDs");
            foreach (var actor in cast)
                if (!actor || !actor.portrait) issues.Add("Missing actor or portrait");
            foreach (var n in nodes)
            {
                void Warn(string msg) => issues.Add(n.title+" · "+msg);
                if(n.kind==Kind.End && n.destination)
                {
                    if(n.destination.Issue!=null)Warn(n.destination.Issue);
                    if(n.destination.type==DestinationType.PlayStory && n.destination.story==this)Warn("Story links to itself");
                }
                if (!visited.Contains(n.id)) Warn("Unreachable");
                for (int i=0;i<n.Ports;i++) if (Find(n.Link(i))==null) Warn("Connect "+n.Port(i));
                if (n.kind==Kind.Choice && n.choices.Count==0) Warn("No options");
                if (n.kind==Kind.Choice && n.choices.Count>0 && n.choices.All(c=>c.requires.Count>0)) Warn("Add an unconditional option");
                if (n.kind==Kind.Condition && n.rules.Count==0) Warn("Missing condition");
                if (n.kind==Kind.Dialogue && n.lines.Count==0) Warn("Empty dialogue");
                foreach (var line in n.lines)
                {
                    if (string.IsNullOrWhiteSpace(line.text)) Warn("Empty line");
                    if (line.text?.Length>150) Warn("Check text fit");
                    if (line.actor && !string.IsNullOrEmpty(line.expression) && line.actor.Find(line.expression)==null) Warn("Unknown expression");
                    if(line.actor && !string.IsNullOrEmpty(line.afterTyping) && line.actor.Find(line.afterTyping)==null)Warn("Unknown after typing pose");
                    if (line.text!=null && skin && skin.body && line.text.Any(c=>c>=0x3040 && c<=0x9fff && !skin.body.HasCharacter(c,true,false))) Warn("Check Japanese glyph coverage");
                }
                foreach (var c in n.actions.Concat(n.lines.SelectMany(b=>b.cues)))
                {
                    if (c.effect<=Effect.Scale && !c.actor) Warn("Missing actor");
                    if ((c.effect==Effect.Sound || c.effect==Effect.Music || c.effect==Effect.Voice) && !c.audio) Warn("Missing audio");
                    if (c.effect==Effect.Illustration && !c.sprite) Warn("Missing illustration");
                    if (c.effect==Effect.Background && !c.background) Warn("Missing background");
                    if (c.effect==Effect.RewardOnce && (string.IsNullOrWhiteSpace(c.rewardId) || !rewards.Add(c.rewardId))) Warn("Empty or duplicate reward ID");
                }
            }
            return issues;
        }
    }
}
