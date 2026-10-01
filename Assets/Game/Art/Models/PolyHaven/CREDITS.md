# Imported industrial models

Downloaded from Poly Haven on 2026-09-30. Poly Haven publishes its assets under CC0: https://polyhaven.com/license. The FBX, Diffuse, OpenGL normal, and AO/roughness/metallic files were downloaded through the official asset API and checked against the published MD5 checksums.

| Asset | Author | Source | Imported maps | Scene use |
| --- | --- | --- | --- | --- |
| Utility Box 02 | James Ray Cock | https://polyhaven.com/a/utility_box_02 | 1K | Retained source asset; replaced in the spare module cabinet by project-authored solid geometry |
| Tool Cart | Savva Zakharov | https://polyhaven.com/a/tool_cart | 1K | Power workbench visual |
| Ammo Box | DanKit | https://polyhaven.com/a/ammo_box | 2K | Paired steel cell housings on each existing module |
| Power Box 01 | Rico Cilliers (model and textures), Yann Kervran (rig) | https://polyhaven.com/a/power_box_01 | 2K | Station breaker bank beside the existing puzzle panel |

All four assets are CC0 and may be modified and included in the game. The ammo box's ammunition stencil is intentionally replaced with the project's blue painted metal color map; its original geometry, normal map, and roughness/metallic data are retained. The model was chosen for its compact rugged steel housing and physical handles. The cabinet's former split mesh lacked internal surfaces and closed cut boundaries. On 2026-10-01 its scene geometry was replaced with project-authored closed enclosure and door meshes; the imported FBX remains unchanged. The breaker bank is baked into a static mesh for mobile rendering.

Generated `*_URP_MetalSmooth_*.png` maps pack metallic into red and inverted roughness into alpha for URP Lit. Original ARM files remain as licensed source files but are not sampled by the game materials. Android import caps are 1K or 2K, ASTC 6x6 for color/masks and ASTC 4x4 for normals; mipmaps, trilinear filtering, and anisotropy 4 remain enabled. No colliders from the downloaded models are used. Existing simple colliders and XRI components remain on the interactive scene objects.
