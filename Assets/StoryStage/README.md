# Story Stage

[Developer guide and C# examples](DEVELOPER-GUIDE.md)

Tested in Unity 6000.3 with Unity UI and TextMesh Pro. Import TMP Essentials, add an EventSystem with your project's input module and use a font covering the story's languages. Keep the Runtime and Editor folders together. No JLPT Quest assets are required.

## Graph controls

Drag across empty space to select cards. Shift-click toggles one card. Drag any selected card to move the group. Delete removes the selection and its links. Undo restores them. Use Ctrl+A or Command+A to select all. Middle-drag or Alt-drag pans the view. Scroll to zoom.

## Make a conversation

1. In the Project window use Create > Story Stage > Actor. Give each speaker a name, then add named expressions with a single sprite or ordered animation frames. Use consistent transparent padding for each pose.
2. Create a Theme with readable fonts and contrasting panel and text colours. Create a Story, assign its theme and cast, and open Window > Story Stage > Story Editor.
3. In Graph add a Dialogue node and choose Set start. Select + Line, choose the actor and expression, then write the line. Use the small + beside an existing line to insert one immediately below it. Use Script for longer edits and pasting lines such as 'Nora: Can I keep it?'.
4. Use + Action on a line. Try Enter on the left before the line, Jump during it and Exit after it. Use parallel for actions that should overlap. Music changes tracks, Sound plays a clip once, Illustration pops up a sprite and Emote shows text. Avoid overlapping actions on the same property.
5. Add a Choice with two replies. Drag each output to a different Dialogue. Link both paths to End. Save and run Checks. Use Stage to plan framing at several aspect ratios. Verify actual movement with Play. From node bypasses earlier staging and memory changes.
6. Add StoryTrigger to a scene object and assign the story. Choose Play On Start or connect a button to StoryTrigger.Play. Overlay leaves the game visible. The host controls gameplay pause. Set a unique Save Key for PlayerPrefs persistence or leave it blank for a fresh run.

## Branching and events

Give a reply a key such as gift and a value such as ribbon. Test it later with a Condition. Use Set and Increment to update variables. Use distinct reward IDs for RewardOnce. End commits changes. Checkpoint commits earlier, so closing after one preserves that progress. External effects such as signals cannot be rolled back.

For a scene effect add a Signal cue with a key such as gate.open. Add a binding with that exact key to StoryTrigger and drag a scene component into its UnityEvent. Select a method such as an MMF_Player playback method. Test the real binding in the scene because preview suppresses external signals and saves.

Developers integrating another save system can supply Playback callbacks to StoryPlayer.Play. Keep game-specific rules and editor preset lists outside this module.
