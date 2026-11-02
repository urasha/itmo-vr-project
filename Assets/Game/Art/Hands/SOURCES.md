# Engineer glove source and attribution

The active scene uses **Valve VR slim gloves**: separate, anatomically left/right skinned models with fabric, leather, stitching, protective panels and a wrist strap. Each model has **4,899 triangles**, one skinned renderer and one shared URP/Lit material. There is no negative-scale mirroring.

Source: [ValveSoftware/steamvr_unity_plugin](https://github.com/ValveSoftware/steamvr_unity_plugin), commit `056c82369d78f253af8cefcae9b289efd69bd960`, retrieved 2026-10-17. Original files:

- `Assets/SteamVR/Models/vr_glove_left_model_slim.fbx`
- `Assets/SteamVR/Models/vr_glove_right_model_slim.fbx`
- `Assets/SteamVR/Models/Materials/vr_glove_color.jpg`
- `Assets/SteamVR/Models/Materials/vr_glove_normal.png`

Copyright (c) Valve Corporation. BSD 3-Clause terms are preserved in [Valve/LICENSE.txt](Valve/LICENSE.txt). Retain that notice, conditions and disclaimer with redistributions. Valve also explicitly permits using the example glove models in products in its [official introduction](https://valvesoftware.github.io/steamvr_unity_plugin/articles/intro.html).

Only the FBX models, textures and license were imported. No SteamVR/OpenVR runtime, input package or vendor DLL was added. The project keeps its existing OpenXR, XRI, tracked controllers, palm anchors, haptics and teleportation. Modifications: per-hand wrist orientation/scale, URP material, local finger-axis adaptation, and a padded-palm connector grasp. The source FBX/texture pixels are unchanged.

Texture budget: one 1024px sRGB color map and one linear normal map, mipmaps, Android ASTC 6x6 / 4x4. Normal strength 0.7, metallic 0.03, smoothness 0.24. The two gloves share their material and textures; no additional hand colliders or real-time shadow casters are used.

`Last Signal > Build Engineer Gloves` reproduces the visuals while retaining existing palm-anchor objects and interaction settings. Pose settings are on `EngineerGlovePose`; wrist and size calibration are on `ControllerHandAlignment`. `Tools/GlovePreview.cs` renders the actual scene models for visual review.

The earlier user-supplied `Source/Lowpoly_Hand.fbx` is retained as an unused source asset: **Lowpoly Glove (Rigged)**, Andrewociones, Creative Commons Attribution (CC BY), https://sketchfab.com/3d-models/lowpoly-glove-rigged-4426fdf19d8247c99fe1e94c59a2a2c2 . It is no longer the scene hand model; its source attribution remains here.
