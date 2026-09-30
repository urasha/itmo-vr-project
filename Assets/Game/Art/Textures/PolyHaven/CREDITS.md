# Poly Haven textures in Last Signal

These four texture sets were downloaded from Poly Haven on 2026-09-30. Poly Haven states that **all its texture assets are CC0**: <https://polyhaven.com/license>. Attribution is not required, but the artists and sources are recorded here.

| In-project set | Author | Source | Downloaded resolution | Physical width | Use |
| --- | --- | --- | --- | --- | --- |
| `blue_metal_plate` | Rob Tuytel | <https://polyhaven.com/a/blue_metal_plate> | 2K | 2.5 m | dark painted wall and hull metal |
| `metal_plate` | Rob Tuytel | <https://polyhaven.com/a/metal_plate> | 1K | 0.5 m | diamond plate floor |
| `metal_plate_02` | Rob Tuytel | <https://polyhaven.com/a/metal_plate_02> | 2K | 2 m | worn technical panels and worktop |
| `rubber_tiles` | Amal Kumar | <https://polyhaven.com/a/rubber_tiles> | 1K | 2 m | dark rubber details |

For each set, the original downloaded maps are `Diffuse` (sRGB), `nor_gl` (OpenGL tangent-space normal), and `arm` (linear AO/roughness/metallic), as JPEG files. Exact file URLs and MD5 checksums are published by Poly Haven at `https://api.polyhaven.com/files/<set-id>`; downloads were checked against those MD5 values. The `*_URP_MetalSmooth.png` file is generated in Unity from the ARM map: metallic comes from blue and smoothness is one minus green roughness. AO is not sampled in the Quest material to avoid an extra texture fetch. No displacement maps are used.

Unity imports color and mask maps with Android ASTC 6x6 and normal maps with ASTC 4x4. Mipmaps remain enabled, with trilinear filtering and anisotropy 4. Source texture resolution is capped at the downloaded 1K or 2K size; no 4K maps are included. Material tiling follows the physical source width because the scene's authored meshes use two UV units per meter. The table finish is a thin visual child of the original table; it has no collider.
