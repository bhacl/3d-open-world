# Preview renders (not from Unity)

These were made outside Unity with a small software renderer, from the same character data
(`Assets/TownPrototype/Editor/CharacterVisuals.json`), smithy dimensions and gameplay-camera math
(`TopDownCameraRig.ComputePose`: pitch 48, FOV 35, distance 15 and 7) used by the generator, at 07:00 on Day 1.
There are no shadows, tonemapping or bloom, so the real thing looks softer and warmer.

For the real frames, run **Town Prototype > Capture Apprentice Sample (Gameplay Camera)** in Unity;
it writes `Assets/TownPrototype/Samples/ApprenticeSample_*.png`.
