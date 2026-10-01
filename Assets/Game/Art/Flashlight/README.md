# Industrial flashlight

Original procedural model authored for Last Signal by `FlashlightSetup`.
No external model, texture, audio, or new UPM package was downloaded for this feature.

The model reuses the project's Blue Painted Metal, Grip Rubber and Exposed Brushed Steel materials.
The two LED materials use URP/Lit; a full front lens has HDR emission when switched on.
Four small 16-bit meshes have UVs, normals and tangents.
Physical size: approximately 29 cm long, 9 cm head diameter, 5.8 cm ribbed grip diameter; mass 0.35 kg.
One Spot Light, default shadows None. Optional hard-shadow experiment uses a custom 256 resolution;
the Mobile URP profile must also support additional-light shadows for that option to render.

Prefab: `Assets/Game/Prefabs/Industrial flashlight.prefab`.
Scene setup: `Last Signal > Build Flashlight and Dark Power State` (rebuilds this feature's own root).
Focused simulated-input checks: `Last Signal > Verify Flashlight in Play Mode`.
There is no belt holster. Lost and manually recalled torches return to the same start stand;
held torches cannot be recalled. Grip contact points are mirrored onto the handle surface for the gloves.
Configure left/right grip position and rotation on `FlashlightGrabInteractable`, ambient/light levels and
startup timings on `StationPowerSequence`, beam on its Light, and recovery timeout/bounds on `HandheldFlashlight`.
Two original deterministic 90 ms PCM switch clips are authored by the generator and played in 3D
through `StationAudioVoice` (Effects), respecting existing station sound settings.
World lettering uses matte URP lighting, including the moving spot, instead of an unlit text shader.
Emergency visibility has been raised for arm's-length navigation and the start stand: ambient
(.065, .080, .10), existing repair light .25 and directional fill .014, with pre-power reflections still zero.
No extra light was added. Main powered levels and flashlight settings are unchanged.
Focused captures and desktop Play evidence are written to `Artifacts/FlashlightRepair`.
Quest hand tracking/controller fit, black levels, audio perception and GPU cost still need device testing.
