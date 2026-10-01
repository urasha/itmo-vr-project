# Industrial flashlight

Original procedural model authored for Last Signal by `FlashlightSetup`.
No external model, texture, audio, or new UPM package was downloaded for this feature.

The model reuses the project's Blue Painted Metal, Grip Rubber and Exposed Brushed Steel materials.
The two LED materials use URP/Lit. Four 16-bit meshes total 1432 triangles, with UVs, normals and tangents.
Physical size: approximately 29 cm long, 9 cm head diameter, 5.8 cm ribbed grip diameter; mass 0.35 kg.
One Spot Light, default shadows None. Optional hard-shadow experiment uses a custom 256 resolution;
the Mobile URP profile must also support additional-light shadows for that option to render.

Prefab: `Assets/Game/Prefabs/Industrial flashlight.prefab`.
Scene setup: `Last Signal > Build Flashlight and Dark Power State` (rebuilds this feature's own root).
Focused simulated-input checks: `Last Signal > Verify Flashlight in Play Mode`.
Configure side/offset/height/capture/yaw delays on `Flashlight belt holster`, brightness and startup timings
on `StationPowerSequence`, beam on its Light component, and recovery timeout/bounds on `HandheldFlashlight`.
