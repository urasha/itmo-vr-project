# Mounted fluorescent lights

- Source: https://polyhaven.com/a/mounted_fluorescent_lights
- Author: Ulan Cabanilla
- License: CC0, https://polyhaven.com/license and https://creativecommons.org/publicdomain/zero/1.0/
- Downloaded 2026-10-01 through the official Poly Haven API, with a descriptive User-Agent. File URLs and verified MD5 checksums are in `download-manifest.json`.
- Imported: FBX plus 1K Diffuse, OpenGL normal, ARM and Emission maps. Only source variant `a` is used (1,496 triangles); original FBX retains all variants. The material uses original diffuse/normal and an ARM-derived URP metallic/smoothness map. The tubes use the existing opaque cyan emissive material, so no transparent glass, additional realtime lights or new lighting logic is introduced.
- Adaptation: source coordinates baked to meters, no nonuniform stretching; paired/triple strips fitted to project-authored folded chassis and mounting saddles. Eight strip instances are combined by material. Existing work light, emergency light and sound objects remain unchanged.
- Android: 1K cap, ASTC 6x6 color/masks, ASTC 4x4 normal, mipmaps on, trilinear filtering, anisotropy 4; source ARM is not readable at runtime. Unused original emission and ARM maps remain source files.

Floor hatch, quarter-turn fastener, beacon guard and stock tray lip meshes are authored in this project. Their PBR materials reuse the licensed sets recorded in `Assets/Game/Art/Textures/PolyHaven/CREDITS.md` (Rob Tuytel: metal plate / blue painted metal; Amal Kumar: rubber tiles). Those assets are also CC0. No external floor geometry or unknown-license assets are included.
