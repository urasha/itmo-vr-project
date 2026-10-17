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

namespace LastSignal.Game.Editor
{
    public static class AntennaVerification
    {
        const string Folder = "Artifacts/Antenna";
        [MenuItem("Last Signal/Verify Antenna in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            SessionState.SetBool("LastSignal.AntennaReview", true);
            SessionState.SetBool("LastSignal.AntennaBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State; }
        static void State(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.AntennaReview", false)) return;
            SessionState.SetBool("LastSignal.AntennaReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<AntennaPuzzle>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string> { "Focused antenna Play verification " + DateTime.Now.ToString("s"),
                "Synthetic tracked controller poses / manual grip input through the existing NearFarInteractor and HandGrabPolicy.",
                "Previous stage cable wiring is a fixture; actual power socket and transmitter CheckConnections/Solved are used.",
                "No Quest hardware, perceived haptics, APK or GPU timings verified." };
            var stack = new Stack<IEnumerator>(); stack.Push(Checks(rows)); bool failed = false;
            while (stack.Count > 0)
            {
                object next = null; bool more = false;
                try { more = stack.Peek().MoveNext(); if (more) next = stack.Peek().Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed) break;
                if (!more) { stack.Pop(); continue; }
                if (next is IEnumerator nested) { stack.Push(nested); continue; }
                yield return next;
            }
            if (!failed) rows.Add("ALL ANTENNA CHECKS PASSED");
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.AntennaBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Require(bool value, string text) { if (!value) throw new InvalidOperationException(text); }
        static void Palm(HandGrabPolicy hand, Vector3 point)
        {
            hand.transform.parent.position += point - hand.palm.position; Physics.SyncTransforms();
        }
        static IEnumerator Grab(HandGrabPolicy hand, StationRotaryControl control)
        {
            var controller = hand.transform.parent;
            var contact = control.Contact(hand.interactor);
            controller.rotation = contact.rotation * Quaternion.Inverse(hand.interactor.GetAttachTransform(control).rotation) * controller.rotation;
            Palm(hand, control.grip.position - control.puzzle.transform.forward * .02f);
            yield return new WaitForSeconds(.12f);
            Require(hand.Allows(control), "Inaccessible mechanism grip: " + control.name + " " + hand.name);
            float before = control.Angle;
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.16f);
            Require(hand.interactor.IsSelecting(control), "Native mechanism grab failed: " + control.name + " " + hand.name);
            Require(Mathf.Abs(control.Angle - before) < .05f, "New grip changed angle");
        }
        static IEnumerator Release(HandGrabPolicy hand)
        {
            hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.13f);
            Require(!hand.interactor.hasSelection, "Grip did not release");
            Palm(hand, new Vector3(2, 3.1f, -5.4f));
        }
        static IEnumerator Orbit(HandGrabPolicy hand, StationRotaryControl control, float degrees)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(degrees) / 6));
            for (int i = 0; i < steps; i++)
            {
                var delta = hand.interactor.GetAttachTransform(control).position - control.transform.position;
                var axis = control.transform.parent.TransformDirection(control.localAxis);
                hand.transform.parent.position += Quaternion.AngleAxis(degrees / steps, axis) * delta - delta;
                Physics.SyncTransforms(); yield return null; yield return null;
            }
        }
        static IEnumerator Latch(HandGrabPolicy hand, AntennaPuzzle puzzle, bool guiding)
        {
            yield return Grab(hand, puzzle.latch);
            yield return Orbit(hand, puzzle.latch, guiding ? 58 : -58);
            yield return Release(hand);
            Require(puzzle.IsLocked != guiding, "Lever detent did not switch");
        }
        static IEnumerator Checks(List<string> rows)
        {
            int frame = Time.frameCount; yield return new WaitForSeconds(.5f);
            Require(Time.frameCount > frame + 4, "Player loop is frozen");
            var puzzle = UnityEngine.Object.FindFirstObjectByType<AntennaPuzzle>();
            var transmitter = puzzle.transmitter;
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(p => p.name).ToArray();
            Require(hands.Length == 2 && puzzle.latch != null, "XR hands/console missing");
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            foreach (var hand in hands)
            {
                var controller = hand.transform.parent; controller.gameObject.SetActive(true); controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                Palm(hand, new Vector3(2, 3.1f, -5.4f));
            }
            origin.Camera.transform.SetPositionAndRotation(new Vector3(2, 4.05f, -5.45f), Quaternion.Euler(0, 180, 0));
            yield return null;
            int events = 0, transitions = 0; puzzle.Solved += () => events++; puzzle.channelReady.AddListener(() => transitions++);
            Require(puzzle.IsLocked && !puzzle.HasSignal && !puzzle.IsStable && !puzzle.IsSolved, "Bad initial gate/latch state");
            Require(Mathf.Abs(puzzle.azimuth.Angle - puzzle.targetAzimuth) > puzzle.azimuthTolerance && Mathf.Abs(puzzle.elevation.Angle - puzzle.targetElevation) > puzzle.elevationTolerance, "Initial axes are in solution band");
            Require(puzzle.status.text == "НЕТ СИГНАЛА ОТ ПЕРЕДАТЧИКА", "Missing transmitter warning");
            Capture("01-NoTransmitter");
            yield return Grab(hands[0], puzzle.azimuth); float angle = puzzle.azimuth.Angle;
            yield return Orbit(hands[0], puzzle.azimuth, 25);
            Require(Mathf.Abs(puzzle.azimuth.Angle - angle) < .05f, "Locked wheel moved"); yield return Release(hands[0]);
            // Direct-only test with the actual near/far controller, at an otherwise permitted remote distance.
            Palm(hands[0], puzzle.azimuth.grip.position - puzzle.transform.forward * .65f);
            hands[0].interactor.activateInput.QueueManualState(true, 1);
            hands[0].interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.2f);
            Require(!hands[0].interactor.IsSelecting(puzzle.azimuth) && !puzzle.azimuth.Process((IXRSelectInteractor)hands[0].interactor, puzzle.azimuth), "Remote mechanism selection accepted");
            hands[0].interactor.activateInput.QueueManualState(false, 0); yield return Release(hands[0]);
            rows.Add("PASS: loop advances; bad initial axes; locked wheel consumes motion; remote selection rejected");
            yield return Latch(hands[1], puzzle, true);
            yield return Grab(hands[0], puzzle.azimuth); yield return Orbit(hands[0], puzzle.azimuth, 19); yield return Release(hands[0]);
            Require(Mathf.Abs(puzzle.azimuth.Angle - (angle + 19)) < .5f, "Orbital movement did not rotate wheel");
            yield return Grab(hands[1], puzzle.azimuth); float regrip = puzzle.azimuth.Angle;
            yield return Orbit(hands[1], puzzle.azimuth, -19); yield return Release(hands[1]);
            Require(Mathf.Abs(puzzle.azimuth.Angle - angle) < .5f, "Other-hand regrip jumps or wrong sensitivity");
            yield return Latch(hands[0], puzzle, false);
            Require(!puzzle.IsSolved && puzzle.CompletionCount == 0, "Completed without transmitter");
            rows.Add("PASS: actual orbit, release/regrip with the other hand, both lever detents; completion blocked before transmitter");
            // Establish previous stages without repeating their unchanged interaction scenarios.
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(false);
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var body = correct.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            correct.transform.SetPositionAndRotation(attach.position, attach.rotation); body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms(); yield return new WaitForSeconds(3);
            Require(transmitter.HasPower && !puzzle.HasSignal, "Power alone unlocked antenna signal");
            var data = transmitter.plugs[1];
            typeof(TransmitterPort).GetProperty(nameof(TransmitterPort.Occupant)).SetValue(data.Port, null);
            data.SeatInitial(transmitter.FindPort(TransmitterPortRole.Data));
            transmitter.plugs[2].SeatInitial(transmitter.FindPort(TransmitterPortRole.Reserve));
            Require(transmitter.CheckConnections() && puzzle.HasSignal, "Actual transmitter event did not enable antenna");
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(true);
            yield return new WaitForSeconds(.2f);
            Require(puzzle.status.text == "ПОИСК СИГНАЛА", "Search status missing");
            Capture("02-Searching"); rows.Add("PASS: power alone cannot enable signal; transmitter CheckConnections/Solved enables search");
            yield return Latch(hands[1], puzzle, true);
            yield return Grab(hands[0], puzzle.azimuth); yield return Grab(hands[1], puzzle.elevation);
            // Two hands can hold independent mechanisms; only azimuth initially improves.
            float q = puzzle.Quality, n = puzzle.noiseVoice.gain, tone = puzzle.toneVoice.gain;
            yield return Orbit(hands[0], puzzle.azimuth, puzzle.targetAzimuth - puzzle.azimuth.Angle);
            Require(puzzle.Quality > q && puzzle.noiseVoice.gain < n && puzzle.toneVoice.gain > tone && !puzzle.IsStable, "Continuous two-axis audio/quality feedback failed");
            Require(hands[1].interactor.IsSelecting(puzzle.elevation), "Second hand cannot hold another axis");
            yield return new WaitForSeconds(2.2f); Require(!puzzle.IsStable, "One correct axis qualified signal");
            yield return Orbit(hands[1], puzzle.elevation, puzzle.targetElevation - puzzle.elevation.Angle);
            Require(puzzle.InsideTolerance && !puzzle.IsStable, "Confirmation delay was bypassed");
            yield return new WaitForSeconds(2.15f); Require(puzzle.IsStable && puzzle.status.text == "СВЯЗЬ УСТОЙЧИВА", "Signal never became stable");
            Capture("03-Stable");
            // Loss of stability must clear the timer, including fixation immediately after loss.
            yield return Orbit(hands[0], puzzle.azimuth, 15);
            Require(!puzzle.IsStable && puzzle.StableSeconds < .01f, "Tolerance exit retained stale stability");
            yield return Release(hands[0]); yield return Release(hands[1]);
            float savedAz = puzzle.azimuth.Angle, savedEl = puzzle.elevation.Angle;
            yield return Latch(hands[1], puzzle, false);
            Require(!puzzle.IsSolved && puzzle.status.text.Contains("СЛАБЫЙ СИГНАЛ") && puzzle.CompletionCount == 0, "Weak fixation completed/reset incorrectly");
            Require(Mathf.Abs(puzzle.azimuth.Angle - savedAz) < .05f && Mathf.Abs(puzzle.elevation.Angle - savedEl) < .05f, "Weak fixation reset axes");
            Capture("04-WeakFixation"); rows.Add("PASS: simultaneous independent grabs; continuous quality/noise/tone; one-axis rejection; 2-second qualification; immediate loss and weak fixation preserve angles");
            yield return Latch(hands[0], puzzle, true);
            yield return Grab(hands[1], puzzle.azimuth);
            yield return Orbit(hands[1], puzzle.azimuth, 220); Require(Mathf.Abs(puzzle.azimuth.Angle - puzzle.azimuth.maximumAngle) < .1f, "Upper stop failed");
            yield return Orbit(hands[1], puzzle.azimuth, -12); Require(Mathf.Abs(puzzle.azimuth.Angle - (puzzle.azimuth.maximumAngle - 12)) < .5f, "Stop wind-up prevents reversal");
            yield return Orbit(hands[1], puzzle.azimuth, -300); Require(Mathf.Abs(puzzle.azimuth.Angle - puzzle.azimuth.minimumAngle) < .1f, "Lower stop failed");
            yield return Orbit(hands[1], puzzle.azimuth, puzzle.targetAzimuth + puzzle.azimuthTolerance - 1 - puzzle.azimuth.Angle);
            yield return Release(hands[1]);
            yield return Grab(hands[0], puzzle.elevation);
            yield return Orbit(hands[0], puzzle.elevation, 100); Require(Mathf.Abs(puzzle.elevation.Angle - puzzle.elevation.maximumAngle) < .1f, "Elevation upper stop failed");
            yield return Orbit(hands[0], puzzle.elevation, -120); Require(Mathf.Abs(puzzle.elevation.Angle - puzzle.elevation.minimumAngle) < .1f, "Elevation lower stop failed");
            yield return Orbit(hands[0], puzzle.elevation, puzzle.targetElevation - puzzle.elevationTolerance + 1 - puzzle.elevation.Angle);
            yield return Release(hands[0]); yield return new WaitForSeconds(2.15f);
            Require(puzzle.IsStable, "Non-exact angles inside tolerance did not qualify");
            yield return Latch(hands[1], puzzle, false);
            Require(puzzle.IsSolved && puzzle.CompletionCount == 1 && events == 1 && transitions == 1 && puzzle.status.text == "КАНАЛ ГОТОВ", "Stable fixation/event count failed");
            Require(transmitter.communicationScreen.text.Contains("КАНАЛ ГОТОВ"), "Communication console transition missing");
            savedAz = puzzle.azimuth.Angle;
            yield return Grab(hands[0], puzzle.azimuth); yield return Orbit(hands[0], puzzle.azimuth, 20); yield return Release(hands[0]);
            puzzle.SetGuiding(true); puzzle.SetGuiding(false); yield return new WaitForSeconds(.2f);
            Require(puzzle.CompletionCount == 1 && events == 1 && transitions == 1 && puzzle.IsLocked && Mathf.Abs(puzzle.azimuth.Angle - savedAz) < .05f, "Solved state emitted again or unlocked");
            Require(puzzle.noiseVoice.gain == 0 && puzzle.toneVoice.gain == 0, "Carrier loops continue after completion");
            Capture("05-ChannelReady"); Capture("06-Side", new Vector3(3.2f, 4.1f, -5.6f));
            rows.Add("PASS: both axes' hard stops; immediate reversal at stop; non-exact angles within tolerances; stable fixation; one C# event and one transition event; solved controls remain locked");
            var filters = puzzle.GetComponentsInChildren<MeshFilter>();
            rows.Add("Console geometry: " + filters.Sum(f => f.sharedMesh.triangles.Length / 3) + " triangles; " + filters.Length + " mesh filters; " + puzzle.GetComponentsInChildren<Collider>().Length + " colliders. Counts only, no GPU performance claim.");
            rows.Add("Frame progression: " + frame + " -> " + Time.frameCount);
        }
        static void Capture(string name, Vector3? eye = null)
        {
            Directory.CreateDirectory(Folder);
            var go = new GameObject("Antenna review camera"); var camera = go.AddComponent<Camera>();
            camera.transform.position = eye ?? new Vector3(2, 4.02f, -5.28f); camera.transform.LookAt(new Vector3(2, 3.65f, -6.62f));
            camera.fieldOfView = 56; camera.nearClipPlane = .04f;
            var rt = RenderTexture.GetTemporary(1400, 1000, 24); var previous = RenderTexture.active;
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); texture.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(go);
        }
    }
}
