using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using LastSignal.Game.Audio;

namespace LastSignal.Game.Editor
{
    public static class HandInteractionVerification
    {
        [MenuItem("Last Signal/Verify Hand Interaction in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("LastSignal.HandReview", true);
            SessionState.SetBool("LastSignal.HandBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged -= State;
            EditorApplication.playModeStateChanged += State;
        }

        static void State(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.HandReview", false)) return;
            SessionState.SetBool("LastSignal.HandReview", false);
            Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<StationSoundscape>().StartCoroutine(Review());
        }

        static IEnumerator Review()
        {
            var rows = new List<string> { "Hand interaction review " + DateTime.Now.ToString("s") };
            var checks = Checks(rows); bool failed = false;
            while (true)
            {
                bool more = false; object next = null;
                try { more = checks.MoveNext(); if (more) next = checks.Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); failed = true; }
                if (failed || !more) break;
                yield return next;
            }
            Directory.CreateDirectory("Artifacts/HandInteraction");
            File.WriteAllLines("Artifacts/HandInteraction/validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.HandBackground", false);
            EditorApplication.isPlaying = false;
        }

        static IEnumerator Checks(List<string> rows)
        {
            yield return new WaitForSeconds(.6f);
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var module = GameObject.Find("AUX module - incorrect").GetComponent<XRGrabInteractable>();
            var original = module.transform.position;
            var rotation = module.transform.rotation;
            // Keep the actual interactors, casters, attach controller and selection filters. Simulate only their input/pose.
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled=false;
            foreach (var behaviour in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour.GetType().Name == "XRInputModalityManager" || behaviour.GetType().Name == "ControllerInputActionManager")
                    behaviour.enabled = false;
            foreach (var policy in hands)
            {
                var controller = policy.transform.parent;
                controller.gameObject.SetActive(true);
                controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                policy.teleportInteractor.gameObject.SetActive(false);
                policy.interactor.gameObject.SetActive(true);
                policy.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                policy.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                controller.position = new Vector3(0, 1.5f, -3);
            }
            yield return null;
            foreach (var policy in hands)
            {
                foreach (var other in hands) if (other != policy) other.transform.parent.position = new Vector3(1.8f,1.5f,-3);
                var controller = policy.transform.parent;
                var nf = policy.interactor;
                policy.playerHead.position=new Vector3(0,1.7f,-3.4f);
                var alignment = controller.GetComponentInChildren<ControllerHandAlignment>();
                var pose = controller.GetComponentInChildren<EngineerGlovePose>();
                var tip = pose.valveFingerRig ? pose.middle[3].GetChild(0) : pose.middle[3];
                float length = Vector3.Distance(alignment.wrist.position, tip.position);
                Require(Mathf.Abs(length - .195f) < .003f, "Unexpected glove length " + length);
                rows.Add("PASS: " + controller.name + " wrist-middle tip=" + length + " m; origin scale=" + origin.transform.lossyScale);
                foreach (var roll in new[] { 0f, 90f, -90f, 180f })
                {
                    controller.rotation = Quaternion.Euler(0,0,roll); yield return null;
                    var palmNormal = alignment.transform.TransformDirection(Vector3.down);
                    var expected = controller.rotation * (alignment.leftHand ? Vector3.right : Vector3.left);
                    Require(Vector3.Dot(palmNormal,expected) > .995f, "Palm roll/handedness mismatch");
                }
                controller.rotation = Quaternion.identity;
                nf.activateInput.manualValue = 0;
                SetPalm(policy,new Vector3(0,1.5f,-3));
                SetModule(module,policy.palm.position + Vector3.forward*.8f,Quaternion.identity);
                yield return new WaitForSeconds(.12f);
                Require(!policy.Allows(module) && !policy.pointer.enabled, "Remote pickup/pointer requires intentional trigger");
                nf.activateInput.manualValue = .4f;
                SetModule(module,policy.palm.position+Vector3.forward*(policy.remoteDistance+.25f),Quaternion.identity);
                yield return new WaitForSeconds(.1f);
                rows.Add("Boundary diagnostic distance=" + policy.SurfaceDistance(module));
                Require(policy.SurfaceDistance(module)>policy.remoteDistance && !policy.Allows(module), "Remote distance not enforced");
                nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.12f);
                Require(!nf.IsSelecting(module) && !policy.pointer.enabled,"Native selection exceeds remote distance");
                nf.selectInput.QueueManualState(false,0);yield return null;
                SetModule(module,policy.palm.position+Vector3.forward*1.04f,Quaternion.identity);
                SetModule(module,module.transform.position+Vector3.forward*(policy.remoteDistance-.01f-policy.SurfaceDistance(module)),Quaternion.identity);
                yield return new WaitForSeconds(.12f);
                Require(policy.SurfaceDistance(module)<policy.remoteDistance && policy.Allows(module), "Closest surface inside configured reach rejected");
                var targets=new List<IXRInteractable>();nf.GetValidTargets(targets);
                Require(targets.Contains(module) && policy.pointer.enabled, "Eligible far module/pointer not discovered by native caster");
                nf.selectInput.QueueManualState(true,1);
                yield return new WaitForSeconds(.9f);
                Require(nf.IsSelecting(module), "Far native selection failed");
                rows.Add("Handle diagnostic: palm="+policy.palm.position+" handle="+module.attachTransform.position+" interactorAttach="+nf.GetAttachTransform(module).position+" body="+module.transform.position+" kinematic="+module.GetComponent<Rigidbody>().isKinematic+" dynamic="+module.useDynamicAttach+" far="+module.farAttachMode);
                Require(Vector3.Distance(Contact(module, nf).position,nf.GetAttachTransform(module).position)<.04f, "Module handle not at palm");
                SetPalm(policy,policy.palm.position+Vector3.left*1.6f);
                Require(policy.Allows(module),"Acquisition range filter rejects already held item");
                yield return new WaitForSeconds(.25f);
                Require(nf.IsSelecting(module) && policy.Allows(module), "Held module dropped on movement/distance");
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.15f);
                Require(!nf.IsSelecting(module),"Release failed");
                rows.Add("PASS: " + controller.name + " inward/down/up/forward pose propagation; remote surface boundary, pointer, native pickup, handle alignment, carry and release.");
                SetPalm(policy,new Vector3(0,1.5f,-3));
                SetModule(module,policy.palm.position+Vector3.forward*.7f,Quaternion.identity);
                var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.name="__Grab blocker";
                blocker.transform.position=policy.palm.position+Vector3.forward*.3f;blocker.transform.localScale=new Vector3(.5f,.5f,.05f);
                Physics.SyncTransforms();yield return new WaitForSeconds(.12f);
                Require(!policy.Allows(module),"Pickup through obstruction accepted");
                nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.12f);
                Require(!nf.IsSelecting(module) && !policy.pointer.enabled,"Blocked native pickup/pointer");
                nf.selectInput.QueueManualState(false,0);
                SetModule(module,policy.palm.position+Vector3.forward*.2f,Quaternion.identity);
                blocker.transform.position=policy.palm.position+Vector3.forward*.025f;
                blocker.transform.localScale=new Vector3(.5f,.5f,.012f);
                Physics.SyncTransforms();yield return new WaitForSeconds(.12f);
                Require(policy.SurfaceDistance(module)<policy.nearDistance && !policy.Allows(module),"Near pickup through thin wall accepted");
                SetPalm(policy,policy.palm.position+Vector3.forward*.18f);
                yield return new WaitForSeconds(.1f);
                Require(!policy.Allows(module),"Tracking hand beyond obstacle bypasses acquisition barrier");
                UnityEngine.Object.Destroy(blocker);yield return null;
                nf.activateInput.manualValue=0;
                SetModule(module,policy.palm.position+Vector3.forward*.08f,Quaternion.identity);
                yield return new WaitForSeconds(.12f);
                nf.GetValidTargets(targets);
                Require(targets.Contains(module) && policy.Allows(module),"Native near target not available without trigger");
                Require(!policy.pointer.enabled,"Pointer visible at near distance");
                var otherModule=GameObject.Find("VENT module - incorrect").GetComponent<XRGrabInteractable>();
                var otherHome=otherModule.transform.position;var otherRotation=otherModule.transform.rotation;
                SetModule(otherModule,policy.palm.position+Vector3.forward*.75f,Quaternion.identity);
                nf.activateInput.manualValue=.5f;yield return new WaitForSeconds(.1f);
                nf.GetValidTargets(targets);
                Require(targets.Contains(module)&&!targets.Contains(otherModule),"Native near priority lost to far candidate");
                nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.2f);
                Require(nf.IsSelecting(module),"Native near pickup failed");
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.12f);
                SetModule(module,original,rotation);module.GetComponent<Rigidbody>().useGravity=true;
                nf.activateInput.manualValue=0;
                SetModule(otherModule,policy.palm.position+Vector3.forward*.08f,Quaternion.identity);
                yield return new WaitForSeconds(.12f);nf.selectInput.QueueManualState(true,1);
                yield return new WaitForSeconds(.2f);
                Require(nf.IsSelecting(otherModule),"VENT module native near pickup failed");
                SetPalm(policy,policy.palm.position+Vector3.left*.3f);yield return new WaitForSeconds(.2f);
                Require(Vector3.Distance(Contact(otherModule, nf).position,nf.GetAttachTransform(otherModule).position)<.04f,"VENT module handle/carry mismatch");
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.12f);
                SetModule(otherModule,otherHome,otherRotation);otherModule.GetComponent<Rigidbody>().useGravity=true;
                rows.Add("PASS: " + controller.name + " blocks native pickup through obstacle; near selection works without remote intent and without ray.");
                policy.teleportInteractor.gameObject.SetActive(true);yield return null;
                nf.activateInput.manualValue=.5f;
                Require(!policy.RemoteIntent,"Remote picking conflicts with teleport mode");
                Require(policy.teleportInteractor.GetComponent<LineRenderer>()!=null,"Teleport line removed");
                policy.teleportInteractor.gameObject.SetActive(false);
                nf.activateInput.manualValue=0;
            }
            SetModule(module,original,rotation);module.GetComponent<Rigidbody>().useGravity=true;
            var cabinet=UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            foreach(var policy in hands)
            {
                policy.interactor.activateInput.manualValue=.5f;
                SetPalm(policy,cabinet.handle.transform.position+cabinet.handle.transform.forward*.7f);
                yield return null;
                Require(!policy.Allows(cabinet.handle),"Cabinet remotely selectable");
            }
            rows.Add("PASS: cabinet handle rejects remote selection; teleport interaction retained.");
            var correct=GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var correctHome=correct.transform.position;var correctRotation=correct.transform.rotation;
            foreach(var policy in hands)
            {
                foreach(var other in hands)if(other!=policy)other.transform.parent.position=new Vector3(1.8f,1.5f,-3);
                var nf=policy.interactor;var controller=policy.transform.parent;
                policy.playerHead.position=cabinet.handle.transform.position+Vector3.right*.8f+Vector3.up*.35f;
                controller.rotation=Quaternion.Euler(0,-90,0);
                nf.activateInput.manualValue=.5f;
                SetPalm(policy,correct.attachTransform.position+Vector3.right*.65f);
                yield return new WaitForSeconds(.1f);
                Require(!policy.Allows(correct),"Correct module can be acquired through closed cabinet");
                SetPalm(policy,correct.attachTransform.position);
                yield return new WaitForSeconds(.1f);
                Require(!policy.Allows(correct),"Hand pushed through closed cabinet bypasses barrier");
                nf.activateInput.manualValue=0;
                SetPalm(policy,cabinet.handle.transform.position);
                yield return new WaitForSeconds(.12f);
                Require(policy.Allows(cabinet.handle),"Near cabinet handle blocked");
                nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.15f);
                Require(nf.IsSelecting(cabinet.handle),"Actual NearFar handle acquisition failed");
                var pivot=cabinet.hinge.parent;
                var radius=pivot.InverseTransformPoint(policy.palm.position)-cabinet.hinge.localPosition;
                for(int i=0;i<65;i++)
                {
                    SetPalm(policy,pivot.TransformPoint(cabinet.hinge.localPosition+Quaternion.Euler(0,100f*i/64f,0)*radius));
                    yield return new WaitForFixedUpdate();
                }
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.12f);
                Require(cabinet.CurrentAngle>85,"Native hand failed to open cabinet");
                SetPalm(policy,correct.attachTransform.position+Vector3.right*.015f);
                yield return new WaitForSeconds(.12f);
                Require(policy.Allows(correct),"Correct module inaccessible after opening cabinet");
                nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.15f);
                Require(nf.IsSelecting(correct),"Actual native grip on correct module failed");
                var from=policy.palm.position;
                for(int i=0;i<90;i++)
                {
                    SetPalm(policy,Vector3.Lerp(from,new Vector3(-1.45f,1.35f,-2.65f),i/89f));
                    yield return new WaitForFixedUpdate();
                }
                Require(Vector3.Distance(Contact(correct, policy.interactor).position,policy.interactor.GetAttachTransform(correct).position)<.04f,"Actual module carry from cabinet failed");
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.12f);
                SetModule(correct,correctHome,correctRotation);correct.GetComponent<Rigidbody>().useGravity=true;
                // Approach the outside face of the opened door, as a player would after walking around it.
                // The previous fixed head pose looked through the door slab at the handle on its far face.
                policy.playerHead.position=cabinet.handle.transform.position-cabinet.hinge.forward*.55f+Vector3.up*.3f;
                controller.rotation=Quaternion.LookRotation(cabinet.hinge.forward,Vector3.up);
                SetPalm(policy,cabinet.handle.transform.position);
                yield return new WaitForSeconds(.12f);nf.selectInput.QueueManualState(true,1);yield return new WaitForSeconds(.1f);
                Require(nf.IsSelecting(cabinet.handle),"Cabinet closing handle unavailable");
                radius=pivot.InverseTransformPoint(policy.palm.position)-cabinet.hinge.localPosition;
                for(int i=0;i<65;i++)
                {
                    SetPalm(policy,pivot.TransformPoint(cabinet.hinge.localPosition+Quaternion.Euler(0,-100f*i/64f,0)*radius));
                    yield return new WaitForFixedUpdate();
                }
                nf.selectInput.QueueManualState(false,0);yield return new WaitForSeconds(.12f);
                Require(cabinet.CurrentAngle<12,"Actual hand failed to close cabinet");
                rows.Add("PASS: "+controller.name+" blocks closed-cabinet pickup; native handle opens/closes, correct module extracted and carried.");
            }
            rows.Add("COMPLETE: synthetic input in Play Mode. Actual grip pose, haptics, comfort and device latency require Quest test.");
        }

        static Transform Contact(XRGrabInteractable module, NearFarInteractor interactor) =>
            module.GetComponent<PowerModuleHandle>()?.Contact(interactor) ?? module.attachTransform;

        static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException(message); }
        static void SetPalm(HandGrabPolicy policy,Vector3 position)
        {
            var controller=policy.transform.parent;
            controller.position+=position-policy.palm.position;
            Physics.SyncTransforms();
        }
        static void SetModule(XRGrabInteractable module,Vector3 position,Quaternion rotation)
        {
            var body=module.GetComponent<Rigidbody>();body.isKinematic=false;body.useGravity=false;
            body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
            body.position=position;body.rotation=rotation;
            module.transform.SetPositionAndRotation(position,rotation);Physics.SyncTransforms();
        }
    }
}
