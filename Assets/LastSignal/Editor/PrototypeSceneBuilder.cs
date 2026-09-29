using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Editor
{
    public static class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/LastSignal/Scenes/Prototype.unity";
        private const string RigPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        private const string RootName = "Last Signal Prototype";

        [MenuItem("Last Signal/Build Prototype Scene")]
        public static void Build()
        {
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);
            if (rigPrefab == null)
                throw new InvalidOperationException($"XR Origin prefab is missing: {RigPath}");

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null
                ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)
                : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.name == RootName)
                    UnityEngine.Object.DestroyImmediate(existing);
            }

            foreach (var existing in scene.GetRootGameObjects())
            {
                if (existing.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true) != null ||
                    existing.GetComponentInChildren<Camera>(true) != null)
                    throw new InvalidOperationException("The prototype already contains an XR Origin or camera outside the generated root.");
            }

            var root = new GameObject(RootName);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, scene);
            rig.transform.SetParent(root.transform, false);
            rig.transform.localPosition = Vector3.zero;

            CreateBlock(root.transform, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(5f, 0.1f, 5f));
            CreateBlock(root.transform, "Tabletop", new Vector3(0f, 0.77f, 0.9f), new Vector3(1.3f, 0.08f, 0.65f));
            foreach (var x in new[] { -0.54f, 0.54f })
            foreach (var z in new[] { 0.66f, 1.14f })
                CreateBlock(root.transform, "Table leg", new Vector3(x, 0.365f, z), new Vector3(0.08f, 0.73f, 0.08f));

            var cube = CreateBlock(root.transform, "Test grab cube", new Vector3(0f, 0.93f, 0.9f), Vector3.one * 0.2f);
            var body = cube.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var grab = cube.AddComponent<XRGrabInteractable>();
            grab.selectMode = InteractableSelectMode.Multiple;

            var lightObject = new GameObject("Directional Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;

            if (root.GetComponentsInChildren<Unity.XR.CoreUtils.XROrigin>(true).Length != 1 ||
                root.GetComponentsInChildren<Camera>(true).Length != 1)
                throw new InvalidOperationException("The generated scene must contain exactly one XR Origin and one camera.");

            System.IO.Directory.CreateDirectory("Assets/LastSignal/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            var buildScenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var buildScene in EditorBuildSettings.scenes)
            {
                if (buildScene.path != ScenePath)
                    buildScenes.Add(buildScene);
            }
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Last Signal] Prototype scene saved: {ScenePath}");
        }

        private static GameObject CreateBlock(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            return block;
        }
    }
}
