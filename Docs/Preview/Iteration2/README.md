# Second-iteration previews (software renders, not Unity)

Made in the cloud without Unity by a small software rasteriser that reads the same data the generator uses:
`Assets/TownPrototype/Editor/CharacterVisuals.json`, the prop shapes in `TownAssets.PropPrefab`, the work furniture and
rose-bed stages in `TownStory`, and the pose maths of `CharacterVisual` (including the arm solver that puts the hammer's
contact point on the anvil). No shadows, tonemapping or bloom, so Unity's URP frames look softer and warmer.

| File | What |
| --- | --- |
| `Street_3DView_1920x1080.png` | Default third-person view from where the game starts, Day 1 afternoon: Rowan hammering at the anvil, Otto at his ledger, with a mock-up of the new name tags |
| `Preview_<rowan/mabel/otto>_3DView.png` | Each resident on the same spot of the street, same camera angle (4.2 m, like the gameplay camera) and light, idle |
| `Preview_<rowan/mabel/otto>_TopDown.png` | The same, in the top-down (V) view: pitch 48, distance 15, FOV 35 |
| `Residents_Lineup_3DView.png`, `Residents_Lineup_TopDown.png` | All three side by side at normal gameplay distance |
| `WorkAnimations_KeyFrames.png` | Rowan's strike at the moment of contact and at the top of the swing, Mabel pruning with shears, Otto writing in the ledger |
| `Mabel_PruneAndGraft.png` | Mabel pruning, and binding a graft with raffia (Day 2, helped) |

For the real thing, press F12 in Play Mode (see the Town Prototype README, "Review pictures").
