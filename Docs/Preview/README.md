# Preview renders (not from Unity)

These were made outside Unity with a small software renderer, from the same character data
(`Assets/TownPrototype/Editor/CharacterVisuals.json`), smithy dimensions and gameplay-camera math
(`GameCameraRig`: 3D view pitch 18, FOV 55, distance 5.5 behind the player; top-down pitch 48, FOV 35, distance 15 and 7)
used by the generator, at 07:00 on Day 1. `ApprenticeSample_Preview_3DView.png` is the default 3D view from where the player starts.
There are no shadows, tonemapping or bloom, so the real thing looks softer and warmer.

For the real frames, run **Town Prototype > Capture Apprentice Sample (Gameplay Camera)** in Unity;
it writes `Assets/TownPrototype/Samples/ApprenticeSample_*.png`.
