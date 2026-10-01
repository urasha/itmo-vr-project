using System.IO;
using LastSignal.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Editor
{
    public static class EngineerGloveBuilder
    {
        const string Base = "Assets/Game/Art/Hands";
        const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        const string InputPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions";
        const string GlovePath = Base + "/Source/Lowpoly_Hand.fbx";

        [MenuItem("Last Signal/Build Engineer Gloves")]
        public static void Build()
        {
            Directory.CreateDirectory(Base + "/Materials");
            var cloth = Material("Glove graphite fabric", new Color(.09f,.12f,.15f), .05f, .38f);
            var gloveAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GlovePath);
            if (gloveAsset == null) throw new System.InvalidOperationException("Imported glove FBX missing: " + GlovePath);
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (actions == null) throw new System.InvalidOperationException("XRI input actions not found: " + InputPath);
            if (SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) throw new System.InvalidOperationException("XR Origin is missing");
            BuildHand(origin.transform, "Left Controller", "Left Controller Visual", "XRI Left Interaction", -1, actions, gloveAsset, cloth);
            BuildHand(origin.transform, "Right Controller", "Right Controller Visual", "XRI Right Interaction", 1, actions, gloveAsset, cloth);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("Engineer gloves built on both tracked controllers. Input, interactors, rays and haptics retained.");
        }

        static Material Material(string name, Color color, float metallic, float smoothness)
        {
            string path = Base + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cull", 0f); // The left glove mirrors the supplied single right-hand mesh.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void BuildHand(Transform origin, string controllerName, string visualName, string map, int side,
            InputActionAsset actions, GameObject gloveAsset, Material cloth)
        {
            var controller = Find(origin, controllerName);
            if (controller == null) throw new System.InvalidOperationException(controllerName + " missing");
            var visual = controller.Find(visualName);
            if (visual == null) throw new System.InvalidOperationException(visualName + " missing");
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var old = controller.Find("Engineer Glove Visual");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var hand = new GameObject("Engineer Glove Visual").transform;
            hand.SetParent(controller, false);
            // Grip-pose tracking supplies unrestricted pitch, yaw and roll. This offset places
            // the virtual palm around the physical Quest controller handle.
            hand.localPosition = new Vector3(side * .012f, -.018f, .045f);
            hand.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            var pose = hand.gameObject.AddComponent<EngineerGlovePose>();
            pose.actions = actions;
            pose.interactionMap = map;
            pose.grabInteractor = controller.GetComponentInChildren<NearFarInteractor>(true);
            if (pose.grabInteractor == null) throw new System.InvalidOperationException("NearFarInteractor missing on " + controllerName);

            var imported = Object.Instantiate(gloveAsset, hand, false);
            imported.name = side < 0 ? "Imported Glove - Left" : "Imported Glove - Right";
            imported.transform.localScale = new Vector3(side < 0 ? -.02f : .02f, .02f, .02f);
            imported.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            imported.transform.localPosition = new Vector3(0f, 0f, .043f);
            foreach (var light in imported.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light.gameObject);
            var empty = imported.transform.Find("Empty");
            if (empty != null) Object.DestroyImmediate(empty.gameObject);
            var skin = imported.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null || skin.bones.Length < 20) throw new System.InvalidOperationException("Glove FBX has no usable finger rig");
            skin.sharedMaterial = cloth;
            skin.updateWhenOffscreen = false;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows = false;
            pose.index = Bones(imported.transform, "Bone.012", "Bone.013", "Bone.014", "Bone.015");
            pose.middle = Bones(imported.transform, "Bone.008", "Bone.009", "Bone.010", "Bone.011");
            pose.ring = Bones(imported.transform, "Bone.004", "Bone.005", "Bone.006", "Bone.007");
            pose.pinky = Bones(imported.transform, "Bone.016", "Bone.017", "Bone.018", "Bone.019");
            pose.thumb = Bones(imported.transform, "Bone.001", "Bone.002", "Bone.003");
        }

        static Transform[] Bones(Transform root, params string[] names)
        {
            var result = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++)
                result[i] = Find(root, names[i]) ?? throw new System.InvalidOperationException("Missing glove bone " + names[i]);
            return result;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
