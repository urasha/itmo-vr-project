using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    public static class PowerAssemblyVerification
    {
        const string Folder = "Artifacts/PowerDesign";
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("PowerAssembly.Review", true); SessionState.SetBool("PowerAssembly.Background", Application.runInBackground); EditorApplication.isPlaying = true;
        }
        public static void VerifyGrips() { SessionState.SetBool("PowerAssembly.GripsOnly", true); Verify(); }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State; }
        static void State(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("PowerAssembly.Review", false)) return;
            SessionState.SetBool("PowerAssembly.Review", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<PowerEquipmentState>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string> { "Focused power assembly native-XRI review " + DateTime.Now.ToString("s"), "Synthetic Editor input/poses; physical headset comfort and GPU time not measured." };
            var stack = new Stack<IEnumerator>(); stack.Push(Checks(rows)); bool failed = false;
            while (stack.Count > 0)
            {
                bool more = false; object next = null;
                try { more = stack.Peek().MoveNext(); if (more) next = stack.Peek().Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed) break; if (!more) { stack.Pop(); continue; }
                if (next is IEnumerator nested) { stack.Push(nested); continue; } yield return next;
            }
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/native-grab-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("PowerAssembly.Background", false); EditorApplication.isPlaying = false;
        }
        static void Require(bool condition, string text) { if (!condition) throw new Exception(text); }
        static void Palm(HandGrabPolicy hand, Vector3 point) { hand.transform.parent.position += point - hand.palm.position; Physics.SyncTransforms(); }
        static IEnumerator Move(HandGrabPolicy hand, XRGrabInteractable module, Vector3 goal, Quaternion rotation)
        {
            var contact = module.GetComponent<PowerModuleHandle>().Contact(hand.interactor); var controller = hand.transform.parent;
            for (int i = 0; i < 3; i++)
            {
                var anchor = hand.interactor.GetAttachTransform(module);
                controller.rotation = rotation * contact.localRotation * Quaternion.Inverse(anchor.rotation) * controller.rotation;
                controller.position += goal + rotation * contact.localPosition - anchor.position;
                Physics.SyncTransforms(); yield return new WaitForSeconds(.3f);
            }
        }
        static IEnumerator Grab(HandGrabPolicy hand, XRGrabInteractable module)
        {
            Palm(hand, module.GetComponent<PowerModuleHandle>().Contact(hand.interactor).position); yield return new WaitForSeconds(.2f);
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            Require(hand.interactor.IsSelecting(module), "Native pickup/removal failed: " + module.name);
        }
        static IEnumerator Release(HandGrabPolicy hand)
        { hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.3f); Palm(hand, new Vector3(1.5f, 1.5f, 0)); yield return null; }
        static IEnumerator Return(HandGrabPolicy hand)
        {
            var button = GameObject.Find("Return modules button").GetComponent<XRSimpleInteractable>(); Palm(hand, button.transform.position); yield return new WaitForSeconds(.2f);
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.2f);
            Require(hand.interactor.IsSelecting(button), "Native RETURN selection failed"); yield return Release(hand);
        }
        public static void Capture(string name, Vector3 eye, Vector3 target)
        {
            Directory.CreateDirectory(Folder); FlashlightVerification.Capture("PowerDesign-" + name, eye, target);
            File.Copy("Artifacts/FlashlightRepair/PowerDesign-" + name + ".png", Folder + "/" + name + ".png", true);
        }
        static IEnumerator Checks(List<string> rows)
        {
            int frame = Time.frameCount; yield return new WaitForSeconds(.6f); Require(Time.frameCount > frame + 5, "Play loop frozen");
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true)) if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToArray();
            foreach (var hand in hands)
            {
                var c = hand.transform.parent; c.gameObject.SetActive(true); c.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var b in c.GetComponentsInChildren<Behaviour>(true)) if (b.GetType().Name == "XRInteractorLineVisual") b.enabled = false;
                foreach (var poke in c.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                Palm(hand, new Vector3(1.5f, 1.5f, 0));
            }
            var aux = GameObject.Find("AUX module - incorrect").GetComponent<XRGrabInteractable>();
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>(); var state = UnityEngine.Object.FindFirstObjectByType<PowerEquipmentState>();
            foreach (var renderer in torch.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            Require(!state.puzzle.IsSolved && state.screen.text == "СБОЙ ПИТАНИЯ" && state.detail.text == "ТРЕБУЕТСЯ МОДУЛЬ PWR-II" && state.warningIcon.activeSelf && !state.successIcon.activeSelf && state.taskLight.intensity <= .1f, "Emergency equipment presentation incorrect");
            torch.transform.SetPositionAndRotation(new Vector3(-.3f, 1.35f, .3f), Quaternion.LookRotation(new Vector3(.2f, -.15f, 1)) ); torch.SetOn(true);
            Capture("01-EmergencyFront", new Vector3(0, 1.55f, -.10f), new Vector3(0, 1.21f, 1.27f));
            Capture("02-EmergencyAngle", new Vector3(1.0f, 1.55f, .1f), new Vector3(.1f, 1.2f, 1.27f));
            Capture("08-PanelEmergencyClose", new Vector3(0, 1.53f, .55f), new Vector3(0, 1.52f, 1.28f));
            foreach (var hand in hands)
            {
                var grip = aux.GetComponent<PowerModuleHandle>(); var contact = grip.Contact(hand.interactor);
                Palm(hand, contact.position); yield return new WaitForSeconds(.18f);
                hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
                Require(hand.interactor.IsSelecting(aux), "Native module pickup failed: " + hand.transform.parent.name);
                var controller = hand.transform.parent; var goal = new Vector3(0, 1.25f, .55f);
                for (int i = 0; i < 2; i++)
                {
                    var anchor = hand.interactor.GetAttachTransform(aux);
                    controller.rotation = contact.localRotation * Quaternion.Inverse(anchor.rotation) * controller.rotation;
                    controller.position += goal + contact.localPosition - anchor.position;
                    Physics.SyncTransforms(); yield return new WaitForSeconds(.3f);
                }
                Require(Vector3.Distance(aux.transform.position, goal) < .06f, "Module did not follow its handle into open space");
                var point = aux.transform.position; torch.transform.SetPositionAndRotation(point + new Vector3(.4f, .25f, -.3f), Quaternion.LookRotation(new Vector3(-.4f, -.25f, .3f)));
                yield return new WaitForEndOfFrame();
                Capture("Grip-" + controller.name, point + new Vector3(.36f, .30f, -.35f), point + Vector3.up * .05f);
                var alignment = controller.GetComponentInChildren<ControllerHandAlignment>(); var glove = alignment.model;
                float bodyDepth = 0;
                foreach (var skin in glove.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked = new Mesh(); skin.BakeMesh(baked);
                    var vertices = baked.vertices.Select(v => aux.transform.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
                    var triangles = baked.triangles;
                    File.WriteAllLines(Folder + "/module-grip-" + controller.name + ".txt", vertices.Select(p => string.Format(System.Globalization.CultureInfo.InvariantCulture, "v {0:F6} {1:F6} {2:F6}", p.x, p.y, p.z)).Concat(Enumerable.Range(0, triangles.Length / 3).Select(i => "f " + triangles[i * 3] + " " + triangles[i * 3 + 1] + " " + triangles[i * 3 + 2])));
                    rows.Add("Bake diagnostic " + controller.name + ": baked=" + baked.bounds + "; skin local=" + skin.localBounds + "; scale=" + skin.transform.lossyScale);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
                        int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / .003f));
                        for (int u = 0; u <= n; u++) for (int v = 0; v <= n - u; v++)
                        {
                            var p = a + (b - a) * u / n + (c - a) * v / n;
                            var box = aux.GetComponent<BoxCollider>(); var d = p - box.center; var half = box.size / 2;
                            float depth = Mathf.Min(half.x - Mathf.Abs(d.x), half.y - Mathf.Abs(d.y), half.z - Mathf.Abs(d.z));
                            bodyDepth = Mathf.Max(bodyDepth, depth);
                        }
                    }
                    UnityEngine.Object.Destroy(baked);
                }
                rows.Add("Glove/case surface audit " + controller.name + ": max sampled depth=" + bodyDepth.ToString("F4") + " m (3 mm sampling)");
                Require(bodyDepth <= .001f, "Rendered glove penetrates the module case: " + controller.name);
                Require(Vector3.Distance(hand.interactor.GetAttachTransform(aux).position, contact.position) < .04f, "Handle attachment drifts from tracked palm");
                hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.25f);
                Require(!aux.isSelected, "Release left module selected"); Palm(hand, new Vector3(1.5f, 1.5f, 0));
                rows.Add("PASS: native " + controller.name + " grasps/carries/releases the real handle; original XRGrab and Rigidbody retained");
                var home = GameObject.Find("AUX recovery").transform; var body = aux.GetComponent<Rigidbody>(); body.position = home.position; body.rotation = home.rotation; aux.transform.SetPositionAndRotation(home.position, home.rotation);
                yield return new WaitForSeconds(.3f);
            }
            if (SessionState.GetBool("PowerAssembly.GripsOnly", false)) { SessionState.SetBool("PowerAssembly.GripsOnly", false); yield break; }
            Capture("05-WellClose", new Vector3(.05f, 1.15f, .75f), new Vector3(0, 1.08f, 1.3f));
            foreach (var wrong in new[] { aux, GameObject.Find("VENT module - incorrect").GetComponent<XRGrabInteractable>() })
            {
                var seat = state.socket.attachTransform; var body = wrong.GetComponent<Rigidbody>();
                body.position = seat.position; body.rotation = seat.rotation; wrong.transform.SetPositionAndRotation(seat.position, seat.rotation); Physics.SyncTransforms();
                yield return new WaitForSeconds(.7f);
                Require(state.socket.IsSelecting(wrong) && !state.puzzle.IsSolved && state.screen.text.Contains("НЕПОДХОДЯЩИЙ"), "Wrong module verdict/display failed: " + wrong.name);
                Require(state.detail.text == "ТРЕБУЕТСЯ PWR-II" && state.warningIcon.activeSelf && !state.successIcon.activeSelf, "Wrong-module icon/caption incorrect");
                Require(Vector3.Distance(wrong.transform.position, seat.position) < .03f, "Wrong module seats at handle rather than case origin");
                Capture("Wrong-" + wrong.name, new Vector3(.3f, 1.35f, .35f), new Vector3(0, 1.13f, 1.27f));
                yield return Grab(hands[0], wrong); yield return Move(hands[0], wrong, new Vector3(0, 1.23f, .6f), Quaternion.identity); yield return Release(hands[0]);
                Require(!state.socket.IsSelecting(wrong) && !state.puzzle.IsSolved, "Wrong module cannot be removed without solving");
                yield return Return(hands[0]);
                var home = GameObject.Find(wrong == aux ? "AUX recovery" : "VENT recovery").transform;
                Require(Vector3.Distance(wrong.transform.position, home.position) < .06f, "RETURN did not preserve module recovery: " + wrong.name);
                rows.Add("PASS: " + wrong.name + " seats by case origin, shows rejection, is removed by native hand and returns through the retained RETURN interactable");
            }
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>(); var cabinet = UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            // Door is opened as a test fixture; its unchanged drag mechanic is outside this review.
            cabinet.hinge.localRotation = Quaternion.Euler(0, 102, 0); Physics.SyncTransforms();
            int solved = 0; state.puzzle.Solved += () => solved++;
            yield return Grab(hands[1], correct); yield return Move(hands[1], correct, new Vector3(0, 1.25f, .65f), Quaternion.identity);
            yield return Move(hands[1], correct, state.socket.attachTransform.position - Vector3.forward * .035f, state.socket.attachTransform.rotation); yield return Release(hands[1]);
            yield return new WaitForSeconds(3.2f);
            Require(state.puzzle.IsSolved && solved == 1 && correct.transform.parent == state.socket.attachTransform && !correct.enabled, "Correct installation did not lock/restore power once");
            Require(Vector3.Distance(correct.transform.position, state.socket.attachTransform.position) < .002f, "Locked module root is offset from seat");
            Require(state.screen.text == "ПИТАНИЕ ВОССТАНОВЛЕНО" && state.detail.text == "ПЕРЕДАТЧИК ДОСТУПЕН" && state.successIcon.activeSelf && !state.warningIcon.activeSelf && state.taskLight.intensity > .1f && UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>().Powered, "Powered equipment display/lighting not synchronized");
            yield return Return(hands[0]); Require(solved == 1 && correct.transform.parent == state.socket.attachTransform, "RETURN unlocks/restarts solved puzzle");
            rows.Add("PASS: native correct-module pickup/installation locks once, existing startup restores main lights, ready diagnostics/green lamp, RETURN preserves solved module");
            torch.SetOn(false);
            Capture("03-PoweredFront", new Vector3(0, 1.55f, -.1f), new Vector3(0, 1.2f, 1.27f));
            Capture("04-PoweredAngle", new Vector3(1.0f, 1.55f, .1f), new Vector3(.1f, 1.2f, 1.27f));
            Capture("06-SeatedReach", new Vector3(.15f, 1.22f, -.10f), new Vector3(0, 1.18f, 1.27f));
            Capture("07-GeneralClean", new Vector3(.95f, 1.55f, -.65f), new Vector3(0, 1.05f, 1.32f));
            Capture("09-PanelReadyClose", new Vector3(0, 1.53f, .55f), new Vector3(0, 1.52f, 1.28f));
            Capture("10-CartModuleClean", new Vector3(.5f, 1.30f, .23f), new Vector3(0, .87f, .87f));
            Require(state.screen.preferredWidth <= state.screen.rectTransform.sizeDelta.x + .005f && state.detail.preferredWidth <= state.detail.rectTransform.sizeDelta.x + .005f, "Display text exceeds its glass area");
            rows.Add("PASS: front, oblique, close well and seated viewpoints captured in actual emergency/powered states");
        }
    }
}
