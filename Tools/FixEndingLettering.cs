var material = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/Game/Art/Ending/Ending lettering.mat");
material.shader = UnityEngine.Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
material.renderQueue = 4001;
UnityEditor.EditorUtility.SetDirty(material);
UnityEditor.AssetDatabase.SaveAssets();
return material.shader.name;
