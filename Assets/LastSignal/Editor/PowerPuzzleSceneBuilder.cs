using System;
using LastSignal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Editor
{
    public static class PowerPuzzleSceneBuilder
    {
        private const string ScenePath = "Assets/LastSignal/Scenes/Prototype.unity";
        private const string PuzzleRootName = "Power Puzzle";
        private const string MaterialsFolder = "Assets/LastSignal/Materials";

        [MenuItem("Last Signal/Build Power Puzzle")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new InvalidOperationException($"Prototype scene is missing: {ScenePath}");

            var scene = SceneManager.GetActiveScene().path == ScenePath
                ? SceneManager.GetActiveScene()
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var prototypeRoot = GameObject.Find("Last Signal Prototype");
            if (prototypeRoot == null)
                throw new InvalidOperationException("The prototype root is missing.");

            var oldTestCube = prototypeRoot.transform.Find("Test grab cube");
            if (oldTestCube != null)
                UnityEngine.Object.DestroyImmediate(oldTestCube.gameObject);

            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.name == PuzzleRootName)
                    UnityEngine.Object.DestroyImmediate(existing);
            }

            EnsureMaterialsFolder();
            var panelMaterial = GetMaterial("Panel", new Color(0.11f, 0.14f, 0.19f));
            var cavityMaterial = GetMaterial("Cavity", new Color(0.025f, 0.03f, 0.045f));
            var powerMaterial = GetMaterial("Power Module Blue", new Color(0.08f, 0.3f, 0.85f));
            var auxiliaryMaterial = GetMaterial("Auxiliary Module Orange", new Color(0.9f, 0.36f, 0.05f));
            var markingMaterial = GetMaterial("White Markings", new Color(0.88f, 0.95f, 1f));
            var resetMaterial = GetMaterial("Return Button", new Color(0.27f, 0.32f, 0.37f));
            var pendingMaterial = GetMaterial("Indicator Pending", new Color(0.9f, 0.08f, 0.06f));
            var readyMaterial = GetMaterial("Indicator Ready", new Color(0.06f, 0.85f, 0.16f));
            var darkMaterial = GetMaterial("Compartment Dark", new Color(0.08f, 0.08f, 0.09f));
            var litMaterial = GetMaterial("Compartment Lit", new Color(1f, 0.87f, 0.25f));

            var root = new GameObject(PuzzleRootName);
            CreateBlock(root.transform, "Power panel", new Vector3(0f, 1.07f, 1.32f),
                new Vector3(0.85f, 0.5f, 0.07f), panelMaterial, false);
            CreateBlock(root.transform, "Socket recess", new Vector3(0f, 1.055f, 1.265f),
                new Vector3(0.29f, 0.22f, 0.012f), cavityMaterial, false);

            var socketObject = new GameObject("Power socket (XR Socket Interactor)");
            socketObject.transform.SetParent(root.transform, false);
            socketObject.transform.localPosition = new Vector3(0f, 1.055f, 1.17f);
            var socketTrigger = socketObject.AddComponent<BoxCollider>();
            socketTrigger.isTrigger = true;
            socketTrigger.size = new Vector3(0.27f, 0.21f, 0.27f);
            var socket = socketObject.AddComponent<XRSocketInteractor>();
            socket.showInteractableHoverMeshes = false;
            var attach = new GameObject("Module snap pose").transform;
            attach.SetParent(socketObject.transform, false);
            attach.localPosition = new Vector3(0f, 0f, 0.035f);
            socket.attachTransform = attach;

            CreateBlock(root.transform, "Socket top rail", new Vector3(0f, 1.185f, 1.23f),
                new Vector3(0.33f, 0.025f, 0.08f), powerMaterial, false);
            CreateBlock(root.transform, "Socket left rail", new Vector3(-0.157f, 1.055f, 1.23f),
                new Vector3(0.025f, 0.25f, 0.08f), powerMaterial, false);
            CreateBlock(root.transform, "Socket right rail", new Vector3(0.157f, 1.055f, 1.23f),
                new Vector3(0.025f, 0.25f, 0.08f), powerMaterial, false);
            AddLabel(root.transform, "Socket marking PWR", "PWR", new Vector3(0f, 1.29f, 1.268f),
                Quaternion.Euler(0f, 180f, 0f), 0.0021f, Color.white);
            for (var i = -1; i <= 1; i += 2)
                CreateBlock(root.transform, "Socket match bar", new Vector3(i * 0.038f, 1.215f, 1.215f),
                    new Vector3(0.02f, 0.042f, 0.016f), markingMaterial, false);

            var indicator = CreateSphere(root.transform, "Status indicator", new Vector3(0.32f, 1.17f, 1.24f),
                Vector3.one * 0.085f, pendingMaterial);
            var compartment = CreateBlock(root.transform, "Compartment diffuser", new Vector3(0f, 0.91f, 1.265f),
                new Vector3(0.24f, 0.055f, 0.015f), darkMaterial, false);
            var compartmentLightObject = new GameObject("Compartment light");
            compartmentLightObject.transform.SetParent(root.transform, false);
            compartmentLightObject.transform.localPosition = new Vector3(0f, 0.97f, 1.15f);
            var compartmentLight = compartmentLightObject.AddComponent<Light>();
            compartmentLight.type = LightType.Point;
            compartmentLight.color = new Color(1f, 0.85f, 0.45f);
            compartmentLight.range = 1.1f;
            compartmentLight.intensity = 2f;
            compartmentLight.enabled = false;

            var powerHome = CreateHome(root.transform, "PWR home", new Vector3(-0.29f, 0.88f, 0.83f));
            var auxiliaryHome = CreateHome(root.transform, "AUX home", new Vector3(0.29f, 0.88f, 0.83f));
            var powerModule = CreateModule(root.transform, "PWR module - correct", powerHome.position,
                powerMaterial, markingMaterial, "PWR", true);
            var auxiliaryModule = CreateModule(root.transform, "AUX module - incorrect", auxiliaryHome.position,
                auxiliaryMaterial, markingMaterial, "AUX", false);

            var returnButtonObject = CreateBlock(root.transform, "Return modules button", new Vector3(0f, 0.84f, 0.64f),
                new Vector3(0.22f, 0.06f, 0.13f), resetMaterial, true);
            var returnButton = returnButtonObject.AddComponent<XRSimpleInteractable>();
            AddLabel(root.transform, "Return button marking", "RETURN", new Vector3(0f, 0.875f, 0.64f),
                Quaternion.Euler(-90f, 0f, 0f), 0.00115f, Color.white);

            var station = root.AddComponent<PowerStationPuzzle>();
            station.Configure(socket, attach, powerModule, auxiliaryModule, powerHome, auxiliaryHome,
                returnButton, indicator, readyMaterial, compartment.GetComponent<Renderer>(), litMaterial,
                compartmentLight);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Power puzzle saved in Prototype.unity.");
        }

        private static Transform CreateHome(Transform parent, string name, Vector3 position)
        {
            var home = new GameObject(name).transform;
            home.SetParent(parent, false);
            home.localPosition = position;
            return home;
        }

        private static XRGrabInteractable CreateModule(Transform parent, string name, Vector3 position,
            Material bodyMaterial, Material markingMaterial, string marking, bool twoBars)
        {
            var module = new GameObject(name);
            module.transform.SetParent(parent, false);
            module.transform.localPosition = position;
            var collider = module.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.18f, 0.11f, 0.24f);
            var body = module.AddComponent<Rigidbody>();
            body.mass = 0.35f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = module.AddComponent<XRGrabInteractable>();

            CreateBlock(module.transform, "Body", Vector3.zero, new Vector3(0.18f, 0.11f, 0.24f),
                bodyMaterial, false);
            AddLabel(module.transform, "Top marking", marking, new Vector3(0f, 0.057f, 0.02f),
                Quaternion.Euler(-90f, 0f, 0f), 0.00165f, Color.white);
            if (twoBars)
            {
                for (var i = -1; i <= 1; i += 2)
                    CreateBlock(module.transform, "Power mark bar", new Vector3(i * 0.037f, 0.058f, -0.075f),
                        new Vector3(0.022f, 0.006f, 0.052f), markingMaterial, false);
            }
            else
            {
                CreateSphere(module.transform, "Auxiliary mark dot", new Vector3(0f, 0.061f, -0.075f),
                    Vector3.one * 0.047f, markingMaterial);
            }

            return grab;
        }

        private static GameObject CreateBlock(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material, bool keepCollider)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(block.GetComponent<Collider>());
            return block;
        }

        private static Renderer CreateSphere(Transform parent, string name, Vector3 position,
            Vector3 scale, Material material)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.transform.SetParent(parent, false);
            sphere.transform.localPosition = position;
            sphere.transform.localScale = scale;
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            return sphere.GetComponent<Renderer>();
        }

        private static void AddLabel(Transform parent, string name, string text, Vector3 position,
            Quaternion rotation, float characterSize, Color color)
        {
            var label = new GameObject(name);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localRotation = rotation;
            var mesh = label.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = characterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                throw new InvalidOperationException("Unity's built-in LegacyRuntime font is unavailable.");
            mesh.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        private static void EnsureMaterialsFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LastSignal"))
                AssetDatabase.CreateFolder("Assets", "LastSignal");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/LastSignal", "Materials");
        }

        private static Material GetMaterial(string name, Color color)
        {
            var path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("URP Lit shader is unavailable.");

            material = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
