# Town Prototype — second iteration ("town polish")

A warm low-poly countryside street with three residents who live their own days, two side quests that play out with or without you, three in-game days, and save/load. Played from a third-person 3D camera (press V for the angled top-down overview). Built for **Unity 6000.3.30f1** (URP, Input System only).

What's new in this iteration:

- **Residents you can tell apart.** Rowan, Mabel and Otto have new faces (eyes with highlights, eyebrows, mouths, ears), hair, layered clothes and props, and natural idle, walk and talk animations (breathing, weight shifts, blinking, glancing around, looking at whoever they talk to). Each has a signature work animation that touches the work: Rowan's hammer lands on the hot iron on the anvil (sparks fly from the point of contact), Mabel prunes with shears and binds grafts, Otto writes in his ledger and pushes his glasses up.
- **Name tags** over each resident with their name, role and what they're doing right now (H toggles them).
- **"Yesterday in town"**: each morning a card tells you what each resident did yesterday and what changed (Y shows it again).
- **A second side quest, "Twine for the Grafts"**, built on Mabel's grafting (see below), with a visible outcome whether or not you help.
- **Town Prototype > Update Existing Town Scene** brings a scene made by the first build up to date in place, without touching your HUD layout.
- **F12** in Play Mode saves a 1920x1080 street shot from the Game view plus a same-angle preview of each resident.

## Open it

1. Open the project in Unity 6000.3.30f1 and wait for scripts to compile.
2. Menu bar: **Town Prototype > Generate Playable Scene**.
   This creates `Assets/TownPrototype/Scenes/TownPrototype.unity`, adds it to Build Settings and opens it.
3. Set the Game view to **1920x1080** (or any 16:9) and press **Play**.

The generator is safe to run again. It never touches other scenes, never overwrites existing prefabs or materials, and only rebuilds scene sections whose root object is missing (`[Systems]`, `[Lighting]`, `[Environment]`, `[Story]`, `[Locations]`, `[Residents]`, `Player`, `Main Camera`, `[UI]`). Delete a section root and run it again to rebuild just that part.

## Updating a town scene you already generated

