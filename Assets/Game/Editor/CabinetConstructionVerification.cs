using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using LastSignal.Game.Audio;

namespace LastSignal.Game.Editor
{
    public static class CabinetConstructionVerification
    {
        [MenuItem("Last Signal/Verify Solid Cabinet in Play Mode")]
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetBool("LastSignal.CabinetReview",true);
            SessionState.SetBool("LastSignal.CabinetBackground",Application.runInBackground);
            EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged-=State;
            EditorApplication.playModeStateChanged+=State;
        }
        static void State(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("LastSignal.CabinetReview",false))return;
            SessionState.SetBool("LastSignal.CabinetReview",false);Application.runInBackground=true;
            UnityEngine.Object.FindFirstObjectByType<StationSoundscape>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows=new List<string>{"Cabinet construction review "+DateTime.Now.ToString("s")};
            var checks=Checks(rows);bool failed=false;
            while(true)
            {
                bool more=false;object next=null;
                try{more=checks.MoveNext();if(more)next=checks.Current;}catch(Exception e){rows.Add("FAIL: "+e);failed=true;}
                if(failed||!more)break;yield return next;
            }
            Directory.CreateDirectory("Artifacts/CabinetRepair");File.WriteAllLines("Artifacts/CabinetRepair/validation.txt",rows);
            Application.runInBackground=SessionState.GetBool("LastSignal.CabinetBackground",false);EditorApplication.isPlaying=false;
        }
        static IEnumerator Checks(List<string> rows)
        {
            yield return new WaitForSeconds(.6f);
            var cabinet=GameObject.Find("Power spare cabinet").transform;
            var mechanism=cabinet.GetComponent<PowerSearchCabinet>();
            var shell=cabinet.Find("Cabinet construction/Solid enclosure");
            var door=mechanism.hinge.Find("Cabinet door");
            foreach(var t in cabinet.GetComponentsInChildren<Transform>(true))
                Require(!t.name.StartsWith("Imported utility cabinet")&&!t.name.StartsWith("Inner door")&&t.name!="Cabinet interior finish","Legacy overlapping surface remains: "+t.name);
            foreach(var part in new[]{shell,door})
            {
                var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                CheckTopology(mesh,rows);
                foreach(var material in part.GetComponent<MeshRenderer>().sharedMaterials)
                    Require(material.GetFloat("_Surface")==0&&material.GetFloat("_Cull")==2,"Transparent/double-sided cabinet material");
            }
            Require(mechanism.maximumOpenAngle==105&&mechanism.handle.name=="Open close handle","Door mechanism changed");
            rows.Add("PASS: old cut meshes/linings removed; ordinary opaque, back-face-culled materials; handle and 105 degree hinge retained.");
            var shellCollider=shell.gameObject.AddComponent<MeshCollider>();shellCollider.sharedMesh=shell.GetComponent<MeshFilter>().sharedMesh;
            var doorCollider=door.gameObject.AddComponent<MeshCollider>();doorCollider.sharedMesh=door.GetComponent<MeshFilter>().sharedMesh;
            bool backfaces=Physics.queriesHitBackfaces;Physics.queriesHitBackfaces=false;
            try
            {
                int hits=0;
                for(int i=0;i<9;i++)for(int j=0;j<9;j++)
                {
                    float x=Mathf.Lerp(-.409f,.409f,i/8f),y=Mathf.Lerp(.621f,1.609f,j/8f),z=Mathf.Lerp(-.299f,.239f,j/8f);
                    Ray(shellCollider,new Vector3(x,y,.1f),Vector3.forward,.2f,ref hits);
                    Ray(shellCollider,new Vector3(0,y,z),Vector3.left,.5f,ref hits);
                    Ray(shellCollider,new Vector3(0,y,z),Vector3.right,.5f,ref hits);
                    Ray(shellCollider,new Vector3(x,.75f,z),Vector3.down,.2f,ref hits);
                    Ray(shellCollider,new Vector3(x,1.3f,z),Vector3.up,.4f,ref hits);
                }
                foreach(float angle in new[]{0f,30f,60f,105f})
                {
                    mechanism.hinge.localRotation=Quaternion.Euler(0,angle,0);
                    mechanism.hinge.GetComponent<Rigidbody>().rotation=mechanism.hinge.rotation;Physics.SyncTransforms();
                    foreach(float x in new[]{-.44f,0f,.44f})foreach(float y in new[]{-.565f,0f,.565f})
                    {
                        Ray(doorCollider,new Vector3(x,y,-.15f),Vector3.forward,.3f,ref hits);
                        Ray(doorCollider,new Vector3(x,y,.15f),Vector3.back,.3f,ref hits);
                    }
                    Ray(doorCollider,new Vector3(.55f,0,0),Vector3.left,.2f,ref hits);
                    Ray(doorCollider,new Vector3(-.55f,0,0),Vector3.right,.2f,ref hits);
                    Capture("Front-"+angle,cabinet,new Vector3(.25f,1.45f,-1.15f),new Vector3(-.12f,1.14f,-.15f),70);
                }
                rows.Add("PASS: "+hits+" geometry rays hit inner back, sides, floor, ceiling and both door faces/edges; culling enabled; closed/30/60/105 degree states.");
                Capture("Side-open",cabinet,new Vector3(.87f,1.40f,-.80f),new Vector3(-.1f,1.16f,-.2f),65);
                Capture("Inside-back",cabinet,new Vector3(0,1.30f,-.06f),new Vector3(0,1.30f,.24f),90);
                Capture("Inside-ceiling",cabinet,new Vector3(0,1.31f,0),new Vector3(0,1.61f,0),90);
                Capture("Inner-door",cabinet,new Vector3(0,1.27f,-.04f),cabinet.InverseTransformPoint(door.position),70);
            }
            finally
            {
                Physics.queriesHitBackfaces=backfaces;
                mechanism.hinge.localRotation=Quaternion.identity;mechanism.hinge.GetComponent<Rigidbody>().rotation=mechanism.hinge.rotation;
                UnityEngine.Object.Destroy(shellCollider);UnityEngine.Object.Destroy(doorCollider);Physics.SyncTransforms();
            }
            rows.Add("PASS: camera renders written for front, side, inside back/ceiling and inner door. Interaction is checked separately with the actual Near-Far hands.");
        }
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void Ray(MeshCollider col,Vector3 position,Vector3 direction,float distance,ref int hits)
        {
            var t=col.transform;
            Require(col.Raycast(new UnityEngine.Ray(t.TransformPoint(position),t.TransformDirection(direction)),out var hit,distance),"Visible mesh gap/backface: "+col.name+" local="+position+" dir="+direction);
            hits++;
        }
        static void CheckTopology(Mesh mesh,List<string> rows)
        {
            var points=mesh.vertices;var indices=mesh.triangles;var ids=new int[points.Length];
            var positions=new Dictionary<Vector3Int,int>();var edges=new Dictionary<long,int>();float volume=0;
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));
                if(!positions.TryGetValue(key,out var id)){id=positions.Count;positions[key]=id;}ids[i]=id;
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                volume+=Vector3.Dot(points[indices[i]],Vector3.Cross(points[indices[i+1]],points[indices[i+2]]))/6f;
                for(int j=0;j<3;j++)
                {
                    int a=ids[indices[i+j]],b=ids[indices[i+(j+1)%3]];
                    long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);edges.TryGetValue(key,out var count);edges[key]=count+1;
                }
            }
            foreach(var count in edges.Values)Require(count==2,"Open/nonmanifold edge in "+mesh.name);
            Require(volume>0,"Inverted solid winding: "+mesh.name);
            rows.Add("PASS: "+mesh.name+": "+indices.Length/3+" triangles, welded edges all shared twice, positive volume="+volume);
        }
        static void Capture(string name,Transform cabinet,Vector3 position,Vector3 target,float fov)
        {
            var camera=Camera.main;var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;
            var oldFov=camera.fieldOfView;var oldTexture=camera.targetTexture;var oldActive=RenderTexture.active;
            var rt=new RenderTexture(1280,960,24);var frame=new Texture2D(1280,960,TextureFormat.RGB24,false);
            try
            {
                var direction=cabinet.TransformDirection(target-position);
                var up=Mathf.Abs(Vector3.Dot(direction.normalized,Vector3.up))>.99f?cabinet.forward:Vector3.up;
                camera.transform.SetPositionAndRotation(cabinet.TransformPoint(position),Quaternion.LookRotation(direction,up));
                camera.fieldOfView=fov;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                frame.ReadPixels(new Rect(0,0,1280,960),0,0);frame.Apply();
                Directory.CreateDirectory("Artifacts/CabinetRepair");File.WriteAllBytes("Artifacts/CabinetRepair/"+name+".png",frame.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;camera.targetTexture=oldTexture;RenderTexture.active=oldActive;
                UnityEngine.Object.Destroy(frame);UnityEngine.Object.Destroy(rt);
            }
        }
    }
}
