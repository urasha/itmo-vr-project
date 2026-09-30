using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastSignal.Editor
{
    /// <summary>Imports licensed PBR maps and applies them without touching gameplay objects or colliders.</summary>
    public static class PolyHavenPbrPass
    {
        const string Sources = "Assets/Game/Art/Textures/PolyHaven";
        const string Materials = "Assets/Game/Art/Materials";
        const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        const string PreviewRoot = "PBR Comparison Samples";
        const string WorktopMaterial = "PBR Worn Worktop";
        public const string ActiveMarker = Sources + "/ACTIVE.txt";
        struct Set
        {
            public string id, resolution, material;
            public int size;
            public float meters, normalStrength;
            public Color tint;
            public Set(string id,string resolution,string material,int size,float meters,float normalStrength,Color tint)
            {this.id=id;this.resolution=resolution;this.material=material;this.size=size;this.meters=meters;this.normalStrength=normalStrength;this.tint=tint;}
        }
        static readonly Set[] Sets = {
            new Set("blue_metal_plate","2k","PBR Blue Painted Metal",2048,2.5f,.65f,Color.white),
            new Set("metal_plate","1k","PBR Diamond Steel",1024,.5f,.8f,new Color(.66f,.70f,.77f)),
            new Set("metal_plate_02","2k","PBR Worn Service Panel",2048,2f,.55f,new Color(.77f,.82f,.87f)),
            new Set("rubber_tiles","1k","PBR Dark Rubber",1024,2f,.5f,Color.white)
        };
        [MenuItem("Last Signal/PBR/Preview Three Surfaces")]
        public static void Preview()
        {
            RequireScene();
            foreach(var set in Sets)ImportSet(set);
            BuildSamples();
            Save();
        }
        [MenuItem("Last Signal/PBR/Apply to Service Bay")]
        public static void Apply()
        {
            RequireScene();
            foreach(var set in Sets)ImportSet(set);
            ApplyToExistingMaterials();
            File.WriteAllText(ActiveMarker,"Poly Haven PBR surface pass active. Sources and licenses: CREDITS.md\n");
            AssetDatabase.ImportAsset(ActiveMarker);
            var comparison=GameObject.Find(PreviewRoot);
            if(comparison!=null)UnityEngine.Object.DestroyImmediate(comparison);
            // A thin finish on the existing table; the table's collider, pads and XR objects remain untouched.
            var tabletop=GameObject.Find("Tabletop");
            var old=tabletop.transform.Find("PBR Worktop Finish");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var finish=new GameObject("PBR Worktop Finish");finish.transform.SetParent(tabletop.transform,false);
            // Tabletop is a scaled prototype primitive; use the meter-UV mesh in world space.
            finish.transform.SetParent(null);finish.transform.position=new Vector3(0,.816f,.9f);
            finish.AddComponent<MeshFilter>().sharedMesh=ServiceBayAtmospherePass.PanelMesh(new Vector3(1.25f,.008f,.61f));
            finish.AddComponent<MeshRenderer>().sharedMaterial=Material(WorktopMaterial);
            finish.transform.SetParent(tabletop.transform,true);
            finish.transform.SetSiblingIndex(0);
            Save();
        }
        static void RequireScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first.");
            if(SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Open Prototype.unity first.");
        }
        static string Path(Set set,string map) => $"{Sources}/{set.id}/{set.id}_{map}_{set.resolution}.jpg";
        static string MaskPath(Set set) => $"{Sources}/{set.id}/{set.id}_URP_MetalSmooth.png";
        static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{name}.mat");
        static void ImportSet(Set set)
        {
            Configure(Path(set,"Diffuse"),set.size,true,false,false);
            Configure(Path(set,"nor_gl"),set.size,false,true,false);
            var maskImporter=AssetImporter.GetAtPath(MaskPath(set));
            bool repack=maskImporter==null||maskImporter.userData!="PolyHaven ARM to URP v1";
            Configure(Path(set,"arm"),set.size,false,false,repack);
            if(repack)PackMask(set);
            Configure(MaskPath(set),set.size,false,false,false);
            var mat=Material(set.material);
            if(mat==null)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=set.material};
                AssetDatabase.CreateAsset(mat,$"{Materials}/{set.material}.mat");
            }
            Assign(mat,set,set.meters,set.tint);
            if(set.id=="metal_plate_02")
            {
                var worktop=Material(WorktopMaterial);
                if(worktop==null){worktop=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=WorktopMaterial};AssetDatabase.CreateAsset(worktop,$"{Materials}/{WorktopMaterial}.mat");}
                Assign(worktop,set,set.meters,Color.white);
            }
            var arm=(TextureImporter)AssetImporter.GetAtPath(Path(set,"arm"));
            if(arm.isReadable){arm.isReadable=false;arm.SaveAndReimport();}
        }
        static void Configure(string path,int size,bool color,bool normal,bool readable)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer==null)throw new FileNotFoundException("PBR source missing",path);
            bool change=importer.textureType!=(normal?TextureImporterType.NormalMap:TextureImporterType.Default)
                ||importer.sRGBTexture!=color||importer.mipmapEnabled!=true||importer.isReadable!=readable
                ||importer.maxTextureSize!=size||importer.filterMode!=FilterMode.Trilinear||importer.anisoLevel!=4
                ||importer.wrapMode!=TextureWrapMode.Repeat||importer.textureCompression!=TextureImporterCompression.CompressedHQ;
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=color;importer.mipmapEnabled=true;importer.isReadable=readable;
            importer.maxTextureSize=size;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            var android=importer.GetPlatformTextureSettings("Android");
            var format=normal?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;
            if(!android.overridden||android.maxTextureSize!=size||android.format!=format)change=true;
            android.name="Android";android.overridden=true;android.maxTextureSize=size;android.format=format;
            importer.SetPlatformTextureSettings(android);
            if(change)importer.SaveAndReimport();
        }
        static void PackMask(Set set)
        {
            var path=MaskPath(set);
            var existing=AssetImporter.GetAtPath(path);
            if(existing!=null&&existing.userData=="PolyHaven ARM to URP v1")return;
            // Poly Haven ARM: R=ambient occlusion, G=roughness, B=metallic.
            // URP Lit: metallic in R, smoothness (=1-roughness) in A.
            var source=AssetDatabase.LoadAssetAtPath<Texture2D>(Path(set,"arm"));
            var input=source.GetPixels32();var output=new Color32[input.Length];
            for(int i=0;i<input.Length;i++)
                output[i]=new Color32(input[i].b,0,0,(byte)(255-input[i].g));
            var mask=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false,true);
            mask.SetPixels32(output);mask.Apply();File.WriteAllBytes(path,mask.EncodeToPNG());UnityEngine.Object.DestroyImmediate(mask);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            AssetImporter.GetAtPath(path).userData="PolyHaven ARM to URP v1";
            AssetImporter.GetAtPath(path).SaveAndReimport();
        }
        static void Assign(Material material,Set set,float meters,Color tint)
        {
            material.shader=Shader.Find("Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor",tint);
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path(set,"Diffuse")));
            material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Path(set,"nor_gl")));
            material.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath(set)));
            // PanelMesh UVs use 2 UV units per meter. Source physical width is set.meters.
            float tile=.5f/meters;
            foreach(var property in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap"})
                material.SetTextureScale(property,Vector2.one*tile);
            material.SetFloat("_Metallic",1);material.SetFloat("_Smoothness",1);
            material.SetFloat("_BumpScale",set.normalStrength);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");material.EnableKeyword("_NORMALMAP");
            material.enableInstancing=true;EditorUtility.SetDirty(material);
        }
        public static void ApplyToExistingMaterials()
        {
            Copy(Sets[0],"Dark Painted Metal",2.5f,Color.white);
            Copy(Sets[1],"Graphite Floor",.5f,new Color(.66f,.70f,.77f));
            Copy(Sets[2],"Heat Scorched Metal",2f,new Color(.77f,.82f,.87f));
            Copy(Sets[3],"Grip Rubber",2f,Color.white);
            // Keep the bright electrical work panel and emissive/status materials readable.
        }
        static void Copy(Set set,string material,float meters,Color tint) => Assign(Material(material),set,meters,tint);
        static void BuildSamples()
        {
            var old=GameObject.Find(PreviewRoot);if(old!=null)UnityEngine.Object.DestroyImmediate(old);
            var root=new GameObject(PreviewRoot).transform;
            Sample(root,"Deck trial",new Vector3(1,.018f,-1),new Vector3(.98f,.012f,.98f),Material(Sets[1].material));
            Sample(root,"Wall cassette trial",new Vector3(1.75f,2.01f,2.428f),new Vector3(1.46f,1.28f,.014f),Material(Sets[0].material));
            Sample(root,"Worktable trial",new Vector3(0,.816f,.9f),new Vector3(1.25f,.008f,.61f),Material(WorktopMaterial));
        }
        static void Sample(Transform root,string name,Vector3 position,Vector3 size,Material material)
        {
            var go=new GameObject(name);go.transform.SetParent(root);go.transform.position=position;
            go.AddComponent<MeshFilter>().sharedMesh=ServiceBayAtmospherePass.PanelMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static void Save()
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
    }
}