1. Pull this branch and let Unity compile (wait for the spinner in the bottom-right corner to stop).
2. Menu bar: **Town Prototype > Update Existing Town Scene**. It opens `Assets/TownPrototype/Scenes/TownPrototype.unity` (asking to save your current scene first) and, in one undoable pass:
   - rebuilds the generated character prefabs (`Prefabs/Characters/Visual_*.prefab`) and prop prefabs (`Prefabs/Props/Prop_*.prefab`) from the data. The prefab files keep their GUIDs, so every resident's `Visual` and every held prop in the scene updates **in place**. Any prefab you replaced with your own model is left alone (see "Replacing the visuals");
   - gives each resident a `HeldPropsL` (left hand) next to `HeldProps` and adds any props that are missing; nothing is removed;
   - rebuilds the generated anvil, workbench and shop counter at heights the residents can work at, lowers the hoe props that sit on the bench, and replaces the old graft stems with the new `[Story]` section (rose-bed stages, raffia on the hay cart, Otto's ledger, the roses jug and the wool sample);
   - moves the three work spots that changed (`smithy_anvil`, `shop_counter`, `garden_roses`), adds `WorkTarget` points and the new `hay_cart` location. Anchors you moved yourself are kept;
   - adds `UI_NameTags` (as the first child, under everything else) and `UI_MorningReport` to your `HUD Canvas` if they aren't there. **Nothing else in the HUD changes**: your existing HUD objects, their positions, and the prefabs in `Prefabs/UI/` are not modified;
   - adds the `ReviewCapture` component (F12) to `[Systems]/GameManager`;
   - saves the scene and shows a report of what it did.
3. Press Play.

Run it again any time (for example after editing `CharacterVisuals.json`): it updates the same objects in place and doesn't duplicate anything. The one-off changes from the first build (lowering the bench props, removing the old stems) only happen once; section roots record `generatorVersion = 2`.

The F1 panel in an existing scene keeps your layout and so doesn't list the new keys (H, Y, F12). Only **Town Prototype > Rebuild UI Prefabs** would add them, and that resets UI layout edits, so it isn't needed.

**Town Prototype > Capture Apprentice Sample (Gameplay Camera)** renders Rowan outside the workshop through the real gameplay camera rig, once in the 3D view (from where the player starts) and once top-down, and saves two 1920x1080 PNGs to `Assets/TownPrototype/Samples/`.

**Already generated the scene before the 3D view was added?** The camera switches to the 3D view on its own (same script). For the larger ground, hills and woods on the horizon, delete `[Environment]` from the scene and run Generate again. For the updated F1 controls panel, run **Town Prototype > Rebuild UI Prefabs** (this resets UI layout edits).

## Controls (keyboard and mouse)

| Key | Action |
| --- | --- |
| WASD / arrow keys | Move relative to the camera (hold Shift to run) |
| Mouse | Look around (3D view; the cursor is hidden while you play) |
| Mouse wheel / Z, C | Zoom / turn the camera |
| V | Switch between the 3D view and the top-down view |
| Left Alt (hold) | Show the mouse cursor |
| E or F | Talk, pick up, use (sleep at your cottage door, read the notice board) |
| Space / Enter / left click | Continue dialogue |
| 1-4 or click | Choose an answer |
| Esc | Walk away / close |
| J or Tab | Quest log |
| H | Name tags on / off |
| Y | "Yesterday in town" card again |
| F5 / F9 | Save / Load (slot 1) |
| N | Sleep until the next morning (anywhere; playtest shortcut) |
| T | Skip one hour |
| F8 | Restart from Day 1 (the save file is kept) |
| F3 | Debug readout: NPC activities, skills, goals, counters, flags, quest states |
| F1 | Controls panel |
| F12 | Save review pictures (see below) |

Time runs at 2 in-game minutes per real second (07:00 to 23:00 is 8 minutes). Change it on `[Systems]/GameManager`. Time pauses during dialogue.

The cursor comes back automatically for dialogue, the quest log and the F1 panel. In the editor, Esc also releases it; click the Game view to take it back.

### Camera settings

`Main Camera` has the `GameCameraRig` component. Third person: distance (5.5 m, zoom 2.5-9 m), pitch, field of view (55), shoulder offset, mouse sensitivity, and whether mouse look is always on or only while holding the right button. It pulls in instead of passing through walls, and during conversations it swings round to frame you and the resident. Top-down: pitch 48, distance 15, FOV 35. In the top-down view the smithy canopy and shop awning are cut away when you're close (`RoofFader`).

## Editing the UI layout

All HUD pieces are prefabs in `Assets/TownPrototype/Prefabs/UI/`, placed in `[UI]/HUD Canvas` (Canvas Scaler: Scale With Screen Size, reference 1920x1080, match 0.5):

| Prefab | What | Main children to adjust |
| --- | --- | --- |
| `UI_DateDisplay` | Top-left day, time of day, coins | `DayText`, `TimeText`, `CoinsText` |
| `UI_InteractionPrompt` | "[E] Talk to Rowan" | `Panel/KeyBadge`, `Panel/Label` |
| `UI_DialogueWindow` | Bottom dialogue box | `Panel/NameTag`, `Panel/BodyText`, `Panel/Choices` (Vertical Layout Group spacing), `Panel/HintText` |
| `UI_QuestLog` | Tracker (always on) + log (J) | `Tracker/TrackerText`, `LogPanel/LogText` |
| `UI_Toast` | "Saved", "Request accepted" | `Label` |
| `UI_DayTransition` | Fade with "Day 2" | `TitleText`, `SubtitleText` |
| `UI_ControlsHelp` | F1 panel | `Panel/Keys`, `Panel/Actions` |
| `UI_NameTags` | Name, role and current activity over each resident | `TagTemplate` (size, colours), `TagTemplate/Title`, `TagTemplate/Activity`; on the root: `NameTagsView` height above the feet and fade distances |
| `UI_MorningReport` | "Yesterday in town" card each morning | `TitleText`, `BodyText`, `HintText`; `MorningReportView.autoHideSeconds` |

Open a prefab (double-click) and change RectTransform positions, font sizes and line spacing on the `Text` components, or the spacing on layout groups. Regenerating the scene keeps your edits. Only **Town Prototype > Rebuild UI Prefabs** resets them, and it asks first.

## Replacing the visuals

### Where to edit the character visuals

| What | Where |
| --- | --- |
| Shapes, colours, sizes and positions of every part (faces, hair, hats, aprons, collars, belt tools) | `Assets/TownPrototype/Editor/CharacterVisuals.json`. One line per part: `shape` (sphere, box, cylinder, cylinder12, cone, dome, ring, ...), `color`, `pos`/`rot`/`scale` in metres, `group` = the bone it moves with. Then run **Town Prototype > Update Existing Town Scene** (or **Rebuild Character and Prop Prefabs**). |
| The prefabs themselves | `Assets/TownPrototype/Prefabs/Characters/`: `Visual_Apprentice` (Rowan), `Visual_Gardener` (Mabel), `Visual_Shopkeeper` (Otto), `Visual_Player`. Double-click to open them in Prefab Mode. |
| Held props (hammer, tongs, file, shears, trowel, quill, roses, wool, raffia, ...) | `Assets/TownPrototype/Prefabs/Props/Prop_*.prefab`, built by `TownAssets.PropPrefab` in `Editor/TownAssets.cs`. A child named `Contact` marks the point that touches the work; a child named `Snip` is the moving shear blade. |
| Which prop is in which hand for each activity, the name-tag text | `Scripts/Runtime/Game/ActivityCatalog.cs` (`HeldPropFor`, `LeftPropFor`, `CarryWhileWalking`, `Label`) |

To swap in your own model, either open the `Visual_*` prefab and replace its contents, or replace the `Visual` child of a resident in `[Residents]` with your own prefab. Remove the `GeneratedVisual` component from a prefab you've edited by hand and the update command will never overwrite it (prefabs whose meshes and materials aren't the generated ones are recognised as yours automatically).

