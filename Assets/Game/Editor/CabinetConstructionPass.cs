using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastSignal.Game.Editor
{
    /// <summary>Replaces the cut external shell with a solid, open-front enclosure and a thick hinged door.</summary>
    public static class CabinetConstructionPass
    {
        const string MeshFolder = "Assets/Game/Art/Meshes/Cabinet";
        const string RootName = "Cabinet construction";

        [MenuItem("Last Signal/Models/Rebuild Solid Service Cabinet")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            if (SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype.unity first.");
            Rebuild(GameObject.Find("Power spare cabinet").transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        public static void Rebuild(Transform cabinet)
        {
            var hinge = cabinet.Find("Cabinet door hinge");
            var door = hinge.Find("Cabinet door");
            var mechanism = cabinet.GetComponent<PowerSearchCabinet>();
            if (hinge == null || door == null || mechanism == null || mechanism.handle == null)
                throw new InvalidOperationException("Working cabinet mechanism is missing.");
            Directory.CreateDirectory(MeshFolder); AssetDatabase.Refresh();

            foreach (var name in new[] { "Imported utility cabinet shell", "Cabinet interior finish", "Cabinet service marker", RootName })
                Remove(cabinet, name);
            foreach (var name in new[] { "Imported utility cabinet door", "Inner door lining", "Inner door stiffener", "Inner door crossbar" })
                Remove(hinge, name);
            var root = new GameObject(RootName).transform; root.SetParent(cabinet, false);
            var painted = Mat("Dark Painted Metal");
            var lining = Mat("PBR Worn Service Panel");
            var steel = Mat("Exposed Brushed Steel");
            foreach (var material in new[] { painted, lining, steel })
                if (material.GetFloat("_Surface") != 0 || material.GetFloat("_Cull") != 2)
                    throw new InvalidOperationException("Cabinet requires opaque materials with ordinary back-face culling.");
            var shell = new GameObject("Solid enclosure"); shell.transform.SetParent(root, false);
            shell.AddComponent<MeshFilter>().sharedMesh = SaveMesh("Solid enclosure", EnclosureMesh());
            shell.AddComponent<MeshRenderer>().sharedMaterials = new[] { painted, lining, steel };

            // Retain the existing physics objects. Their visual surfaces are now represented once in the enclosure mesh.
            foreach (var child in cabinet.Cast<Transform>().ToArray())
            {
                var col = child.GetComponent<BoxCollider>();
                if (child.name == "Cabinet back")
                {
                    StripVisual(child); col.enabled = true; col.size = new Vector3(.94f, 1.18f, .08f);
                }
                else if (child.name == "Cabinet side")
                {
                    StripVisual(child); col.enabled = true; col.center = new Vector3(0,0,.01f);
                    col.size = new Vector3(.06f,1.18f,.62f);
                }
                else if (child.name == "Cabinet shelf")
                {
                    StripVisual(child); col.enabled = true;
                    bool bottom = child.localPosition.y < 1;
                    col.center = new Vector3(0, bottom ? -.005f : .01f, .01f);
                    col.size = new Vector3(.94f, bottom ? .09f : .10f, .62f);
                }
            }
            var shelf = cabinet.Find("Spare module shelf");
            shelf.GetComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.84f,.06f,.52f));
            shelf.GetComponent<MeshRenderer>().sharedMaterial = lining;
            shelf.GetComponent<BoxCollider>().size = new Vector3(.84f,.06f,.52f);

            // Use the original door object, collider and pivot; front, edges and inner face belong to one closed solid.
            door.GetComponent<MeshFilter>().sharedMesh = SaveMesh("Solid recessed door", DoorMesh());
            var renderer = door.GetComponent<MeshRenderer>(); renderer.enabled = true;
            renderer.sharedMaterials = new[] { painted, lining, steel };
            door.GetComponent<BoxCollider>().size = new Vector3(.90f,1.15f,.045f);
            var plate = hinge.Find("Cabinet manual access plate");
            if (plate != null)
            {
                plate.localPosition = new Vector3(.45f,.30f,-.0215f);
                var text = plate.Find("Cabinet door access marking");
                if (text != null) text.localPosition = new Vector3(0,0,-.0068f);
            }
            // Solid mountings attach the preserved handle to the actual door, without adding small colliders.
            foreach (var y in new[] { -.08f, .08f })
                Detail(hinge, "Handle mounting", new Vector3(.79f,y,-.029f), new Vector3(.045f,.025f,.022f), steel);
            Detail(root, "Cabinet inspection strip", new Vector3(0,1.603f,-.255f),new Vector3(.44f,.015f,.014f),Mat("Work Cyan Emissive"));
            foreach (var x in new[] { -.24f,.24f })
                Detail(root,"Spare sign bracket",new Vector3(x,1.655f,-.315f),new Vector3(.04f,.10f,.04f),steel);
            var lamp = GameObject.Find("Spare storage inspection light").GetComponent<Light>();
            lamp.transform.position = cabinet.TransformPoint(new Vector3(0,1.42f,-.09f));
            lamp.range = 1.35f; lamp.intensity = .65f; lamp.shadows = LightShadows.None;
        }

        static void Remove(Transform parent, string name)
        {
            foreach (var child in parent.Cast<Transform>().Where(t => t.name == name).ToArray())
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
        static void StripVisual(Transform item)
        {
            if (item.TryGetComponent<MeshRenderer>(out var renderer)) UnityEngine.Object.DestroyImmediate(renderer);
            if (item.TryGetComponent<MeshFilter>(out var mesh)) UnityEngine.Object.DestroyImmediate(mesh);
        }
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/"+name+".mat")
            ?? throw new InvalidOperationException("Missing cabinet material " + name);
        static void Detail(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            // Idempotent even when details are attached to the retained hinge rather than the rebuilt root.
            foreach(var old in parent.Cast<Transform>().Where(t=>t.name==name && Vector3.Distance(t.localPosition,position)<.001f).ToArray())
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=position;
            go.AddComponent<MeshFilter>().sharedMesh=LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static Mesh SaveMesh(string name,Mesh mesh)
        {
            mesh.name=name;var path=MeshFolder+"/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing==null){AssetDatabase.CreateAsset(mesh,path);return mesh;}
            EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);return existing;
        }

        // Vertices are duplicated for hard normals/UV seams, but every geometric edge has two adjoining triangles.
        static Mesh EnclosureMesh()
        {
            var b=new SolidMesh();
            var outerFront=Rect(.47f,.53f,1.71f,-.30f);
            var outerBack=Rect(.47f,.53f,1.71f,.32f);
            var innerFront=Rect(.41f,.62f,1.61f,-.30f);
            var innerBack=Rect(.41f,.62f,1.61f,.24f);
            b.Walls(outerFront,outerBack,false,0);
            b.Quad(outerBack[0],outerBack[1],outerBack[2],outerBack[3],Vector3.forward,0);
            b.Walls(innerFront,innerBack,true,1);
            b.Quad(innerBack[0],innerBack[1],innerBack[2],innerBack[3],Vector3.back,1);
            b.Ring(outerFront,innerFront,Vector3.back,2);
            return b.Build();
        }
        static Mesh DoorMesh()
        {
            var b=new SolidMesh();
            var front=Rect(.45f,-.575f,.575f,-.0225f);
            var back=Rect(.45f,-.575f,.575f,.0225f);
            var insetFront=Rect(.39f,-.515f,.515f,-.014f);
            var insetBack=Rect(.40f,-.525f,.525f,.018f);
            b.Walls(front,back,false,0);
            b.Ring(front,insetFront,Vector3.back,0);
            b.Quad(insetFront[0],insetFront[1],insetFront[2],insetFront[3],Vector3.back,0);
            b.Ring(back,insetBack,Vector3.forward,1);
            b.Quad(insetBack[0],insetBack[1],insetBack[2],insetBack[3],Vector3.forward,1);
            return b.Build();
        }
        static Vector3[] Rect(float halfWidth,float bottom,float top,float z) => new[] {
            new Vector3(-halfWidth,bottom,z),new Vector3(halfWidth,bottom,z),
            new Vector3(halfWidth,top,z),new Vector3(-halfWidth,top,z) };

        sealed class SolidMesh
        {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<int>[] triangles={new List<int>(),new List<int>(),new List<int>()};
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,int material)
            {
                int i=vertices.Count;vertices.AddRange(new[]{a,b,c,d});
                var n=new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
                foreach(var p in new[]{a,b,c,d})uv.Add((n.y>n.x&&n.y>n.z?new Vector2(p.x,p.z):n.x>n.z?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*2f);
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0)triangles[material].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                else triangles[material].AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
            }
            public void Walls(Vector3[] a,Vector3[] b,bool inside,int material)
            {
                var normals=new[]{Vector3.down,Vector3.right,Vector3.up,Vector3.left};
                for(int i=0;i<4;i++){int j=(i+1)%4;Quad(a[i],a[j],b[j],b[i],inside?-normals[i]:normals[i],material);}
            }
            public void Ring(Vector3[] a,Vector3[] b,Vector3 normal,int material)
            {
                for(int i=0;i<4;i++){int j=(i+1)%4;Quad(a[i],a[j],b[j],b[i],normal,material);}
            }
            public Mesh Build()
            {
                var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=3;
                for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);
                mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
            }
        }
    }
}
