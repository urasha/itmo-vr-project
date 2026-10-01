# Solid service cabinet

The previous Utility Box 02 visual was split by triangle position into a fixed shell and a moving front. This left open boundaries (714 on the shell and 338 on the door), without inner walls or cut caps. Its materials were opaque, with ordinary back-face culling. The separate door lining was on the exterior side of the door, so it could not repair the missing inner face.

`CabinetConstructionPass` replaces those visuals and removes the old linings. It generates a single closed enclosure mesh with outer walls, inner walls, back, floor, ceiling and front rim, plus a closed recessed door. Each has 28 triangles. The existing storage shelf is a separate solid panel matching its simple collider. Materials use the project's existing URP palette and PBR textures.

The retained cabinet, hinge, door, handle and shelf objects keep their gameplay identities. The enclosure is 0.94 m wide, 1.18 m high and 0.62 m deep; the door is 0.90 m wide, 1.15 m high and 0.045 m thick. Opening remains manually controlled, limited to 105 degrees. No decorative MeshColliders are saved in the scene.

## Editor commands

- `Last Signal > Models > Rebuild Solid Service Cabinet`: rebuild and save the current Prototype scene, without duplicate visual layers.
- `Last Signal > Verify Solid Cabinet in Play Mode`: check welded topology and front-facing inner surfaces, render closed/30/60/105 degree and side/interior views, then exit Play Mode. Results: `Artifacts/CabinetRepair`.

The hand and power puzzle regression checks also passed after this replacement: both simulated XRI hands opened and closed the cabinet and carried the stored module; incorrect modules were rejected, the correct module locked, recovery and station feedback worked. These Editor checks do not replace a Quest headset test of hand ergonomics, door motion and close-up visibility.