### Where to edit the animations

All animation is procedural, in `Assets/TownPrototype/Scripts/Runtime/Game/CharacterVisual.cs`:

- `ComputeBasePose` has one `case` per `AnimMode` (Idle, Walk, Talk, Hammer, File, Dig, Prune, Graft, Ledger, Post, Sweep, Water, Read, Worried, Proud, Carry, Eat, Hoe) with the angles of the body, head, arms and legs over time. The signature work animations are `Hammer` (Rowan), `Prune` and `Graft` (Mabel) and `Ledger` (Otto).
- Work animations reach for the location's work target: each `LocationAnchor` (`[Locations]/Loc_*`) can have a child `WorkTarget` (the anvil face, a rose stem, the ledger page). `SolveArm` aims the arm so the prop's `Contact` lands exactly on it at the moment of contact, and `UpdateReach` lets the resident take a small step if it's out of reach. Move a `WorkTarget` in the scene to change where they work.
- `ContactPulse` fires at each contact; `ActivityEffect` (on the anvil) turns it into sparks. The forge glow and spark light are on `[Environment]/Smithy/Forge` and `.../Anvil`.
- Blinking, eyebrows and the talking mouth use the face parts named `EyeL`, `EyeR`, `BrowL`, `BrowR`, `Mouth`.
- `ActivityCatalog.ModeFor` picks the animation for each schedule activity.

For your own rigged models: keep child transforms named `Rig_Body`, `Rig_Head`, `Rig_ArmL`, `Rig_ArmR`, `Rig_LegL`, `Rig_LegR`, `Socket_HandR` and `Socket_HandL` to keep the procedural animation and props, **or** add an Animator. `CharacterVisual` then only sets `Speed` (float) and `Activity` (int, the `AnimMode` number) if those parameters exist, and still keeps the props in the hands.

## The side quests

### Wood for the Hoe (Rowan)

- **Day 1** Rowan, the blacksmith's apprentice, starts the day sweeping outside the workshop and tells you he's learning to repair tools while Master Bram is away. From 08:00 he practises at the anvil (hammer on hot iron, sparks) and the woodpile shrinks with every hour of practice.
- **Day 2** The wood is gone. His "repair Mabel's hoe" goal becomes blocked overnight, and the local rules turn that into a request. Talk to him to accept, decline, or walk away. Otto at the shop gives a clue: offcuts behind the festival stage in the square.
- **Day 3, if you brought the wood** Rowan is outside the smithy showing off the repaired hoe (pale ash handle), pale ash logs are on the woodpile and a finished-repair note is on the bench. Before lunch he carries the hoe to Mabel, who works with it all afternoon (and leans it on her fence in the evening).
- **Day 3, if you didn't** (declined, walked away, or kept the wood) Otto stepped in overnight. At 07:00 Rowan is at Otto's shop; at 08:00 three of Otto's crates disappear from the shop front and a pile of crate slats appears in the workshop, with glued slats clamped on the bench. Rowan works at the bench all day and late into the evening: the repair is delayed.

### Twine for the Grafts (Mabel)

