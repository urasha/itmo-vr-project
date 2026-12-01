using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    public static class PracticalTutorialSetup
    {
        public const string RootName = "Practical tutorial";
        [MenuItem("Last Signal/Build Practical Tutorial (LS-03)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            var tutorial = UnityEngine.Object.FindFirstObjectByType<PracticalTutorial>();
            if (tutorial == null) tutorial = new GameObject(RootName).AddComponent<PracticalTutorial>();
            Bind(tutorial);
            if (tutorial.hintCanvas == null) CreateCard(tutorial);
            ConfigureDiagrams(tutorial);
            tutorial.hintCanvas.gameObject.SetActive(false);
            EditorUtility.SetDirty(tutorial);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
        }
        // Equipment generators refresh only references; the card and Inspector tuning survive rebuilding.
        public static void RefreshIfPresent()
        {
            var tutorial = UnityEngine.Object.FindFirstObjectByType<PracticalTutorial>();
            if (tutorial == null) return;
            Bind(tutorial); EditorUtility.SetDirty(tutorial);
        }
        static void Bind(PracticalTutorial tutorial)
        {
            tutorial.flashlight = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>();
            tutorial.cabinet = UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            tutorial.power = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>();
            tutorial.antenna = UnityEngine.Object.FindFirstObjectByType<AntennaPuzzle>();
            tutorial.head = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>().Camera.transform;
            if (tutorial.flashlight == null || tutorial.cabinet == null || tutorial.power == null || tutorial.antenna == null)
                throw new InvalidOperationException("LS-03 needs the existing flashlight, spare cabinet, power and antenna.");
            var power = new SerializedObject(tutorial.power);
            tutorial.powerSocket = (UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor)power.FindProperty("socket").objectReferenceValue;
            tutorial.modules = new[] { (XRGrabInteractable)power.FindProperty("powerModule").objectReferenceValue,
                (XRGrabInteractable)power.FindProperty("auxiliaryModule").objectReferenceValue,
                (XRGrabInteractable)power.FindProperty("thirdModule").objectReferenceValue };
            // Override only the scene instance. Its first actual use is now a meaningful tutorial action.
            tutorial.flashlight.startOn = false; tutorial.flashlight.SetOn(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(tutorial.flashlight);
            EditorUtility.SetDirty(tutorial.flashlight);
            foreach (var manager in tutorial.head.root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (manager.GetType().Name != "ControllerInputActionManager") continue;
                var serialized = new SerializedObject(manager);
                var move = serialized.FindProperty("m_Move").objectReferenceValue as UnityEngine.InputSystem.InputActionReference;
                bool smooth = serialized.FindProperty("m_SmoothMotionEnabled").boolValue;
                if (move != null && move.action.actionMap.name.Contains("Left")) tutorial.leftSmoothMove = smooth;
                if (move != null && move.action.actionMap.name.Contains("Right")) tutorial.rightSmoothMove = smooth;
            }
        }
        static void CreateCard(PracticalTutorial tutorial)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            var panel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Ending/Ending panels.mat");
            var text = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Ending/Ending lettering.mat");
            if (font == null || panel == null || text == null) throw new InvalidOperationException("LS-02 ending assets missing.");
            var card = Rect(tutorial.transform, "Single contextual instruction", Vector2.zero, new Vector2(740, 310));
            card.localScale = Vector3.one * .0008f;
            tutorial.hintCanvas = card.gameObject.AddComponent<Canvas>();
            tutorial.hintCanvas.renderMode = RenderMode.WorldSpace; tutorial.hintCanvas.worldCamera = tutorial.head.GetComponent<Camera>();
            tutorial.hintCanvas.sortingOrder = 800;
            // Read-only instruction. No raycaster and no raycast targets to intercept real equipment.
            var background = card.gameObject.AddComponent<UnityEngine.UI.Image>(); background.raycastTarget = false;
            background.material = panel; background.color = new Color(.018f, .035f, .045f, .94f);
            var rule = Rect(card, "Service stripe", new Vector2(-352, 0), new Vector2(5, 270)).gameObject.AddComponent<UnityEngine.UI.Image>();
            rule.raycastTarget = false; rule.material = panel; rule.color = new Color(.35f, .83f, .71f);
            tutorial.heading = Label(card, "Current action", new Vector2(4, 108), new Vector2(665, 42), 26, new Color(.40f, .88f, .73f), font, text);
            tutorial.instruction = Label(card, "Only active instruction", new Vector2(4, 0), new Vector2(665, 164), 27, new Color(.90f, .94f, .94f), font, text);
            tutorial.skipHint = Label(card, "Skip control", new Vector2(4, -120), new Vector2(665, 45), 20, new Color(.64f, .75f, .78f), font, text);
        }
        static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        static void ConfigureDiagrams(PracticalTutorial tutorial)
        {
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/Hands/Tutorial controls.png");
            if (atlas == null) throw new InvalidOperationException("Tutorial controller atlas missing.");
            var card = tutorial.hintCanvas.transform;
            tutorial.leftDiagram = Diagram("Left control", -295);
            tutorial.rightDiagram = Diagram("Right control", -213);
            if (tutorial.diagramCaption == null)
                tutorial.diagramCaption = Label(card, "Control hand", new Vector2(-254,-59), new Vector2(170,32),
                    18, tutorial.heading.color, tutorial.heading.font, tutorial.heading.fontSharedMaterial);
            tutorial.diagramCaption.alignment = TextAlignmentOptions.Center;
            tutorial.instruction.rectTransform.anchoredPosition = new Vector2(88,0);
            tutorial.instruction.rectTransform.sizeDelta = new Vector2(500,178);
            tutorial.instruction.enableAutoSizing = true;
            tutorial.instruction.fontSizeMin = 22; tutorial.instruction.fontSizeMax = 27;

            UnityEngine.UI.RawImage Diagram(string name, float x)
            {
                var node = card.Find(name) ?? Rect(card, name, new Vector2(x,6), new Vector2(100,100));
                var image = node.GetComponent<UnityEngine.UI.RawImage>() ?? node.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                image.texture = atlas; image.raycastTarget = false;
                image.material = card.GetComponent<UnityEngine.UI.Image>().material;
                return image;
            }
        }
        static TMP_Text Label(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color, TMP_FontAsset font, Material material)
        {
            var label = Rect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.fontSharedMaterial = material; label.fontSize = fontSize; label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft; label.textWrappingMode = TextWrappingModes.Normal; label.raycastTarget = false;
            return label;
        }
    }
}
