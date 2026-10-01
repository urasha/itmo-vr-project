# Engineer glove source and attribution

**Used model:** Lowpoly Glove (Rigged), Andrewociones, Creative Commons Attribution
(CC BY): https://sketchfab.com/3d-models/lowpoly-glove-rigged-4426fdf19d8247c99fe1e94c59a2a2c2

The user supplied `Source/Lowpoly_Hand.fbx`. Unity imports one skinned glove
with 920 triangles and 20 finger bones. The scene uses two instances of that
mesh; the left hand is mirrored because the supplied FBX contains one hand.
Changes for this project: Unity scale and wrist orientation, dark graphite URP
Lit material, controller-driven finger poses. No imported lights, cameras, or
collision shapes are used. Keep this attribution with the project when sharing
or distributing it.

The source FBX is kept intact. `Last Signal > Build Engineer Gloves` updates
both visual-only children of the existing tracked XR controllers without
replacing their input, interactors, rays, haptics or teleportation components.
