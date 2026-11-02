using System;
using System.IO;
using System.Linq;
using LastSignal.Game;
using UnityEngine;
using UnityEngine.Rendering;

public static class GlovePreview
{
    // Isolated studio render of the actual scene gloves. Never modifies their models/materials.
    public static string Main(string name = "Textured")
    {
        const int layer = 30;
        var stage = new GameObject("Temporary glove preview"); stage.transform.position = new Vector3(100, 100, 100);
        var alignments = UnityEngine.Object.FindObjectsByType<ControllerHandAlignment>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(a => a.leftHand ? 0 : 1).ToArray();
        for (int i = 0; i < 4; i++)
        {
            var alignment = alignments[i % 2];
            var model = UnityEngine.Object.Instantiate(alignment.model.gameObject, stage.transform);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var display = Quaternion.Euler(-90, 0, 0);
            if (i >= 2) display = Quaternion.Euler(0, 180, 0) * display;
            model.transform.rotation = display * Quaternion.Euler(alignment.modelEulerOffset);
            model.transform.localScale = alignment.model.localScale;
            var wrist = model.GetComponentsInChildren<Transform>().First(t => t.name == alignment.wrist.name);
            var position = stage.transform.position + new Vector3((i - 1.5f) * .16f, -.08f, 0);
            model.transform.position += position - wrist.position;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>()) { skin.updateWhenOffscreen = true; skin.shadowCastingMode = ShadowCastingMode.Off; }
        }
        foreach (var item in new[] { (new Vector3(25, -30, 0), 1.6f), (new Vector3(5, 130, 0), .75f) })
        {
            var lightObject = new GameObject("Preview light"); lightObject.transform.SetParent(stage.transform, false);
            lightObject.transform.rotation = Quaternion.Euler(item.Item1);
            var light = lightObject.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = item.Item2; light.cullingMask = 1 << layer;
        }
        var cameraObject = new GameObject("Preview camera"); cameraObject.transform.SetParent(stage.transform, false);
        var camera = cameraObject.AddComponent<Camera>(); camera.cullingMask = 1 << layer;
        camera.transform.position = stage.transform.position + new Vector3(0, .015f, -.6f); camera.transform.LookAt(stage.transform.position + new Vector3(0, .015f, 0));
        camera.orthographic = true; camera.orthographicSize = .15f; camera.nearClipPlane = .01f; camera.farClipPlane = 3;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.055f, .068f, .08f);
        var rt = RenderTexture.GetTemporary(1800, 800, 24); var previous = RenderTexture.active;
        var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); texture.Apply();
            Directory.CreateDirectory("Artifacts/HandsReplacement");
            File.WriteAllBytes("Artifacts/HandsReplacement/" + name + ".png", texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(stage);
        }
        return "Artifacts/HandsReplacement/" + name + ".png";
    }
}
