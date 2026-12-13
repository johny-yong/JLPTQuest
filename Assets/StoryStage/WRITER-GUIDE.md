# Story Stage | Writer’s quick guide

## Make Ryū talk, then wait in Idle

1. Open a Story in Window → Story Stage → Story Editor. Under Cast & settings add Ryū to Cast.
2. Choose a Dialogue node. Expand a line or click + Line.
3. Set Speaker to Ryū, Expression to Talking and After typing to Idle. Write the dialogue and press Play.
4. When the last letter appears, Ryū switches to Idle and loops while the player reads. Skipping the typing also switches to Idle. A voice clip can continue past this change.
5. On the next line choose Keep pose to leave her in Idle. Choose Talking again when she speaks.

For a reaction that should last until the player clicks, set Expression to Startled and After typing to Keep pose. Add an Expression action with timing After, speaker Ryū and expression Idle. Before runs ahead of the line, During starts with the line, and After runs once the reader advances. A non-looping expression holds its final frame. Avoid a competing During expression when using After typing.

## Place characters

Turn on Previews in Graph and choose the aspect ratio. Double-click a thumbnail to cycle through its lines. Select a node and open Stage to drag a character. Use + Stage to bring in another actor. A Move action animates a visible actor to a new spot. Exit takes them offstage.

Thumbnails show a still during speech, using the first sprite of the pose and the final positions of movement cues. Following cards inherit the pose after typing and After actions. Varies indicates differing incoming states. One route is shown. Play from the beginning to check each branch, timing, camera effects and actual screen fit. From node skips earlier staging.

## Finish a conversation

Choose Create → Story Stage → Destination in the Project window. Name the asset for the result, choose its type and fill in the target. Drag it onto End → Destination. Clear the asset to use the original outcome again.

- Return hands control back to the caller.
- Menu Screen opens an existing panel. Start Battle uses a registered stage.
- Load Scene needs a scene enabled in Build Profiles.
- Play Story links to another graph. Give each story a unique ID and avoid endless chains.
- Custom Event sends a signal key to a matching event binding.

In JLPTQuest choose Ink and a direction or Instant for the full-screen exit. Enable Allow Preview on each linked menu or story destination to follow it in editor playback. Preview skips battles, scene loads, custom events, onboarding and saves. Close cancels without running End.

## Add another speaker

Create → Story Stage → Actor. Set Display Name, Portrait and Accent. Add named Expressions with ordered frames, FPS and Loop. A single frame works for stills. Add the actor to Cast in each story that uses them. Reuse the same asset across stories.
