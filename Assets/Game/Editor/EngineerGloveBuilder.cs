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
        const string Valve = Base + "/Valve";

        [MenuItem("Last Signal/Build Engineer Gloves")]
        public static void Build()
        {
            Directory.CreateDirectory(Base + "/Materials");
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Build gloves in Edit Mode.");
            ConfigureImports();
            var cloth = TexturedMaterial();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (actions == null) throw new System.InvalidOperationException("XRI input actions not found: " + InputPath);
            if (SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);
            var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) throw new System.InvalidOperationException("XR Origin is missing");
            BuildHand(origin.transform, "Left Controller", "Left Controller Visual", "XRI Left Interaction", -1, actions, LoadGlove("left"), cloth);
            BuildHand(origin.transform, "Right Controller", "Right Controller Visual", "XRI Right Interaction", 1, actions, LoadGlove("right"), cloth);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("Engineer gloves built on both tracked controllers. Input, interactors, rays and haptics retained.");
        }

        static GameObject LoadGlove(string side) => AssetDatabase.LoadAssetAtPath<GameObject>(Valve + "/Source/vr_glove_" + side + "_model_slim.fbx")
            ?? throw new System.InvalidOperationException("Valve glove model missing: " + side);

        static void ConfigureImports()
        {
            foreach (var side in new[] { "left", "right" })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(Valve + "/Source/vr_glove_" + side + "_model_slim.fbx");
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
                importer.isReadable = false; importer.SaveAndReimport();
            }
            foreach (var name in new[] { "vr_glove_color.jpg", "vr_glove_normal.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Valve + "/Textures/" + name);
                bool normal = name.Contains("normal");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal; importer.mipmapEnabled = true; importer.isReadable = false;
                importer.maxTextureSize = 1024; importer.filterMode = FilterMode.Trilinear; importer.anisoLevel = 2;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true; android.maxTextureSize = 1024;
                android.format = normal ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android); importer.SaveAndReimport();
            }
        }

        static Material TexturedMaterial()
        {
            var material = Material("Valve textile and leather glove", Color.white, .03f, .24f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Valve + "/Textures/vr_glove_color.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Valve + "/Textures/vr_glove_normal.png"));
            material.SetFloat("_BumpScale", .7f); material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Cull", 2); EditorUtility.SetDirty(material); return material;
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
            // Keep the authored palm anchor, pose component, input and all interactor references.
            var hand = controller.Find("Engineer Glove Visual");
            bool newHand = hand == null;
            if (newHand) { hand = new GameObject("Engineer Glove Visual").transform; hand.SetParent(controller, false); }
            var pose = hand.GetComponent<EngineerGlovePose>() ?? hand.gameObject.AddComponent<EngineerGlovePose>();
            var existingAlignment = hand.GetComponent<ControllerHandAlignment>();
            if (existingAlignment != null && existingAlignment.model != null) Object.DestroyImmediate(existingAlignment.model.gameObject);
            pose.actions = actions;
            pose.interactionMap = map;
            pose.grabInteractor = controller.GetComponentInChildren<NearFarInteractor>(true);
            if (pose.grabInteractor == null) throw new System.InvalidOperationException("NearFarInteractor missing on " + controllerName);

            var imported = Object.Instantiate(gloveAsset, hand, false);
            imported.name = side < 0 ? "Imported Glove - Left" : "Imported Glove - Right";
            imported.transform.localScale = Vector3.one;
            foreach (var light in imported.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light.gameObject);
            var empty = imported.transform.Find("Empty");
            if (empty != null) Object.DestroyImmediate(empty.gameObject);
            var skin = imported.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null || skin.bones.Length < 20) throw new System.InvalidOperationException("Glove FBX has no usable finger rig");
            skin.sharedMaterial = cloth;
            skin.updateWhenOffscreen = false;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            skin.receiveShadows = false;
            string suffix = side < 0 ? "l" : "r";
            pose.index = Finger(imported.transform, "index", suffix); pose.middle = Finger(imported.transform, "middle", suffix);
            pose.ring = Finger(imported.transform, "ring", suffix); pose.pinky = Finger(imported.transform, "pinky", suffix);
            pose.thumb = Bones(imported.transform, "finger_thumb_0_" + suffix, "finger_thumb_1_" + suffix, "finger_thumb_2_" + suffix);
            pose.valveFingerRig = true;
            var wrist = Find(imported.transform, "wrist_" + suffix);
            var tip = Find(imported.transform, "finger_middle_" + suffix + "_end");
            float sourceLength = Vector3.Distance(wrist.position, tip.position);
            var palm = existingAlignment != null ? existingAlignment.palmAnchor : null;
            if (palm == null) { palm = new GameObject("Palm Grip Anchor").transform; palm.SetParent(hand, false); }
            var alignment = existingAlignment ?? hand.gameObject.AddComponent<ControllerHandAlignment>();
            alignment.leftHand = side < 0;
            alignment.model = imported.transform;
            alignment.wrist = wrist;
            alignment.palmAnchor = palm;
            alignment.sourceWristToMiddleTip = sourceLength;
            alignment.mirrorLeftModel = false;
            // Source gloves already have correct chirality: fingers +Z, thumb +Y, palms inward.
            // Normalize each source to the existing hand-contact coordinate system without mirroring.
            alignment.modelEulerOffset = new Vector3(0, 0, side * 90);
            if (newHand)
            {
                alignment.handLength = .195f;
                alignment.wristOffset = new Vector3(side * .005f, 0, -.075f);
                alignment.visualEulerOffset = new Vector3(0, 0, -side * 90f);
            }
            alignment.ApplyCalibration();
            if (newHand) ConfigureInteraction(controller, origin, pose.grabInteractor, palm);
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
            far.hitDetectionType = CurveInteractionCaster.HitDetectionType.SphereCast;
            far.sphereCastRadius = .028f;
            far.enableStabilization = false;
            far.raycastMask = Physics.DefaultRaycastLayers;
            // Keep the existing aim pose for pointing and the separate teleport interactor unchanged.
            var curveVisual = interactor.GetComponentInChildren<CurveVisualController>(true);
            curveVisual.enabled = false;
            var line = curveVisual.GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = 1f;
            line.startWidth = .0032f; line.endWidth = .0025f;
            line.numCapVertices = 2; line.numCornerVertices = 0;
            line.startColor = new Color(.40f,.80f,.74f,.55f);
            line.endColor = new Color(.69f,1f,.94f,.95f);
            line.enabled = false;
            var policy = interactor.GetComponent<HandGrabPolicy>() ?? interactor.gameObject.AddComponent<HandGrabPolicy>();
            policy.interactor = interactor; policy.palm = palm; policy.playerRoot = origin;
            policy.wrist = palm.parent.GetComponent<ControllerHandAlignment>().wrist;
            policy.playerHead = origin.GetComponent<Unity.XR.CoreUtils.XROrigin>().Camera.transform;
            policy.nearCaster = near; policy.farCaster = far; policy.pointer = line;
            policy.teleportInteractor = controller.Find("Teleport Interactor").GetComponent<XRRayInteractor>();
            policy.nearDistance = .12f; policy.remoteDistance = 2.25f; policy.remoteTriggerThreshold = .2f;
            var haptics = interactor.GetComponent<SimpleHapticFeedback>();
            haptics.playHoverEntered = true;
            haptics.hoverEnteredData.amplitude = .08f; haptics.hoverEnteredData.duration = .035f;
            haptics.playHoverExited = false;
            haptics.allowHoverHapticsWhileSelecting = false;
            // Starter Assets is a prefab instance. Persist the component changes as instance overrides.
            foreach (var component in new Component[] { interactor, near, far, attach, curveVisual, line, haptics })
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        static Transform[] Finger(Transform root, string finger, string suffix) => Bones(root,
            "finger_" + finger + "_meta_" + suffix, "finger_" + finger + "_0_" + suffix,
            "finger_" + finger + "_1_" + suffix, "finger_" + finger + "_2_" + suffix);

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
