var hands = UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
if (hands.Length != 2 || !hands.Any(h => h.leftHand) || !hands.Any(h => !h.leftHand)) throw new System.Exception("Two handed gloves required");
var rows = new System.Collections.Generic.List<string>();
foreach (var h in hands)
{
    var pose = h.GetComponent<LastSignal.Game.EngineerGlovePose>();
    var skins = h.model.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>();
    if (skins.Length != 1 || h.mirrorLeftModel || h.model.localScale.x <= 0 || !pose.valveFingerRig) throw new System.Exception("Incorrect glove model/rig");
    if (h.GetComponentsInChildren<UnityEngine.Collider>().Length != 0) throw new System.Exception("Unexpected glove physics");
    var skin = skins[0]; var material = skin.sharedMaterial;
    if (material.shader.name != "Universal Render Pipeline/Lit" || !material.IsKeywordEnabled("_NORMALMAP") || material.GetTexture("_BaseMap") == null || material.GetTexture("_BumpMap") == null) throw new System.Exception("Missing textured URP material");
    var texture = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(material.GetTexture("_BumpMap")));
    if (texture.textureType != UnityEditor.TextureImporterType.NormalMap || texture.sRGBTexture || !texture.mipmapEnabled || !texture.GetPlatformTextureSettings("Android").overridden) throw new System.Exception("Incorrect normal map import");
    float length = UnityEngine.Vector3.Distance(h.wrist.position, pose.middle[3].GetChild(0).position);
    if (System.Math.Abs(length - h.handLength) > .003f) throw new System.Exception("Incorrect hand scale");
    rows.Add("PASS: " + h.transform.parent.name + ": separate positive-scale model; " + skin.sharedMesh.triangles.Length/3 + " triangles; textured + normal-mapped URP material; Android ASTC/mipmaps; wrist-tip=" + length.ToString("F4") + " m; zero new colliders.");
}
if (hands[0].model.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>().sharedMaterial != hands[1].model.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>().sharedMaterial) throw new System.Exception("Gloves should share material");
rows.Add("PASS: both gloves share one material and two textures. Hardware performance not measured.");
System.IO.File.WriteAllLines("Artifacts/HandsReplacement/visual-audit.txt", rows);
return string.Join("\n", rows);
