using System;
using System.Collections.Generic;
using System.Linq;
using LastSignal.Game;
using LastSignal.Game.Audio;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace LastSignal.Editor
{
    /// <summary>Replaces only the room dressing. Power station, sound and XR references survive.</summary>
    public static class StationExpansionBuilder
    {
        const string RootName = "Station Expansion";
        const string Materials = "Assets/Game/Art/Materials/";
        static Material dark, light, floor, rubber, metal, orange, cyan, damaged;
        static Transform root, geometry;

        [MenuItem("Last Signal/Expand and Repair Station")]
        public static void Build()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype.unity outside Play Mode.");
            var station = GameObject.Find("Power Puzzle");
            var visual = GameObject.Find("Service Bay Visuals");
            if (station == null || visual == null) throw new InvalidOperationException("Existing station missing.");
            LoadMaterials();
            FixTextures();
            // The old room was decorative, with no wall/ceiling colliders. Remove that whole owned group.
            var oldRoom = visual.transform.Find("Modular Room");
            if (oldRoom != null) UnityEngine.Object.DestroyImmediate(oldRoom.gameObject);
            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;
            geometry = Group(root, "Pressure hull and modular cladding");
            Shell(); FloorAndCeiling(); Walls(); Platform(); Zones(station.transform); FixPowerDetails(station.transform);
            ConfigurePhysics(); LightingAndSound();
            foreach(var text in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var stencil=text.GetComponent<WorldStencilText>()??text.gameObject.AddComponent<WorldStencilText>();
                stencil.shader=Shader.Find("LastSignal/WorldStencil");stencil.Refresh();EditorUtility.SetDirty(stencil);
            }
            Combine(geometry);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Expanded sealed station saved: 9 x 10 m, ceiling 5.4 m, upper deck 2.5 m.");
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat");
        static void LoadMaterials()
        {
            dark=Mat("Dark Painted Metal"); light=Mat("Light Work Panel");floor=Mat("Graphite Floor");
            rubber=Mat("Grip Rubber");metal=Mat("Exposed Brushed Steel");orange=Mat("Warning Orange");
            cyan=Mat("Work Cyan Emissive"); damaged=Mat("Heat Scorched Metal");
            light.SetColor("_BaseColor",new Color(.46f,.53f,.56f));
            damaged.SetColor("_BaseColor",new Color(.18f,.20f,.22f));
            dark.SetColor("_BaseColor",new Color(.22f,.29f,.34f));
            foreach(var m in new[]{dark,light,damaged})EditorUtility.SetDirty(m);
            // The former 8:1 material tiling stretched the hazard stripe angle on thin fascia strips.
            var hazard=Mat("Hazard Stripes");hazard.SetTextureScale("_BaseMap",Vector2.one);EditorUtility.SetDirty(hazard);
        }
        static void FixTextures()
        {
            foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Game/Art/Textures"}))
            {
                var path=AssetDatabase.GUIDToAssetPath(guid);
                var t=(TextureImporter)AssetImporter.GetAtPath(path);
                t.filterMode=FilterMode.Trilinear;t.anisoLevel=8;t.mipmapEnabled=true;
                // Maintain the original 512-pixel budget; improve angular sampling, not blanket resolution.
                if(path.Contains("Surfaces")) {
                    var p=t.GetPlatformTextureSettings("Android");p.name="Android";p.overridden=true;
                    p.maxTextureSize=512;p.format=path.Contains("Normal")?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6;
                    t.SetPlatformTextureSettings(p);
                }
                t.SaveAndReimport();
            }
        }
        static Transform Group(Transform parent,string name)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
        }
        static GameObject Box(string name,Vector3 p,Vector3 size,Material mat,bool collision=false,Transform parent=null)
        {
            var t=Group(parent??geometry,name);t.localPosition=p;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=ServiceBayAtmospherePass.PanelMesh(size);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
            if(collision){var c=t.gameObject.AddComponent<BoxCollider>();c.size=size;c.contactOffset=.005f;}
            t.gameObject.isStatic=true;return t.gameObject;
        }
        static BoxCollider Barrier(string name,Vector3 p,Vector3 size)
        {
            var t=Group(root,name);t.position=p;var c=t.gameObject.AddComponent<BoxCollider>();c.size=size;c.contactOffset=.005f;return c;
        }
        static void Shell()
        {
            // Thick, overlapping backing closes bevel joints and allows ordinary head leaning near the wall.
            Box("North pressure wall",new Vector3(1,2.6f,2.9f),new Vector3(10.6f,6,.8f),dark,true);
            Box("South pressure wall",new Vector3(1,2.6f,-7.9f),new Vector3(10.6f,6,.8f),dark,true);
            Box("West pressure wall",new Vector3(-3.9f,2.6f,-2.5f),new Vector3(.8f,6,10.8f),dark,true);
            Box("East pressure wall",new Vector3(5.9f,2.6f,-2.5f),new Vector3(.8f,6,10.8f),dark,true);
            Box("Ceiling pressure liner",new Vector3(1,5.7f,-2.5f),new Vector3(10.6f,.6f,10.8f),dark,true);
            // A plain closed slab under the decorative bevels prevents pinholes at panel seams.
            var liner=Box("Continuous floor liner",new Vector3(1,-.08f,-2.5f),new Vector3(9.4f,.15f,10.4f),dark);
            liner.GetComponent<MeshFilter>().sharedMesh=GameObject.Find("Floor").GetComponent<MeshFilter>().sharedMesh;
            liner.transform.localScale=new Vector3(9.4f,.15f,10.4f);
            var baseFloor=GameObject.Find("Floor");
            baseFloor.transform.position=new Vector3(1,-.15f,-2.5f);baseFloor.transform.localScale=new Vector3(9,.3f,10);
            baseFloor.GetComponent<Renderer>().enabled=false; // Hide stretched cube UVs; tiled panels cover it.
            var area=baseFloor.GetComponent<TeleportationArea>()??baseFloor.AddComponent<TeleportationArea>();
            Teleport(area,baseFloor.GetComponent<Collider>());
        }
        static void Teleport(TeleportationArea area,Collider collider)
        {
            area.interactionLayers=(InteractionLayerMask)(1<<31);
            area.colliders.Clear();area.colliders.Add(collider);
            area.filterSelectionByHitNormal=true;area.upNormalToleranceDegrees=35;
            area.matchOrientation=MatchOrientation.WorldSpaceUp;
            area.teleportationProvider=UnityEngine.Object.FindFirstObjectByType<TeleportationProvider>();
        }
        static void FloorAndCeiling()
        {
            for(int x=0;x<9;x++)for(int z=0;z<10;z++)
            {
                var p=new Vector3(-3+x,.004f,-7+z);
                Box("Deck tile",p,new Vector3(.995f,.008f,.995f),floor);
                if(x%2==0&&z%2==0)Box("Deck latch",p+new Vector3(.34f,.008f,.34f),new Vector3(.07f,.008f,.045f),metal);
            }
            for(int x=0;x<6;x++)for(int z=0;z<5;z++)
                Box("Overhead panel",new Vector3(-2.75f+x*1.5f,5.36f,-6.5f+z*2),new Vector3(1.47f,.08f,1.96f),dark);
            for(int z=0;z<6;z++)Box("Overhead transverse rib",new Vector3(1,5.24f,-7.4f+z*1.97f),new Vector3(8.9f,.18f,.14f),metal);
            foreach(float x in new[]{-3.3f,5.3f})
            {
                Box("Upper cable trunk",new Vector3(x,4.95f,-2.5f),new Vector3(.18f,.20f,9.7f),rubber);
                for(int z=0;z<10;z++)Box("Cable trunk clamp",new Vector3(x,4.95f,-7+z),new Vector3(.22f,.24f,.06f),metal);
            }
        }
        static void Walls()
        {
            foreach(float z in new[]{-7.47f,2.47f})for(int x=0;x<6;x++)for(int y=0;y<4;y++)
                Box("End wall cassette",new Vector3(-2.75f+x*1.5f,.69f+y*1.32f,z),new Vector3(1.47f,1.29f,.06f),dark);
            foreach(float x in new[]{-3.47f,5.47f})for(int z=0;z<8;z++)for(int y=0;y<4;y++)
                Box("Side wall cassette",new Vector3(x,.69f+y*1.32f,-6.875f+z*1.25f),new Vector3(.06f,1.29f,1.22f),dark);
            foreach(float x in new[]{-3.4f,5.4f})for(int z=0;z<5;z++)
                Box("Hull stiffener",new Vector3(x,2.65f,-6.7f+z*2.25f),new Vector3(.14f,5.25f,.12f),metal);
            // Covers sit directly against the skin, with gasket and visible attachment screws.
            for(int i=0;i<4;i++)
            {
                float z=-6+i*2;
                Box("West cover gasket",new Vector3(-3.425f,.9f,z),new Vector3(.035f,.72f,1.02f),rubber);
                Box("West access cover",new Vector3(-3.39f,.9f,z),new Vector3(.05f,.67f,.97f),i==1?damaged:dark);
                foreach(float y in new[]{.64f,1.16f})foreach(float dz in new[]{-.4f,.4f})
                    Box("Cover fastener",new Vector3(-3.356f,y,z+dz),new Vector3(.018f,.025f,.025f),metal);
            }
            // Damage stays in the hull recess; a continuous sealed wall backs every cutout.
            Box("Damaged lining recess",new Vector3(5.40f,1.55f,-1.8f),new Vector3(.10f,1.4f,1.2f),rubber);
            for(int i=0;i<4;i++)Box("Exposed harness",new Vector3(5.32f,1.55f,-2.2f+i*.23f),new Vector3(.045f,1.18f,.04f),i==1?orange:metal);
            var flap=Box("Bent attached cover",new Vector3(5.27f,2.14f,-1.8f),new Vector3(.035f,.34f,1.16f),damaged);
            flap.transform.rotation=Quaternion.Euler(0,0,12);
            Box("Cover hinge",new Vector3(5.37f,2.28f,-1.8f),new Vector3(.14f,.07f,1.2f),metal);
        }
        static void Rail(Vector3 a,Vector3 b)
        {
            var mid=(a+b)*.5f;var delta=b-a;
            var beam=Box("Handrail",mid,new Vector3(.07f,.07f,delta.magnitude),orange,true);
            beam.transform.rotation=Quaternion.LookRotation(delta);
            for(int i=0;i<=Mathf.CeilToInt(delta.magnitude/.9f);i++)
            {
                float t=i/(float)Mathf.CeilToInt(delta.magnitude/.9f);var p=Vector3.Lerp(a,b,t);
                Box("Railing post",p-Vector3.up*.49f,new Vector3(.065f,.98f,.065f),metal,true);
            }
            var guard=Box("Railing infill",mid-Vector3.up*.49f,new Vector3(.04f,.87f,delta.magnitude),dark,true);
            // For sloped rails shear the visual/physical panel by aligning its long axis to the incline.
            guard.transform.rotation=Quaternion.LookRotation(delta);
        }
        static void Platform()
        {
            var deckObj=Box("Upper service deck",new Vector3(2.875f,2.38f,-5.9f),new Vector3(4.75f,.24f,3.2f),floor,true);
            Teleport(deckObj.AddComponent<TeleportationArea>(),deckObj.GetComponent<Collider>());
            foreach(float x in new[]{.68f,5.06f})foreach(float z in new[]{-4.55f,-7.08f})
                Box("Deck structural leg",new Vector3(x,1.19f,z),new Vector3(.18f,2.38f,.18f),metal,true);
            Rail(new Vector3(.55f,3.5f,-7.2f),new Vector3(.55f,3.5f,-4.3f));
            Rail(new Vector3(.55f,3.5f,-4.3f),new Vector3(3.32f,3.5f,-4.3f));
            Rail(new Vector3(5.04f,3.5f,-4.3f),new Vector3(5.22f,3.5f,-4.3f));
            // Sixteen broad treads, 15.6 cm rise. A solid ramp collider gives comfortable continuous VR movement.
            for(int i=0;i<16;i++)
            {
                float y=(i+1)*2.5f/16;float z=-.25f-(i+.5f)*4.05f/16;
                Box("Stair tread "+i,new Vector3(4.18f,y-.06f,z),new Vector3(1.65f,.12f,4.05f/16),floor);
                Box("Stair nosing",new Vector3(4.18f,y+.002f,z+.116f),new Vector3(1.65f,.012f,.025f),orange);
                Box("Stair riser",new Vector3(4.18f,y-.14f,z+.12f),new Vector3(1.65f,.18f,.035f),dark);
            }
            // Triangular solid mesh includes sides and underside; normal points up on walking surface.
            var mesh=new Mesh{name="Stair collision ramp"};
            mesh.vertices=new[]{new Vector3(3.3f,0,-.1f),new Vector3(5.06f,0,-.1f),new Vector3(3.3f,2.5f,-4.3f),new Vector3(5.06f,2.5f,-4.3f),new Vector3(3.3f,0,-4.3f),new Vector3(5.06f,0,-4.3f)};
            mesh.triangles=new[]{0,1,2,1,3,2,0,2,4,1,5,3,2,3,4,3,5,4,0,4,1,1,4,5};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            const string path="Assets/Game/Art/Meshes/Station Stair Ramp.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing==null)AssetDatabase.CreateAsset(mesh,path);else{EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}
            var ramp=Group(root,"Stair continuous collision ramp").gameObject;
            ramp.AddComponent<MeshCollider>().sharedMesh=mesh;
            Rail(new Vector3(3.32f,1,-.15f),new Vector3(3.32f,3.5f,-4.3f));
            Rail(new Vector3(5.04f,1,-.15f),new Vector3(5.04f,3.5f,-4.3f));
            // Large landing pads support teleporting both up and back down, without targeting stair risers.
            Sign(new Vector3(3.02f,1.3f,-.3f),Quaternion.Euler(0,180,0),"UPPER DECK",.65f);
            Box("Stair sign post",new Vector3(3.02f,.64f,-.28f),new Vector3(.055f,1.28f,.055f),metal,true);
        }
        static void Sign(Vector3 p,Quaternion rotation,string text,float width)
        {
            var holder=Group(root,"Mounted sign - "+text);holder.position=p;
            Box("Sign backing",Vector3.zero,new Vector3(width+.12f,.23f,.04f),rubber,false,holder);
            var t=Group(holder,"Stencil");t.localPosition=new Vector3(0,0,-.023f);
            var label=t.gameObject.AddComponent<TextMesh>();label.text=text;label.fontSize=96;label.characterSize=.025f;
            label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.color=new Color(.68f,.77f,.79f);
            label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var renderer=t.GetComponent<MeshRenderer>();renderer.sharedMaterial=label.font.material;
            float measured=renderer.bounds.size.x;if(measured>.001f)t.localScale=Vector3.one*(width/measured);
            holder.rotation=rotation;
        }
        static void Zones(Transform station)
        {
            // Power cabinet is carried by a freestanding service bulkhead; no floating wall hardware.
            Box("Power cabinet mounting bulkhead",new Vector3(0,.97f,1.50f),new Vector3(1.18f,1.94f,.20f),dark,true);
            foreach(float x in new[]{-.56f,.56f})Box("Power bulkhead foot",new Vector3(x,.08f,1.54f),new Vector3(.18f,.16f,.55f),metal,true);
            Sign(new Vector3(0,1.77f,1.384f),Quaternion.identity,"01  POWER",.75f);
            // Future transmitter: blank, bolted equipment rack and fixed service bench, no interactables.
            Box("Transmitter rack plinth",new Vector3(-2.7f,.18f,-4.8f),new Vector3(1.25f,.36f,2.1f),metal,true);
            Box("Transmitter blank cabinet",new Vector3(-2.92f,1.35f,-4.8f),new Vector3(.60f,2.35f,1.9f),dark,true);
            for(int i=0;i<5;i++)Box("Rack blanking plate",new Vector3(-2.60f,.65f+i*.36f,-4.8f),new Vector3(.04f,.30f,1.65f),i==2?light:dark);
            Box("Future service bench",new Vector3(-1.9f,.83f,-5.1f),new Vector3(1.0f,.14f,1.5f),floor,true);
            foreach(float z in new[]{-5.7f,-4.5f})Box("Service bench foot",new Vector3(-1.9f,.4f,z),new Vector3(.75f,.8f,.12f),dark,true);
            Sign(new Vector3(-2.575f,2.05f,-4.8f),Quaternion.Euler(0,-90,0),"02  TRANSMITTER",1.35f);
            Box("Antenna service pedestal",new Vector3(2.0f,2.98f,-6.8f),new Vector3(1.6f,.96f,.65f),dark,true);
            Box("Antenna covered interface",new Vector3(2,3.49f,-6.8f),new Vector3(1.64f,.08f,.69f),light);
            Sign(new Vector3(2,3.12f,-6.463f),Quaternion.Euler(0,180,0),"03  ANTENNA",1.1f);
            // Rear wall access hatch and uninterrupted open central exploration aisle.
            Box("Sealed pressure door",new Vector3(-1,1.35f,-7.40f),new Vector3(1.65f,2.7f,.10f),metal);
            Box("Door seam",new Vector3(-1,1.35f,-7.335f),new Vector3(.045f,2.6f,.04f),rubber);
            Sign(new Vector3(-1,2.10f,-7.33f),Quaternion.Euler(0,180,0),"SERVICE ACCESS",1.1f);
        }
        static void FixPowerDetails(Transform station)
        {
            var console=GameObject.Find("Service Bay Visuals").transform.Find("Repair Console Art");
            // Remove redundant tiny text floating in front of cabinet or fascia; retain puzzle symbols.
            foreach(var text in console.GetComponentsInChildren<TextMesh>(true))text.gameObject.SetActive(false);
            var cabinet=station.Find("Art - Electrical Cabinet");
            foreach(var text in cabinet.GetComponentsInChildren<TextMesh>(true))text.gameObject.SetActive(false);
            foreach(var text in station.GetComponentsInChildren<TextMesh>(true))
                if(text.name=="Panel title"||text.name=="Instruction label")text.gameObject.SetActive(false);
            // Console hazard geometry gets physical UVs after conversion, without scaling the scene objects.
            foreach(var r in console.GetComponentsInChildren<MeshRenderer>(true))
                if(r.sharedMaterial!=null&&r.sharedMaterial.name=="Hazard Stripes")r.enabled=false;
            for(int i=0;i<14;i++)
            {
                var stripe=Box("Console warning inlay",new Vector3(-.60f+i*.09f,.73f,.529f),new Vector3(.035f,.045f,.006f),orange);
                stripe.transform.rotation=Quaternion.Euler(0,0,-25);
            }
        }
        static void ConfigurePhysics()
        {
            foreach(var jump in UnityEngine.Object.FindObjectsByType<JumpProvider>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            { jump.enabled=false;jump.gameObject.SetActive(false);EditorUtility.SetDirty(jump); }
            var rig=UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            var controller=rig.GetComponent<CharacterController>();controller.radius=.20f;controller.skinWidth=.02f;controller.stepOffset=.24f;
            foreach(var name in new[]{"PWR module - correct","AUX module - incorrect"})
            {
                var g=GameObject.Find(name);var grab=g.GetComponent<XRGrabInteractable>();
                grab.movementType=XRBaseInteractable.MovementType.VelocityTracking;
                grab.limitLinearVelocity=true;grab.maxLinearVelocityDelta=8;grab.limitAngularVelocity=true;grab.maxAngularVelocityDelta=12;
                grab.throwVelocityScale=1;grab.useDynamicAttach=true;
                var rb=g.GetComponent<Rigidbody>();rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                rb.interpolation=RigidbodyInterpolation.Interpolate;rb.maxLinearVelocity=8;rb.maxAngularVelocity=12;
                rb.solverIterations=12;rb.solverVelocityIterations=6;
                var c=g.GetComponent<BoxCollider>();c.size=new Vector3(.195f,.14f,.25f);c.center=new Vector3(0,.01f,0);c.contactOffset=.003f;
                EditorUtility.SetDirty(grab);EditorUtility.SetDirty(rb);EditorUtility.SetDirty(c);
            }
        }
        static void LightingAndSound()
        {
            // Support the retained low work fixture from the new ceiling.
            foreach(float x in new[]{-.37f,.37f})Box("Work-light suspension",new Vector3(x,3.96f,.45f),new Vector3(.035f,2.76f,.035f),metal);
            Box("Work-light crossmember",new Vector3(0,2.61f,.45f),new Vector3(.9f,.06f,.10f),dark);
            foreach(float x in new[]{-.17f,.17f})
                Box("Emergency-light suspension",new Vector3(x,3.965f,1.45f),new Vector3(.025f,2.77f,.025f),metal);
            var fixtures=GameObject.Find("Service Bay Visuals").transform.Find("Emergency and work fixtures");
            foreach(var name in new[]{"Aft alarm lens","Aft ready lens"})
            {
                var lens=fixtures.Find(name);var p=lens.position;p.z=2.413f;lens.position=p;
                Box("Alarm mounting bezel",new Vector3(p.x,p.y,2.433f),new Vector3(.135f,.06f,.025f),rubber);
            }
            var go=Group(root,"Upper and rear work light");go.position=new Vector3(.7f,4.65f,-4.1f);
            var lamp=go.gameObject.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(.52f,.70f,.84f);lamp.range=8;lamp.intensity=.55f;lamp.shadows=LightShadows.None;
            var lighting=root.gameObject.AddComponent<ServiceBayLighting>();
            lighting.Configure(UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>(),null,lamp,Array.Empty<Renderer>(),Array.Empty<Renderer>(),dark,Mat("Emergency Red Emissive"),Mat("Ready Green Emissive"));
            var so=new SerializedObject(lighting);so.FindProperty("emergencyWorkIntensity").floatValue=.55f;so.FindProperty("repairedWorkIntensity").floatValue=1.1f;so.ApplyModifiedPropertiesWithoutUndo();lamp.intensity=.55f;
            foreach(var p in new[]{new Vector3(.7f,5.15f,-4.1f),new Vector3(3.9f,5.15f,-6.1f)})
            {Box("Overhead light housing",p,new Vector3(1.25f,.16f,.32f),metal);Box("Overhead diffuser",p-Vector3.up*.09f,new Vector3(1.1f,.025f,.23f),cyan);}
            var audio=UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            if(audio!=null){audio.hull.transform.position=new Vector3(-3.2f,2.3f,-3);audio.duct.transform.position=new Vector3(4.8f,3.7f,-6.6f);audio.electrical.transform.position=new Vector3(5.2f,1.8f,-1.8f);audio.ventilation.transform.position=new Vector3(1.3f,5.0f,-3.3f);}
        }
        static void Combine(Transform parent)
        {
            var batches=new Dictionary<Material,List<CombineInstance>>();
            foreach(var r in parent.GetComponentsInChildren<MeshRenderer>())
            {
                // Keep the continuous backing slab as a separate closed draw surface.
                if(!r.enabled || r.name=="Continuous floor liner")continue;var f=r.GetComponent<MeshFilter>();if(f==null)continue;
                if(!batches.TryGetValue(r.sharedMaterial,out var list))batches[r.sharedMaterial]=list=new List<CombineInstance>();
                list.Add(new CombineInstance{mesh=f.sharedMesh,transform=parent.worldToLocalMatrix*f.transform.localToWorldMatrix});r.enabled=false;
            }
            foreach(var entry in batches)
            {
                var mesh=new Mesh{name="Expansion "+entry.Key.name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(entry.Value.ToArray());
                var path="Assets/Game/Art/Meshes/Expansion_"+entry.Key.name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing==null)AssetDatabase.CreateAsset(mesh,path);else{EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}
                var t=Group(parent,mesh.name);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=entry.Key;
            }
        }
    }
}