- **Day 1** Mabel waters and weeds in the morning, practises grafting cuts at the rose bed in the afternoon (shears, snipping) and studies her grafting book on the garden bench in the evening (the green book lies on the bench the rest of the time). Her practice uses up her last raffia; she tells you so if you talk to her in the evening.
- **Day 2** Her real grafts are cut and waiting under damp cloths. She worries over them, then walks to Otto's shop at 09:00 to ask for twine (Otto steps out to meet her; he has none until the bridge reopens). Talk to her for the request. Otto's second line is the clue: a spare bundle of raffia hangs off the back of the hay cart by Rowan's cottage.
- **Day 3, if you brought the raffia** She bound the grafts straight away (you see her doing it, raffia in hand). Overnight all three take: three pink-on-white rose bushes bloom in the bed. At 09:00 she carries a bouquet to Otto, and from then on a jug of her roses stands on Otto's counter. Her and Otto's dialogue is about the roses.
- **Day 3, if you didn't** (declined, walked away, or kept the raffia) She made do with her own knitting wool. Wool stretches in the night dew: only one graft takes. You find one blooming bush, two drooping scions with sagging red wool, and her fresh re-cuts. She spends the day redoing them (wool in hand), and at 17:00 takes the wool to Otto to order proper grafting twine; after that the wool sample and the order slip lie on his counter. Her and Otto's dialogue is about the failed grafts and the order.

The two quests are independent; you can help with both, either, or neither. Every combination is covered by the tests. Every morning the "Yesterday in town" card sums up what changed.

## Review pictures (F12)

1. Set the Game view's resolution to **1920x1080** (Game tab > resolution dropdown > + > Fixed Resolution 1920x1080).
2. Press Play, walk to where you want the street shot, and press **F12**.
3. It saves to `<project folder>/Captures/Review_<date-time>/`:
   - `Street_GameView_1920x1080.png`: the Game view exactly as you see it, HUD included;
   - `Preview_rowan_3DView.png`, `Preview_mabel_...`, `Preview_otto_...` (and `_TopDown`): each resident steps onto the same spot of the street in front of Rowan's cottage, idle, and is photographed from the same angle (4.2 m away, like the gameplay camera) in the same light. The clock stops while it works;
   - `Residents_Lineup_3DView.png` and `Residents_Lineup_TopDown.png`: all three side by side at normal gameplay distance (about 6 m) in the 3D view and in the V view.
   Everyone goes back to their schedule afterwards.

`Docs/Preview/Iteration2/` in the repository has software previews of the same shots (made outside Unity: no shadows or post-processing).

## How it's put together

```
Scripts/Runtime/Core      Engine-independent game rules (the game owns these)
  WorldState.cs           Everything that's saved: day, time, residents (skills, relationships,
                          memories, goals), quests, flags, counters, inventory, news
  TownDatabase.cs         Handcrafted data: residents, schedules (with per-hour effects),
                          places, items, overnight rules, main quests
  WorldSimulation.cs      Clock, hourly ticks (runs whether or not you're nearby), overnight
  QuestSystem.cs          Quest states, deadlines, rewards (coins from tier), expiry/fallbacks
  Conditions.cs/Effects.cs  The small rule language used by schedules, templates and quests
  GameSession.cs          Facade used by both the scene and the tests
  SaveSystem.cs           JSON saves in Application.persistentDataPath/TownPrototype/
Scripts/Runtime/Content   Replaceable content generation
  IWorldContentProvider   Suggests dialogue, news and quests from a world snapshot
  LocalRuleContentProvider  Offline rules + Resources/TownPrototype/DialogueTemplates.json
  SuggestionValidator     Checks every suggestion before the game accepts it
Scripts/Runtime/Game, UI  MonoBehaviours that present the world: NpcAgent (movement, props, who to look at),
                          CharacterVisual (procedural animation), ActivityCatalog, ActivityEffect, name tags,
                          morning report, ReviewCapture (F12)
Editor/                   TownSceneBuilder (Generate), TownSceneUpdater (Update Existing Town Scene),
                          TownEnvironment, TownStory (work furniture and the [Story] section), TownAssets
                          (character and prop prefabs), UiPrefabs, LowPolyMesh
Tests/Editor/             EditMode tests for the whole quest, both outcomes, save/load
```

### Plugging in an AI provider later

Implement `IWorldContentProvider` and set `GameManager.Instance.Session.Primary = new YourProvider();`. Your provider receives a deep copy of `WorldState` and returns suggestions. It must mention characters, items and places with tokens (`{npc:mabel}`, `{item:ash_wood}`, `{loc:square_stage}`), base quests on a real NPC goal (`sourceGoal`), and leave time, skills, quest state, rewards and saves to the game. `SuggestionValidator` rejects anything that references unknown characters, locations or items, uses a condition that doesn't parse or isn't true right now, or reaches into game-owned state (coins, items, skills, flags like `hoe_repaired`). Rejected suggestions fall back to the local rules, so the game always stays playable.

