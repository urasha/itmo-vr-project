using System;
using System.Collections.Generic;
using System.IO;
using LastSignal.Game;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Editor
{
    /// <summary>Repeatable visual pass. Deletes only its own art roots and keeps all gameplay objects.</summary>
    public static class ServiceBayVisualBuilder
    {
        private const string OldScene = "Assets/LastSignal/Scenes/Prototype.unity";
        private const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        private const string ArtRootName = "Service Bay Visuals";
        private const string CabinetArtName = "Art - Electrical Cabinet";
        private const string CellArtName = "Art - Energy Cell";
        private const string MaterialsPath = "Assets/Game/Art/Materials";
        private const string PrefabsPath = "Assets/Game/Art/Prefabs";
        private const string MeshesPath = "Assets/Game/Art/Meshes";
        private const string TexturesPath = "Assets/Game/Art/Textures";

        private static Mesh beveledMesh;
        private static GameObject panelPrefab;
        private static Material dark, light, floor, rubber, plastic, orange, red, green, cyan, damaged, hazard;

        [MenuItem("Last Signal/Build Service Bay Visuals")]
        public static void Build()
        {
            EnsureFolders();
            MoveSceneOnce();
            var scene = SceneManager.GetActiveScene().path == ScenePath
                ? SceneManager.GetActiveScene()
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var prototype = GameObject.Find("Last Signal Prototype");
            var station = GameObject.Find("Power Puzzle");
            if (prototype == null || station == null || station.GetComponent<PowerStationPuzzle>() == null)
                throw new InvalidOperationException("Existing prototype or power puzzle is missing.");

            var before = MechanicsSnapshot.Capture(scene, prototype.transform, station.transform);
            CreateAssets();
            DestroyNamedRoot(scene, ArtRootName);
            DestroyNamedChild(station.transform, CabinetArtName);

            var root = new GameObject(ArtRootName);
            BuildRoom(root.transform, prototype.transform);
            BuildConsole(root.transform, prototype.transform);
            BuildCabinet(station.transform);
            DecorateCell(Required(station.transform, "PWR module - correct"), true);
            DecorateCell(Required(station.transform, "AUX module - incorrect"), false);
            ConfigureLighting(root.transform, prototype.transform, station.transform);
            ServiceBayAtmospherePass.Apply(root.transform, prototype.transform, station.transform);
            MarkStatic(root.transform.Find("Modular Room"));
            MarkStatic(root.transform.Find("Repair Console Art"));
            MarkStatic(station.transform.Find(CabinetArtName));
            before.AssertUnchanged(scene, prototype.transform, station.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Service bay visual pass saved. Gameplay components and transforms preserved.");
            if (GameObject.Find("Station Expansion") != null)
                StationExpansionBuilder.Build();
        }

        private static void EnsureFolders()
        {
            Folder("Assets", "Game");
            Folder("Assets/Game", "Art");
            Folder("Assets/Game/Art", "Materials");
            Folder("Assets/Game/Art", "Prefabs");
            Folder("Assets/Game/Art", "Meshes");
            Folder("Assets/Game/Art", "Textures");
            Folder("Assets/Game", "Scenes");
            Folder("Assets/Game", "Editor");
        }

        private static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static void MoveSceneOnce()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OldScene) == null)
                    throw new InvalidOperationException("Prototype.unity is missing.");
                EditorSceneManager.SaveOpenScenes();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var error = AssetDatabase.MoveAsset(OldScene, ScenePath);
                if (!string.IsNullOrEmpty(error))
                    throw new InvalidOperationException("Could not move Prototype.unity: " + error);
            }

            var scenes = EditorBuildSettings.scenes;
            for (var i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].path == OldScene)
                    scenes[i] = new EditorBuildSettingsScene(ScenePath, scenes[i].enabled);
            }
            EditorBuildSettings.scenes = scenes;
        }

        private static void CreateAssets()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("URP Lit shader is unavailable.");

            dark = Material("Dark Painted Metal", shader, new Color(0.055f, 0.085f, 0.14f), .75f, .37f);
            light = Material("Light Work Panel", shader, new Color(.58f, .67f, .73f), .33f, .42f);
            floor = Material("Graphite Floor", shader, new Color(.105f, .14f, .18f), .67f, .28f);
            rubber = Material("Grip Rubber", shader, new Color(.025f, .033f, .043f), .03f, .18f);
            plastic = Material("Black Plastic", shader, new Color(.035f, .048f, .064f), .08f, .28f);
            orange = Material("Warning Orange", shader, new Color(.86f, .31f, .045f), .28f, .31f);
            red = Material("Emergency Red Emissive", shader, new Color(.58f, .025f, .025f), .04f, .3f,
                new Color(1.6f, .035f, .018f));
            green = Material("Ready Green Emissive", shader, new Color(.025f, .45f, .12f), .04f, .36f,
                new Color(.025f, 1.35f, .13f));
            cyan = Material("Work Cyan Emissive", shader, new Color(.08f, .48f, .63f), .15f, .43f,
                new Color(.09f, .85f, 1.2f));
            damaged = Material("Heat Scorched Metal", shader, new Color(.095f, .09f, .09f), .46f, .14f);
            beveledMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshesPath + "/Beveled Unit Box.asset");
            if (beveledMesh == null)
            {
                beveledMesh = GenerateBeveledCube(.075f);
                AssetDatabase.CreateAsset(beveledMesh, MeshesPath + "/Beveled Unit Box.asset");
            }
            panelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsPath + "/Service Panel.prefab");
            if (panelPrefab == null)
            {
                var source = new GameObject("Service Panel");
                source.AddComponent<MeshFilter>().sharedMesh = beveledMesh;
                source.AddComponent<MeshRenderer>().sharedMaterial = dark;
                panelPrefab = PrefabUtility.SaveAsPrefabAsset(source, PrefabsPath + "/Service Panel.prefab");
                UnityEngine.Object.DestroyImmediate(source);
            }
            CreateWarningTexture();
            hazard = Material("Hazard Stripes", shader, Color.white, .25f, .25f);
            hazard.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesPath + "/Hazard Stripes.png"));
            hazard.SetTextureScale("_BaseMap", new Vector2(8f, 1f));
            EditorUtility.SetDirty(hazard);
        }

        private static Material Material(string name, Shader shader, Color baseColor, float metallic,
            float smoothness, Color? emission = null)
        {
            var path = MaterialsPath + "/" + name + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result == null)
            {
                result = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(result, path);
            }
            result.SetColor("_BaseColor", baseColor);
            result.SetFloat("_Metallic", metallic);
            result.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                result.EnableKeyword("_EMISSION");
                result.SetColor("_EmissionColor", emission.Value);
                result.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(result);
            return result;
        }

        private static void CreateWarningTexture()
        {
            var path = TexturesPath + "/Hazard Stripes.png";
            if (File.Exists(path))
                return;
            var texture = new Texture2D(128, 128, TextureFormat.RGBA32, false, false);
            var bright = new Color32(235, 100, 19, 255);
            var shadow = new Color32(31, 39, 47, 255);
            for (var y = 0; y < 128; y++)
            for (var x = 0; x < 128; x++)
                texture.SetPixel(x, y, ((x + y) / 18) % 2 == 0 ? bright : shadow);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        private static void BuildRoom(Transform root, Transform prototype)
        {
            var floorObject = Required(prototype, "Floor");
            floorObject.GetComponent<Renderer>().sharedMaterial = floor;
            var tabletop = Required(prototype, "Tabletop");
            tabletop.GetComponent<Renderer>().sharedMaterial = light;
            foreach (var render in prototype.GetComponentsInChildren<MeshRenderer>(true))
                if (render.name == "Table leg") render.sharedMaterial = dark;

            var room = Group(root, "Modular Room");
            // Original Floor and Tabletop colliders remain the only walk and tabletop surfaces.
            for (var x = 0; x < 4; x++)
            for (var z = 0; z < 4; z++)
            {
                Panel(room, "Floor / inset tile", new Vector3(-1.875f + x * 1.25f, .003f,
                    -1.875f + z * 1.25f), new Vector3(1.18f, .007f, 1.18f), floor);
            }
            for (var i = 0; i < 4; i++)
            {
                var p = -1.875f + i * 1.25f;
                for (var row = 0; row < 2; row++)
                {
                    var y = .68f + row * 1.28f;
                    Panel(room, "Aft wall / panel", new Vector3(p, y, 2.465f),
                        new Vector3(1.18f, 1.21f, .07f), row == 0 && i == 2 ? light : dark);
                    Panel(room, "Forward wall / panel", new Vector3(p, y, -2.465f),
                        new Vector3(1.18f, 1.21f, .07f), dark);
                    var sideColor = row == 1 && i == 3 ? damaged : dark;
                    Panel(room, "Port wall / panel", new Vector3(-2.465f, y, p),
                        new Vector3(.07f, 1.21f, 1.18f), dark);
                    Panel(room, "Starboard wall / panel", new Vector3(2.465f, y, p),
                        new Vector3(.07f, 1.21f, 1.18f), sideColor);
                }
                Panel(room, "Ceiling / service tile", new Vector3(p, 2.635f, -1.25f),
                    new Vector3(1.18f, .075f, 2.35f), dark);
                Panel(room, "Ceiling / service tile", new Vector3(p, 2.635f, 1.25f),
                    new Vector3(1.18f, .075f, 2.35f), dark);
            }

            for (var i = -2; i <= 2; i++)
            {
                var p = i * 1.24f;
                Bar(room, "Aft seam", new Vector3(p, 1.32f, 2.414f),
                    new Vector3(.024f, 2.52f, .026f), plastic);
                Bar(room, "Forward seam", new Vector3(p, 1.32f, -2.414f),
                    new Vector3(.024f, 2.52f, .026f), plastic);
                Bar(room, "Port seam", new Vector3(-2.414f, 1.32f, p),
                    new Vector3(.026f, 2.52f, .024f), plastic);
                Bar(room, "Starboard seam", new Vector3(2.414f, 1.32f, p),
                    new Vector3(.026f, 2.52f, .024f), plastic);
            }
            foreach (var y in new[] { .075f, 1.32f, 2.56f })
            {
                Bar(room, "Aft rail", new Vector3(0f, y, 2.405f), new Vector3(4.86f, .055f, .06f), plastic);
                Bar(room, "Forward rail", new Vector3(0f, y, -2.405f), new Vector3(4.86f, .055f, .06f), plastic);
                Bar(room, "Port rail", new Vector3(-2.405f, y, 0f), new Vector3(.06f, .055f, 4.86f), plastic);
                Bar(room, "Starboard rail", new Vector3(2.405f, y, 0f), new Vector3(.06f, .055f, 4.86f), plastic);
            }

            BuildVent(room, new Vector3(-1.72f, 1.88f, 2.405f));
            BuildVent(room, new Vector3(1.72f, 1.88f, 2.405f));
            BuildDamage(room);
            BuildConduits(room);
            Label(room, "Bay marking", "SERVICE BAY  /  POWER DISTRIBUTION", new Vector3(0f, 2.32f, 2.401f),
                Quaternion.identity, .0035f, new Color(.7f, .87f, .92f));
        }

        private static void BuildVent(Transform parent, Vector3 position)
        {
            var vent = Group(parent, "Vent grille");
            vent.localPosition = position;
            Panel(vent, "Recess", Vector3.zero, new Vector3(.55f, .32f, .018f), plastic);
            for (var i = 0; i < 5; i++)
                Bar(vent, "Louver", new Vector3(0f, -.105f + i * .053f, -.016f),
                    new Vector3(.48f, .017f, .025f), floor);
            Bar(vent, "Upper bezel", new Vector3(0f, .16f, -.03f), new Vector3(.6f, .025f, .03f), light);
            Bar(vent, "Lower bezel", new Vector3(0f, -.16f, -.03f), new Vector3(.6f, .025f, .03f), light);
        }

        private static void BuildDamage(Transform room)
        {
            var breach = Group(room, "Scorched maintenance niche");
            Panel(breach, "Open dark cavity", new Vector3(2.388f, 1.96f, 1.84f),
                new Vector3(.025f, .69f, .67f), plastic);
            for (var i = 0; i < 3; i++)
                Bar(breach, "Exposed rib", new Vector3(2.353f, 1.73f + i * .19f, 1.83f),
                    new Vector3(.04f, .033f, .54f), orange);
            var jagged = Panel(breach, "Buckled plating", new Vector3(2.32f, 2.20f, 1.82f),
                new Vector3(.06f, .15f, .7f), damaged);
            jagged.transform.rotation = Quaternion.Euler(0f, -8f, 16f);
            Label(breach, "Damage warning", "FAULT", new Vector3(2.36f, 1.49f, 1.84f),
                Quaternion.Euler(0f, -90f, 0f), .0035f, new Color(1f, .45f, .16f));
        }

        private static void BuildConduits(Transform room)
        {
            var pipes = Group(room, "Pipes and cable channels");
            foreach (var x in new[] { -2.18f, 2.18f })
            {
                Bar(pipes, "Aft vertical conduit", new Vector3(x, 1.32f, 2.30f),
                    new Vector3(.075f, 2.35f, .07f), plastic);
                Bar(pipes, "Ceiling cable tray", new Vector3(x, 2.52f, .1f),
                    new Vector3(.085f, .065f, 4.45f), floor);
            }
            Bar(pipes, "High pressure line", new Vector3(0f, 2.38f, 2.30f),
                new Vector3(3.9f, .055f, .065f), rubber);
            for (var x = -1.5f; x <= 1.5f; x += .75f)
                Bar(pipes, "Pipe clamp", new Vector3(x, 2.38f, 2.257f),
                    new Vector3(.055f, .11f, .07f), light);
            Bar(pipes, "Warning band", new Vector3(-2.18f, 1.15f, 2.254f),
                new Vector3(.09f, .12f, .012f), orange);
        }

        private static void BuildConsole(Transform root, Transform prototype)
        {
            var console = Group(root, "Repair Console Art");
            Panel(console, "Recessed underframe", new Vector3(0f, .655f, .9f),
                new Vector3(1.34f, .16f, .67f), dark);
            Bar(console, "Front console fascia", new Vector3(0f, .735f, .568f),
                new Vector3(1.38f, .13f, .055f), floor);
            Bar(console, "Front orange rule", new Vector3(0f, .815f, .565f),
                new Vector3(1.34f, .012f, .025f), orange);
            StripedPlate(console, "Caution stripe", new Vector3(0f, .727f, .532f),
                new Vector3(1.27f, .038f, .009f));
            foreach (var x in new[] { -.65f, .65f })
                Panel(console, "Side console extrusion", new Vector3(x, .79f, .9f),
                    new Vector3(.055f, .07f, .7f), dark);

            foreach (var x in new[] { -.29f, .29f })
            {
                Panel(console, "Module staging tray", new Vector3(x, .813f, .83f),
                    new Vector3(.27f, .01f, .32f), plastic);
                Bar(console, "Tray rear guide", new Vector3(x, .83f, .975f),
                    new Vector3(.26f, .025f, .018f), light);
            }
            Label(console, "Module caption", "MODULE", new Vector3(-.29f, .778f, .520f),
                Quaternion.identity, .0023f, Color.white);
            Label(console, "Auxiliary caption", "MODULE", new Vector3(.29f, .778f, .520f),
                Quaternion.identity, .0023f, Color.white);
            foreach (var x in new[] { -.58f, .58f })
            foreach (var z in new[] { .62f, 1.18f })
                Panel(console, "Top fastener", new Vector3(x, .818f, z),
                    new Vector3(.032f, .01f, .032f), floor);
            Label(console, "Console serial", "PWR / 01", new Vector3(0f, .725f, .535f),
                Quaternion.identity, .0022f, Color.white);
        }

        private static void BuildCabinet(Transform station)
        {
            var art = Group(station, CabinetArtName);
            Panel(art, "Cabinet rear shell", new Vector3(0f, 1.075f, 1.362f),
                new Vector3(.98f, .67f, .12f), dark);
            Panel(art, "Electrical face plate", new Vector3(0f, 1.07f, 1.282f),
                new Vector3(.85f, .51f, .012f), light);
            Panel(art, "Socket well shadow", new Vector3(0f, 1.065f, 1.268f),
                new Vector3(.39f, .285f, .018f), plastic);
            // Leave the existing socket trigger, attach pose and old rails entirely untouched.
            foreach (var x in new[] { -.44f, .44f })
                Panel(art, "Side case rail", new Vector3(x, 1.075f, 1.25f),
                    new Vector3(.06f, .67f, .13f), dark);
            foreach (var y in new[] { .755f, 1.395f })
                Panel(art, "Horizontal case rail", new Vector3(0f, y, 1.25f),
                    new Vector3(.95f, .05f, .13f), dark);

            foreach (var x in new[] { -.205f, .205f })
                Bar(art, "Socket clamp", new Vector3(x, 1.065f, 1.238f),
                    new Vector3(.035f, .28f, .06f), floor);
            foreach (var y in new[] { .915f, 1.215f })
                Bar(art, "Socket bezel", new Vector3(0f, y, 1.237f),
                    new Vector3(.44f, .028f, .06f), floor);
            Bar(art, "Input light guide", new Vector3(0f, 1.227f, 1.206f),
                new Vector3(.31f, .008f, .014f), cyan);
            Label(art, "Power stencil", "POWER", new Vector3(-.24f, 1.325f, 1.228f),
                Quaternion.identity, .0033f, Color.white);
            Label(art, "Input stencil", "INPUT", new Vector3(0f, 1.35f, 1.226f),
                Quaternion.identity, .0035f, Color.white);
            Label(art, "Fault stencil", "FAULT", new Vector3(.32f, 1.265f, 1.221f),
                Quaternion.identity, .003f, new Color(.92f, .42f, .27f));

            foreach (var x in new[] { -.36f, .36f })
            foreach (var y in new[] { .825f, 1.325f })
                Panel(art, "Captive screw", new Vector3(x, y, 1.218f),
                    new Vector3(.032f, .032f, .012f), plastic);
            for (var i = 0; i < 5; i++)
                Bar(art, "Compartment louver", new Vector3(-.26f + i * .13f, .865f, 1.241f),
                    new Vector3(.063f, .01f, .014f), plastic);

            // Original renderers keep their identity; only their surface finish changes.
            Required(station, "Power panel").GetComponent<Renderer>().sharedMaterial = dark;
            Required(station, "Socket recess").GetComponent<Renderer>().sharedMaterial = plastic;
            foreach (var name in new[] { "Socket top rail", "Socket left rail", "Socket right rail" })
                Required(station, name).GetComponent<Renderer>().sharedMaterial = floor;
            Required(station, "Status indicator").GetComponent<Renderer>().sharedMaterial = red;
            Required(station, "Compartment diffuser").GetComponent<Renderer>().sharedMaterial = plastic;
            Required(station, "Return modules button").GetComponent<Renderer>().sharedMaterial = orange;
            Required(station, "Socket marking PWR").localRotation = Quaternion.identity;
            Required(station, "Socket marking PWR").GetComponent<TextMesh>().characterSize = .003f;
            Required(station, "Return button marking").GetComponent<TextMesh>().characterSize = .002f;
            var puzzle = station.GetComponent<PowerStationPuzzle>();
            var serialized = new SerializedObject(puzzle);
            serialized.FindProperty("readyMaterial").objectReferenceValue = green;
            serialized.FindProperty("litMaterial").objectReferenceValue = cyan;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void DecorateCell(Transform module, bool correct)
        {
            DestroyNamedChild(module, CellArtName);
            var art = Group(module, CellArtName);
            var accent = correct ? cyan : orange;
            Required(module, "Body").GetComponent<Renderer>().sharedMaterial = dark;
            Panel(art, "Top armour", new Vector3(0f, .044f, .002f),
                new Vector3(.165f, .016f, .211f), floor);
            foreach (var x in new[] { -.083f, .083f })
            {
                Bar(art, "Side isolation strip", new Vector3(x, .01f, 0f),
                    new Vector3(.008f, .073f, .175f), rubber);
                Bar(art, "Color key", new Vector3(x, .052f, -.075f),
                    new Vector3(.009f, .01f, .056f), accent);
                Bar(art, "Handle foot", new Vector3(x * .58f, .063f, .075f),
                    new Vector3(.014f, .022f, .026f), rubber);
            }
            Bar(art, "Grab bridge", new Vector3(0f, .077f, .075f),
                new Vector3(.11f, .013f, .024f), rubber);
            Panel(art, "Insertion nose", new Vector3(0f, 0f, -.112f),
                new Vector3(.13f, .075f, .018f), plastic);
            for (var i = -1; i <= 1; i++)
                Bar(art, "Contact rail", new Vector3(i * .035f, .004f, -.124f),
                    new Vector3(.018f, .038f, .006f), light);
            // Keep PWR/AUX text and the original two-bar/dot symbols. They are the non-colour key.
            Required(module, "Top marking").localPosition = new Vector3(0f, .061f, .02f);
            Required(module, "Top marking").GetComponent<TextMesh>().characterSize = .003f;
        }

        private static void ConfigureLighting(Transform root, Transform prototype, Transform station)
        {
            var ambient = Required(prototype, "Directional Light").GetComponent<Light>();
            ambient.color = new Color(.54f, .73f, 1f);
            ambient.intensity = .37f;
            ambient.shadows = LightShadows.None;

            var fixtures = Group(root, "Emergency and work fixtures");
            Panel(fixtures, "Ceiling light housing", new Vector3(0f, 2.56f, .45f),
                new Vector3(.9f, .08f, .26f), light);
            var cyanLens = Panel(fixtures, "Work light lens", new Vector3(0f, 2.509f, .45f),
                new Vector3(.72f, .01f, .12f), cyan).GetComponent<Renderer>();
            var redLens = Panel(fixtures, "Emergency beacon", new Vector3(0f, 2.51f, 1.45f),
                new Vector3(.34f, .012f, .12f), red).GetComponent<Renderer>();
            Panel(fixtures, "Beacon housing", new Vector3(0f, 2.55f, 1.45f),
                new Vector3(.45f, .07f, .19f), plastic);
            var redLight = PointLight(fixtures, "Red emergency pool", new Vector3(0f, 2.27f, 1.40f),
                new Color(1f, .075f, .055f), 1.7f, 2.8f);
            var workLight = PointLight(fixtures, "White blue repair lighting", new Vector3(0f, 2.25f, .45f),
                new Color(.72f, .89f, 1f), 1.55f, 3.2f);
            var redAft = Panel(fixtures, "Aft alarm lens", new Vector3(-.72f, 1.53f, 2.393f),
                new Vector3(.11f, .035f, .012f), red).GetComponent<Renderer>();
            var greenAft = Panel(fixtures, "Aft ready lens", new Vector3(.72f, 1.53f, 2.393f),
                new Vector3(.11f, .035f, .012f), plastic).GetComponent<Renderer>();

            var reaction = root.gameObject.AddComponent<ServiceBayLighting>();
            reaction.Configure(station.GetComponent<PowerStationPuzzle>(), redLight, workLight,
                new[] { redLens, redAft }, new[] { greenAft }, plastic, red, green);
            // The ceiling lens is cyan even in emergency mode; it identifies the repair area without a light.
            cyanLens.sharedMaterial = cyan;
        }

        private static Light PointLight(Transform parent, string name, Vector3 position,
            Color color, float intensity, float range)
        {
            var obj = Group(parent, name);
            obj.localPosition = position;
            var lamp = obj.gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        private static GameObject Panel(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(panelPrefab, parent);
            obj.name = name;
            obj.transform.localPosition = position;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        private static GameObject Bar(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material) => Panel(parent, name, position, scale, material);

        private static void StripedPlate(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(parent, false);
            plate.transform.localPosition = position;
            plate.transform.localScale = scale;
            plate.GetComponent<Renderer>().sharedMaterial = hazard;
            UnityEngine.Object.DestroyImmediate(plate.GetComponent<Collider>());
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static void Label(Transform parent, string name, string text, Vector3 position,
            Quaternion rotation, float characterSize, Color color)
        {
            var label = Group(parent, name);
            label.localPosition = position;
            label.localRotation = rotation;
            var mesh = label.gameObject.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = characterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        private static Transform Required(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child == null)
                throw new InvalidOperationException("Required object is missing: " + parent.name + "/" + name);
            return child;
        }

        private static void DestroyNamedChild(Transform parent, string name)
        {
            var child = parent.Find(name);
            if (child != null)
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }

        private static void DestroyNamedRoot(Scene scene, string name)
        {
            foreach (var candidate in scene.GetRootGameObjects())
                if (candidate.name == name)
                    UnityEngine.Object.DestroyImmediate(candidate);
        }

        private static void MarkStatic(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.GetComponent<MeshFilter>() != null)
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
        }

        private static Mesh GenerateBeveledCube(float bevel)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var a = .5f - bevel;
            void Quad(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 expected)
            {
                var index = vertices.Count;
                vertices.Add(v0); vertices.Add(v1); vertices.Add(v2); vertices.Add(v3);
                if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), expected) < 0f)
                { triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 1);
                  triangles.Add(index); triangles.Add(index + 3); triangles.Add(index + 2); }
                else
                { triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
                  triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3); }
            }
            void Triangle(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 expected)
            {
                var index = vertices.Count;
                vertices.Add(v0); vertices.Add(v1); vertices.Add(v2);
                if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), expected) < 0f)
                { triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 1); }
                else
                { triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2); }
            }
            foreach (var s in new[] { -1f, 1f })
            {
                Quad(new Vector3(s * .5f, -a, -a), new Vector3(s * .5f, a, -a),
                    new Vector3(s * .5f, a, a), new Vector3(s * .5f, -a, a), Vector3.right * s);
                Quad(new Vector3(-a, s * .5f, -a), new Vector3(a, s * .5f, -a),
                    new Vector3(a, s * .5f, a), new Vector3(-a, s * .5f, a), Vector3.up * s);
                Quad(new Vector3(-a, -a, s * .5f), new Vector3(a, -a, s * .5f),
                    new Vector3(a, a, s * .5f), new Vector3(-a, a, s * .5f), Vector3.forward * s);
            }
            foreach (var s in new[] { -1f, 1f })
            foreach (var t in new[] { -1f, 1f })
            {
                Quad(new Vector3(s * .5f, t * a, -a), new Vector3(s * a, t * .5f, -a),
                    new Vector3(s * a, t * .5f, a), new Vector3(s * .5f, t * a, a),
                    new Vector3(s, t, 0f));
                Quad(new Vector3(s * .5f, -a, t * a), new Vector3(s * a, -a, t * .5f),
                    new Vector3(s * a, a, t * .5f), new Vector3(s * .5f, a, t * a),
                    new Vector3(s, 0f, t));
                Quad(new Vector3(-a, s * .5f, t * a), new Vector3(-a, s * a, t * .5f),
                    new Vector3(a, s * a, t * .5f), new Vector3(a, s * .5f, t * a),
                    new Vector3(0f, s, t));
            }
            foreach (var x in new[] { -1f, 1f })
            foreach (var y in new[] { -1f, 1f })
            foreach (var z in new[] { -1f, 1f })
                Triangle(new Vector3(x * .5f, y * a, z * a),
                    new Vector3(x * a, y * .5f, z * a),
                    new Vector3(x * a, y * a, z * .5f), new Vector3(x, y, z));

            var mesh = new Mesh { name = "Beveled Unit Box" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private sealed class MechanicsSnapshot
        {
            private readonly Transform[] transforms;
            private readonly Vector3[] positions;
            private readonly Quaternion[] rotations;
            private readonly Vector3[] scales;
            private readonly int colliders, bodies, grabs, sockets, origins, cameras;

            private MechanicsSnapshot(Scene scene, Transform prototype, Transform station)
            {
                transforms = new[]
                {
                    Required(prototype, "Floor"), Required(prototype, "Tabletop"),
                    Required(station, "Power socket (XR Socket Interactor)"),
                    Required(station, "PWR module - correct"), Required(station, "AUX module - incorrect"),
                    Required(station, "Return modules button"), Required(station, "PWR home"),
                    Required(station, "AUX home")
                };
                positions = new Vector3[transforms.Length];
                rotations = new Quaternion[transforms.Length];
                scales = new Vector3[transforms.Length];
                for (var i = 0; i < transforms.Length; i++)
                { positions[i] = transforms[i].localPosition;
                  rotations[i] = transforms[i].localRotation;
                  scales[i] = transforms[i].localScale; }
                colliders = Count<Collider>(scene); bodies = Count<Rigidbody>(scene);
                grabs = Count<XRGrabInteractable>(scene); sockets = Count<XRSocketInteractor>(scene);
                origins = Count<XROrigin>(scene); cameras = Count<Camera>(scene);
            }

            public static MechanicsSnapshot Capture(Scene scene, Transform prototype, Transform station)
                => new MechanicsSnapshot(scene, prototype, station);

            public void AssertUnchanged(Scene scene, Transform prototype, Transform station)
            {
                for (var i = 0; i < transforms.Length; i++)
                    if (transforms[i] == null || transforms[i].localPosition != positions[i] ||
                        transforms[i].localRotation != rotations[i] || transforms[i].localScale != scales[i])
                        throw new InvalidOperationException("A gameplay transform changed during visual build.");
                if (colliders != Count<Collider>(scene) || bodies != Count<Rigidbody>(scene) ||
                    grabs != Count<XRGrabInteractable>(scene) || sockets != Count<XRSocketInteractor>(scene) ||
                    origins != Count<XROrigin>(scene) || cameras != Count<Camera>(scene) ||
                    origins != 1 || cameras != 1 || grabs != 2 || sockets != 1)
                    throw new InvalidOperationException("XR, collision, or puzzle component counts changed.");
                if (station.GetComponent<PowerStationPuzzle>() == null ||
                    Required(station, "Return modules button").GetComponent<XRSimpleInteractable>() == null)
                    throw new InvalidOperationException("The power station's working components are missing.");
            }

            private static int Count<T>(Scene scene) where T : Component
            {
                var count = 0;
                foreach (var root in scene.GetRootGameObjects())
                    count += root.GetComponentsInChildren<T>(true).Length;
                return count;
            }
        }
    }
}
