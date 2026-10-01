using System.IO;
using LastSignal.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Feedback;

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
            foreach (var item in Object.FindObjectsByType<XRBaseInteractable>(FindObjectsSortMode.None))
            {
                if (!(item is XRGrabInteractable) && !(item is XRSimpleInteractable)) continue;
                var feedback = item.GetComponent<HandHoverFeedback>() ?? item.gameObject.AddComponent<HandHoverFeedback>();
                feedback.interactable = item;
                if (item is XRGrabInteractable grab)
                {
                    // Keep the existing authored handle anchor and socket anchor. Dynamic attachment otherwise
                    // preserves an arbitrary body/ray hit and leaves the handle away from the palm.
                    grab.useDynamicAttach = false;
                }
            }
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
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            var old = controller.Find("Engineer Glove Visual");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var hand = new GameObject("Engineer Glove Visual").transform;
            hand.SetParent(controller, false);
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
            var wrist = Find(imported.transform, "Bone");
            float sourceLength = Vector3.Distance(wrist.position, pose.middle[3].position) / .02f;
            var palm = new GameObject("Palm Grip Anchor").transform;
            palm.SetParent(hand, false);
            var alignment = hand.gameObject.AddComponent<ControllerHandAlignment>();
            alignment.leftHand = side < 0;
            alignment.model = imported.transform;
            alignment.wrist = wrist;
            alignment.palmAnchor = palm;
            alignment.sourceWristToMiddleTip = sourceLength;
            alignment.handLength = .195f;
            alignment.wristOffset = new Vector3(side * .005f, 0, -.075f);
            // Source +Z is the fingers, -Y the palm, and the right thumb lies toward -X.
            // Opposite rolls put both palms inward and both thumbs upward in neutral grip pose.
            alignment.visualEulerOffset = new Vector3(0, 0, -side * 90f);
            alignment.ApplyCalibration();
            ConfigureInteraction(controller, origin, pose.grabInteractor, palm);
        }

        static void ConfigureInteraction(Transform controller, Transform origin, NearFarInteractor interactor, Transform palm)
        {
            var near = interactor.GetComponent<SphereInteractionCaster>();
            var far = interactor.GetComponent<CurveInteractionCaster>();
            var attach = interactor.GetComponent<InteractionAttachController>();
            attach.transformToFollow = palm;
            attach.useManipulationInput = false;
            attach.useDistanceBasedVelocityScaling = false;
            attach.useMomentum = false;
            interactor.farAttachMode = InteractorFarAttachMode.Near;
            near.castOrigin = palm;
            near.castRadius = .12f;
            near.physicsTriggerInteraction = QueryTriggerInteraction.Collide;
            far.castDistance = 1.15f;
            far.hitDetectionType = CurveInteractionCaster.HitDetectionType.Raycast;
            far.enableStabilization = false;
            far.raycastMask = Physics.DefaultRaycastLayers;
            // Keep the existing aim pose for pointing and the separate teleport interactor unchanged.
            var curveVisual = interactor.GetComponentInChildren<CurveVisualController>(true);
            curveVisual.enabled = false;
            var line = curveVisual.GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = 1f;
            line.startWidth = .0011f; line.endWidth = .0007f;
            line.numCapVertices = 2; line.numCornerVertices = 0;
            line.startColor = new Color(.48f,.7f,.8f,.25f);
            line.endColor = new Color(.65f,.82f,.9f,.45f);
            line.enabled = false;
            var policy = interactor.GetComponent<HandGrabPolicy>() ?? interactor.gameObject.AddComponent<HandGrabPolicy>();
            policy.interactor = interactor; policy.palm = palm; policy.playerRoot = origin;
            policy.wrist = palm.parent.GetComponent<ControllerHandAlignment>().wrist;
            policy.playerHead = origin.GetComponent<Unity.XR.CoreUtils.XROrigin>().Camera.transform;
            policy.nearCaster = near; policy.farCaster = far; policy.pointer = line;
            policy.teleportInteractor = controller.Find("Teleport Interactor").GetComponent<XRRayInteractor>();
            policy.nearDistance = .12f; policy.remoteDistance = 1f; policy.remoteTriggerThreshold = .2f;
            var haptics = interactor.GetComponent<SimpleHapticFeedback>();
            haptics.playHoverEntered = true;
            haptics.hoverEnteredData.amplitude = .08f; haptics.hoverEnteredData.duration = .035f;
            haptics.playHoverExited = false;
            haptics.allowHoverHapticsWhileSelecting = false;
            // Starter Assets is a prefab instance. Persist the component changes as instance overrides.
            foreach (var component in new Component[] { interactor, near, far, attach, curveVisual, line, haptics })
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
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