New in this iteration, and open to providers the same way: a quest suggestion can carry `expireNote`, the quest-log line shown if the town resolves the request without the player, and quest and rule effects can write `diary:npc:text` lines, which feed "Yesterday in town" (dialogue can't). When nobody helps, the local rules look up `TownDatabase.SubstituteSources`: a neighbour's spare material (Otto's crates for Rowan) or the resident's own, worse material (`selfSubstitute`, Mabel's wool). The overnight rules then decide how well that went. Conditions can test what a resident is doing right now with `doing:mabel.ask_otto`.

Dialogue lines can be edited in `Resources/TownPrototype/DialogueTemplates.json` without touching code (**Town Prototype > Validate Dialogue Templates** checks them).

## Verifying the outcomes

**Automated (about 30 seconds):** Window > General > Test Runner > EditMode > Run All.

- `SideQuestFlowTests` (Wood for the Hoe, unchanged expectations): the helped, declined, walked-away and kept-the-wood paths, and save/load round trips of each.
- `GraftingStoryTests` (Twine for the Grafts): Day 1 practice and study, Day 2 request and Otto's clue, both Day 3 outcomes (helped; declined, walked away, kept the raffia), what Mabel carries and where she goes, Otto's lines, the "Yesterday in town" lines, both quests helped together, save/load of each outcome and mid-Day 2, and data checks (every scheduled activity has an animation, props and a name-tag label; every effect and condition is valid).
- `SuggestionValidatorTests`: the AI-ready content checks.

From a Windows command prompt:

```
"C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe" -batchmode -projectPath "<path to project>" -runTests -testPlatform EditMode -testResults "%CD%\TownPrototypeTests.xml"
```

### Windows playtest steps

Start each run from the generated or updated scene, Game view at 1920x1080. N sleeps to the next morning, T skips an hour, F3 shows activities, flags, counters and quest states.

**1. Both helped**
1. Day 1: talk to Rowan outside the smithy (E). Press T twice: he hammers at the anvil; the hammer meets the hot iron and sparks fly at each strike. Walk through Mabel's garden gate (south side of the street, west end): press T until 13:00 and watch her snip practice cuts with her shears; press T until 18:00 and she reads on the garden bench. Otto writes in his ledger at the shop counter from 08:00 and pushes his glasses up now and then.
2. Press N. Day 2: read the "Yesterday in town" card (Y shows it again). Talk to Otto twice: the first line is the ash clue, the second the raffia clue.
3. Talk to Rowan, choose "I'll find you some wood." Behind the festival stage in the square, press E on the pale offcuts. Bring them to Rowan: "Here, it's for the hoe."
4. Talk to Mabel, choose "I'll find you some twine." Go to the hay cart between Rowan's cottage and the smithy, press E on the raffia bundle. Bring it to Mabel: "Here, for the grafts." She goes to the rose bed and binds the grafts, raffia in her left hand.
5. Press N. Day 3: the card mentions the ash handle and the bloomed grafts. Three pink-on-white rose bushes in the bed; Rowan shows off the hoe outside the smithy. Press T twice: at 09:00 Mabel walks to Otto's with a bouquet; from 10:00 a jug of roses stands on his counter. Talk to Mabel and Otto (twice each). At 12:00 Rowan has taken the hoe to Mabel.
6. Press F5, F8 (restart to Day 1), then F9: you're back on Day 3 at the same time, roses in the bed and on the counter, both quests "done", same coins (30). F3 confirms.

**2. Neither helped**
1. F8. Press N. Day 2: talk to Rowan and choose "Sorry, I can't right now"; talk to Mabel and choose "Sorry, I can't today" (or press Esc on either to walk away).
2. Press N. Day 3: the card says Rowan agreed to use Otto's crate slats and Mabel bound her grafts with wool, and only one took. The bed has one blooming bush and two drooping grafts with red wool. Mabel redoes them at the rose bed with a ball of wool in her hand; she does not go to Otto's at 09:00. Rowan is at the shop at 07:00; press T: at 08:00 crates leave the shop and slats appear in the workshop.
3. Press T until 17:00: Mabel walks to Otto's carrying the wool to order twine. After 17:00 the wool and an order slip lie on Otto's counter. Talk to Mabel and Otto (twice each).
4. F5, F8, F9 restores Day 3 with both quests "resolved without you", the bed and the counter as they were.

**3. Mixed** (one helped, one not) works the same way; for example help Rowan but not Mabel: Day 3 has the hoe story and the wool story, and Mabel hoes with her mended hoe in the afternoon instead of regrafting.
