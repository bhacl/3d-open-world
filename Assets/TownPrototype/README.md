# Town Prototype — first playable build

A warm low-poly countryside street with three residents who live their own days, one fully playable side quest, three in-game days, and save/load. Played from a third-person 3D camera (press V for the angled top-down overview). Built for **Unity 6000.3.30f1** (URP, Input System only).

## Open it

1. Open the project in Unity 6000.3.30f1 and wait for scripts to compile.
2. Menu bar: **Town Prototype > Generate Playable Scene**.
   This creates `Assets/TownPrototype/Scenes/TownPrototype.unity`, adds it to Build Settings and opens it.
3. Set the Game view to **1920x1080** (or any 16:9) and press **Play**.

The generator is safe to run again. It never touches other scenes, never overwrites existing prefabs or materials, and only rebuilds scene sections whose root object is missing (`[Systems]`, `[Lighting]`, `[Environment]`, `[Locations]`, `[Residents]`, `Player`, `Main Camera`, `[UI]`). Delete a section root and run it again to rebuild just that part.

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
| F5 / F9 | Save / Load (slot 1) |
| N | Sleep until the next morning (anywhere; playtest shortcut) |
| T | Skip one hour |
| F8 | Restart from Day 1 (the save file is kept) |
| F3 | Debug readout: NPC activities, skills, goals, counters, flags, quest states |
| F1 | Controls panel |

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

Open a prefab (double-click) and change RectTransform positions, font sizes and line spacing on the `Text` components, or the spacing on layout groups. Regenerating the scene keeps your edits. Only **Town Prototype > Rebuild UI Prefabs** resets them, and it asks first.

## Replacing the visuals

Characters are placeholder prefabs in `Assets/TownPrototype/Prefabs/Characters/`: `Visual_Apprentice` (navy shirt, brown apron, hammer at the belt), `Visual_Gardener` (wide straw hat, pale green apron), `Visual_Shopkeeper` (round glasses, brick-red vest) and `Visual_Player`. They are about three heads tall, built from `Editor/CharacterVisuals.json`.

Each resident in `[Residents]` has a child named `Visual` that is a prefab instance. To swap a model, replace that child with your own prefab. Animation comes from `CharacterVisual`:

- Keep child transforms named `Rig_Body`, `Rig_Head`, `Rig_ArmL`, `Rig_ArmR`, `Rig_LegL`, `Rig_LegR` and `Socket_HandR` to keep the procedural animation and held props, **or**
- Add an Animator. `CharacterVisual` then only sets `Speed` (float) and `Activity` (int, see `AnimMode`) if those parameters exist.

Held props (`Prop_Hammer`, `Prop_Broom`, `Prop_Hoe`, ...) live in `Prefabs/Props/` and are shown by activity (`ActivityCatalog.cs`).

## The side quest: Wood for the Hoe

- **Day 1** Rowan, the blacksmith's apprentice, starts the day sweeping outside the workshop and tells you he's learning to repair tools while Master Bram is away. From 08:00 he practises at the anvil (sparks, hammering) and the woodpile shrinks with every hour of practice.
- **Day 2** The wood is gone. His "repair Mabel's hoe" goal becomes blocked overnight, and the local rules turn that into a request. Talk to him to accept, decline, or walk away. Otto at the shop gives a clue: offcuts behind the festival stage in the square.
- **Day 3, if you brought the wood** Rowan is outside the smithy showing off the repaired hoe (pale ash handle), pale ash logs are on the woodpile and a finished-repair note is on the bench. Before lunch he carries the hoe to Mabel, who works with it all afternoon (and leans it on her fence in the evening).
- **Day 3, if you didn't** (declined, walked away, or kept the wood) Otto stepped in overnight. At 07:00 Rowan is at Otto's shop; at 08:00 three of Otto's crates disappear from the shop front and a pile of crate slats appears in the workshop, with glued slats clamped on the bench. Rowan works at the bench all day and late into the evening: the repair is delayed. Everyone's dialogue reflects it.

Other things happening on their own: Mabel studies grafting every evening and the grafted roses bloom on Day 3; Otto and Mabel visit each other and pass on rumours; Otto checks on Rowan on Day 2 evening.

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
Scripts/Runtime/Game, UI  MonoBehaviours that present the world (NPC movement, props, HUD)
Editor/                   The generator, UI/character builders, sample capture
Tests/Editor/             EditMode tests for the whole quest, both outcomes, save/load
```

### Plugging in an AI provider later

Implement `IWorldContentProvider` and set `GameManager.Instance.Session.Primary = new YourProvider();`. Your provider receives a deep copy of `WorldState` and returns suggestions. It must mention characters, items and places with tokens (`{npc:mabel}`, `{item:ash_wood}`, `{loc:square_stage}`), base quests on a real NPC goal (`sourceGoal`), and leave time, skills, quest state, rewards and saves to the game. `SuggestionValidator` rejects anything that references unknown characters, locations or items, uses a condition that doesn't parse or isn't true right now, or reaches into game-owned state (coins, items, skills, flags like `hoe_repaired`). Rejected suggestions fall back to the local rules, so the game always stays playable.

Dialogue lines can be edited in `Resources/TownPrototype/DialogueTemplates.json` without touching code (**Town Prototype > Validate Dialogue Templates** checks them).

## Verifying both Day 3 outcomes

**Automated (about 20 seconds):** Window > General > Test Runner > EditMode > Run All. `SideQuestFlowTests` plays the quest end to end for the helped, declined, walked-away and kept-the-wood paths, and round-trips each through a save file. From a terminal:

```
"C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe" -batchmode -projectPath "<path to project>" -runTests -testPlatform EditMode -testResults "%CD%\TownPrototypeTests.xml"
```

**In play mode, helped path:**
1. Day 1: talk to Rowan outside the smithy (E). Press T once or twice and watch him hammer at the anvil.
2. Press N. Day 2: Rowan stands by the empty woodpile. Talk to Otto at the shop for the clue, then to Rowan and choose "I'll find you some wood."
3. In the square, go behind the festival stage and press E on the pale offcuts. Bring them to Rowan and choose "Here, it's for the hoe."
4. Press N. Day 3: Rowan holds the repaired hoe outside the smithy. Talk to him and look at the woodpile and bench.
5. Press F5, then F8 (restart to Day 1), then F9. You're back on Day 3 with the same date, Rowan's progress and the "Helped" outcome. F3 shows the details.

**Not helped:** F8 to restart, N to Day 2, talk to Rowan and choose "Sorry, I can't right now" (or press Esc). Press N. Day 3: Rowan is at Otto's shop. Press T: at 08:00 three crates leave the shop, crate slats appear in the workshop, and Rowan works at the bench. F5, F8, F9 restores it.
