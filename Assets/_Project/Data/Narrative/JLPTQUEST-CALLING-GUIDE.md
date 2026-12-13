# Calling Story Stage in JLPTQuest

Use `QuestStory.Play(graph)` for a full conversation or `QuestStory.Play(graph, overlay: true)` to keep the current gameplay visible. Pass a **StoryGraph asset**. The same Dialogue scene hosts all full-screen conversations.

## Wire a button without writing code

1. Add **Quest Story Event** to an active GameObject in the calling scene.
2. Drag a graph from `Assets/_Project/Art/Resources/Stories` into **Story**. For example, choose **The Missing Stroke**.
3. In the button’s **On Click ()** list, add the GameObject and choose **QuestStoryEvent → Play()**.
4. Enter Play Mode. Finish the last line using the reply button. **Close** cancels the story and skips its End destination.

## Start from code

Save this as `QuestConversation.cs` in a runtime scripts folder. If the folder has its own assembly definition, reference both `JLPTQuest.Runtime` and `StoryStage.Runtime`. Attach it to a GameObject, assign **Story**, and call **Talk()** from a button, NPC or gameplay event.

```csharp
using UnityEngine;
using JLPTQuest;
using StoryStage;

public sealed class QuestConversation : MonoBehaviour
{
    [SerializeField] private StoryGraph story = null;
    [SerializeField] private bool overlay = false;

    public void Talk()
    {
        if (!story)
        {
            Debug.LogWarning("Assign a StoryGraph in the Inspector.", this);
            return;
        }
        if (QuestStory.Busy) return;
        QuestStory.Play(story, overlay, OnReturn);
    }

    private void OnReturn(string result)
    {
        if (result == null)
        {
            Debug.Log("Conversation closed before End.");
            return;
        }
        if (result == "accept")
            Debug.Log("The player accepted.");
        else
            Debug.Log("Conversation finished with outcome " + result);
    }
}
```

To test the callback, create a Choice with two connected End nodes. Leave **Destination** empty and enter `accept` and `decline` in the two outcome fields. Check the Console after each run. For a third test, press Close.

## First Meeting and proficiency selection

The Continue End node uses **Proficiency Selection**. This opens the three learning paths directly without restarting the introduction. Reuse the destination asset or select **Go to → Proficiency Selection** in the outcome menu. The equivalent outcome is `menu.ProficiencySelection`.

**Return to Caller** hands control to the launching script. First Meeting's original caller still opens selection for a normal return. A different caller may do something else. Closing during onboarding still goes Home.

## Decide who handles the ending

`QuestStory.Play(StoryGraph graph, bool overlay = false, Action<string> done = null)` starts asynchronously and returns void. A missing graph or busy player silently rejects the call. There is no queue or callback for rejected calls. Keep the source scene loaded and avoid relying on the callback for mandatory cleanup.

| End configuration | Result in gameplay |
|---|---|
| Return asset or blank outcome | Calls `done("")` if supplied |
| Plain string such as `accept` | Calls `done("accept")` |
| Close before End | Normally calls `done(null)`. A broken route can also close this way |
| Menu Screen asset or valid `menu.Tower` | Opens the panel directly and skips `done` |
| Start Battle, Load Scene or Custom Event asset | Runs the target directly and skips `done` |
| Play Story asset | Continues with the next graph. The final ending determines callback behavior |
| Legacy `battle.<stageId>` string | A supplied callback receives the string. Without one, the game starts the battle |

A Destination asset overrides the old outcome text. To let designers own navigation, create **Story Stage → Destination** and drag it onto End. Try `Assets/_Project/Data/Narrative/Go to Tower.asset`. Use a Start Battle asset for automatic battle routing even when a callback is supplied. A chain stops after 32 links. Give every graph a unique Story ID.

## Trigger an effect during dialogue

Add a **Signal** action with key `gate.open` and value `east`. On an active **Quest Story Event** in the source scene set **Signal** to `gate.open`. Wire **On Signal** to a no-argument method such as a feedback player, or **On Value** to a dynamic string method. Every matching receiver gets the signal. A Custom Event destination sends an empty value. Signals happen immediately and closing a story cannot undo them.

## Saves, previews and troubleshooting

- The game supplies story memory and commits at Checkpoint and End. Close keeps earlier checkpoints. Conditions can read `path`, `stars`, `mistakes`, `lastAccuracy`, `hour` and registered study or stage keys. Use distinct names such as `quest.gate.accepted` for your own facts.
- The full-screen path uses additive **Dialogue** and an ink transition when the scene is enabled in Build Profiles. Overlay skips that load. Both modes pause time in the Battle scene and restore the previous time scale on return.
- Editor preview suppresses saves, external signals, battles, scene loads and onboarding. Enable **Allow Preview** for Menu Screen and Play Story assets. A legacy menu outcome can still navigate. Verify real events using a gameplay button.
- If nothing starts, check the assigned graph, `QuestStory.Busy`, the active EventSystem and **Checks** in the graph editor. If an End appears ignored, check that the last output is wired to it, finish with the reply button and inspect the asset override.
- [Writer’s guide](../../../StoryStage/WRITER-GUIDE.md) covers poses and node previews. [Portable API](../../../StoryStage/DEVELOPER-GUIDE.md) covers the standalone package.
