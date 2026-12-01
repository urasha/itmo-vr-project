using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using LastSignal.Game.Audio;

namespace LastSignal.Game.Editor
{
    public static class PowerSearchVerification
    {
        [MenuItem("Last Signal/Verify Power Module Search in Play Mode")]
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetBool("LastSignal.SearchReview",true);
            SessionState.SetBool("LastSignal.ReviewBackground",Application.runInBackground);
            EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged-=State;
            EditorApplication.playModeStateChanged+=State;
            EditorApplication.delayCall+=RequestedBuild;
        }
        static void RequestedBuild()
        {
            const string request="Temp/build-power-search.request";
            if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(EditorSceneManager.GetActiveScene().path!="Assets/Game/Scenes/Prototype.unity")return;
            File.Delete(request);
            try{PowerSearchBuilder.Build();File.WriteAllText("Temp/power-search-build.txt","Scene built and saved");Verify();}
            catch(Exception e){File.WriteAllText("Temp/power-search-build.txt",e.ToString());Debug.LogException(e);}
        }
        static void State(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("LastSignal.SearchReview",false))return;
            SessionState.SetBool("LastSignal.SearchReview",false);
            Application.runInBackground=true;
            var sound=UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            sound.StartCoroutine(Review(sound));
        }
        static IEnumerator Review(StationSoundscape sound)
        {
            var rows=new List<string>();
            var routine=Checks(sound,rows);
            bool failed=false;
            while(true)
            {
                object next=null;bool more=false;
                try{more=routine.MoveNext();if(more)next=routine.Current;}
                catch(Exception e){rows.Add("FAIL: "+e);failed=true;}
                if(failed||!more)break;
                yield return next;
            }
            Directory.CreateDirectory("Artifacts/PowerSearch");File.WriteAllLines("Artifacts/PowerSearch/validation.txt",rows,new System.Text.UTF8Encoding(true));
            Application.runInBackground=SessionState.GetBool("LastSignal.ReviewBackground",false);
            EditorApplication.isPlaying=false;
        }
        static IEnumerator Checks(StationSoundscape s,List<string> rows)
        {
            yield return new WaitForSeconds(.6f);
            var correct=GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var third=GameObject.Find("VENT module - incorrect").GetComponent<XRGrabInteractable>();
            var cabinet=UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            var handGo=new GameObject("__Power search verification hand");var collider=handGo.AddComponent<SphereCollider>();collider.radius=.04f;collider.isTrigger=true;handGo.AddComponent<Rigidbody>().isKinematic=true;
            handGo.transform.position=cabinet.handle.transform.position;
            var hand=handGo.AddComponent<XRDirectInteractor>();hand.interactionManager=s.socket.interactionManager;
            yield return null;
            hand.StartManualInteraction((IXRSelectInteractable)cabinet.handle);
            yield return new WaitForSeconds(.25f);
            if(cabinet.CurrentAngle>2f)throw new Exception("Cabinet still opens automatically after selecting its handle.");
            rows.Add("PASS: selecting the handle alone does not open the door.");
            var fromHandle=handGo.transform.position;
            var pivot=cabinet.hinge.parent;
            var radius=pivot.InverseTransformPoint(fromHandle)-cabinet.hinge.localPosition;
            for(int i=0;i<65;i++)
            {
                handGo.transform.position=pivot.TransformPoint(cabinet.hinge.localPosition+Quaternion.Euler(0,102f*i/64f,0)*radius);
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(.15f);hand.EndManualInteraction();
            if(cabinet.CurrentAngle<85f||cabinet.CurrentAngle>cabinet.maximumOpenAngle+.5f)throw new Exception("Hand drag did not open the cabinet within hinge limits: "+cabinet.CurrentAngle);
            rows.Add("PASS: first XR hand drags door open; angle="+cabinet.CurrentAngle);
            handGo.transform.position=correct.transform.position;yield return null;hand.StartManualInteraction((IXRSelectInteractable)correct);
            var from=handGo.transform.position;
            // The rotated cabinet faces +X. Pull the cell through that face, clear of both side walls.
            var clearOfDoor=new Vector3(-1.45f,1.1f,-2.65f);
            for(int i=0;i<90;i++){handGo.transform.position=Vector3.Lerp(from,clearOfDoor,i/89f);yield return new WaitForFixedUpdate();}
            rows.Add("Cabinet carry diagnostic: module="+correct.transform.position+" hand="+handGo.transform.position+" selected="+correct.isSelected+" rigidbody="+correct.GetComponent<Rigidbody>().position);
            if(Vector3.Distance(correct.transform.position,handGo.transform.position)>.4f)
            {
                foreach(var nearby in Physics.OverlapSphere(correct.transform.position,.65f))
                    if(!nearby.transform.IsChildOf(correct.transform)&&nearby!=collider)
                        rows.Add("Nearby collider: "+nearby.name+" bounds="+nearby.bounds);
                throw new Exception("Module did not leave cabinet with moving hand.");
            }
            rows.Add("PASS: correct module extracted and carried with VelocityTracking, pose="+correct.transform.position);
            hand.EndManualInteraction();yield return new WaitForSeconds(.7f);
            var otherGo=new GameObject("__Power search verification other hand");
            var otherCollider=otherGo.AddComponent<SphereCollider>();otherCollider.radius=.04f;otherCollider.isTrigger=true;
            otherGo.AddComponent<Rigidbody>().isKinematic=true;
            otherGo.transform.position=cabinet.handle.transform.position;
            var other=otherGo.AddComponent<XRDirectInteractor>();other.interactionManager=s.socket.interactionManager;
            yield return null;other.StartManualInteraction((IXRSelectInteractable)cabinet.handle);
            radius=pivot.InverseTransformPoint(otherGo.transform.position)-cabinet.hinge.localPosition;
            for(int i=0;i<65;i++)
            {
                otherGo.transform.position=pivot.TransformPoint(cabinet.hinge.localPosition+Quaternion.Euler(0,-102f*i/64f,0)*radius);
                yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(.15f);other.EndManualInteraction();
            if(cabinet.CurrentAngle>12f)throw new Exception("Second hand did not close the cabinet: "+cabinet.CurrentAngle);
            rows.Add("PASS: second XR hand drags door closed; angle="+cabinet.CurrentAngle);
            UnityEngine.Object.Destroy(otherGo);
            foreach(var wrong in new[]{s.incorrectModule,third})
            {
                Pose(wrong,s.socket.attachTransform.position,s.socket.attachTransform.rotation);
                yield return new WaitForSeconds(1.6f);
                if(!s.socket.IsSelecting(wrong)||s.puzzle.IsSolved)throw new Exception("Wrong socket verdict: "+wrong.name);
                if(s.stationEffects.LastClip!=s.reject.name) rows.Add("NOTE: rejection cue last clip="+s.stationEffects.LastClip);
                rows.Add("PASS: "+wrong.name+" sockets without solving; cue="+s.stationEffects.LastClip);
                handGo.transform.position=wrong.transform.position;
                s.socket.interactionManager.SelectExit((IXRSelectInteractor)s.socket,(IXRSelectInteractable)wrong);
                hand.StartManualInteraction((IXRSelectInteractable)wrong);from=handGo.transform.position;
                for(int i=0;i<70;i++){handGo.transform.position=Vector3.Lerp(from,new Vector3(.5f,1.1f,-.3f),i/69f);yield return new WaitForFixedUpdate();}
                hand.EndManualInteraction();yield return new WaitForSeconds(.4f);
                if(s.socket.IsSelecting(wrong))throw new Exception("Wrong module cannot be removed.");rows.Add("PASS: wrong module removed with moving XRI hand.");
            }
            Pose(third,new Vector3(-2,1,-5),Quaternion.identity);yield return new WaitForSeconds(.65f);
            if(third.transform.position.z>-4)throw new Exception("In-bounds module incorrectly auto-returned.");rows.Add("PASS: module remains in room when far from its original shelf.");
            Pose(third,new Vector3(10,1,-3),Quaternion.identity);yield return new WaitForSeconds(.7f);
            if(Vector3.Distance(third.transform.position,GameObject.Find("VENT recovery").transform.position)>.10f)throw new Exception("Out-of-bounds recovery failed.");rows.Add("PASS: out-of-bounds module returns to its storage shelf.");
            Pose(s.incorrectModule,new Vector3(0,-1,0),Quaternion.identity);yield return new WaitForSeconds(.7f);
            if(Vector3.Distance(s.incorrectModule.transform.position,GameObject.Find("AUX recovery").transform.position)>.10f)throw new Exception("Below-floor recovery failed.");rows.Add("PASS: below-floor recovery.");
            var button=GameObject.Find("Return modules button").GetComponent<XRSimpleInteractable>();handGo.transform.position=button.transform.position;yield return null;hand.StartManualInteraction((IXRSelectInteractable)button);rows.Add("Recovery press: button="+button.isSelected+" hand="+hand.hasSelection+" correct="+correct.transform.position+" home="+GameObject.Find("PWR recovery").transform.position);yield return new WaitForSeconds(.3f);hand.EndManualInteraction();
            rows.Add("Recovery diagnostic: correct="+correct.transform.position+" selected="+correct.isSelected+" button="+button.isSelected+" home="+s.puzzle.transform.position);
            if(Vector3.Distance(correct.transform.position,GameObject.Find("PWR recovery").transform.position)>.10f)throw new Exception("Manual recovery failed.");rows.Add("PASS: XRI return button restores modules to original storage positions.");
            Pose(correct,s.socket.attachTransform.position,s.socket.attachTransform.rotation);yield return new WaitForSeconds(3.3f);
            var guide=UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>();
            if(!s.puzzle.IsSolved||correct.enabled||!s.Repaired||!guide.IsGuiding||!guide.transmitterLight.enabled)throw new Exception("Repair/guidance transition failed.");
            rows.Add("PASS: correct module locked; station repaired; transmitter lit after delay; message="+guide.message.text);
            Capture("PowerRepaired",new Vector3(0,1.65f,-.35f),new Vector3(0,1.38f,1.2f));
            Capture("TransmitterRepaired",new Vector3(-.45f,1.7f,-3.8f),new Vector3(-2.75f,1.4f,-4.8f));
            handGo.transform.position=button.transform.position;hand.StartManualInteraction((IXRSelectInteractable)button);yield return new WaitForSeconds(.3f);hand.EndManualInteraction();
            if(correct.transform.parent!=s.socket.attachTransform)throw new Exception("Recovery unlocked solved module.");rows.Add("PASS: recovery preserves locked correct module.");
            var locomotion=UnityEngine.Object.FindFirstObjectByType<ContinuousMovementAudio>();
            locomotion.teleport.QueueTeleportRequest(new UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest { destinationPosition=new Vector3(2.7f,2.5f,-5.7f) });
            yield return new WaitForSeconds(.4f);
            if(locomotion.origin.position.y<2.3f)throw new Exception("Upper-deck teleport did not reach the landing.");
            rows.Add("PASS: upper-deck teleport, origin="+locomotion.origin.position);
            locomotion.teleport.QueueTeleportRequest(new UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportRequest { destinationPosition=new Vector3(-1.3f,0,-4.1f) });
            yield return new WaitForSeconds(.4f);
            if(locomotion.origin.position.y>.3f)throw new Exception("Lower-deck teleport did not return.");
            rows.Add("PASS: lower-deck return teleport, origin="+locomotion.origin.position);
            UnityEngine.Object.Destroy(handGo);rows.Add("Review complete. Headset ergonomics and search duration remain manual.");
        }
        static void Pose(XRGrabInteractable item,Vector3 position,Quaternion rotation)
        {
            var body=item.GetComponent<Rigidbody>();if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            body.position=position;body.rotation=rotation;item.transform.SetPositionAndRotation(position,rotation);Physics.SyncTransforms();
        }
        static void Capture(string name,Vector3 position,Vector3 target)
        {
            var camera=Camera.main;var p=camera.transform.position;var r=camera.transform.rotation;
            var fov=camera.fieldOfView;var texture=camera.targetTexture;var active=RenderTexture.active;
            try
            {
                camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));camera.fieldOfView=80;
                var rt=new RenderTexture(1280,800,24);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                var frame=new Texture2D(1280,800,TextureFormat.RGB24,false);frame.ReadPixels(new Rect(0,0,1280,800),0,0);frame.Apply();
                Directory.CreateDirectory("Artifacts/PowerSearch");File.WriteAllBytes("Artifacts/PowerSearch/"+name+".png",frame.EncodeToPNG());
                camera.targetTexture=texture;RenderTexture.active=active;UnityEngine.Object.Destroy(frame);UnityEngine.Object.Destroy(rt);
            }
            finally{camera.transform.SetPositionAndRotation(p,r);camera.fieldOfView=fov;camera.targetTexture=texture;RenderTexture.active=active;}
        }
    }
}
