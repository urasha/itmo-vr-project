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
    public static class TransmitterVerification
    {
        const string Folder = "Artifacts/Transmitter";
        public static void VerifyGrips() { SessionState.SetBool("LastSignal.TransmitterGripsOnly", true); Verify(); }
        [MenuItem("Last Signal/Verify Transmitter in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("LastSignal.TransmitterReview", true);
            SessionState.SetBool("LastSignal.TransmitterBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State; }
        static void State(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.TransmitterReview", false)) return;
            SessionState.SetBool("LastSignal.TransmitterReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<TransmitterPuzzle>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string> { "Transmitter focused Play verification " + DateTime.Now.ToString("s"), "Synthetic controller poses/input through existing XRI; no physical Quest, haptic perception or GPU timing tested." };
            var checks = new Stack<IEnumerator>(); checks.Push(Checks(rows)); bool failed = false;
            while (checks.Count > 0)
            {
                object next = null; bool more = false;
                try { more = checks.Peek().MoveNext(); if (more) next = checks.Peek().Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed) break;
                if (!more) { checks.Pop(); continue; }
                if (next is IEnumerator nested) { checks.Push(nested); continue; }
                yield return next;
            }
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.TransmitterBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Require(bool value, string text) { if (!value) throw new InvalidOperationException(text); }
        static void Palm(HandGrabPolicy hand, Vector3 point)
        {
            hand.transform.parent.position += point - hand.palm.position; Physics.SyncTransforms();
        }
        static IEnumerator Grab(HandGrabPolicy hand, TetheredPlug plug, List<string> rows)
        {
            Palm(hand, plug.transform.position + Vector3.right * .04f);
            yield return new WaitForSeconds(.14f);
            rows.Add("Grab " + plug.line + " / " + hand.transform.parent.name + ": near=" + hand.SurfaceDistance(plug).ToString("F3") + " eligible=" + hand.Allows(plug));
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.30f);
            Require(hand.interactor.IsSelecting(plug), "Native near pickup failed: " + plug.line + " / " + hand.transform.parent.name);
            Require(plug.Port == null, "Selected plug still occupies a port");
        }
        static IEnumerator AimHeld(HandGrabPolicy hand, TetheredPlug plug, Vector3 position, Quaternion rotation)
        {
            var controller = hand.transform.parent;
            for (int i = 0; i < 2; i++)
            {
                var attach = hand.interactor.GetAttachTransform(plug);
                controller.rotation = rotation * plug.attachTransform.localRotation * Quaternion.Inverse(attach.rotation) * controller.rotation;
                controller.position += position + rotation * plug.attachTransform.localPosition - attach.position;
                Physics.SyncTransforms(); yield return new WaitForSeconds(.22f);
            }
        }
        static IEnumerator Release(HandGrabPolicy hand)
        {
            hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.4f);
            Palm(hand, new Vector3(.5f, 1.5f, -4.8f)); yield return null;
        }
        static IEnumerator Connect(HandGrabPolicy hand, TetheredPlug plug, TransmitterPort port, List<string> rows)
        {
            yield return Grab(hand, plug, rows);
            // Approach 45 mm off-axis: exercises forgiving release proximity and soft seating, rather than exact alignment.
            yield return AimHeld(hand, plug, port.seat.position + port.seat.right * .045f, port.seat.rotation);
            Require(plug.Port == null && port.Occupant != plug, "Connector auto-seated while held");
            rows.Add("Release pose " + plug.line + " -> " + port.role + ": " + plug.transform.position + " seat=" + port.seat.position);
            yield return Release(hand);
            Require(plug.Port == port && port.Occupant == plug && !plug.Seating, "Release did not seat " + plug.line + " in " + port.role);
            Require(Vector3.Distance(plug.transform.position, port.seat.position) < .002f && Quaternion.Angle(plug.transform.rotation, port.seat.rotation) < 1, "Soft-seat final pose is wrong");
        }
        static IEnumerator Button(HandGrabPolicy hand, TransmitterPuzzle puzzle)
        {
            Palm(hand, puzzle.checkButton.transform.position + Vector3.right * .045f); yield return new WaitForSeconds(.15f);
            hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.15f);
            Require(hand.interactor.IsSelecting(puzzle.checkButton), "Physical CHECK button was not selected");
            yield return Release(hand);
        }
        static IEnumerator Checks(List<string> rows)
        {
            int frame = Time.frameCount; yield return new WaitForSeconds(.65f);
            Require(Time.frameCount > frame + 5, "Play loop is frozen");
            var puzzle = UnityEngine.Object.FindFirstObjectByType<TransmitterPuzzle>();
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>();
            var powerSequence = UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>();
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(p => p.name).ToArray();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var behaviour in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour.GetType().Name == "XRInputModalityManager" || behaviour.GetType().Name == "ControllerInputActionManager") behaviour.enabled = false;
            foreach (var hand in hands)
            {
                var controller = hand.transform.parent; controller.gameObject.SetActive(true); controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                Palm(hand, new Vector3(.5f, 1.5f, -4.8f));
            }
            origin.Camera.transform.SetPositionAndRotation(new Vector3(-1.25f, 1.65f, -4.8f), Quaternion.Euler(0, -90, 0));
            yield return null;
            var power = puzzle.plugs[0]; var data = puzzle.plugs[1]; var output = puzzle.plugs[2];
            var pwr = puzzle.ports[0]; var dat = puzzle.ports[1]; var burnt = puzzle.ports[2]; var reserve = puzzle.ports[3];
            int solvedEvents = 0; puzzle.Solved += () => solvedEvents++;
            Require(power.Port == pwr && data.Port == reserve && output.Port == null && dat.Occupant == null && burnt.Damaged, "Initial wiring differs from brief");
            Require(!puzzle.HasPower && !puzzle.screen.enabled && !puzzle.IsSolved && puzzle.ports.All(p => p.indicator.sharedMaterial == p.offMaterial), "Pre-power electronics active");
            Require(output.transform.position.y > .915f, "Free plug fell through table");
            Require(!power.Process((IXRSelectInteractor)sound.socket, (IXRSelectInteractable)power), "Power socket accepts a transmitter plug");
            rows.Add("PASS: three unique tethered plugs, POWER correct, DATA wrongly in RESERVE, burnt OUTPUT empty, free output resting on bench; no diagnostics before power");
            torch.transform.SetPositionAndRotation(new Vector3(-1.20f, 1.18f, -4.65f), Quaternion.LookRotation(puzzle.transform.position - new Vector3(-1.20f, 1.18f, -4.65f))); torch.SetOn(true);
            yield return null; Capture("01-PrePowerTorch", new Vector3(-1.25f, 1.62f, -4.8f), new Vector3(-2.1f, 1.44f, -4.8f));
            foreach (var hand in hands)
            {
                yield return Grab(hand, output, rows);
                yield return AimHeld(hand, output, new Vector3(-1.65f, 1.35f, -4.8f), puzzle.transform.rotation);
                var point = output.transform.position;
                torch.transform.SetPositionAndRotation(point + new Vector3(.45f, .3f, .2f), Quaternion.LookRotation(new Vector3(-.45f, -.3f, -.2f)));
                // Glove contact correction runs in LateUpdate. Audit the pose actually rendered,
                // rather than the intermediate model reset during Update.
                yield return new WaitForEndOfFrame();
                string side = hand.transform.parent.name;
                Capture("Grip-" + side, point + new Vector3(.28f, .22f, .20f), point);
                torch.transform.SetPositionAndRotation(point + new Vector3(.05f, .16f, -.35f), Quaternion.LookRotation(new Vector3(-.05f, -.16f, .35f)));
                Capture("Grip-side-" + side, point + new Vector3(.05f, .16f, -.35f), point);
                float penetration = 0; int inside = 0;
                // Poke/pinch pointer skins are interaction indicators, not glove geometry.
                var gloveModel = hand.transform.parent.GetComponentInChildren<ControllerHandAlignment>().model;
                foreach (var skin in gloveModel.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var baked = new Mesh(); skin.BakeMesh(baked);
                    var geometry = new List<string>();
                    foreach (var vertex in baked.vertices)
                    {
                        var p = output.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex));
                        geometry.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "v {0:F6} {1:F6} {2:F6}", p.x, p.y, p.z));
                        if (p.z < -.063f || p.z > .043f) continue;
                        float radius = p.z > .019f ? .031f : .029f;
                        float depth = radius - new Vector2(p.x, p.y).magnitude;
                        if (depth > 0) { inside++; penetration = Mathf.Max(penetration, depth); }
                    }
                    var triangles = baked.triangles;
                    for (int i = 0; i < triangles.Length; i += 3) geometry.Add("f " + triangles[i] + " " + triangles[i + 1] + " " + triangles[i + 2]);
                    var points = baked.vertices.Select(v => output.transform.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var a = points[triangles[i]]; var b = points[triangles[i + 1]]; var c = points[triangles[i + 2]];
                        int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / .002f));
                        for (int u = 0; u <= steps; u++) for (int v = 0; v <= steps - u; v++)
                        {
                            var p = a + (b - a) * u / steps + (c - a) * v / steps;
                            if (p.z < -.063f || p.z > .043f) continue;
                            float radius = p.z > .019f ? .031f : .029f;
                            penetration = Mathf.Max(penetration, radius - new Vector2(p.x, p.y).magnitude);
                        }
                    }
                    File.WriteAllLines(Folder + "/grip-" + side + ".txt", geometry);
                    UnityEngine.Object.Destroy(baked);
                }
                var glovePose = hand.transform.parent.GetComponentInChildren<EngineerGlovePose>();
                Require(penetration <= .001f, "Glove surface penetrates connector beyond 1 mm: " + side +
                    " depth=" + penetration.ToString("F4") + " lift=" + glovePose.connectorPose.palmOffset.y.ToString("F4") +
                    " fingers=" + glovePose.connectorPose.fingerAngles + " thumb=" + glovePose.connectorPose.thumbAngles +
                    " contactEuler=" + output.attachTransform.localEulerAngles + " gloveOrigin=" + output.transform.InverseTransformPoint(gloveModel.position));
                rows.Add("PASS: Grip surface audit " + side + ": 2 mm triangle sampling; vertices inside conservative grip/collar envelope=" + inside + ", maximum radial depth=" + penetration.ToString("F4") + " m");
                yield return Release(hand); output.Recover(); yield return new WaitForSeconds(.2f);
            }
            if (SessionState.GetBool("LastSignal.TransmitterGripsOnly", false)) { SessionState.SetBool("LastSignal.TransmitterGripsOnly", false); yield break; }
            torch.transform.SetPositionAndRotation(new Vector3(-1.20f, 1.18f, -4.65f), Quaternion.LookRotation(puzzle.transform.position - new Vector3(-1.20f, 1.18f, -4.65f)));
            yield return Connect(hands[0], data, dat, rows);
            yield return Connect(hands[1], output, reserve, rows);
            yield return Button(hands[0], puzzle);
            Require(!puzzle.IsSolved && solvedEvents == 0 && !puzzle.screen.enabled, "Correct pre-power wiring completed stage");
            // A native poke sweep presses the authored physical plane, without manual SelectEnter or a grip input.
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(false);
            int checksBefore = puzzle.CheckCount;
            var probe = new GameObject("__Transmitter physical poke probe"); probe.transform.rotation = puzzle.transform.rotation;
            var probePoke = probe.AddComponent<XRPokeInteractor>(); probePoke.interactionManager = puzzle.checkButton.interactionManager;
            var start = puzzle.checkButton.transform.position - puzzle.checkButton.transform.forward * .16f;
            var finish = puzzle.checkButton.transform.position - puzzle.checkButton.transform.forward * .040f;
            probe.transform.position = start; yield return new WaitForSeconds(.15f);
            for (int i = 0; i <= 24; i++) { probe.transform.position = Vector3.Lerp(start, finish, i / 24f); yield return new WaitForFixedUpdate(); }
            Require(puzzle.CheckCount > checksBefore, "Native finger poke did not press CHECK");
            probe.transform.position = start; yield return new WaitForSeconds(.15f); UnityEngine.Object.Destroy(probe);
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(true);
            rows.Add("PASS: native physical finger poke also presses CHECK without a controller grip; pre-power press cannot complete");
            rows.Add("PASS: both native near hands can unplug and release-to-seat 45 mm off-axis before power; correct wiring and CHECK cannot complete without power");
            // Release near an occupied socket must leave the existing cable in place.
            yield return Grab(hands[1], output, rows);
            yield return AimHeld(hands[1], output, pwr.seat.position, pwr.seat.rotation); yield return Release(hands[1]);
            Require(pwr.Occupant == power && output.Port == null, "An occupied port accepted/replaced a second plug");
            rows.Add("PASS: one plug per port; releasing beside occupied POWER does not displace its cable");
            output.Recover(); yield return new WaitForSeconds(.15f);
            yield return Grab(hands[1], output, rows);
            var glove = hands[1].transform.parent.GetComponentInChildren<ControllerHandAlignment>().model;
            yield return new WaitForEndOfFrame();
            var contactInGlove = glove.InverseTransformPoint(output.attachTransform.position);
            yield return AimHeld(hands[1], output, output.cableAnchor.position + Vector3.right * 2f + Vector3.up * .3f, Quaternion.identity);
            yield return new WaitForEndOfFrame();
            Require(Vector3.Distance(glove.TransformPoint(contactInGlove), output.attachTransform.position) < .002f, "Rendered glove left the constrained connector at full tether length: " + Vector3.Distance(glove.TransformPoint(contactInGlove), output.attachTransform.position).ToString("F4") + " m");
            Require(Vector3.Distance(output.cableAnchor.position, output.cableEnd.position) <= output.cableLength + .025f && output.isSelected, "Held cable length constraint failed");
            Require(!output.Recover(), "Held plug was recalled"); yield return Release(hands[1]);
            rows.Add("PASS: ordered grab transformer limits held cable length; rendered glove keeps its contact within 2 mm; recovery refuses a held plug");
            output.Recover(); yield return new WaitForSeconds(.15f);
            yield return Grab(hands[1], output, rows);
            yield return new WaitForEndOfFrame();
            contactInGlove = glove.InverseTransformPoint(output.attachTransform.position);
            yield return AimHeld(hands[1], output, puzzle.transform.position - Vector3.right * .3f, puzzle.transform.rotation);
            yield return new WaitForEndOfFrame();
            Require(Vector3.Distance(glove.TransformPoint(contactInGlove), output.attachTransform.position) < .002f, "Rendered glove left the connector at the panel stop");
            Require(puzzle.transform.InverseTransformPoint(output.transform.position).z <= -.13f, "Tracked plug penetrated the service face");
            yield return Release(hands[1]); output.Recover();
            rows.Add("PASS: held plug stops on the accessible side of the rack instead of crossing into its chassis");
            int recoveries = output.RecoveryCount;
            var outBody = output.GetComponent<Rigidbody>(); outBody.position = new Vector3(-1.9f, -3, -4.8f); output.transform.position = outBody.position;
            yield return new WaitForSeconds(1.6f);
            Require(output.RecoveryCount > recoveries && output.transform.position.y > .915f && puzzle.plugs.Length == UnityEngine.Object.FindObjectsByType<TetheredPlug>(FindObjectsSortMode.None).Length, "Dropped plug recovery lost/duplicated connector");
            rows.Add("PASS: same-instance dropped connector recovery returns to its tabletop home");
            recoveries = output.RecoveryCount; outBody.position = puzzle.transform.position - Vector3.right * .35f; output.transform.position = outBody.position;
            yield return new WaitForSeconds(1.6f);
            Require(output.RecoveryCount > recoveries && output.transform.position.y > .915f, "Connector lost behind chassis was not recovered");
            rows.Add("PASS: an unheld connector displaced behind the chassis is recovered onto the bench");
            // Normal first-puzzle socket overlap, without forcing its solved flag or invoking events.
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(false);
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var body = correct.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            correct.transform.SetPositionAndRotation(attach.position, attach.rotation); body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms(); yield return new WaitForSeconds(3f);
            Require(sound.puzzle.IsSolved && powerSequence.Powered && puzzle.HasPower && puzzle.screen.enabled, "First puzzle did not power transmitter diagnostics");
            Require(puzzle.screen.text.Contains("ВЫХОД → РЕЗЕРВ") && puzzle.screen.text.Contains("ОБГОРЕЛ"), "Diagnostic bypass instruction is ambiguous");
            rows.Add("PASS: actual power socket solves original stage and enables diagnostics after existing light startup; screen explicitly maps OUTPUT to RESERVE");
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(true);
            torch.SetOn(false); yield return null;
            Capture("02-PoweredFront", new Vector3(-.63f, 1.62f, -4.8f), new Vector3(-2.1f, 1.4f, -4.8f));
            Capture("03-PoweredAngle", new Vector3(-.85f, 1.58f, -5.75f), new Vector3(-2.1f, 1.42f, -4.8f));
            Capture("04-PoweredClose", new Vector3(-1.35f, 1.56f, -4.8f), new Vector3(-2.1f, 1.53f, -4.8f));
            Capture("05-Seated", new Vector3(-1.25f, 1.22f, -4.8f), new Vector3(-2.1f, 1.4f, -4.8f));
            yield return Connect(hands[1], output, burnt, rows);
            Require(burnt.indicator.sharedMaterial == burnt.warningMaterial && puzzle.screen.text.Contains("ВЫХОД обгорел"), "Damaged port did not warn about bypass");
            yield return Button(hands[0], puzzle); Require(!puzzle.IsSolved, "Burnt main port completed repair");
            Capture("08-BurntPortWarning", new Vector3(-.63f, 1.62f, -4.8f), new Vector3(-2.1f, 1.4f, -4.8f));
            rows.Add("PASS: burnt main OUTPUT seats physically but stays amber and cannot complete; diagnostic explains reserve bypass");
            yield return Connect(hands[0], data, reserve, rows);
            Require(reserve.indicator.sharedMaterial == reserve.warningMaterial && puzzle.screen.text.Contains("неверная линия ДАННЫЕ"), "Wrong cable not explained");
            yield return Button(hands[1], puzzle); Require(!puzzle.IsSolved, "Wrong wiring completed repair");
            Capture("09-WrongDataWarning", new Vector3(-.63f, 1.62f, -4.8f), new Vector3(-2.1f, 1.4f, -4.8f));
            rows.Add("PASS: wrong DATA-to-RESERVE connection turns amber and reports the named wrong line; CHECK rejects it without resetting other plugs");
            yield return Connect(hands[0], power, dat, rows);
            Require(dat.indicator.sharedMaterial == dat.warningMaterial && puzzle.screen.text.Contains("неверная линия ПИТАНИЕ"), "POWER cable is not validated independently");
            yield return Button(hands[1], puzzle); Require(!puzzle.IsSolved, "Missing/wrong POWER connection accepted");
            yield return Connect(hands[0], power, pwr, rows);
            rows.Add("PASS: native POWER unplug/replug; wrong POWER-to-DATA amber, empty POWER rejected, restoring POWER leaves other cables untouched");
            int clicksBefore = puzzle.voice.PlayCount;
            yield return Connect(hands[0], data, dat, rows);
            yield return Connect(hands[1], output, reserve, rows);
            Require(pwr.Correct && dat.Correct && reserve.Correct && burnt.Occupant == null && !puzzle.IsSolved, "Correct wiring auto-completed or is not valid");
            Require(puzzle.voice.PlayCount >= clicksBefore + 2 && dat.indicator.sharedMaterial == dat.readyMaterial && reserve.indicator.sharedMaterial == reserve.readyMaterial, "Latch clicks/green indicators missing");
            int audioBefore = puzzle.voice.PlayCount;
            yield return Button(hands[0], puzzle);
            Require(puzzle.IsSolved && puzzle.CompletionCount == 1 && solvedEvents == 1, "Successful physical check did not complete once");
            Require(puzzle.voice.PlayCount == audioBefore + 1 && puzzle.voice.LastClip == puzzle.startup.name, "Transmitter startup sound missing");
            Require(puzzle.communicationScreen.enabled && puzzle.screen.text.Contains("АНТЕННА НЕ НАВЕДЕНА") && puzzle.antennaRouteLights.All(l => l.enabled), "Communication display/path guidance missing");
            yield return Button(hands[1], puzzle);
            Require(puzzle.CompletionCount == 1 && solvedEvents == 1 && puzzle.voice.PlayCount == audioBefore + 1, "Repeated CHECK retriggered completion/startup");
            rows.Add("PASS: repaired connections are green and click; physical CHECK completes exactly once, starts audio/communications and upper-deck route; repeat CHECK cannot restart completion");
            Capture("06-Ready", new Vector3(-.70f, 1.62f, -4.8f), new Vector3(-2.1f, 1.48f, -4.8f));
            Capture("07-AntennaRoute", new Vector3(1.7f, 1.65f, -.7f), new Vector3(3.8f, 2.3f, -1.5f));
            Capture("10-RouteApproach", new Vector3(2f, 1.65f, 1.2f), new Vector3(3.4f, 1.5f, -.6f));
            Capture("11-RouteOnStairs", new Vector3(4.18f, 3f, -2.25f), new Vector3(3.365f, 2.5f, -2.9167f));
            Require(torch != null && torch.beam.shadows == LightShadows.None && UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>() != null, "Existing flashlight/cabinet missing");
            rows.Add("INFO: first socket/startup and presence of original cabinet/flashlight checked. Unchanged cabinet operation and flashlight buttons were not rerun; their earlier focused verification is retained.");
            rows.Add("Geometry: tube meshes = " + UnityEngine.Object.FindObjectsByType<TetheredCableVisual>(FindObjectsSortMode.None).Length + " x 192 triangles; two fixed route point lights without shadows, enabled only on completion.");
        }
        public static void Capture(string name, Vector3 eye, Vector3 target)
        {
            FlashlightVerification.Capture("Transmitter-" + name, eye, target); Directory.CreateDirectory(Folder);
            File.Copy("Artifacts/FlashlightRepair/Transmitter-" + name + ".png", Folder + "/" + name + ".png", true);
        }
    }
}
