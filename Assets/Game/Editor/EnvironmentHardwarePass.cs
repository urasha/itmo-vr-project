using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastSignal.Game.Editor
{
    /// <summary>Visual replacement only: existing physics, lighting events and audio remain on their original objects.</summary>
    public static class EnvironmentHardwarePass
    {
        const string RootName = "Station finished hardware";
        const string Art = "Assets/Game/Art/";
        const string Folder = Art + "Meshes/Hardware";
        const string Source = Art + "Models/PolyHaven/mounted_fluorescent_lights/mounted_fluorescent_lights_";
        static Transform root;
        static Material paint, steel, rubber, deck;

        [MenuItem("Last Signal/Models/Finish Floor and Light Hardware")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode first.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var previous = GameObject.Find(RootName); if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            root = new GameObject(RootName).transform;
            paint = Mat("PBR Blue Painted Metal"); steel = Mat("PBR Worn Service Panel");
            rubber = Mat("PBR Dark Rubber"); deck = Mat("PBR Diamond Steel");
            // Names are the retained authorship markers of the old combined geometry.
            var markers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.name == "Deck latch" || r.name == "Overhead light housing" || r.name == "Overhead diffuser").ToArray();
            RemoveBatchedVisuals(markers);
            foreach (var latch in markers.Where(r => r.name == "Deck latch")) FloorLatch(latch.transform.position);
            foreach (var p in new[] { new Vector3(1.45f, 0, -1.20f), new Vector3(.5f, 0, -5.1f) }) Hatch(p);
            var material = ImportLampMaterial();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "FBX_1k.fbx");
            var source = model.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "mounted_fluorescent_lights_a");
            var mesh = new Mesh(); mesh.CombineMeshes(new[] { new CombineInstance { mesh = source.sharedMesh,
                transform = Matrix4x4.TRS(Vector3.zero, source.transform.localRotation, source.transform.localScale) } }, false, true);
            mesh = Save("Mounted strip light", mesh);
            var housing = GameObject.Find("Ceiling light housing"); housing.GetComponent<Renderer>().enabled = false;
            GameObject.Find("Work light lens").GetComponent<Renderer>().enabled = false;
            Luminaire("Repair suspended luminaire", new Vector3(0, 2.58f, .45f), mesh, material, 2);
            foreach (var marker in markers.Where(r => r.name == "Overhead light housing"))
            {
                var p = marker.transform.position; Luminaire("Deck overhead luminaire", p + Vector3.up * .02f, mesh, material, 3);
                foreach (float x in new[] { -.34f, .34f }) Box("Ceiling mounting foot", p + new Vector3(x, .105f, 0), new Vector3(.10f, .13f, .08f), paint);
            }
            Beacon(); PartsShelf();
            Batch();
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            if (GameObject.Find("Station structural finish") != null) StructuralFinishPass.Apply();
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/" + name + ".mat")
            ?? throw new InvalidOperationException("Missing material " + name);
        static void FloorLatch(Vector3 p)
        {
            // Low recessed quarter-turn fastener; no new collider to snag feet or teleport rays.
            Box("Latch rubber socket", new Vector3(p.x, .010f, p.z), new Vector3(.072f, .009f, .050f), rubber);
            Box("Latch steel insert", new Vector3(p.x, .014f, p.z), new Vector3(.050f, .007f, .030f), steel);
            Box("Quarter turn driver slot", new Vector3(p.x, .018f, p.z), new Vector3(.023f, .002f, .004f), rubber);
        }
        static void Hatch(Vector3 p)
        {
            Box("Inspection hatch gasket", p + Vector3.up * .014f, new Vector3(.86f, .014f, 1.04f), rubber);
            Box("Inspection hatch cover", p + Vector3.up * .018f, new Vector3(.79f, .019f, .97f), deck);
            foreach (float x in new[] { -.414f, .414f }) Box("Hatch frame", p + new Vector3(x, .023f, 0), new Vector3(.031f, .013f, 1.04f), paint);
            foreach (float z in new[] { -.505f, .505f }) Box("Hatch frame", p + new Vector3(0, .023f, z), new Vector3(.80f, .013f, .031f), paint);
            foreach (float x in new[] { -.34f, .34f }) foreach (float z in new[] { -.43f, .43f }) FloorLatch(p + new Vector3(x, 0, z));
            Box("Flush lift pocket", p + new Vector3(0, .029f, -.29f), new Vector3(.14f, .004f, .044f), rubber);
            Box("Flush folding grip", p + new Vector3(0, .032f, -.29f), new Vector3(.10f, .005f, .012f), steel);
        }
        static void Luminaire(string name, Vector3 p, Mesh mesh, Material material, int strips)
        {
            var group = new GameObject(name).transform; group.SetParent(root, false); group.position = p;
            for (int i = 0; i < strips; i++)
            {
                var go = new GameObject("CC0 mounted fluorescent strip"); go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(0, 0, (i - (strips - 1) * .5f) * .075f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { material, Mat("Work Cyan Emissive") };
            }
            Box("Luminaire folded chassis", p + Vector3.up * .006f, new Vector3(.95f, .025f, strips * .075f + .015f), paint);
            foreach (float x in new[] { -.32f, .32f })
                Box("Luminaire mounting saddle", p + new Vector3(x, .025f, 0), new Vector3(.046f, .035f, strips * .075f + .035f), steel);
            // Caps, end screws, lamp clips and tubular diffuser are in the licensed source mesh.
        }
        static void Beacon()
        {
            var housing = GameObject.Find("Beacon housing");
            housing.GetComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.45f, .07f, .19f));
            housing.transform.localScale = Vector3.one; housing.GetComponent<MeshRenderer>().sharedMaterial = paint;
            var beacon = GameObject.Find("Emergency beacon");
            // Retain the renderer which ServiceBayLighting changes after power restoration.
            beacon.GetComponent<MeshFilter>().sharedMesh = Save("Emergency cylindrical diffuser", Cylinder(.060f, .022f));
            beacon.transform.localScale = Vector3.one;
            for (int i = 0; i < 3; i++) Box("Beacon impact guard", beacon.transform.position + new Vector3(-.075f + i * .075f, -.016f, 0), new Vector3(.007f, .012f, .14f), steel);
            foreach (float x in new[] { -.18f, .18f }) Box("Beacon wall fixing", housing.transform.position + new Vector3(x, .04f, 0), new Vector3(.036f, .025f, .15f), steel);
        }
        static void PartsShelf()
        {
            // This is the VENT stock tray, not a new puzzle: retain the existing shelf collider.
            var shelf = GameObject.Find("Parts shelf"); shelf.GetComponent<MeshRenderer>().sharedMaterial = steel;
            var b = shelf.GetComponent<Renderer>().bounds;
            foreach (float x in new[] { b.min.x + .012f, b.max.x - .012f })
                Box("Stock tray side lip", new Vector3(x, b.max.y + .012f, b.center.z), new Vector3(.018f, .032f, b.size.z), paint);
            Box("Stock tray rear lip", new Vector3(b.center.x, b.max.y + .012f, b.min.z), new Vector3(b.size.x, .032f, .020f), paint);
            foreach (var support in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == "Shelf support"))
            {
                support.sharedMaterial = paint; var bounds = support.bounds;
                foreach (float x in new[] { bounds.min.x + .018f, bounds.max.x - .018f })
                    Box("Stock bench folded upright", new Vector3(x, bounds.center.y, bounds.min.z - .004f), new Vector3(.028f, .75f, .018f), steel);
                Box("Stock bench isolation foot", new Vector3(bounds.center.x, .012f, bounds.center.z), new Vector3(bounds.size.x + .025f, .022f, bounds.size.z + .018f), rubber);
            }
            // Keep the open front clear for grasping the stored module.
        }
        static void Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        static void RemoveBatchedVisuals(MeshRenderer[] markers)
        {
            foreach (var batch in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Expansion ")))
            {
                var matching = markers.Where(m => m.sharedMaterial == batch.sharedMaterial).Select(m => m.bounds).ToArray();
                if (matching.Length == 0) continue;
                var filter = batch.GetComponent<MeshFilter>(); var mesh = filter.sharedMesh;
                // Keep the original input for repeatable filtering instead of trimming a trim.
                var backup = Folder + "/Original " + batch.name + ".asset";
                var original = AssetDatabase.LoadAssetAtPath<Mesh>(backup);
                if (original == null) original = Save("Original " + batch.name, UnityEngine.Object.Instantiate(mesh));
                var v = original.vertices; var tris = original.triangles; var keep = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    var center = batch.transform.TransformPoint((v[tris[i]] + v[tris[i + 1]] + v[tris[i + 2]]) / 3);
                    bool remove = matching.Any(b => { b.Expand(.0004f); return b.Contains(center); });
                    if (!remove) { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); }
                }
                var result = UnityEngine.Object.Instantiate(original); result.triangles = keep.ToArray(); result.RecalculateBounds();
                filter.sharedMesh = Save("Finished " + batch.name, result);
            }
        }
        static void Batch()
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            var groups = new Dictionary<Material, List<CombineInstance>>();
            foreach (var renderer in renderers)
            {
                var source = renderer.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                {
                    var material = renderer.sharedMaterials[i];
                    if (!groups.TryGetValue(material, out var list)) groups[material] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = source, subMeshIndex = i, transform = renderer.transform.localToWorldMatrix });
                }
            }
            foreach (var group in groups)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(group.Value.ToArray());
                var go = new GameObject("Finished hardware " + group.Key.name); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = Save(go.name, mesh); go.AddComponent<MeshRenderer>().sharedMaterial = group.Key;
            }
            foreach (var renderer in renderers) UnityEngine.Object.DestroyImmediate(renderer.gameObject);
        }
        static Mesh Save(string name, Mesh mesh)
        {
            mesh.name = name; var path = Folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old); UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(old); return old;
        }
        static Mesh Cylinder(float radius, float height)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c) { int start = v.Count; v.AddRange(new[] { a, b, c }); uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.up }); triangles.AddRange(new[] { start, start + 1, start + 2 }); }
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI / 10, b = (i + 1) * Mathf.PI / 10;
                var p = new Vector3(Mathf.Cos(a) * radius, -height / 2, Mathf.Sin(a) * radius);
                var q = new Vector3(Mathf.Cos(b) * radius, -height / 2, Mathf.Sin(b) * radius);
                var p2 = p + Vector3.up * height; var q2 = q + Vector3.up * height;
                Face(p, p2, q2); Face(p, q2, q); Face(Vector3.down * height / 2, p, q); Face(Vector3.up * height / 2, q2, p2);
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        static Material ImportLampMaterial()
        {
            foreach (var kind in new[] { "Diffuse", "nor_gl", "arm", "Emission" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Source + kind + "_1k.jpg");
                importer.textureType = kind == "nor_gl" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = kind == "Diffuse" || kind == "Emission"; importer.mipmapEnabled = true;
                importer.isReadable = kind == "arm"; importer.maxTextureSize = 1024; importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 4;
                var android = importer.GetPlatformTextureSettings("Android"); android.overridden = true; android.maxTextureSize = 1024;
                android.format = kind == "nor_gl" ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android); importer.SaveAndReimport();
            }
            var maskPath = Source + "URP_MetalSmooth_1k.png";
            var arm = AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "arm_1k.jpg"); var pixels = arm.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
            var texture = new Texture2D(arm.width, arm.height, TextureFormat.RGBA32, false, true); texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(maskPath, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); AssetDatabase.ImportAsset(maskPath);
            var mask = (TextureImporter)AssetImporter.GetAtPath(maskPath); mask.sRGBTexture = false; mask.mipmapEnabled = true; mask.maxTextureSize = 1024; mask.filterMode = FilterMode.Trilinear; mask.anisoLevel = 4;
            var settings = mask.GetPlatformTextureSettings("Android"); settings.overridden = true; settings.maxTextureSize = 1024; settings.format = TextureImporterFormat.ASTC_6x6; mask.SetPlatformTextureSettings(settings); mask.SaveAndReimport();
            var original = (TextureImporter)AssetImporter.GetAtPath(Source + "arm_1k.jpg"); original.isReadable = false; original.SaveAndReimport();
            var path = Art + "Materials/PH mounted fluorescent housing.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "Diffuse_1k.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "nor_gl_1k.jpg"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
            material.SetColor("_BaseColor", new Color(.42f, .51f, .59f)); material.SetFloat("_Metallic", 1); material.SetFloat("_Smoothness", .72f); material.SetFloat("_BumpScale", .65f);
            material.EnableKeyword("_NORMALMAP"); material.EnableKeyword("_METALLICSPECGLOSSMAP"); material.enableInstancing = true; EditorUtility.SetDirty(material); return material;
        }
    }
}
