using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastSignal.Editor
{
    // Authored geometry and deterministic PBR maps. No downloaded content or gameplay components.
    public static class ServiceBayAtmospherePass
    {
        private const string Art = "Assets/Game/Art/";
        private const string TextureFolder = Art + "Textures/Surfaces";
        private const string MeshFolder = Art + "Meshes/Surfaces";
        private static Material paint, panel, deck, rubber, plastic, orange, scorch, steel, cyan;
        private static Mesh template;

        public static void Apply(Transform visuals, Transform prototype, Transform station)
        {
            EnsureFolder(Art + "Textures", "Surfaces");
            EnsureFolder(Art + "Meshes", "Surfaces");
            MakeTextures();
            SetMaterials();
            template = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "Meshes/Beveled Unit Box.asset");

            // Meter-based UVs and actual small bevels, rather than scaling a giant bevel with each panel.
            ConvertPanels(visuals);
            ConvertPanels(station.Find("Art - Electrical Cabinet"));
            ConvertPanels(station.Find("PWR module - correct/Art - Energy Cell"));
            ConvertPanels(station.Find("AUX module - incorrect/Art - Energy Cell"));
            var room = visuals.Find("Modular Room");
            AddPressureShell(room);
            DressRoom(room);
            DressConsole(visuals.Find("Repair Console Art"), prototype);
            DressCabinet(station);
            DressCell(station.Find("PWR module - correct"), true);
            DressCell(station.Find("AUX module - incorrect"), false);
            SetLighting(visuals, prototype, station);
            BakeGroup(room, "Room");
            BakeGroup(visuals.Find("Repair Console Art"), "Console");
            BakeGroup(station.Find("Art - Electrical Cabinet"), "Cabinet");
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child);
        }

        private static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/" + name + ".mat");

        private static void SetMaterials()
        {
            paint = Get("Dark Painted Metal"); panel = Get("Light Work Panel"); deck = Get("Graphite Floor");
            rubber = Get("Grip Rubber"); plastic = Get("Black Plastic"); orange = Get("Warning Orange");
            scorch = Get("Heat Scorched Metal"); cyan = Get("Work Cyan Emissive");
            steel = Get("Exposed Brushed Steel");
            if (steel == null)
            {
                steel = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Exposed Brushed Steel" };
                AssetDatabase.CreateAsset(steel, Art + "Materials/Exposed Brushed Steel.mat");
            }
            Surface(paint, "Paint", new Color(.24f,.31f,.36f), .75f);
            Surface(panel, "Paint", new Color(.63f,.65f,.60f), .7f);
            Surface(deck, "Deck", new Color(.37f,.40f,.41f), .75f);
            Surface(rubber, "Rubber", new Color(.085f,.097f,.10f), .6f);
            Surface(plastic, "Rubber", new Color(.10f,.12f,.14f), .3f);
            Surface(orange, "Paint", new Color(.82f,.38f,.095f), .4f);
            Surface(scorch, "Scorch", new Color(.36f,.26f,.19f), .7f);
            Surface(steel, "Paint", new Color(.53f,.56f,.56f), .25f);
            steel.SetFloat("_Metallic", .85f);
            Get("Emergency Red Emissive").SetColor("_EmissionColor", new Color(.8f,.018f,.008f));
            cyan.SetColor("_EmissionColor", new Color(.12f,.52f,.66f));
            Get("Ready Green Emissive").SetColor("_EmissionColor", new Color(.02f,.85f,.12f));
            if (File.Exists(PolyHavenPbrPass.ActiveMarker)) PolyHavenPbrPass.ApplyToExistingMaterials();
        }

        private static void Surface(Material material, string family, Color tint, float bump)
        {
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", LoadTexture(family, "Color"));
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTexture("_MetallicGlossMap", LoadTexture(family, "MetalSmooth"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", .65f);
            material.SetTexture("_BumpMap", LoadTexture(family, "Normal"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_BumpScale", bump);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static Texture2D LoadTexture(string family, string map) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{family}_{map}.png");

        private static void MakeTextures()
        {
            const int n = 512;
            foreach (var family in new[] { "Paint", "Deck", "Rubber", "Scorch" })
            {
                var previous=AssetImporter.GetAtPath($"{TextureFolder}/{family}_Normal.png");
                if (previous!=null && previous.userData=="LastSignal surface v4") continue;
                var colors = new Color[n*n]; var masks = new Color[n*n]; var height = new float[n*n];
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    float u = x/(float)n, v = y/(float)n;
                    float broad = TileNoise(u, v, 5f), grain = TileNoise(u, v, 83f);
                    float fine = Hash(x,y);
                    float dirt = Fade(.30f,.70f,broad);
                    float shade = .48f + .38f*dirt + .08f*grain;
                    float h = grain*.12f, metal = .23f, smooth = .30f + .2f*dirt;
                    if (family == "Paint")
                    {
                        // Sparse paint chips and long, fine abrasion marks, at physical sub-mm scale.
                        shade=.80f+.075f*broad+.025f*grain;
                        h=.045f*grain; smooth=.26f+.12f*broad;
                        bool scratch = Hash(x/23,y) > .995f && fine > .60f;
                        bool chip = grain < .26f && broad < .40f;
                        if (scratch || chip) { shade = .96f; metal = .78f; smooth = .46f; h -= .18f; }
                    }
                    else if (family == "Deck")
                    {
                        float px=u*4f, py=v*4f;
                        float a=px-Mathf.Floor(px)-.5f, b=py-Mathf.Floor(py)-.5f;
                        float sign=((Mathf.FloorToInt(px)+Mathf.FloorToInt(py))%2)==0 ? 1f : -1f;
                        float across=(a+sign*b)*.7071f, along=(a-sign*b)*.7071f;
                        float rib = (1f-Fade(.055f,.095f,Mathf.Abs(across))) *
                            (1f-Fade(.27f,.36f,Mathf.Abs(along)));
                        shade = .40f+.20f*dirt+.22f*rib+.025f*fine;
                        h = .85f*rib+.06f*grain; metal=.68f; smooth=.20f+.15f*rib;
                    }
                    else if (family == "Rubber")
                    {
                        float knurl = Mathf.Sin(u*Mathf.PI*128f)*Mathf.Sin(v*Mathf.PI*128f);
                        h = .15f*knurl+.1f*grain; shade=.70f+.10f*grain+.035f*knurl;
                        metal=.01f; smooth=.16f;
                    }
                    else
                    {
                        shade=.18f+.60f*dirt+.08f*grain;
                        h=.3f*grain; metal=.25f; smooth=.13f;
                    }
                    int k=y*n+x;
                    colors[k] = new Color(shade, shade*(family=="Scorch"?.89f:1f), shade*(family=="Scorch"?.76f:1f),1f);
                    masks[k] = new Color(metal,0f,0f,smooth);
                    height[k]=h;
                }
                var normals=new Color[n*n];
                float strength=family=="Deck"?1.2f:family=="Rubber"?.35f:.16f;
                for(int y=0;y<n;y++) for(int x=0;x<n;x++)
                {
                    float dx=height[y*n+(x+1)%n]-height[y*n+(x+n-1)%n];
                    float dy=height[((y+1)%n)*n+x]-height[((y+n-1)%n)*n+x];
                    var normal=new Vector3(-dx*strength,-dy*strength,1f).normalized;
                    normals[y*n+x]=new Color(normal.x*.5f+.5f,normal.y*.5f+.5f,normal.z*.5f+.5f,1f);
                }
                WriteTexture(family,"Color",colors,n); WriteTexture(family,"MetalSmooth",masks,n);
                WriteTexture(family,"Normal",normals,n);
            }
            AssetDatabase.Refresh();
            foreach(var family in new[]{"Paint","Deck","Rubber","Scorch"})
            foreach(var map in new[]{"Color","MetalSmooth","Normal"})
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath($"{TextureFolder}/{family}_{map}.png");
                bool normal=map=="Normal";
                if(importer.userData=="LastSignal surface v4") continue;
                importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.sRGBTexture=map=="Color";
                importer.mipmapEnabled=true; importer.isReadable=false;
                importer.wrapMode=TextureWrapMode.Repeat; importer.anisoLevel=2;
                importer.maxTextureSize=512;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings {
                    name="Android",overridden=true,maxTextureSize=512,format=TextureImporterFormat.ASTC_6x6 });
                importer.userData="LastSignal surface v4";
                importer.SaveAndReimport();
            }
        }

        private static float Fade(float a,float b,float value) => Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,value));

        private static float Hash(int x,int y)
        {
            uint h=unchecked((uint)(x*374761393+y*668265263+1907));
            h=(h^(h>>13))*1274126177u; return (h&65535)/65535f;
        }
        private static float TileNoise(float u,float v,float f)
        {
            float a=Mathf.Lerp(Mathf.PerlinNoise(u*f+17,v*f+31),Mathf.PerlinNoise((u-1)*f+17,v*f+31),u);
            float b=Mathf.Lerp(Mathf.PerlinNoise(u*f+17,(v-1)*f+31),Mathf.PerlinNoise((u-1)*f+17,(v-1)*f+31),u);
            return Mathf.Lerp(a,b,v);
        }
        private static void WriteTexture(string family,string map,Color[] pixels,int size)
        {
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,map!="Color");
            tex.SetPixels(pixels); tex.Apply();
            File.WriteAllBytes($"{TextureFolder}/{family}_{map}.png",tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        public static Mesh PanelMesh(Vector3 size)
        {
            if (template == null) template = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "Meshes/Beveled Unit Box.asset");
            return Bevel(size);
        }

        private static Mesh Bevel(Vector3 size, bool normalized=false)
        {
            string key=$"Plate_{Mathf.RoundToInt(size.x*10000)}_{Mathf.RoundToInt(size.y*10000)}_{Mathf.RoundToInt(size.z*10000)}"+(normalized?"_unit":"");
            string path=$"{MeshFolder}/{key}.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh!=null) return mesh;
            mesh=BuildPlate(size, normalized);
            mesh.name=key;
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }

        internal static Mesh BuildPlate(Vector3 size, bool normalized = false)
        {
            if (template == null) template = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "Meshes/Beveled Unit Box.asset");
            var mesh=UnityEngine.Object.Instantiate(template);
            float bevel=Mathf.Min(.009f,Mathf.Min(size.x,Mathf.Min(size.y,size.z))*.22f);
            var v=mesh.vertices;
            for(int i=0;i<v.Length;i++) for(int axis=0;axis<3;axis++)
                v[i][axis]=Mathf.Sign(v[i][axis])*(size[axis]*.5f-(Mathf.Abs(v[i][axis])>.49f?0f:bevel));
            mesh.vertices=v; mesh.RecalculateNormals();
            var normals=mesh.normals; var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                var a=new Vector3(Mathf.Abs(normals[i].x),Mathf.Abs(normals[i].y),Mathf.Abs(normals[i].z));
                uv[i]=a.y>=a.x&&a.y>=a.z?new Vector2(v[i].x,v[i].z)*2f:
                    a.x>=a.z?new Vector2(v[i].z,v[i].y)*2f:new Vector2(v[i].x,v[i].y)*2f;
            }
            mesh.uv=uv;
            if(normalized)
            {
                for(int i=0;i<v.Length;i++) v[i]=new Vector3(v[i].x/size.x,v[i].y/size.y,v[i].z/size.z);
                mesh.vertices=v; mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        private static void ConvertPanels(Transform parent)
        {
            foreach(var filter in parent.GetComponentsInChildren<MeshFilter>(true))
            {
                if(filter.sharedMesh==null||filter.sharedMesh.name!="Beveled Unit Box") continue;
                filter.sharedMesh=Bevel(filter.transform.localScale);
                filter.transform.localScale=Vector3.one;
            }
        }

        private static Transform Group(Transform parent,string name)
        {
            var t=new GameObject(name).transform; t.SetParent(parent,false); return t;
        }
        private static GameObject Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            var t=Group(parent,name); t.localPosition=position;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Bevel(size);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            return t.gameObject;
        }
        private static void Hide(Transform parent,string name)
        {
            var t=parent.Find(name); if(t!=null && t.TryGetComponent<Renderer>(out var r)) r.enabled=false;
        }
        private static void Label(Transform parent,string text,Vector3 position,Quaternion rotation,float size,Color color)
        {
            var t=Group(parent,"Stencil "+text); t.localPosition=position; t.localRotation=rotation;
            var label=t.gameObject.AddComponent<TextMesh>(); label.text=text; label.fontSize=64;
            label.characterSize=size; label.anchor=TextAnchor.MiddleCenter; label.alignment=TextAlignment.Center;
            label.color=color; label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.GetComponent<Renderer>().sharedMaterial=label.font.material;
        }

        private static void AddPressureShell(Transform room)
        {
            var shell=Group(room,"Continuous pressure liner");
            // Interior faces lie exactly outside the 5 x 5 m walkable floor. Overlapping corners seal bevel gaps.
            Box(shell,"Aft continuous wall",new Vector3(0,1.35f,2.55f),new Vector3(5.2f,2.9f,.10f),plastic);
            Box(shell,"Forward continuous wall",new Vector3(0,1.35f,-2.55f),new Vector3(5.2f,2.9f,.10f),plastic);
            Box(shell,"Port continuous wall",new Vector3(-2.55f,1.35f,0),new Vector3(.10f,2.9f,5.2f),plastic);
            Box(shell,"Starboard continuous wall",new Vector3(2.55f,1.35f,0),new Vector3(.10f,2.9f,5.2f),plastic);
            Box(shell,"Continuous ceiling",new Vector3(0,2.75f,0),new Vector3(5.2f,.18f,5.2f),plastic);
            Box(shell,"Floor substructure",new Vector3(0,-.09f,0),new Vector3(5.2f,.06f,5.2f),plastic);
        }

        private static void DressRoom(Transform room)
        {
            var detail=Group(room,"Service frames and repaired hull");
            foreach(float x in new[]{-2.34f,2.34f})
            {
                Box(detail,"Heavy corner column",new Vector3(x,1.32f,2.33f),new Vector3(.12f,2.59f,.14f),paint);
                Box(detail,"Ceiling perimeter beam",new Vector3(x,2.53f,0),new Vector3(.16f,.15f,4.65f),paint);
                Box(detail,"Lower maintenance belt",new Vector3(x, .38f,0),new Vector3(.05f,.13f,4.6f),scorch);
                for(int i=0;i<4;i++)
                {
                    float z=-1.85f+i*1.24f;
                    Box(detail,"Inset access cover",new Vector3(x, .69f,z),new Vector3(.045f,.49f,.84f),i%3==0?scorch:panel);
                    Box(detail,"Access pull recess",new Vector3(x-Mathf.Sign(x)*.03f,.80f,z),new Vector3(.016f,.035f,.18f),rubber);
                }
            }
            for(int i=0;i<4;i++)
            {
                float x=-1.86f+i*1.24f;
                Box(detail,"Aft raised mullion",new Vector3(x,1.33f,2.36f),new Vector3(.045f,2.5f,.06f),paint);
                foreach(float y in new[]{.19f,1.19f,1.45f,2.43f})
                {
                    Bolt(detail,new Vector3(x-.50f,y,2.39f),Quaternion.Euler(90,0,0),.012f);
                    Bolt(detail,new Vector3(x+.50f,y,2.39f),Quaternion.Euler(90,0,0),.012f);
                }
            }
            // Closed service hatch behind the player; no new interaction or collision surface.
            Box(detail,"Sealed hatch gasket",new Vector3(0,1.13f,-2.37f),new Vector3(1.42f,2.24f,.065f),rubber);
            foreach(float x in new[]{-.345f,.345f})
                Box(detail,"Hatch armour leaf",new Vector3(x,1.15f,-2.31f),new Vector3(.665f,2.10f,.07f),paint);
            Box(detail,"Hatch header",new Vector3(0,2.24f,-2.25f),new Vector3(1.5f,.11f,.13f),steel);
            Label(detail,"ACCESS SEALED",new Vector3(0,1.73f,-2.26f),Quaternion.Euler(0,180,0),.004f,new Color(.8f,.43f,.17f));
            foreach(float x in new[]{-.53f,.53f})
                Box(detail,"Hatch locking dog",new Vector3(x,1.08f,-2.22f),new Vector3(.12f,.28f,.09f),scorch);

            // Pipes follow the walls and ceiling, outside the controller workspace.
            Tube(detail,"Aft coolant line",new[]{new Vector3(-2.12f,.22f,2.29f),new Vector3(-2.12f,2.24f,2.29f),
                new Vector3(-1.96f,2.42f,2.29f),new Vector3(1.95f,2.42f,2.29f)},.027f,steel);
            Tube(detail,"Ceiling return line",new[]{new Vector3(1.97f,2.44f,2.29f),new Vector3(2.13f,2.44f,2.1f),
                new Vector3(2.13f,2.44f,-2.22f)},.025f,paint);
            for(int i=0;i<3;i++)
                Tube(detail,"Exposed insulated cable "+i,new[]{new Vector3(2.32f,2.40f,1.45f+i*.09f),
                    new Vector3(2.30f,2.08f,1.47f+i*.09f),new Vector3(2.28f,1.72f,1.52f+i*.09f),
                    new Vector3(2.33f,1.54f,1.80f+i*.09f)},.013f,i==1?orange:rubber);
            for(int i=0;i<3;i++)
            {
                var patch=Box(detail,"Riveted field repair",new Vector3(-1.52f+i*.27f,1.58f+i*.04f,2.36f),
                    new Vector3(.22f,.32f,.025f),i==1?scorch:steel);
                patch.transform.localRotation=Quaternion.Euler(0,0,i*4-4);
            }
            // A scorched panel hangs against the wall, with the solid pressure liner behind it.
            var peeled=Box(detail,"Delaminated wall sheet",new Vector3(2.29f,1.97f,2.08f),
                new Vector3(.018f,.63f,.29f),scorch);
            peeled.transform.localRotation=Quaternion.Euler(-7,-13,8);
            Box(detail,"Deck inspection hatch",new Vector3(1.45f,.014f,-1.20f),new Vector3(.77f,.016f,.96f),paint);
            Box(detail,"Recessed hatch grip",new Vector3(1.45f,.024f,-1.20f),new Vector3(.18f,.006f,.045f),rubber);
            foreach(float x in new[]{-.82f,.82f})
                for(int i=0;i<3;i++)
                    Box(detail,"Faded workzone dash",new Vector3(x,.009f,-.15f+i*.27f),new Vector3(.025f,.003f,.12f),orange);
            AddGrime(detail);
        }

        private static void AddGrime(Transform parent)
        {
            string path=TextureFolder+"/Coolant Stains.png";
            if(!File.Exists(path))
            {
                const int w=256,h=512;var pixels=new Color[w*h];
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                {
                    float u=x/(float)(w-1),v=y/(float)(h-1);
                    float border=Fade(0,.12f,u)*(1-Fade(.85f,1,u))*Fade(0,.12f,v)*(1-Fade(.94f,1,v));
                    float flow=Mathf.PerlinNoise(u*24f+13,v*2f+8);
                    float patch=Mathf.PerlinNoise(u*5f+12,v*4f+11);
                    float alpha=border*Mathf.Clamp01((flow-.35f)*2.7f)*Mathf.Clamp01((patch-.25f)*2)*.62f;
                    pixels[y*w+x]=new Color(.065f,.052f,.039f,alpha);
                }
                var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.SetPixels(pixels);tex.Apply();
                File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.alphaIsTransparency=true;
                importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=512;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Android",overridden=true,maxTextureSize=512,format=TextureImporterFormat.ASTC_6x6});
                importer.SaveAndReimport();
            }
            var material=Get("Coolant and Soot Deposits");
            if(material==null)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Coolant and Soot Deposits"};
                AssetDatabase.CreateAsset(material,Art+"Materials/Coolant and Soot Deposits.mat");
            }
            material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_Surface",1);material.SetFloat("_Blend",0);
            material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite",0);material.SetFloat("_Smoothness",.06f);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType","Transparent");material.renderQueue=(int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            var positions=new[]{new Vector3(-1.65f,1.66f,2.424f),new Vector3(.62f,1.61f,2.424f),
                new Vector3(2.424f,1.73f,1.82f),new Vector3(-2.424f,1.68f,-.5f)};
            var rotations=new[]{Quaternion.identity,Quaternion.identity,Quaternion.Euler(0,90,0),Quaternion.Euler(0,-90,0)};
            for(int i=0;i<positions.Length;i++)
            {
                string meshPath=MeshFolder+"/StainQuad.asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(mesh==null)
                {
                    mesh=new Mesh{name="StainQuad"};mesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
                    mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};mesh.triangles=new[]{0,2,1,0,3,2};
                    mesh.RecalculateNormals();mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,meshPath);
                }
                var t=Group(parent,"Coolant leak stain");t.localPosition=positions[i];t.localRotation=rotations[i];t.localScale=new Vector3(.94f,1.38f,1);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        private static void DressConsole(Transform art,Transform prototype)
        {
            foreach(var r in prototype.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.name!="Tabletop"&&r.name!="Table leg") continue;
                r.GetComponent<MeshFilter>().sharedMesh=Bevel(r.transform.localScale,true);
                r.sharedMaterial=r.name=="Tabletop"?panel:paint;
            }
            // Knee space remains open. Side braces give the existing four-legged table a service-console silhouette.
            foreach(float x in new[]{-.55f,.55f})
            {
                Box(art,"Console side brace",new Vector3(x,.51f,1.13f),new Vector3(.065f,.41f,.19f),paint);
                Box(art,"Foot isolator",new Vector3(x,.055f,.67f),new Vector3(.14f,.10f,.14f),rubber);
                Box(art,"Tool-side trim",new Vector3(x,.814f,.89f),new Vector3(.035f,.015f,.44f),steel);
            }
            Box(art,"Worn rubber work mat",new Vector3(0,.813f,.88f),new Vector3(.97f,.007f,.43f),rubber);
            // Put the pads below the modules without raising their physical resting surface.
            foreach(float x in new[]{-.29f,.29f})
                Box(art,"Cell contact pad",new Vector3(x,.819f,.83f),new Vector3(.215f,.003f,.27f),deck);
            Tube(art,"Cabinet supply cable",new[]{new Vector3(.42f,.45f,1.19f),new Vector3(.48f,.58f,1.29f),
                new Vector3(.46f,.82f,1.39f),new Vector3(.41f,.94f,1.39f)},.017f,rubber);
            Label(art,"MAINTENANCE  /  01",new Vector3(0,.684f,.526f),Quaternion.identity,.0023f,new Color(.65f,.72f,.72f));
        }

        private static void DressCabinet(Transform station)
        {
            var art=station.Find("Art - Electrical Cabinet");
            Hide(art,"Electrical face plate"); Hide(art,"Socket well shadow"); Hide(station,"Socket recess");
            // Four independent front plates surround a real recess; no plate cuts through the inserted module.
            foreach(float x in new[]{-.306f,.306f})
                Box(art,"Electrical side face",new Vector3(x,1.07f,1.287f),new Vector3(.218f,.50f,.035f),panel);
            Box(art,"Electrical top face",new Vector3(0,1.285f,1.287f),new Vector3(.40f,.10f,.035f),panel);
            Box(art,"Electrical bottom face",new Vector3(0,.858f,1.287f),new Vector3(.40f,.075f,.035f),panel);
            Box(art,"Socket backwall",new Vector3(0,1.061f,1.344f),new Vector3(.35f,.26f,.014f),rubber);
            foreach(float x in new[]{-.178f,.178f})
                Box(art,"Recess liner side",new Vector3(x,1.063f,1.303f),new Vector3(.012f,.25f,.093f),steel);
            foreach(float y in new[]{.94f,1.187f})
                Box(art,"Recess liner horizontal",new Vector3(0,y,1.303f),new Vector3(.35f,.01f,.093f),rubber);
            foreach(float x in new[]{-.075f,.075f})
                Box(art,"Module support shoe",new Vector3(x,.993f,1.26f),new Vector3(.031f,.014f,.14f),steel);
            foreach(var marker in station.GetComponentsInChildren<Transform>(true))
                if(marker.name=="Socket match bar")
                    marker.localPosition=new Vector3(Mathf.Sign(marker.localPosition.x)*.025f,1.253f,1.251f);
            foreach(float x in new[]{-.377f,.377f}) foreach(float y in new[]{.835f,1.32f})
                Bolt(art,new Vector3(x,y,1.256f),Quaternion.Euler(90,0,0),.011f);
            for(int i=0;i<4;i++)
                Box(art,"Left bank cooling slit",new Vector3(-.305f,.967f+i*.022f,1.264f),new Vector3(.11f,.007f,.008f),plastic);
            Box(art,"Indicator bezel",new Vector3(.32f,1.17f,1.261f),new Vector3(.105f,.105f,.024f),rubber);
            Box(art,"Cabinet service patch",new Vector3(.30f,.875f,1.26f),new Vector3(.15f,.075f,.013f),scorch);
            var mark=station.Find("Socket marking PWR").GetComponent<TextMesh>(); mark.text="PWR  II";
            mark.characterSize=.0038f; mark.transform.localPosition=new Vector3(0,1.285f,1.257f);
            var returnLabel=station.Find("Return button marking");
            returnLabel.localRotation=Quaternion.Euler(90,0,0);
            returnLabel.GetComponent<TextMesh>().characterSize=.0032f;
            var returnButton=station.Find("Return modules button");
            returnButton.GetComponent<MeshFilter>().sharedMesh=Bevel(returnButton.localScale,true);
        }

        private static void DressCell(Transform module,bool correct)
        {
            var art=module.Find("Art - Energy Cell");
            var body=module.Find("Body");
            body.GetComponent<MeshFilter>().sharedMesh=Bevel(body.localScale,true);
            body.GetComponent<Renderer>().sharedMaterial=steel;
            Hide(art,"Top armour"); Hide(art,"Grab bridge");
            foreach(var t in art.GetComponentsInChildren<Transform>()) if(t.name=="Handle foot")
                t.GetComponent<Renderer>().enabled=false;
            Box(art,"Inset label plate",new Vector3(0,.054f,-.020f),new Vector3(.137f,.004f,.14f),paint);
            foreach(float x in new[]{-.078f,.078f})
            {
                Box(art,"Armour corner rail",new Vector3(x,-.003f,0),new Vector3(.016f,.084f,.22f),rubber);
                for(int i=0;i<5;i++)
                    Box(art,"Cooling fin",new Vector3(x,0,-.071f+i*.027f),new Vector3(.02f,.063f,.007f),paint);
            }
            Tube(art,"Rounded insulated handle",new[]{new Vector3(-.054f,.049f,.077f),
                new Vector3(-.054f,.073f,.077f),new Vector3(-.043f,.083f,.077f),new Vector3(.043f,.083f,.077f),
                new Vector3(.054f,.073f,.077f),new Vector3(.054f,.049f,.077f)},.008f,rubber);
            foreach(float x in new[]{-.062f,.062f}) foreach(float z in new[]{-.094f,.094f})
                Bolt(art,new Vector3(x,.057f,z),Quaternion.identity,.0045f);
            var text=module.Find("Top marking"); text.localRotation=Quaternion.Euler(90,0,0);
            text.localPosition=new Vector3(0,.059f,.009f);
            text.GetComponent<TextMesh>().characterSize=.004f;
            text.GetComponent<TextMesh>().text=correct?"PWR":"AUX";
            Label(art,correct?"PWR / II":"AUX / O",new Vector3(0,-.01f,-.124f),Quaternion.identity,.002f,Color.white);
        }

        private static void SetLighting(Transform visuals,Transform prototype,Transform station)
        {
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.12f,.145f,.18f);
            RenderSettings.reflectionIntensity=.22f;
            var fill=prototype.Find("Directional Light").GetComponent<Light>();
            fill.intensity=.18f; fill.color=new Color(.55f,.70f,.85f); fill.shadows=LightShadows.None;
            var fixtures=visuals.Find("Emergency and work fixtures");
            var emergency=fixtures.Find("Red emergency pool").GetComponent<Light>();
            emergency.intensity=.75f; emergency.range=2.1f;
            var work=fixtures.Find("White blue repair lighting").GetComponent<Light>();
            work.transform.localPosition=new Vector3(0,2.31f,.55f);
            work.color=new Color(.75f,.87f,1f); work.intensity=.95f; work.enabled=true; work.range=3.4f;
            var compartment=station.Find("Compartment light").GetComponent<Light>();
            compartment.color=new Color(.55f,.85f,1f); compartment.intensity=.18f; compartment.range=1.0f;
        }

        private static void Bolt(Transform parent,Vector3 position,Quaternion rotation,float radius)
        {
            // Low-poly hex head, no Collider, no extra material.
            var go=Box(parent,"Hex fastener",position,new Vector3(radius*2f,.007f,radius*2f),steel);
            go.transform.localRotation=rotation;
            var slot=Box(parent,"Fastener slot",position+rotation*new Vector3(0,.0041f,0),new Vector3(radius*1.2f,.001f,.002f),rubber);
            slot.transform.localRotation=rotation;
        }

        private static void Tube(Transform parent,string name,Vector3[] path,float radius,Material material)
        {
            const int sides=8;
            var vertices=new List<Vector3>(); var uv=new List<Vector2>(); var triangles=new List<int>();
            float length=0;
            for(int p=0;p<path.Length;p++)
            {
                if(p>0) length+=Vector3.Distance(path[p-1],path[p]);
                var direction=p==0?path[1]-path[0]:p==path.Length-1?path[p]-path[p-1]:path[p+1]-path[p-1];
                direction.Normalize();
                var tangent=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up).normalized;
                var bitangent=Vector3.Cross(direction,tangent);
                for(int s=0;s<=sides;s++)
                {
                    float angle=s*Mathf.PI*2f/sides;
                    vertices.Add(path[p]+radius*(Mathf.Cos(angle)*tangent+Mathf.Sin(angle)*bitangent));
                    uv.Add(new Vector2(s/(float)sides,length*2f));
                    if(p>0&&s<sides)
                    {
                        int a=(p-1)*(sides+1)+s,b=p*(sides+1)+s;
                        triangles.Add(a);triangles.Add(a+1);triangles.Add(b);
                        triangles.Add(a+1);triangles.Add(b+1);triangles.Add(b);
                    }
                }
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            string safe=name.Replace(" ","_"); string file=$"{MeshFolder}/Tube_{safe}.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(existing!=null){UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;}else AssetDatabase.CreateAsset(mesh,file);
            var obj=Group(parent,name);obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }

        private static void BakeGroup(Transform root,string groupName)
        {
            var batches=new Dictionary<Material,List<CombineInstance>>();
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!renderer.enabled||!renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
                var material=renderer.sharedMaterial;
                if(!batches.TryGetValue(material,out var list)) { list=new List<CombineInstance>();batches[material]=list; }
                list.Add(new CombineInstance{mesh=filter.sharedMesh,transform=root.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                renderer.enabled=false;
            }
            foreach(var entry in batches)
            {
                string name=groupName+"_"+entry.Key.name.Replace(" ","_");
                var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(entry.Value.ToArray(),true,true);
                string path=$"{MeshFolder}/Batch_{name}.asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing!=null){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}
                else AssetDatabase.CreateAsset(mesh,path);
                var obj=Group(root,"Batched "+entry.Key.name);obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=entry.Key;
            }
        }
    }
}
