# JLPTQuest dialogue

[Developer guide and C# examples](JLPTQUEST-CALLING-GUIDE.md)

[Read the writer’s quick guide](../../../StoryStage/WRITER-GUIDE.md) for expressions, staging and End destinations.

Open Tools → JLPT Quest → Story Stage → Open showcase. The Missing Stroke is editable. Tap Ryū’s Home speech text to play the current version. Go to Tower.asset is a reusable destination. Drop it on any End node to open Tower.

Assign a StoryGraph in the Inspector to QuestStoryEvent.story and connect a button to QuestStoryEvent.Play(). For code use QuestStory.Play(graph) for full screen or QuestStory.Play(graph, true) for an overlay. To receive a Custom Event, set the matching signal on an active QuestStoryEvent and wire On Signal.

Story graphs are in Assets/_Project/Art/Resources/Stories. First Meeting holds the introduction. The assigned graphs on Data/Companions/Ryu.asset take priority over legacy sequences. Changes to old sequences do not sync into converted graphs.

Assets/StoryStage is portable. JLPTQuest supplies the menu and battle lists, ink transitions and saving. In other games StoryTrigger forwards game-specific outcomes to Completed for your own integration.
