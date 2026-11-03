using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace LastSignal.Game.Editor
{
    public static class EndingCreditsSetup
    {
        const string Folder = "Assets/Game/Art/Ending";
        static TMP_FontAsset font;
        static Material textMaterial, panelMaterial;
        [MenuItem("Last Signal/Build Ending Credits")]
        public static void Build() => Apply(UnityEngine.Object.FindFirstObjectByType<RescueResponse>());
        public static void Apply(RescueResponse rescue, bool saveScene = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity" || rescue == null)
                throw new InvalidOperationException("Open Prototype with LS-02 in Edit Mode.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            textMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Ending lettering.mat");
            if (textMaterial == null) { textMaterial = new Material(font.material); AssetDatabase.CreateAsset(textMaterial, Folder + "/Ending lettering.mat"); }
            textMaterial.shader = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
            textMaterial.renderQueue = 4001;
            panelMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Ending panels.mat");
            if (panelMaterial == null) { panelMaterial = new Material(Shader.Find("LastSignal/Ending Overlay")); AssetDatabase.CreateAsset(panelMaterial, Folder + "/Ending panels.mat"); }
            var ending = rescue.GetComponent<EndingCredits>(); if (ending == null) ending = rescue.gameObject.AddComponent<EndingCredits>();
            ending.rescue = rescue;
            ending.head = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>().Camera.transform;
            var old = rescue.transform.Find("Ending credits canvas"); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = Rect(rescue.transform, "Ending credits canvas", Vector2.zero, new Vector2(1280, 900));
            root.localScale = Vector3.one * .0008f;
            ending.canvas = root.gameObject.AddComponent<Canvas>(); ending.canvas.renderMode = RenderMode.WorldSpace;
            ending.canvas.overrideSorting = true; ending.canvas.sortingOrder = 1000;
            root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var trackedRaycaster = root.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            trackedRaycaster.checkFor3DOcclusion = false; trackedRaycaster.checkFor2DOcclusion = false;
            ending.group = root.gameObject.AddComponent<CanvasGroup>(); ending.group.alpha = 0;
            Image(root, "Dark peripheral veil", Vector2.zero, new Vector2(10000, 10000), new Color(.006f, .012f, .018f, .97f));
            Image(root, "End card", Vector2.zero, new Vector2(1280, 900), new Color(.020f, .035f, .046f, 1));
            Image(root, "Top signal rule", new Vector2(0, 400), new Vector2(1120, 3), new Color(.30f, .85f, .65f));
            Label(root, "Game completed", new Vector2(0, 355), new Vector2(1120, 55), "ИГРА ЗАВЕРШЕНА", 30, new Color(.38f, .90f, .68f));
            Label(root, "Game title", new Vector2(0, 255), new Vector2(1160, 110), "ПОСЛЕДНИЙ СИГНАЛ", 65, Color.white);
            Label(root, "Ending outcome", new Vector2(0, 145), new Vector2(1120, 90), "Сигнал принят. Помощь в пути.\nВы восстановили связь со станцией.", 32, new Color(.79f, .89f, .88f));
            ending.credits = Label(root, "Credits", new Vector2(0, -25), new Vector2(1120, 200), ending.creditsText, 27, new Color(.65f, .76f, .79f));
            Label(root, "Thanks", new Vector2(0, -165), new Vector2(1100, 55), "Спасибо за прохождение", 33, Color.white);
            var buttonRect = Rect(root, "Restart button", new Vector2(0, -265), new Vector2(530, 80));
            var image = buttonRect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.material = panelMaterial; image.color = new Color(.08f, .26f, .23f);
            ending.restartButton = buttonRect.gameObject.AddComponent<UnityEngine.UI.Button>(); ending.restartButton.targetGraphic = image;
            Label(buttonRect, "Restart lettering", Vector2.zero, new Vector2(510, 70), "НАЧАТЬ ЗАНОВО", 31, Color.white);
            ending.restartHint = Label(root, "Controller restart hint", new Vector2(0, -355), new Vector2(1150, 70), "Удерживайте A (справа) или X (слева) 1 секунду", 25, new Color(.65f, .76f, .79f));
            root.gameObject.SetActive(false);
            EditorUtility.SetDirty(ending); EditorUtility.SetDirty(textMaterial); EditorUtility.SetDirty(panelMaterial);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (saveScene) { AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); }
        }
        static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.sizeDelta = size; rect.anchoredPosition = position; return rect;
        }
        static void Image(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(parent, name, position, size).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color; image.material = panelMaterial; image.raycastTarget = false;
        }
        static TMP_Text Label(Transform parent, string name, Vector2 position, Vector2 size, string text, float fontSize, Color color)
        {
            var label = Rect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.fontSharedMaterial = textMaterial; label.fontSize = fontSize; label.text = text; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.Normal; label.raycastTarget = false; return label;
        }
    }
}
