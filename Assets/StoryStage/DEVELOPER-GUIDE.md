# Story Stage runtime integration

Use **StoryTrigger** for Inspector wiring or **StoryPlayer.Play** when your game owns state and routing. In JLPTQuest use its game adapter `QuestStory.Play(graph)` for transitions and game saves. The standalone package contains only Story Stage.

## Install and run a first graph

1. Import the package once. Keep the Editor and Runtime folders together. The project uses Unity 6000.3, Unity UI and TextMesh Pro. Import TMP Essentials, assign fonts covering your languages and configure one active EventSystem with the correct input module.
2. Create a Theme and Story via **Assets → Create → Story Stage**. Assign the theme, set a unique Story ID and open **Window → Story Stage → Story Editor**.
3. Add a Dialogue with one line, choose **Set start** and connect it to an End. Clear Destination and enter `accepted` as its outcome. Save and run **Checks**.
4. On an active scene object add **Story Trigger**. Assign the graph, then enable **Play On Start** or connect a button to **StoryTrigger.Play()**. Wire **Completed** to a dynamic string listener and **Cancelled** to a no-argument listener.
5. Verify that finishing emits `accepted` and closing emits Cancelled. Use a stable **Save Key** for PlayerPrefs persistence. Leave it empty for fresh memory on each new invocation. Triggers with the same key share facts.

## Call from C#

Save this as `ConversationHost.cs`, attach it and assign the graph. Reference `StoryStage.Runtime` from custom runtime assemblies. Use this component instead of the trigger when testing the same button.

```csharp
using UnityEngine;
using StoryStage;

public sealed class ConversationHost : MonoBehaviour
{
    [SerializeField] private StoryGraph story = null;
    private StoryMemory memory = new StoryMemory();

    public void Talk()
    {
        if (!story || StoryPlayer.Active) return;
        var settings = new Playback
        {
            memory = memory,
            save = snapshot => memory = snapshot,
            signal = (key, value) => Debug.Log(key + " = " + value),
            finish = OnFinished
        };
        StoryPlayer.Play(story, settings);
    }

    private void OnFinished(string outcome)
    {
        if (outcome == null) Debug.Log("Cancelled");
        else if (outcome == "accepted") Debug.Log("Accepted");
        else Debug.Log("Completed with " + outcome);
    }
}
```

This example keeps memory for the lifetime of the component. For persistence, load a StoryMemory before Play and store each snapshot in your save system. Unity’s JsonUtility can serialize StoryMemory. Use a fresh Playback per invocation.

## Runtime contract

`StoryPlayer.Play(StoryGraph story, Playback settings = null)` returns the player or null if the graph is missing or another player is active. It creates the UI in the current scene. The host owns scene changes, gameplay pause, input outside the UI and the lifetime of the calling object.

| Member | Behavior |
|---|---|
| `StoryPlayer.Active` | Single current player. Cleared when Close runs |
| `Current`, `LineIndex`, `VisibleText` | Current node, zero-based line and full displayed text string. Current may be null on startup |
| `Waiting`, `Options`, `Choose(i)` | Choose a zero-based visible reply while waiting. Calling during typing first reveals the line |
| `Close()` | Cancels without executing End. Use the graph to complete normally |
| `Playback.start` | Node ID, then saved checkpoint, then graph entry. Starting mid-graph skips earlier actions |
| `memory`, `save` | Player works on a copy. Checkpoint saves the next node. End clears the checkpoint and sets the seen flag |
| `readGame` | Return a string for a game-owned key or null to fall back to story memory. Missing memory values default to "0" |
| `signal` | Receives the key and value of a Signal cue immediately |
| `finish` | Receives the outcome string, empty for normal Return, or null for cancellation or an aborted route |
| `destination` | Populated at End. Inspect it in finish if your host implements destination routing |
| `preview` | Suppresses save and Signal cues. A custom finish handler still runs, so guard external effects yourself |
| `overlay`, `reducedMotion`, `music`, `effects` | Presentation options. Use normalized audio gains |
| `format` | Optional text formatter. Story variables use double braces such as `{{hero}}` |

## Destination ownership

The raw player reports an ending. It does not load scenes or start the next graph for you. **StoryTrigger** follows Play Story links with shared memory up to 32 links, loads available scenes, and invokes the first matching signal binding for Custom Event. It forwards game-specific outcomes such as `menu.Tower` or `battle.floor1` through Completed. Connect your own router to handle them. Ink transitions belong to the JLPTQuest adapter.

If a scene fails to open, ensure it is enabled in Build Profiles. If a click does nothing, check the EventSystem, the assigned graph and whether another player is active. If progress resumes unexpectedly, check the Save Key and story ID before changing either.

[Writer’s quick guide](WRITER-GUIDE.md) · [Graph controls and setup](README.md)
