using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;

namespace LastSignal.Game.Editor
{
    /// <summary>Focused checks for the refitted work surface and retained structural collision.</summary>
    public static class StructuralFinishVerification
    {
        [MenuItem("Last Signal/Verify Structural Finish in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("LastSignal.StructureReview", true);
            SessionState.SetBool("LastSignal.StructureBackground", Application.runInBackground);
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.StructureReview", false)) return;
            SessionState.SetBool("LastSignal.StructureReview", false);
            Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<StationSoundscape>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string> { "Focused structural Play Mode review" };
            var checks = Checks(rows); bool failed = false;
            while (true)
            {
                object next = null; bool more = false;
                try { more = checks.MoveNext(); if (more) next = checks.Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed || !more) break; yield return next;
            }
            Directory.CreateDirectory("Artifacts/StructuralFinish");
            File.WriteAllLines("Artifacts/StructuralFinish/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.StructureBackground", false);
            EditorApplication.isPlaying = false;
        }
        static IEnumerator Checks(List<string> rows)
        {
            yield return new WaitForSeconds(.6f);
            var surface = GameObject.Find("Tabletop").GetComponent<BoxCollider>();
            var cart = GameObject.Find("Worn service work cart");
            var probe = cart.AddComponent<MeshCollider>(); probe.sharedMesh = cart.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            foreach (float x in new[] { -.29f, 0, .29f })
            {
                var ray = new Ray(new Vector3(x, 1.5f, .83f), Vector3.down);
                Require(probe.Raycast(ray, out var sheet, 2) && surface.Raycast(ray, out var physical, 2)
                    && Mathf.Abs(sheet.point.y - physical.point.y) < .003f, "Cart sheet and retained tabletop disagree at " + x);
            }
            UnityEngine.Object.Destroy(probe); yield return null;
            rows.Add("PASS: three mesh probes match actual cart sheet to collider within 3 mm");
            foreach (var c in GameObject.Find("Pressure hull and modular cladding").GetComponentsInChildren<BoxCollider>()
                .Where(c => c.name == "Deck structural leg"))
                Require(c.Raycast(new Ray(c.bounds.center + Vector3.right * .5f, Vector3.left), out _, 1), "Lost column collider");
            var wall = GameObject.Find("South pressure wall").GetComponent<BoxCollider>();
            Require(wall.Raycast(new Ray(new Vector3(-1, 1.5f, -6.9f), Vector3.back), out _, 2), "Sealed doorway is traversable");
            Require(UnityEngine.Object.FindObjectsByType<JumpProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .All(j => !j.enabled || !j.gameObject.activeInHierarchy), "Jump enabled");
            rows.Add("PASS: original four post barriers and sealed-door backing block physics rays; jump disabled");

            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var policy in hands)
            {
                var controller = policy.transform.parent; controller.gameObject.SetActive(true);
                controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                policy.teleportInteractor.gameObject.SetActive(false); policy.interactor.gameObject.SetActive(true);
                policy.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                policy.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                controller.position = new Vector3(1.5f, 1.6f, -.5f);
            }
            var module = GameObject.Find("AUX module - incorrect").GetComponent<XRGrabInteractable>();
            var body = module.GetComponent<Rigidbody>();
            foreach (var hand in hands)
            {
                foreach (var other in hands) if (other != hand) other.transform.parent.position = new Vector3(1.5f, 1.6f, -.5f);
                hand.playerHead.position = new Vector3(.29f, 1.65f, .15f);
                body.isKinematic = false; body.useGravity = false; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                body.position = new Vector3(.29f, 1.08f, .83f); body.rotation = Quaternion.identity;
                module.transform.SetPositionAndRotation(body.position, body.rotation); Physics.SyncTransforms();
                hand.interactor.activateInput.manualValue = 0; hand.transform.parent.rotation = Quaternion.identity;
                SetPalm(hand, module.attachTransform.position);
                yield return new WaitForSeconds(.15f);
                Require(hand.Allows(module), "Dock module blocked for " + hand.name);
                hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.2f);
                Require(hand.interactor.IsSelecting(module), "Native near grip failed on refitted bench");
                var from = hand.palm.position;
                for (int i = 0; i < 35; i++) { SetPalm(hand, from + Vector3.up * (.20f * i / 34)); yield return new WaitForFixedUpdate(); }
                Require(Vector3.Distance(module.attachTransform.position, hand.palm.position) < .1f, "Module caught on cart rim during lift");
                hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.1f);
                SetPalm(hand, new Vector3(.29f, 1.5f, .2f));
                body.useGravity = true; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                body.position = new Vector3(.29f, 1.12f, .83f); body.rotation = Quaternion.identity;
                module.transform.SetPositionAndRotation(body.position, body.rotation); Physics.SyncTransforms();
                yield return new WaitForSeconds(1);
                float bottom = module.GetComponent<BoxCollider>().bounds.min.y;
                float visualBottom = module.transform.Find("Imported twin-cell casing").GetComponent<MeshRenderer>().bounds.min.y;
                rows.Add("Dock contact diagnostic: collider bottom=" + bottom.ToString("F4") + ", casing bottom=" + visualBottom.ToString("F4"));
                Require(bottom > .805f && bottom < .825f && Mathf.Abs(visualBottom - .824f) < .008f, "Module floats above or falls through dock");
                rows.Add("PASS: " + hand.transform.parent.name + " native near pickup, lift clear of cart, release and physical dock contact");
            }
            var pressHand = hands[0];
            var button = GameObject.Find("Return modules button").GetComponent<XRSimpleInteractable>();
            Require(Mathf.Abs(button.GetComponent<Collider>().bounds.min.y - surface.bounds.max.y) < .003f,
                "Return button is not seated on worktop");
            pressHand.playerHead.position = new Vector3(0, 1.65f, .1f);
            SetPalm(pressHand, button.transform.position + Vector3.up * .025f);
            yield return new WaitForSeconds(.15f);
            pressHand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.15f);
            Require(pressHand.interactor.IsSelecting(button), "Return button native near press blocked by cart rim");
            pressHand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.25f);
            Require(Vector3.Distance(module.transform.position, GameObject.Find("AUX recovery").transform.position) < .05f,
                "Return callback/reference lost");
            rows.Add("PASS: seated Return button acquired by actual NearFar hand; original callback returns AUX module");
            rows.Add("COMPLETE: retained gameplay/audio references checked separately against serialized snapshot; no other puzzle regression requested");
        }
        static void SetPalm(HandGrabPolicy hand, Vector3 point)
        { hand.transform.parent.position += point - hand.palm.position; Physics.SyncTransforms(); }
        static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
