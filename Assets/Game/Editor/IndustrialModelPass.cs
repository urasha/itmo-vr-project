using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    /// <summary>Fits CC0 industrial meshes around the established XR gameplay objects.</summary>
    public static class IndustrialModelPass
    {
        const string Models = "Assets/Game/Art/Models/PolyHaven";
        const string Materials = "Assets/Game/Art/Materials";
        const string Adapted = "Assets/Game/Art/Models/Adapted";
        const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        const string RootName = "Industrial Model Pass";

        [MenuItem("Last Signal/Models/Apply Industrial Models")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            if (SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Open Prototype.unity first.");
            foreach (var item in new[] { ("ammo_box", 2048), ("utility_box_02", 1024), ("tool_cart", 1024), ("power_box_01", 2048) })
                Import(item.Item1, item.Item2);
            Directory.CreateDirectory(Adapted);
            AssetDatabase.Refresh();
            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var root = new GameObject(RootName).transform;
            FitWorkbench(root);
            FitModules();
            FitSpareCabinet();
            RestoreRecoveryMarkers();
            FitBreakerBank(root);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            StationLetteringCabinetPass.Apply();
            if (GameObject.Find("Station structural finish") != null) StructuralFinishPass.Apply();
        }

        static string Source(string id, string kind, int resolution) => $"{Models}/{id}/{id}_{kind}_{resolution / 1024}k.jpg";
        static string Mask(string id, int resolution) => $"{Models}/{id}/{id}_URP_MetalSmooth_{resolution / 1024}k.png";
        static string Model(string id, int resolution) => $"{Models}/{id}/{id}_FBX_{resolution / 1024}k.fbx";
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{name}.mat");
        static GameObject Required(string name) => GameObject.Find(name) ?? throw new InvalidOperationException($"Missing scene object: {name}");

        static void RestoreRecoveryMarkers()
        {
            // These scene markers had drifted away from the current module locations
            // when the larger room was laid out. The return button uses their world poses.
            Required("PWR recovery").transform.position = new Vector3(-2.72f, 1.06f, -2.65f);
            Required("AUX recovery").transform.position = new Vector3(.29f, .88f, .83f);
            Required("VENT recovery").transform.position = new Vector3(-2.75f, .94f, -.81f);
        }

        static void Import(string id, int resolution)
        {
            Configure(Source(id, "Diffuse", resolution), resolution, true, false, false);
            Configure(Source(id, "nor_gl", resolution), resolution, false, true, false);
            var arm = Source(id, "arm", resolution);
            Configure(arm, resolution, false, false, true);
            var mask = Mask(id, resolution);
            if (!File.Exists(mask))
            {
                var source = AssetDatabase.LoadAssetAtPath<Texture2D>(arm);
                var pixels = source.GetPixels32();
                for (var i = 0; i < pixels.Length; i++) pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
                var packed = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(pixels); packed.Apply();
                File.WriteAllBytes(mask, packed.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(packed);
                AssetDatabase.ImportAsset(mask, ImportAssetOptions.ForceSynchronousImport);
            }
            Configure(mask, resolution, false, false, false);
            Configure(arm, resolution, false, false, false);
            var path = $"{Materials}/PH {id}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "PH " + id };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Source(id, "Diffuse", resolution)));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Source(id, "nor_gl", resolution)));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
            material.SetFloat("_Metallic", 1);
            material.SetFloat("_Smoothness", 1);
            material.SetFloat("_BumpScale", .7f);
            material.SetColor("_BaseColor", id == "tool_cart" ? new Color(.62f, .75f, .86f) : id == "power_box_01" ? new Color(.68f, .76f, .85f) : Color.white);
            if (id == "ammo_box")
            {
                // Keep the photographed metal detail without the source's ammunition stencil.
                material.SetTexture("_BaseMap", Mat("PBR Blue Painted Metal").GetTexture("_BaseMap"));
                material.SetColor("_BaseColor", new Color(.84f, .9f, 1f));
            }
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_NORMALMAP");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        static void Configure(string path, int resolution, bool color, bool normal, bool readable)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException("Missing model texture", path);
            var format = normal ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
            var android = importer.GetPlatformTextureSettings("Android");
            var changed = importer.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default)
                || importer.sRGBTexture != color || importer.isReadable != readable || !importer.mipmapEnabled
                || importer.maxTextureSize != resolution || importer.filterMode != FilterMode.Trilinear
                || importer.anisoLevel != 4 || !android.overridden || android.maxTextureSize != resolution || android.format != format;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = color; importer.isReadable = readable; importer.mipmapEnabled = true;
            importer.maxTextureSize = resolution; importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 4;
            android.name = "Android"; android.overridden = true; android.maxTextureSize = resolution; android.format = format;
            importer.SetPlatformTextureSettings(android);
            if (changed) importer.SaveAndReimport();
        }

        static GameObject Prefab(string id, int resolution, Transform parent, string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model(id, resolution));
            if (source == null) throw new FileNotFoundException("Missing model", Model(id, resolution));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = name;
            instance.transform.SetParent(parent, true);
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            return instance;
        }

        static void FitWorkbench(Transform root)
        {
            var table = Required("Tabletop");
            table.GetComponent<Renderer>().enabled = false;
            var finish = table.transform.Find("PBR Worktop Finish"); if (finish != null) finish.GetComponent<Renderer>().enabled = false;
            foreach (var renderer in table.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == "Table leg") renderer.enabled = false;
            var console = Required("Repair Console Art");
            foreach (var renderer in console.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == "Recessed underframe" || renderer.name == "Front console fascia" ||
                    renderer.name == "Side console extrusion" || renderer.name == "Front orange rule" || renderer.name == "Caution stripe") renderer.enabled = false;
            var cart = Prefab("tool_cart", 1024, root, "Worn service work cart");
            cart.transform.position = new Vector3(0, 0, .9f);
            cart.transform.localScale *= .83f;
            foreach (var renderer in cart.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = Mat("PH tool_cart");
            // The original tabletop remains the solid surface for modules. Its width now follows the cart.
            table.GetComponent<BoxCollider>().size = new Vector3(.84f, 1f, 1f);
            TrimOldTableFeet();
        }

        static void TrimOldTableFeet()
        {
            // Expansion geometry was batched earlier; remove only the old bright feet under this cart.
            var render = Required("Expansion Exposed Brushed Steel").GetComponent<MeshFilter>();
            var source = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Game/Art/Meshes/Expansion_Exposed Brushed Steel.asset");
            var vertices = source.vertices; var triangles = source.triangles; var keep = new List<int>();
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3;
                if (Mathf.Abs(center.x) < .8f && center.y < .2f && center.z > .5f && center.z < 1.9f) continue;
                keep.Add(triangles[i]); keep.Add(triangles[i + 1]); keep.Add(triangles[i + 2]);
            }
            var path = $"{Adapted}/Expansion steel without old table feet.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            var updated = UnityEngine.Object.Instantiate(source); updated.name = "Expansion steel without old table feet";
            updated.SetTriangles(keep, 0); updated.RecalculateBounds(); AssetDatabase.CreateAsset(updated, path);
            render.sharedMesh = updated;
        }

        static void FitModules()
        {
            var twinMesh = TwinCellMesh();
            foreach (var name in new[] { "PWR module - correct", "AUX module - incorrect", "VENT module - incorrect" })
            {
                var module = Required(name);
                var old = module.transform.Find("Imported twin-cell casing");
                var marking = module.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(child => child.name == "Top marking");
                if (marking != null && old != null && marking.IsChildOf(old)) marking.SetParent(module.transform, true);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                module.transform.Find("Body").GetComponent<Renderer>().enabled = false;
                var art = module.transform.Find("Art - Energy Cell");
                foreach (var renderer in art.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = renderer.name == "Insertion nose" || renderer.name == "Contact rail" || renderer.name == "Side isolation strip";
                var casing = new GameObject("Imported twin-cell casing").transform;
                casing.SetParent(module.transform, false);
                casing.gameObject.AddComponent<MeshFilter>().sharedMesh = twinMesh;
                casing.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat("PH ammo_box");
                // Existing text and shape code remain scene-owned, with a backing plate above the steel handles.
                var plate = new GameObject("Code plate"); plate.transform.SetParent(casing, false);
                plate.transform.localPosition = new Vector3(0, .105f, .09f);
                plate.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.18f, .012f, .07f));
                plate.AddComponent<MeshRenderer>().sharedMaterial = Mat("Light Work Panel");
                var label = module.transform.Find("Top marking"); label.localPosition = new Vector3(0, .114f, .09f);
                foreach (var childName in new[] { "Power mark bar", "Auxiliary mark dot", "VENT code bar" })
                    foreach (Transform child in module.transform) if (child.name == childName) child.localPosition = new Vector3(child.localPosition.x, .126f, .09f);
                foreach (Transform child in module.transform)
                    if (child.name == "Auxiliary mark dot") child.GetComponent<Renderer>().enabled = false;
                var box = module.GetComponent<BoxCollider>(); box.center = new Vector3(0, .013f, 0); box.size = new Vector3(.21f, .20f, .27f);
                var grab = module.GetComponent<XRGrabInteractable>();
                var point = module.transform.Find("Model grip pose");
                if (point == null) { point = new GameObject("Model grip pose").transform; point.SetParent(module.transform, false); }
                point.localPosition = new Vector3(0, .10f, .055f);
                point.localRotation = Quaternion.identity;
                grab.attachTransform = point;
            }
        }

        static Mesh TwinCellMesh()
        {
            var path = $"{Adapted}/Twin steel cell casing.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model("ammo_box", 2048));
            var parts = new List<CombineInstance>();
            foreach (var x in new[] { -.049f, .049f })
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                parts.Add(new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3(x, -.075f, 0), Quaternion.identity, Vector3.one)
                        * model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix
                });
            var combined = new Mesh { name = "Twin steel cell casing", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            combined.CombineMeshes(parts.ToArray(), true, true, false);
            AssetDatabase.CreateAsset(combined, path);
            return combined;
        }

        static void FitSpareCabinet()
        {
            CabinetConstructionPass.Rebuild(Required("Power spare cabinet").transform);
        }

        static void FitBreakerBank(Transform root)
        {
            var box = Prefab("power_box_01", 2048, root, "Auxiliary breaker bank");
            box.transform.position = new Vector3(.62f, 1.12f, 1.39f);
            box.transform.rotation = Quaternion.Euler(0, 180, 0);
            box.transform.localScale *= .82f;
            foreach (var y in new[] { .98f, 1.27f })
            {
                var bracket = new GameObject("Breaker bank tie bracket"); bracket.transform.SetParent(root, false);
                bracket.transform.position = new Vector3(.51f, y, 1.39f);
                bracket.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.25f, .035f, .07f));
                bracket.AddComponent<MeshRenderer>().sharedMaterial = Mat("Exposed Brushed Steel");
            }
            foreach (var skinned in box.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.name.Contains("door")) { skinned.enabled = false; continue; }
                skinned.sharedMaterial = Mat("PH power_box_01");
                // This static station fitting does not need skinning every frame on Quest.
                var baked = new Mesh { name = "Breaker bank static" };
                skinned.BakeMesh(baked);
                var path = $"{Adapted}/Breaker bank static.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(baked, path);
                var part = skinned.gameObject;
                UnityEngine.Object.DestroyImmediate(skinned);
                part.AddComponent<MeshFilter>().sharedMesh = baked;
                part.AddComponent<MeshRenderer>().sharedMaterial = Mat("PH power_box_01");
                // BakeMesh includes the FBX child scale; avoid applying that scale twice.
                part.transform.localScale *= .01f;
            }
        }
    }
}
