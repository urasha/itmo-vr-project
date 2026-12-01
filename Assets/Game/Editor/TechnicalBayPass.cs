using System;
using System.Collections.Generic;
using System.Linq;
using LastSignal.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LastSignal.Game.Editor
{
    // Final environment pass over the authored puzzle scene. Source batches are shared
    // with the combat trial. Bake replacements exclusively into this scene's art folder.
    public static class TechnicalBayPass
    {
        public const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        const string Folder = "Assets/Game/Art/TechnicalBay";
        const string RootName = "Technical bay fabrication";
        static readonly Vector3 CartOffset = new(1.34f, 0, .69f);
        static readonly Dictionary<Material, List<CombineInstance>> parts = new();
        static readonly Dictionary<Vector3, Mesh> plates = new();
        static Transform root;
        static Material steel, blue, graphite, alloy, tread, grip, amber, lamp, locator;
        static Mesh rod;
        static Transform Find(string name) => GameObject.Find(name).transform;
        static Vector3 V(float x, float y, float z) => new(x,y,z);
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + name + ".mat");

        internal static void RefreshIfPresent()
        {
            if (GameObject.Find(RootName) != null) Apply();
        }

        [MenuItem("Last Signal/Models/Finish Technical Bay")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != ScenePath)
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Art", "TechnicalBay");
            var old = GameObject.Find(RootName);
            if (old) UnityEngine.Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;
            steel = Finish("Service laminate", "PBR Worn Service Panel", new Color(.72f,.75f,.75f), .33f);
            graphite = Finish("Graphite structure", "PBR Blue Painted Metal", new Color(.20f,.235f,.25f), .27f);
            blue = Finish("Petrol enamel", "PBR Blue Painted Metal", new Color(.42f,.56f,.60f), .32f);
            alloy = Finish("Rolled deck plate", "PBR Worn Worktop", new Color(.62f,.64f,.65f), .29f);
            amber = Finish("Safety enamel", "Warning Orange", new Color(.98f,.46f,.07f), .38f);
            tread=Mat("PBR Diamond Steel"); grip=Mat("PBR Dark Rubber"); lamp=Finish("Work lamp diffuser","Light Work Panel",Color.white,.25f);
            lamp.SetTexture("_BaseMap",null); lamp.EnableKeyword("_EMISSION"); lamp.SetColor("_EmissionColor",new Color(1.5f,1.38f,1.12f));
            amber.SetTexture("_BaseMap",null);
            locator=Finish("Locator lens","Light Work Panel",Color.white,.25f);
            locator.SetTexture("_BaseMap",null);locator.EnableKeyword("_EMISSION");locator.SetColor("_EmissionColor",new Color(.92f,.52f,.20f));
            rod = TransmitterSetup.RingMesh(.05f,0,.1f);
            try
            {
                EquipmentLayout();
                var hull = Find("Pressure hull and modular cladding");
                RefitBatches(hull);
                Stairs(hull);
                DeckAndWalls();
                Storage();
                Communications();
                Drive();
                Lighting();
                foreach (var pair in parts)
                {
                    var mesh = new Mesh { indexFormat = pair.Value.Sum(v => v.mesh.vertexCount) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.CombineMeshes(pair.Value.ToArray());
                    var go = Child("Fabrication - " + pair.Key.name);
                    go.AddComponent<MeshFilter>().sharedMesh = TransmitterSetup.SaveMesh(go.name,mesh,Folder);
                    var renderer=go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=pair.Key;
                    if (pair.Key==lamp)
                    {
                        var sequence=Find("Flashlight and power startup").GetComponent<StationPowerSequence>();
                        sequence.taskDiffuser=renderer; sequence.litDiffuser=lamp; sequence.unlitDiffuser=steel;
                        renderer.sharedMaterial=sequence.unlitDiffuser;
                    }
                }
            }
            finally
            {
                foreach (var mesh in plates.Values) UnityEngine.Object.DestroyImmediate(mesh);
                plates.Clear(); parts.Clear();
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        static GameObject Child(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(root,false); go.isStatic=true; return go;
        }
        static Material Finish(string name, string source, Color tint, float smooth)
        {
            var path=Folder+"/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m=new Material(Mat(source)); AssetDatabase.CreateAsset(m,path); }
            else m.CopyPropertiesFromMaterial(Mat(source));
            m.SetTexture("_MetallicGlossMap",null);m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_BumpScale",.30f);
            m.SetFloat("_Metallic", .32f); m.SetColor("_BaseColor",tint); m.SetFloat("_Smoothness",smooth); EditorUtility.SetDirty(m); return m;
        }
        static void Part(Mesh m, Material mat, Vector3 p, Quaternion rotation, Vector3 scale)
        {
            if (!parts.TryGetValue(mat,out var list)) parts[mat]=list=new List<CombineInstance>();
            list.Add(new CombineInstance {mesh=m,transform=Matrix4x4.TRS(p,rotation,scale)});
        }
        static void Box(Vector3 p, Vector3 size, Material mat, Quaternion? rotation=null)
        {
            if (!plates.TryGetValue(size,out var mesh)) plates[size]=mesh=ServiceBayAtmospherePass.BuildPlate(size);
            Part(mesh,mat,p,rotation??Quaternion.identity,Vector3.one);
        }
        static void Tube(Vector3 a, Vector3 b, float radius, Material mat)
        {
            var d=b-a; Part(rod,mat,(a+b)*.5f,Quaternion.FromToRotation(Vector3.forward,d),V(radius*20,radius*20,d.magnitude*10));
        }
        static void Beam(Vector3 a, Vector3 b, float width, float height, Material mat)
        {
            var d=b-a; Box((a+b)*.5f,V(width,height,d.magnitude),mat,Quaternion.LookRotation(d));
        }
        static void Collision(string name,Vector3 p,Vector3 size)
        {
            var go=Child(name); go.transform.position=p; go.AddComponent<BoxCollider>().size=size;
        }
        static void EquipmentLayout()
        {
            Find("Worn service work cart").position=V(0,0,.90f)+CartOffset;
            var table=Find("Tabletop"); var top=table.position; table.position=V(CartOffset.x,top.y,.90f+CartOffset.z);
            foreach (Transform leg in table.parent)
                if(leg.name=="Table leg") leg.gameObject.SetActive(false);
            Find("Return modules button").position=V(-.075f,.848f,.69f)+CartOffset;
            Find("Return button marking").position=V(.046f,.84f,.69f)+CartOffset;
            Find("AUX recovery").position=Find("AUX module - incorrect").position=V(.29f,.88f,.83f)+CartOffset;
            Find("Parts shelf").position=V(-2.75f,.82f,-1.70f);
            Find("Shelf service marker").position=V(-2.49f,.88f,-1.70f);
            Find("VENT recovery").position=Find("VENT module - incorrect").position=V(-2.75f,.94f,-1.70f);
            foreach(Transform child in Find("Power Module Search"))
                if(child.name=="Shelf support") child.gameObject.SetActive(false);

            var mount=Find("Flashlight start stand");
            mount.SetPositionAndRotation(V(-1.13f,.19f,2.22f),Quaternion.identity);
            mount.Find("Stand foot")?.gameObject.SetActive(false);
            mount.Find("Stand upright")?.gameObject.SetActive(false);
            var home=mount.Find("Flashlight start pose"); home.localRotation=Quaternion.Euler(0,180,0); Find("Industrial flashlight").SetPositionAndRotation(home.position,home.rotation);
            var belt=GameObject.Find("Flashlight belt holster");
            if (belt != null) UnityEngine.Object.DestroyImmediate(belt);
            Box(V(-1.13f,1.18f,2.394f),V(.41f,.43f,.082f),graphite);
            foreach(float x in new[]{-1.27f,-.99f})
            {
                Beam(V(x,.99f,2.38f),V(x,1.10f,2.11f),.032f,.032f,steel);
                Tube(V(x,1.33f,2.356f),V(x,1.33f,2.346f),.018f,steel);
            }
            Box(V(-1.13f,1.35f,2.345f),V(.18f,.012f,.012f),locator);
            var sign=Find("Mounted sign - SERVICE ACCESS").Find("Stencil");
            const string isolated="ОТСЕК ИЗОЛИРОВАН";
            if (sign.TryGetComponent<TMP_Text>(out var label)) label.text=isolated;
            else sign.GetComponent<TextMesh>().text=isolated;
        }

        // Every rewrite starts with the upstream mesh. Keep its GUID in the generated
        // filename so a repeat or an upstream rebuild never transforms geometry twice.
        static void Refit(MeshFilter f, Func<Vector3,Vector3,Vector3,bool> discard, Func<Vector3,Vector3> move=null)
        {
            var src=f.sharedMesh; string path=AssetDatabase.GetAssetPath(src);
            if(path.StartsWith(Folder+"/Refit ",StringComparison.Ordinal))
                src=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(src.name.Substring(6)));
            string id=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(src));
            var v=src.vertices; var tris=src.triangles; var keep=new List<int>(tris.Length);
            for(int i=0;i<tris.Length;i+=3)
                if(!discard(v[tris[i]],v[tris[i+1]],v[tris[i+2]])) {keep.Add(tris[i]);keep.Add(tris[i+1]);keep.Add(tris[i+2]);}
            bool changed=keep.Count!=tris.Length || (move!=null && v.Any(p=>move(p)!=p));
            if(!changed) {f.sharedMesh=src;return;}
            var output=StructuralFinishPass.Compact(src,keep);
            if(move!=null) {output.vertices=output.vertices.Select(move).ToArray();output.RecalculateBounds();}
            f.sharedMesh=TransmitterSetup.SaveMesh("Refit "+id,output,Folder);
        }
        static void RefitBatches(Transform hull)
        {
            var markers=hull.Cast<Transform>().Where(t=>t.name=="Handrail" || t.name=="Railing infill" || t.name=="Deck tile" || t.name=="Future service bench" || t.name=="Service bench foot" || t.name=="Transmitter blank cabinet" || t.name=="Transmitter rack plinth").ToArray();
            var keys=new HashSet<string>();
            foreach(var t in markers)
            {
                t.GetComponent<MeshRenderer>().enabled=false;
                var m=t.GetComponent<MeshFilter>().sharedMesh;var v=m.vertices.Select(t.TransformPoint).ToArray();var tris=m.triangles;
                for(int i=0;i<tris.Length;i+=3) keys.Add(StructuralFinishPass.TriangleKey(v[tris[i]],v[tris[i+1]],v[tris[i+2]]));
                if(t.name=="Railing infill" || t.name=="Future service bench" || t.name=="Service bench foot" || t.name=="Transmitter blank cabinet" || t.name=="Transmitter rack plinth") t.GetComponent<Collider>().enabled=false;
            }
            foreach(Transform t in hull)
                if(t.name.StartsWith("Expansion ")) Refit(t.GetComponent<MeshFilter>(),(a,b,c)=>keys.Contains(StructuralFinishPass.TriangleKey(a,b,c)));
            // Old stock table trim and its fasteners are baked into the hardware mesh.
            foreach(Transform t in Find("Station finished hardware"))
                if(t.name.StartsWith("Finished hardware ")) Refit(t.GetComponent<MeshFilter>(),(a,b,c)=>{
                    var p=(a+b+c)/3;
                    return (p.x < -2.29f && p.x > -3.24f && p.z > -1.40f && p.z < -.21f && p.y<.93f) || (p.y<.04f && p.y>=0);
                });
            var console=Find("Communications panel");
            foreach(var f in console.Find("Static console castings").GetComponentsInChildren<MeshFilter>())
                Refit(f,(a,b,c)=>Mathf.Max(a.y,Mathf.Max(b.y,c.y)) < -.36f);
            foreach(var collider in console.GetComponents<BoxCollider>())
                if(collider.center.y < -.5f) collider.enabled=false;
            var pedestalLabel=console.Find("Pedestal equipment number");
            if(pedestalLabel != null) pedestalLabel.gameObject.SetActive(false);
            var deckBounds=new Bounds(V(0,.82f,.86f),V(1.02f,.13f,.57f));
            foreach(var f in Find("Static equipment fittings").GetComponentsInChildren<MeshFilter>())
                Refit(f,(a,b,c)=>false,p=>deckBounds.Contains(p)?p+CartOffset:p);
        }
        static void Stairs(Transform hull)
        {
            foreach (Transform t in hull)
            {
                if(t.name!="Handrail")continue;
                var col=t.GetComponent<BoxCollider>();var direction=t.forward*col.size.z*.5f;
                var a=t.position-direction;var b=t.position+direction;
                Tube(a,b,.038f,amber);
                foreach(float h in new[]{.35f,.64f}) Tube(a-Vector3.up*h,b-Vector3.up*h,.014f,steel);
                Beam(a-Vector3.up*.915f,b-Vector3.up*.915f,.065f,.155f,graphite);
                Beam(a-Vector3.up*1.04f,b-Vector3.up*1.04f,.105f,.085f,steel);
            }
            for(int i=0;i<4;i++)
            {
                float t=(i+.35f)/4; var rail=Vector3.Lerp(V(5.04f,1,-.15f),V(5.04f,3.5f,-4.3f),t)-Vector3.up*.88f;
                Box(V(5.26f,rail.y,rail.z),V(.44f,.075f,.082f),steel);
                Box(V(5.416f,rail.y,rail.z),V(.04f,.21f,.19f),graphite);
            }
            Beam(V(.57f,2.19f,-4.51f),V(5.15f,2.19f,-4.51f),.16f,.15f,graphite);
            foreach(float x in new[]{.68f,5.06f}) Beam(V(x,1.78f,-4.55f),V(x,2.18f,-4.99f),.10f,.11f,steel);
        }
        static void DeckAndWalls()
        {
            for(int x=0;x<5;x++)for(int z=0;z<5;z++)
                Box(V(-2.60f+x*1.8f,.004f,-6.50f+z*2),V(1.794f,.010f,1.994f),alloy);
            foreach(var mat in new[]{(V(0,.012f,.71f),V(.94f,.009f,.85f)),(V(-1.48f,.012f,-4.61f),V(.78f,.009f,2.56f)),(V(4.18f,.012f,.24f),V(1.64f,.009f,.65f))})
                Box(mat.Item1,mat.Item2,tread);
            // Local X runs along each wall, local negative Z faces the aisle.
            void Wall(Vector3 origin,float yaw,int bays,float pitch,bool door)
            {
                var rotation=Quaternion.Euler(0,yaw,0);
                void Panel(float x,float y,float z,float w,float h,float d,Material m)
                    =>Box(origin+rotation*V(x,y,z),V(w,h,d),m,rotation);
                for(int i=0;i<bays;i++)
                {
                    float x=(i-(bays-1)*.5f)*pitch;
                    // Leave the entire existing access frame and auxiliary plumbing exposed.
                    if(!door || Mathf.Abs((origin+rotation*V(x,0,0)).x+1)>1.4f)
                    {
                        Panel(x,.56f,-.04f,pitch-.024f,.93f,.06f,steel);
                        Panel(x,.105f,-.077f,pitch-.014f,.09f,.03f,graphite);
                        Panel(x,1.063f,-.058f,pitch-.008f,.055f,.06f,graphite);
                        Panel(x+pitch*.3f,.79f,-.08f,.14f,.032f,.022f,grip);
                    }
                    Panel(x,4.61f,-.084f,pitch-.025f,.48f,.19f,graphite);
                    if(i%3==1)
                    {
                        Panel(x,4.61f,-.19f,pitch*.67f,.32f,.035f,grip);
                        for(int j=0;j<5;j++) Panel(x,4.49f+j*.059f,-.218f,pitch*.61f,.022f,.050f,steel);
                    }
                    Panel(x,4.89f,-.13f,pitch-.009f,.046f,.15f,steel);
                    if(i%2==0) Panel(x,5.016f,-.15f,.075f,.20f,.23f,graphite);
                    for(int j=0;j<2;j++)
                    {
                        var a=origin+rotation*V(x-pitch/2,4.97f+j*.078f,-.23f);
                        Tube(a,a+rotation*Vector3.right*pitch,j==0?.031f:.024f,j==0?grip:amber);
                    }
                }
            }
            Wall(V(1,0,2.435f),0,6,1.50f,false);Wall(V(1,0,-7.435f),180,6,1.50f,true);
            Wall(V(-3.435f,0,-2.5f),-90,8,1.25f,false);Wall(V(5.435f,0,-2.5f),90,8,1.25f,false);
        }
        static void Storage()
        {
            // Bed and back rail tie the shelf into the cabinet at its non-hinged end.
            Box(V(-3.04f,.79f,-1.73f),V(.17f,.11f,1.09f),graphite);
            Box(V(-3.21f,.74f,-1.70f),V(.42f,.12f,.85f),graphite);
            foreach(float z in new[]{-2.03f,-1.38f})
            {
                Box(V(-3.38f,.63f,z),V(.08f,.45f,.115f),steel);
                Beam(V(-3.35f,.47f,z),V(-2.51f,.779f,z),.052f,.052f,graphite);
            }
            Box(V(-2.75f,.874f,-1.70f),V(.34f,.009f,.43f),grip);
            foreach(float z in new[]{-1.905f,-1.495f}) Box(V(-2.75f,.884f,z),V(.34f,.021f,.025f),steel);
            Box(V(-2.76f,.98f,-2.180f),V(.55f,.24f,.045f),blue);
        }
        static void Communications()
        {
            Box(V(-2.107f,.827f,-4.60f),V(.79f,.10f,2.50f),graphite);
            Box(V(-2.107f,.884f,-4.60f),V(.78f,.014f,2.49f),grip);
            Collision("Communications bench collision",V(-2.107f,.834f,-4.60f),V(.79f,.114f,2.50f));
            foreach(float z in new[]{-5.77f,-3.41f})
            {
                foreach(float x in new[]{-2.42f,-1.80f})
                {
                    Box(V(x,.38f,z),V(.065f,.76f,.065f),graphite);
                    Box(V(x,.032f,z),V(.14f,.064f,.15f),steel);
                }
                Beam(V(-2.40f,.39f,z),V(-1.82f,.77f,z),.05f,.05f,steel);
            }
            Box(V(-2.405f,.40f,-4.59f),V(.07f,.09f,2.41f),graphite);
            // Instrument feet meet the bench top at 0.891 m.
            foreach(float z in new[]{-5.26f,-4.34f,-3.86f,-3.42f})
            {
                Box(V(-2.22f,.996f,z),V(.24f,.210f,.075f),graphite);
                Box(V(-2.22f,.904f,z),V(.32f,.026f,.13f),steel);
            }
            for(int j=0;j<2;j++)
            {
                float y=1.60f+j*.085f;
                Tube(V(-2.24f,y,-4.55f),V(-2.24f,y,-3.64f),.025f,grip);
                Box(V(-2.24f,y,-4.30f),V(.075f,.068f,.031f),steel);
            }
        }
        static void Drive()
        {
            const float x=3.90f,z=-6.865f;
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/Antenna gearbox.fbx");
            var gearbox=(GameObject)PrefabUtility.InstantiatePrefab(asset,root);
            gearbox.transform.localPosition=V(x,3.20f,z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(gearbox.transform);
            foreach(var renderer in gearbox.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial=renderer.name switch { "Enamel"=>blue, "Graphite"=>graphite, "Machined"=>steel, _=>throw new InvalidOperationException(renderer.name) };
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            foreach(float dx in new[]{-.34f,.34f})
            {
                Box(V(x+dx,2.85f,z),V(.11f,.70f,.32f),graphite);
                Box(V(x+dx,2.53f,z),V(.21f,.06f,.42f),steel);
            }
            Box(V(x,3.166f,z),V(1.02f,.094f,.67f),steel);
            Tube(V(x,3.985f,z-.015f),V(x,5.30f,z-.015f),.138f,graphite);
            foreach(float y in new[]{4f,4.24f,4.96f,5.27f}) Tube(V(x,y-.034f,z-.015f),V(x,y+.034f,z-.015f),.173f,steel);
            Tube(V(x,5.26f,z-.015f),V(x,5.35f,z-.015f),.285f,graphite);
            // Align the complete drive with the console inlet for a straight connection.
            Tube(V(2.88f,3.56f,z-.035f),V(x-.68f,3.56f,z-.035f),.075f,steel);
            Box(V(x,2.88f,z),V(.80f,.10f,.28f),graphite);
            Collision("Antenna gearbox housing",V(x-.18f,3.56f,z),V(1.12f,.81f,.70f));
        }
        static void Lighting()
        {
            var sequence=Find("Flashlight and power startup").GetComponent<StationPowerSequence>();
            sequence.repair.transform.rotation=Quaternion.LookRotation(V(-.32f,1.15f,1.56f)-sequence.repair.transform.position);
            sequence.repair.type=LightType.Spot; sequence.repair.spotAngle=112; sequence.repair.innerSpotAngle=68;
            sequence.repair.color=new Color(.91f,.94f,1);
            sequence.upper.color=new Color(.85f,.91f,1);
            sequence.fillPowered=.65f; sequence.repairPowered=4.0f; sequence.upperPowered=3.1f;
            sequence.ambientPowered=new Color(.32f,.35f,.39f); sequence.reflectionPowered=.45f;
            sequence.taskLights = new[] {
                WorkLight("Radio bench light", V(-1.83f,2.40f,-4.50f), V(-2.2f,1.0f,-4.50f), .85f),
                WorkLight("Stores bench light", V(-2.32f,2.08f,-1.93f), V(-2.84f,.82f,-2.18f), .60f),
                WorkLight("Antenna service light", V(2.54f,4.78f,-6.12f), V(2.65f,3.47f,-6.90f), 1.18f)
            };
        }
        static Light WorkLight(string name,Vector3 p,Vector3 target,float width)
        {
            bool rear = name.StartsWith("Antenna");
            var rotation = Quaternion.Euler(0,rear?0:90,0);
            Box(p+Vector3.up*.034f,V(width,.075f,.18f),graphite,rotation);
            Box(p-Vector3.up*.009f,V(width-.07f,.016f,.12f),lamp,rotation);
            for(int i=-1;i<=1;i+=2)
            {
                var lug=p+rotation*V(i*(width*.37f),.063f,0);
                var wall=rear?V(lug.x,lug.y,-7.40f):V(-3.40f,lug.y,lug.z);
                Beam(lug,wall,.038f,.042f,steel);
                Box(wall,V(.11f,.16f,.11f),graphite);
            }
            var go=Child(name);go.transform.position=p-Vector3.up*.015f;go.transform.LookAt(target);
            var l=go.AddComponent<Light>();l.type=LightType.Spot;l.shadows=LightShadows.None;l.spotAngle=102;
            l.innerSpotAngle=60;l.range=4.0f;l.color=new Color(1,.92f,.78f);
            l.intensity=0;l.enabled=false;return l;
        }
    }
}
