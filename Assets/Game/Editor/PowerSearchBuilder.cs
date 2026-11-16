using UnityEditor;
using LastSignal.Editor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    public static class PowerSearchBuilder
    {
        const string RootName = "Power Module Search";
        static Transform root;
        static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + n + ".mat");
        [MenuItem("Last Signal/Build Power Module Search")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Exit Play Mode first.");
            if (EditorSceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity") throw new System.InvalidOperationException("Open Assets/Game/Scenes/Prototype.unity first.");
            var old = GameObject.Find(RootName); if (old != null) Object.DestroyImmediate(old);
            var oldThird = GameObject.Find("VENT module - incorrect"); if (oldThird != null) Object.DestroyImmediate(oldThird);
            root = new GameObject(RootName).transform;
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var aux = GameObject.Find("AUX module - incorrect").GetComponent<XRGrabInteractable>();
            var third = Object.Instantiate(aux.gameObject, aux.transform.parent).GetComponent<XRGrabInteractable>();
            third.name = "VENT module - incorrect";
            for(int i=0;i<3;i++)Box("VENT code bar",new Vector3(-.04f+i*.04f,.09f,0),new Vector3(.015f,.012f,.07f),"Warning Orange",false,third.transform);
            Mark(correct, "PWR  II\nBUS / 24V"); Mark(aux, "AUX  O\nBACKUP / 12V"); Mark(third, "VENT  III\nFAN / 48V");
            foreach (var t in third.GetComponentsInChildren<TextMesh>(true)) if (t.name != "Top marking") t.text = t.text.Replace("AUX", "VENT");
            var station = Object.FindFirstObjectByType<PowerStationPuzzle>();
            station.ConfigureCandidates(third, Home("PWR recovery", new Vector3(-2.72f,1.06f,-2.65f)), Home("AUX recovery", new Vector3(.29f,.88f,.83f)), Home("VENT recovery", new Vector3(-2.75f,.94f,-.9f)));
            Place(aux, new Vector3(.29f,.88f,.83f));
            // Open-faced shelf next to the lower service aisle, without occupying its centre.
            Box("Parts shelf",new Vector3(-2.75f,.82f,-.9f),new Vector3(.9f,.10f,.7f),"Light Work Panel",true);
            foreach(float x in new[]{-3.1f,-2.4f})Box("Shelf support",new Vector3(x,.4f,-.9f),new Vector3(.06f,.8f,.5f),"Dark Painted Metal",true);
            Place(third,new Vector3(-2.75f,.94f,-.9f));
            Label("Vent inventory",root,new Vector3(-2.75f,.85f,-1.255f),"VENT / 48V",.38f);
            // Service cabinet opens into a clear area alongside the west wall.
            var cabinet = new GameObject("Power spare cabinet").transform; cabinet.SetParent(root); cabinet.position=new Vector3(-2.72f,0,-2.65f);
            Box("Cabinet service marker",new Vector3(0,1.69f,-.16f),new Vector3(.48f,.025f,.12f),"Work Cyan Emissive",false,cabinet);
            Box("Cabinet back",new Vector3(0,1.12f,.28f),new Vector3(.9f,1.18f,.08f),"Dark Painted Metal",true,cabinet);
            foreach(float x in new[]{-.44f,.44f})Box("Cabinet side",new Vector3(x,1.12f,0),new Vector3(.06f,1.18f,.6f),"Dark Painted Metal",true,cabinet);
            foreach(float y in new[]{.58f,1.65f})Box("Cabinet shelf",new Vector3(0,y,0),new Vector3(.9f,.08f,.6f),"Light Work Panel",true,cabinet);
            Box("Spare module shelf",new Vector3(0,.95f,0),new Vector3(.84f,.06f,.52f),"Grip Rubber",true,cabinet);
            foreach(float x in new[]{-.35f,.35f})Box("Cabinet foot",new Vector3(x,.27f,.1f),new Vector3(.07f,.54f,.4f),"Exposed Brushed Steel",true,cabinet);
            var hinge = new GameObject("Cabinet door hinge").transform; hinge.SetParent(cabinet,false);hinge.localPosition=new Vector3(-.45f,1.12f,-.32f);
            var door=Box("Cabinet door",new Vector3(.45f,0,0),new Vector3(.9f,1.15f,.045f),"Dark Painted Metal",true,hinge);
            var rb=hinge.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            var handle=Box("Open close handle",new Vector3(.79f,0,-.085f),new Vector3(.05f,.22f,.1f),"Warning Orange",true,hinge);
            var control=handle.AddComponent<XRSimpleInteractable>();control.colliders.Add(handle.GetComponent<BoxCollider>());
            var opener=cabinet.gameObject.AddComponent<PowerSearchCabinet>();opener.hinge=hinge;opener.handle=control;
            Label("Spare door label",hinge,new Vector3(.45f,.3f,-.026f),"POWER SPARES\nOPEN",.42f);
            Place(correct,cabinet.position+new Vector3(0,1.06f,0));
            Box("Shelf service marker",new Vector3(-2.75f,.88f,-1.16f),new Vector3(.55f,.02f,.025f),"Work Cyan Emissive");
            var localLampObject=new GameObject("Spare storage inspection light");localLampObject.transform.SetParent(root);localLampObject.transform.position=new Vector3(-2.25f,2.25f,-1.85f);
            var localLamp=localLampObject.AddComponent<Light>();localLamp.type=LightType.Point;localLamp.color=new Color(.51f,.71f,.86f);localLamp.intensity=.45f;localLamp.range=2.8f;localLamp.shadows=LightShadows.None;
            var socketLabel=GameObject.Find("Socket marking PWR");if(socketLabel!=null)socketLabel.GetComponent<TextMesh>().text="PWR  II";
            // Display mounted on the cabinet face, directed towards the player.
            var text=Label("Power route display",root,new Vector3(0,1.54f,1.275f),"FAULT / INPUT PWR II\nNEXT: FIND POWER SPARE",.68f);
            var strip=Box("Transmitter guidance strip",new Vector3(-2.58f,2.2f,-4.8f),new Vector3(.03f,.05f,1.6f),"Grip Rubber").GetComponent<Renderer>();
            var lampGo=new GameObject("Transmitter restored work light");lampGo.transform.SetParent(root);lampGo.transform.position=new Vector3(-1.8f,2.9f,-4.7f);
            var lamp=lampGo.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(.5f,.78f,1);lamp.range=3.5f;lamp.intensity=1.4f;lamp.shadows=LightShadows.None;lamp.enabled=false;
            var guide=root.gameObject.AddComponent<PowerRestorationGuidance>();guide.puzzle=station;guide.transmitterLight=lamp;guide.strip=strip;guide.activeMaterial=Mat("Work Cyan Emissive");guide.legacyMessage=text;
            PracticalTutorialSetup.RefreshIfPresent();
            EditorUtility.SetDirty(station);EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
        static Transform Home(string name,Vector3 p){var t=new GameObject(name).transform;t.SetParent(root);t.position=p;return t;}
        static void Place(XRGrabInteractable g,Vector3 p){g.transform.SetPositionAndRotation(p,Quaternion.identity);var b=g.GetComponent<Rigidbody>();b.position=p;b.rotation=Quaternion.identity;}
        static void Mark(XRGrabInteractable g,string value){var t=g.transform.Find("Top marking");if(t!=null)t.GetComponent<TextMesh>().text=value;}
        static GameObject Box(string name,Vector3 p,Vector3 size,string material,bool collision=false,Transform parent=null)
        {
            var g=new GameObject(name);g.transform.SetParent(parent??root,false);g.transform.localPosition=p;
            g.AddComponent<MeshFilter>().sharedMesh=ServiceBayAtmospherePass.PanelMesh(size);g.AddComponent<MeshRenderer>().sharedMaterial=Mat(material);
            if(collision)g.AddComponent<BoxCollider>().size=size;return g;
        }
        static TextMesh Label(string name,Transform parent,Vector3 p,string value,float width)
        {
            var original=GameObject.Find("Socket marking PWR").GetComponent<TextMesh>();var t=Object.Instantiate(original,parent);t.name=name;t.transform.localPosition=p;t.transform.localRotation=Quaternion.identity;t.transform.localScale=Vector3.one;
            t.gameObject.SetActive(true);t.text=value;t.fontSize=96;t.characterSize=.025f;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;
            var measured=t.GetComponent<MeshRenderer>().bounds.size.x;
            if(measured>.001f)t.transform.localScale=Vector3.one*(width/measured);
            return t;
        }
    }
}
