using UnityEngine;

namespace StoryStage
{
    public enum DestinationType { Return, MenuScreen, LoadScene, StartBattle, PlayStory, CustomEvent }
    public enum ExitStyle { Ink, Instant }
    public enum ExitDirection { Up, Down, Left, Right }

    [CreateAssetMenu(menuName="Story Stage/Destination")]
    public sealed class StoryDestination : ScriptableObject
    {
        public DestinationType type;
        public string target;
        public StoryGraph story;
        public ExitStyle transition;
        public ExitDirection direction;
        public bool allowPreview;
        public Vector2 Sweep => direction==ExitDirection.Down?Vector2.down:
            direction==ExitDirection.Left?Vector2.left:direction==ExitDirection.Right?Vector2.right:Vector2.up;
        public string Outcome => type switch {
            DestinationType.MenuScreen=>"menu."+target,
            DestinationType.StartBattle=>"battle."+target,
            DestinationType.LoadScene=>"scene."+target,
            DestinationType.CustomEvent=>"event."+target,
            _=>""
        };
        public string Issue => type switch {
            DestinationType.Return=>null,
            DestinationType.PlayStory=>story?null:"Choose a story",
            _=>string.IsNullOrWhiteSpace(target)?"Choose a destination target":null
        };
    }
}
