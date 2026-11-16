using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace LastSignal.Game.Editor
{
    public static class PracticalTutorialVerification
    {
        const string Folder = "Artifacts/PracticalTutorial";
        static List<string> rows;
        static PracticalTutorial tutorial;
        static HandGrabPolicy left, right;

        [MenuItem("Last Signal/Verify Practical Tutorial (LS-03)")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start in Edit Mode.");
            SessionState.SetBool("LastSignal.TutorialReview", true);
            SessionState.SetBool("LastSignal.TutorialBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= Changed; EditorApplication.playModeStateChanged += Changed; }
        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.TutorialReview", false)) return;
            SessionState.SetBool("LastSignal.TutorialReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<PracticalTutorial>().StartCoroutine(Run());
        }
        static IEnumerator Run()
        {
            rows = new List<string> { "LS-03 focused Play Mode checks " + DateTimeOffset.Now.ToString("o"),
                "Synthetic controller poses and inputs in Editor. No headset or participant acceptance." };
            var stack = new Stack<IEnumerator>(); stack.Push(Checks()); Exception failure = null;
            while (stack.Count > 0)
            {
                bool more = false; object current = null;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { failure = e; break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            if (failure == null) rows.Add("ALL LS-03 CHECKS PASSED"); else { rows.Add("FAIL: " + failure); Debug.LogException(failure); }
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.TutorialBackground", false);
            if (failure == null || !SessionState.GetBool("LastSignal.KeepTutorialFailure", false)) EditorApplication.isPlaying = false;
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); rows.Add("PASS: " + message); }
        static void Palm(HandGrabPolicy hand, Vector3 target) { hand.transform.parent.position += target - hand.palm.position; Physics.SyncTransforms(); }
        static IEnumerator Select(HandGrabPolicy hand, XRBaseInteractable item, Vector3 target)
        {
            Palm(hand, target); yield return new WaitForSeconds(.2f);
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            if (!hand.interactor.IsSelecting((IXRSelectInteractable)item))
                throw new InvalidOperationException("Native near selection failed: " + item.name + "; allows=" + hand.Allows(item) + "; surface=" + hand.SurfaceDistance(item) + "; palm=" + hand.palm.position + "; target=" + item.transform.position);
            rows.Add("PASS: Native near selection: " + hand.transform.parent.name + " / " + item.name);
        }
        static IEnumerator Release(HandGrabPolicy hand)
        {
            hand.interactor.activateInput.QueueManualState(false, 0);
            hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.3f);
            Palm(hand, new Vector3(1.2f, 1.4f, -.5f)); yield return null;
        }
        static void PoseModule(XRGrabInteractable module, Vector3 position, Quaternion rotation)
        {
            module.transform.SetPositionAndRotation(position, rotation);
            var body = module.GetComponent<Rigidbody>(); body.position = position; body.rotation = rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms();
        }
        static void Look(Vector3 position, Vector3 at)
        {
            tutorial.head.SetPositionAndRotation(position, Quaternion.LookRotation(at - position));
            tutorial.Present();
        }
        static void Capture(string name)
        {
            rows.Add("Capture " + name + ": hint=" + tutorial.hintCanvas.transform.position + "; eye=" + tutorial.head.position +
                "; angle=" + Vector3.Angle(tutorial.head.forward, tutorial.hintCanvas.transform.position - tutorial.head.position));
            var go = new GameObject("__Tutorial review camera"); var camera = go.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(tutorial.head.position, tutorial.head.rotation);
            camera.fieldOfView = 95; camera.nearClipPlane = .03f; camera.farClipPlane = 40;
            var target = RenderTexture.GetTemporary(1800, 1100, 24); var previous = RenderTexture.active;
            var pixels = new Texture2D(1800, 1100, TextureFormat.RGB24, false);
            try
            {
                Canvas.ForceUpdateCanvases(); camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1800, 1100), 0, 0); pixels.Apply(); Directory.CreateDirectory(Folder);
                File.WriteAllBytes(Folder + "/" + name + ".png", pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.Destroy(pixels); UnityEngine.Object.Destroy(go); }
        }
        static void CheckCardClearOf(Transform target)
        {
            var antenna = target.GetComponent<AntennaPuzzle>();
            if (antenna != null)
            {
                // The console casting has a large perspective AABB with empty corners.
                // Verify the actual instrument, note and controls rather than those empty corners.
                foreach (var part in new[] { antenna.status.transform, antenna.readings.transform, antenna.serviceNote.transform,
                    antenna.azimuth.transform, antenna.elevation.transform, antenna.latch.transform }) CheckCardClearOf(part);
                return;
            }
            var camera = tutorial.head.GetComponent<Camera>();
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var renderer in target.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                var bounds = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var world = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var point = camera.WorldToViewportPoint(world); if (point.z <= 0) continue;
                    min = Vector2.Min(min, point); max = Vector2.Max(max, point);
                }
            }
            var corners = new Vector3[4]; tutorial.hintCanvas.GetComponent<RectTransform>().GetWorldCorners(corners);
            var cardMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var cardMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var corner in corners) { var point = camera.WorldToViewportPoint(corner); cardMin = Vector2.Min(cardMin, point); cardMax = Vector2.Max(cardMax, point); }
            Require(!(cardMin.x < max.x && cardMax.x > min.x && cardMin.y < max.y && cardMax.y > min.y),
                "Hint projection does not cover equipment: " + target.name);
            Require(!tutorial.instruction.isTextOverflowing, "Current instruction fits the card");
        }
        static void CaptureReadingHint(string name)
        {
            var rotation = tutorial.head.rotation;
            tutorial.head.rotation = Quaternion.LookRotation(tutorial.hintCanvas.transform.position - tutorial.head.position);
            Capture(name); tutorial.head.rotation = rotation;
        }
        static IEnumerator DragDoor(HandGrabPolicy hand, float degrees)
        {
            var cabinet = tutorial.cabinet;
            if (degrees < 0)
                Look(cabinet.handle.transform.position - cabinet.transform.forward * .8f + Vector3.up * .5f, cabinet.handle.transform.position);
            yield return Select(hand, cabinet.handle, cabinet.handle.transform.position);
            var pivot = cabinet.hinge.parent;
            var radius = pivot.InverseTransformPoint(hand.interactor.GetAttachTransform(cabinet.handle).position) - cabinet.hinge.localPosition;
            var start = hand.interactor.GetAttachTransform(cabinet.handle).position;
            for (int i = 1; i <= 45; i++)
            {
                var goal = pivot.TransformPoint(cabinet.hinge.localPosition + Quaternion.Euler(0, degrees * i / 45, 0) * radius);
                hand.transform.parent.position += goal - hand.interactor.GetAttachTransform(cabinet.handle).position;
                Physics.SyncTransforms(); yield return new WaitForFixedUpdate();
            }
            yield return new WaitForSeconds(.2f); yield return Release(hand);
        }
        static IEnumerator Orbit(HandGrabPolicy hand, StationRotaryControl wheel, float degrees)
        {
            yield return Select(hand, wheel, wheel.grip.position);
            var from = hand.interactor.GetAttachTransform(wheel).position;
            var axis = wheel.transform.parent.TransformDirection(wheel.localAxis).normalized;
            var radius = from - wheel.transform.position;
            for (int i = 1; i <= 30; i++)
            {
                var target = wheel.transform.position + Quaternion.AngleAxis(degrees * i / 30, axis) * radius;
                hand.transform.parent.position += target - hand.interactor.GetAttachTransform(wheel).position;
                Physics.SyncTransforms(); yield return null;
            }
            yield return new WaitForSeconds(.15f); yield return Release(hand);
        }
        static PracticalTutorial FreshObserver(PracticalTutorial source)
        {
            var go = UnityEngine.Object.Instantiate(source.gameObject); go.name = "__Fresh tutorial observer";
            var observer = go.GetComponent<PracticalTutorial>(); observer.enabled = true; return observer;
        }
        static IEnumerator Checks()
        {
            yield return new WaitForSeconds(.6f);
            tutorial = UnityEngine.Object.FindFirstObjectByType<PracticalTutorial>();
            Require(tutorial != null && !tutorial.power.IsSolved && !tutorial.flashlight.IsOn, "Initial power untouched, flashlight starts off");
            Require(tutorial.CurrentStep == PracticalTutorial.Step.TakeFlashlight && tutorial.hintCanvas.gameObject.activeSelf, "One initial contextual instruction");
            Require(tutorial.leftSmoothMove && !tutorial.rightSmoothMove && tutorial.MovementHint.Contains("Правый стик вперёд"), "Movement help matches authored left-walk/right-teleport configuration");
            Require(tutorial.hintCanvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).All(g => !g.raycastTarget), "Instruction cannot intercept equipment raycasts");
            tutorial.enabled = false;
            var initialSkip = FreshObserver(tutorial);
            initialSkip.ProcessSkipInput(false, 0); initialSkip.ProcessSkipInput(true, initialSkip.skipHoldSeconds + .1f); initialSkip.Observe();
            Require(initialSkip.CurrentStep == PracticalTutorial.Step.Skipped && !tutorial.power.IsSolved && !tutorial.antenna.IsSolved &&
                !UnityEngine.Object.FindFirstObjectByType<SignalTransmission>().IsSent, "Skip at the start never solves or sends anything");
            UnityEngine.Object.Destroy(initialSkip.gameObject); tutorial.enabled = true;
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var component in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (component.GetType().Name == "XRInputModalityManager" || component.GetType().Name == "ControllerInputActionManager" || component is LocomotionProvider) component.enabled = false;
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(h => h.transform.parent.GetComponentInChildren<ControllerHandAlignment>(true).leftHand ? 0 : 1).ToArray();
            left = hands[0]; right = hands[1];
            foreach (var hand in hands)
            {
                var controller = hand.transform.parent; controller.gameObject.SetActive(true); controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                Palm(hand, new Vector3(1.2f, 1.4f, -.5f));
            }
            Look(new Vector3(0, 1.60f, -.4f), tutorial.flashlight.transform.position);
            yield return new WaitForSeconds(.2f); Capture("01-TakeFlashlight"); CheckCardClearOf(tutorial.flashlight.transform);
            tutorial.Observe(); Require(tutorial.CurrentStep == PracticalTutorial.Step.TakeFlashlight, "Looking or waiting alone does not complete a grab");

            // Early actions are remembered while the current instruction still asks for the torch.
            yield return DragDoor(left, 102);
            Require(tutorial.CabinetOpened && tutorial.CurrentStep == PracticalTutorial.Step.TakeFlashlight, "Early actual door opening remembered without skipping flashlight instruction");
            var wrong = tutorial.modules.First(tutorial.power.IsIncorrectModule);
            yield return Select(right, wrong, wrong.GetComponent<PowerModuleHandle>().rightContact.position);
            Require(tutorial.ModuleTaken && tutorial.CurrentStep == PracticalTutorial.Step.TakeFlashlight, "Early module grab remembered; wrong candidate is not a solution");
            yield return Release(right);

            var lamp = tutorial.flashlight;
            yield return Select(left, lamp.grab, lamp.grab.attachTransform.position);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.SwitchLight && tutorial.LastHandIsLeft && tutorial.InstructionText.Contains("Левый"), "Left hand pickup selects left trigger instruction");
            PoseModule(wrong, new Vector3(0, 1.55f, -1.2f), Quaternion.identity);
            wrong.GetComponent<Rigidbody>().useGravity = false; yield return new WaitForSeconds(.2f);
            yield return Select(right, wrong, wrong.GetComponent<PowerModuleHandle>().rightContact.position);
            Require(tutorial.LastHandIsLeft && tutorial.InstructionText.Contains("Левый"), "Other hand touching equipment does not change held flashlight trigger label");
            yield return Release(right);
            wrong.GetComponent<Rigidbody>().useGravity = true;
            yield return new WaitForSeconds(.3f);
            yield return Release(left);
            Require(!lamp.IsOn && tutorial.CurrentStep == PracticalTutorial.Step.SwitchLight, "Dropping unlit torch does not complete activation");
            PoseModule(lamp.grab, lamp.home.position, lamp.home.rotation); yield return new WaitForSeconds(.2f);
            yield return Select(right, lamp.grab, lamp.grab.attachTransform.position);
            Require(!tutorial.LastHandIsLeft && tutorial.InstructionText.Contains("Правый"), "Regrip in right hand updates trigger label without resetting progress");
            right.interactor.activateInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            right.interactor.activateInput.QueueManualState(false, 0);
            Require(lamp.IsOn && tutorial.FlashlightUsed && tutorial.CurrentStep == PracticalTutorial.Step.ReachCabinet, "Actual XRI activation advances to movement");
            yield return Release(right);
            Look(new Vector3(-1.6f, 1.6f, -2.65f), tutorial.cabinet.handle.transform.position);
            yield return new WaitForSeconds(.2f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.InstallModule, "Actual approach consumes remembered door/module actions; no deadlock");

            // A second observer exercises the regular order against the same original interactions.
            yield return DragDoor(left, -102);
            lamp.SetOn(false);
            Look(new Vector3(0, 1.6f, -.4f), lamp.transform.position);
            var earlyObserver = tutorial; earlyObserver.enabled = false;
            tutorial = FreshObserver(earlyObserver);
            yield return new WaitForSeconds(.2f);
            yield return Select(left, lamp.grab, lamp.grab.attachTransform.position);
            left.interactor.activateInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            left.interactor.activateInput.QueueManualState(false, 0); yield return Release(left);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.ReachCabinet, "Regular order: grab and activate then approach");
            Look(new Vector3(-1.6f, 1.6f, -2.65f), tutorial.cabinet.handle.transform.position); yield return new WaitForSeconds(.2f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.OpenCabinet, "Regular order: near cabinet now asks for opening");
            yield return Select(right, tutorial.cabinet.handle, tutorial.cabinet.handle.transform.position);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.OpenCabinet, "Selecting handle without moving does not complete opening"); yield return Release(right);
            yield return DragDoor(right, 102);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.TakeModule, "Regular order: actual open door asks for a module"); Capture("02-CabinetOpen");
            PoseModule(wrong, GameObject.Find("AUX recovery").transform.position, Quaternion.identity); yield return new WaitForSeconds(.2f);
            yield return Select(left, wrong, wrong.GetComponent<PowerModuleHandle>().leftContact.position);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.InstallModule, "Regular order: actual module grab asks for installation"); yield return Release(left);

            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>(); var socket = sound.socket;
            PoseModule(wrong, socket.attachTransform.position, socket.attachTransform.rotation); yield return new WaitForSeconds(.8f);
            Require(socket.IsSelecting(wrong) && !tutorial.power.IsSolved && tutorial.CurrentStep == PracticalTutorial.Step.InstallModule && tutorial.WrongModuleSeated,
                "Wrong socket candidate shows retry guidance and never completes installation");
            Require(!tutorial.InstructionText.Contains("PWR-II") && !tutorial.InstructionText.Contains("24 В"), "Tutorial gives handling help without revealing module answer");
            // Remove the fixture through XRI before testing the valid module.
            Palm(left, wrong.GetComponent<PowerModuleHandle>().leftContact.position);
            socket.socketActive = false;
            socket.interactionManager.SelectExit((IXRSelectInteractor)socket, wrong);
            left.interactor.StartManualInteraction((IXRSelectInteractable)wrong);
            Require(left.interactor.IsSelecting(wrong), "XRI hand takes the rejected module out of the socket");
            var fromHand = left.transform.parent.position;
            for (int i = 1; i <= 45; i++)
            {
                left.transform.parent.position = fromHand + new Vector3(-.5f, .2f, -1.3f) * i / 45;
                Physics.SyncTransforms(); yield return new WaitForFixedUpdate();
            }
            left.interactor.EndManualInteraction(); yield return Release(left);
            socket.socketActive = true;
            // The existing socket intentionally ignores candidates during its one-second recycle delay.
            yield return new WaitForSeconds(socket.recycleDelayTime + .2f);
            Require(!socket.hasSelection, "Wrong-module fixture fully detached before valid installation");
            var correct = tutorial.modules.First(m => !tutorial.power.IsIncorrectModule(m));
            PoseModule(correct, socket.attachTransform.position, socket.attachTransform.rotation);
            // LS-03 observes power completion, not socket physics. Prepare that prerequisite via
            // a real XRI socket selection; the existing puzzle still performs its normal lock/event.
            socket.StartManualInteraction((IXRSelectInteractable)correct);
            for (float waited = 0; waited < 3 && !tutorial.power.IsSolved; waited += .1f) yield return new WaitForSeconds(.1f);
            yield return null; tutorial.Observe(); tutorial.Present();
            rows.Add("Install fixture diagnostic: solved=" + tutorial.power.IsSolved + "; step=" + tutorial.CurrentStep +
                "; canvas=" + tutorial.hintCanvas.gameObject.activeSelf + "; socket selects=" + socket.IsSelecting(correct) +
                "; socketActive=" + socket.socketActive + "; selected=" + string.Join(",", socket.interactablesSelected.Select(i => i.transform.name)) +
                "; candidate=" + correct.name + " " + correct.transform.position + "; attach=" + socket.attachTransform.position);
            Require(tutorial.power.IsSolved && tutorial.CurrentStep == PracticalTutorial.Step.AwaitAntenna && !tutorial.hintCanvas.gameObject.activeSelf,
                "Real power completion hides tutorial during transmitter work");

            var tx = tutorial.antenna.transmitter;
            var data = tx.plugs[1]; typeof(TransmitterPort).GetProperty(nameof(TransmitterPort.Occupant)).SetValue(data.Port, null);
            data.SeatInitial(tx.FindPort(TransmitterPortRole.Data)); tx.plugs[2].SeatInitial(tx.FindPort(TransmitterPortRole.Reserve));
            Require(tx.CheckConnections(), "Existing transmitter fixture is complete");
            yield return new WaitForSeconds(.2f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.AwaitAntenna, "Transmitter completion alone does not display a remote antenna lesson");
            Look(new Vector3(2, 4.05f, -5.7f), tutorial.antenna.transform.position);
            yield return new WaitForSeconds(.25f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.ReleaseLatch, "First upper-platform approach starts latch lesson"); Capture("03-AntennaLatch"); CheckCardClearOf(tutorial.antenna.transform);
            CaptureReadingHint("03-AntennaLatch-Reading");
            float before = tutorial.antenna.azimuth.Angle;
            yield return Orbit(left, tutorial.antenna.azimuth, 15);
            Require(Mathf.Abs(tutorial.antenna.azimuth.Angle - before) < .1f && tutorial.AzimuthTravel < .1f,
                "Blocked wheel movement does not count as learned rotation");
            tutorial.antenna.SetGuiding(true); yield return new WaitForSeconds(.2f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.TurnWheels, "Released mechanism starts manual rotation lesson"); Capture("04-WheelInstruction"); CheckCardClearOf(tutorial.antenna.transform);
            CaptureReadingHint("04-WheelInstruction-Reading");
            yield return Orbit(left, tutorial.antenna.azimuth, 14);
            Require(tutorial.AzimuthTravel >= tutorial.wheelTravelDegrees && tutorial.CurrentStep == PracticalTutorial.Step.TurnWheels,
                "One wheel alone does not complete both-axis lesson");
            float regripAngle = tutorial.antenna.azimuth.Angle;
            yield return Select(right, tutorial.antenna.azimuth, tutorial.antenna.azimuth.grip.position);
            Require(Mathf.Abs(tutorial.antenna.azimuth.Angle - regripAngle) < 1, "Other-hand wheel regrip preserves setting"); yield return Release(right);
            yield return Orbit(right, tutorial.antenna.elevation, 14);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.SecureSignal, "Both actual wheel orbits advance to feedback/fixation instruction");
            tutorial.antenna.SetGuiding(false); yield return new WaitForSeconds(.2f);
            Require(!tutorial.antenna.IsSolved && tutorial.CurrentStep == PracticalTutorial.Step.ReleaseLatch, "Weak fixation offers reopening; settings and learned movement preserved");
            tutorial.antenna.SetGuiding(true); yield return new WaitForSeconds(.2f);
            Require(tutorial.CurrentStep == PracticalTutorial.Step.SecureSignal, "Reopening weak signal does not require relearning wheels");
            var angle = typeof(StationRotaryControl).GetMethod("ApplyAngle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            angle.Invoke(tutorial.antenna.azimuth, new object[] { tutorial.antenna.targetAzimuth });
            angle.Invoke(tutorial.antenna.elevation, new object[] { tutorial.antenna.targetElevation });
            yield return new WaitForSeconds(tutorial.antenna.confirmationSeconds + .15f);
            Require(tutorial.antenna.IsStable && tutorial.InstructionText.Contains("Связь устойчива"), "Stable feedback updates the one current instruction");
            tutorial.antenna.SetGuiding(false); yield return new WaitForSeconds(.2f);
            Require(tutorial.IsFinished && !tutorial.hintCanvas.gameObject.activeSelf && tutorial.antenna.CompletionCount == 1,
                "Real antenna completion hides learning; original completion remains once");

            // Fresh components emulate a repeat run / late enabled observer; existing equipment is never reset.
            tutorial.enabled = false;
            var fresh = FreshObserver(tutorial); fresh.Observe();
            Require(fresh.CurrentStep == PracticalTutorial.Step.Complete, "Already completed puzzles cannot strand a late observer on initial actions");
            UnityEngine.Object.Destroy(fresh.gameObject);
            var skipped = FreshObserver(tutorial);
            Require(!skipped.ProcessSkipInput(true, 10), "Button held when enabling cannot accidentally skip");
            skipped.ProcessSkipInput(false, 0); Require(!skipped.ProcessSkipInput(true, .4f), "Short secondary-button press does not skip");
            skipped.ProcessSkipInput(false, 0); skipped.ProcessSkipInput(true, .8f); skipped.ProcessSkipInput(false, 0);
            Require(!skipped.ProcessSkipInput(true, .5f), "Releasing skip resets hold progress");
            Require(skipped.ProcessSkipInput(true, .8f) && skipped.CurrentStep == PracticalTutorial.Step.Skipped && !skipped.hintCanvas.gameObject.activeSelf,
                "Deliberate B/Y hold skips training and hides instruction");
            Require(tutorial.antenna.CompletionCount == 1 && tutorial.power.IsSolved && !UnityEngine.Object.FindFirstObjectByType<SignalTransmission>().IsSent,
                "Skip and observations do not send signal or alter puzzle completion");
            UnityEngine.Object.Destroy(skipped.gameObject);
        }
    }
}
