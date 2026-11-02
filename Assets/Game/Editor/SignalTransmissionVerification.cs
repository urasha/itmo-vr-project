using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game.Editor
{
    /// <summary>Only LS-01: prerequisites are fixtures, not a replay of earlier puzzles.</summary>
    public static class SignalTransmissionVerification
    {
        const string Folder = "Artifacts/SignalTransmission";
        [MenuItem("Last Signal/Verify Distress Transmission in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            SessionState.SetBool("LastSignal.SignalReview", true);
            SessionState.SetBool("LastSignal.SignalBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= Changed; EditorApplication.playModeStateChanged += Changed; }
        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.SignalReview", false)) return;
            SessionState.SetBool("LastSignal.SignalReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<SignalTransmission>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string>
            {
                "LS-01 focused Play verification / " + DateTimeOffset.Now.ToString("o"),
                "Power socket placement and cable seating are fixtures; previous puzzle interactions are NOT retested.",
                "Antenna qualification/fixation and its real Solved/Refresh transition are exercised.",
                "Native XRI near controller input and native XRPoke sweep; synthetic poses, no Quest hardware."
            };
            bool failed = false;
            var stack = new Stack<IEnumerator>(); stack.Push(Checks(rows));
            while (stack.Count > 0)
            {
                bool more = false; object current = null;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed) break;
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            if (!failed) rows.Add("ALL LS-01 CHECKS PASSED");
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.SignalBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Palm(HandGrabPolicy hand, Vector3 position)
        {
            hand.transform.parent.position += position - hand.palm.position; Physics.SyncTransforms();
        }
        static IEnumerator Press(HandGrabPolicy hand, SignalTransmission signal)
        {
            Palm(hand, signal.sendButton.transform.position - signal.transform.forward * .045f);
            yield return new WaitForSeconds(.15f);
            Require(hand.Allows(signal.sendButton), "Send switch inaccessible to " + hand.name);
            hand.interactor.selectInput.QueueManualState(true, 1);
            yield return new WaitForSeconds(.15f);
            Require(hand.interactor.IsSelecting(signal.sendButton), "Native SEND selection failed for " + hand.name);
            hand.interactor.selectInput.QueueManualState(false, 0);
            yield return new WaitForSeconds(.15f);
            Require(!hand.interactor.hasSelection, "SEND selection failed to release");
            Palm(hand, new Vector3(.5f, 1.2f, -3.1f));
        }
        static void Fits(SignalTransmission signal)
        {
            foreach (var text in signal.GetComponentsInChildren<TMPro.TMP_Text>())
            {
                text.ForceMeshUpdate();
                Require(!text.isTextOverflowing, "Display text overflows: " + text.name + " / " + text.text);
            }
        }
        static IEnumerator Checks(List<string> rows)
        {
            int frame = Time.frameCount; yield return new WaitForSeconds(.5f);
            Require(Time.frameCount > frame + 4, "Player loop is frozen");
            var signal = UnityEngine.Object.FindFirstObjectByType<SignalTransmission>();
            var tx = signal.transmitter; var antenna = tx.antenna;
            int sent = 0, transition = 0; bool reentrantAccepted = false;
            signal.Sent += () => { sent++; reentrantAccepted |= signal.TryTransmit(); };
            signal.signalSent.AddListener(() => transition++);
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(h => h.name).ToArray();
            Require(hands.Length == 2, "Expected existing left/right hands");
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            origin.Camera.transform.SetPositionAndRotation(new Vector3(-.85f, 1.60f, -3.64f), Quaternion.LookRotation(Vector3.left));
            foreach (var hand in hands)
            {
                hand.transform.parent.gameObject.SetActive(true);
                hand.transform.parent.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in hand.transform.parent.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                Palm(hand, new Vector3(.5f, 1.2f, -3.1f));
            }
            Require(signal.State == SignalTransmission.TransmissionState.ChannelUnavailable && !signal.TryTransmit(), "Transmission before power");
            Require(signal.detail.text.Contains("ПИТАНИЕ"), "Missing power explanation");
            Fits(signal); Capture("01-Unavailable", signal);
            foreach (var hand in hands)
            {
                int clicks = signal.effectsVoice.PlayCount;
                yield return Press(hand, signal);
                Require(signal.effectsVoice.PlayCount == clicks + 1 && signal.CompletionCount == 0, "Near switch did not reject unavailable channel");
            }
            rows.Add("PASS: both original near controllers press/release SEND; pre-power request rejected with status and feedback.");
            // Physical finger probe uses the native XRI poke path and the authored plane.
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(false);
            int beforePoke = signal.effectsVoice.PlayCount;
            var probe = new GameObject("__Signal physical poke probe"); probe.transform.rotation = signal.transform.rotation;
            var pokeProbe = probe.AddComponent<XRPokeInteractor>(); pokeProbe.interactionManager = signal.sendButton.interactionManager;
            var start = signal.sendButton.transform.position - signal.transform.forward * .16f;
            var finish = signal.sendButton.transform.position - signal.transform.forward * .040f;
            probe.transform.position = start; yield return new WaitForSeconds(.15f);
            for (int i = 0; i <= 24; i++) { probe.transform.position = Vector3.Lerp(start, finish, i / 24f); yield return new WaitForFixedUpdate(); }
            Require(signal.effectsVoice.PlayCount > beforePoke && !signal.IsSent, "Native finger poke did not reach SEND or bypassed gate");
            UnityEngine.Object.Destroy(probe); yield return new WaitForSeconds(.2f);
            foreach (var hand in hands) hand.interactor.gameObject.SetActive(true);
            rows.Add("PASS: native XRPoke sweep selects physical SEND; unavailable channel remains blocked.");
            foreach (var hand in hands)
            {
                Palm(hand, signal.sendButton.transform.position - signal.transform.forward * .6f);
                hand.interactor.activateInput.QueueManualState(true, 1); yield return new WaitForSeconds(.15f);
                Require(!hand.Allows(signal.sendButton) && !signal.sendButton.Process((IXRSelectInteractor)hand.interactor, signal.sendButton), "Remote SEND interaction allowed");
                hand.interactor.activateInput.QueueManualState(false, 0);
                Palm(hand, new Vector3(.5f, 1.2f, -3.1f));
            }
            var sound = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.Audio.StationSoundscape>();
            var module = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var body = module.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            module.transform.SetPositionAndRotation(attach.position, attach.rotation);
            body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms(); yield return new WaitForSeconds(3);
            Require(tx.HasPower, "Power socket fixture failed"); tx.Refresh();
            Require(!signal.TryTransmit() && signal.detail.text.Contains("ПЕРЕДАТЧИК"), "Unrepaired transmitter gate failed");
            var data = tx.plugs[1];
            typeof(TransmitterPort).GetProperty(nameof(TransmitterPort.Occupant)).SetValue(data.Port, null);
            data.SeatInitial(tx.FindPort(TransmitterPortRole.Data));
            tx.plugs[2].SeatInitial(tx.FindPort(TransmitterPortRole.Reserve));
            Require(tx.CheckConnections(), "Transmitter cable fixture failed");
            Require(!signal.TryTransmit() && signal.detail.text.Contains("АНТЕННУ"), "Unfixed antenna gate failed");
            antenna.SetGuiding(true); antenna.SetGuiding(false);
            Require(!signal.TryTransmit() && !antenna.IsSolved, "Weak antenna fixation enabled SEND");
            rows.Add("PASS: remote selection rejected; power-only, repaired transmitter and weak antenna fixation cannot send.");
            var applyAngle = typeof(StationRotaryControl).GetMethod("ApplyAngle", BindingFlags.Instance | BindingFlags.NonPublic);
            applyAngle.Invoke(antenna.azimuth, new object[] { antenna.targetAzimuth });
            applyAngle.Invoke(antenna.elevation, new object[] { antenna.targetElevation });
            antenna.SetGuiding(true); yield return new WaitForSeconds(antenna.confirmationSeconds + .2f);
            Require(antenna.IsStable && !signal.TryTransmit(), "Alignment without fixation enabled SEND");
            antenna.SetGuiding(false); yield return null;
            Require(antenna.IsSolved && signal.State == SignalTransmission.TransmissionState.Ready && signal.status.text == "КАНАЛ ГОТОВ", "Antenna completion did not enable console");
            UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>().ApplyPreview(true);
            Fits(signal); Capture("02-Ready", signal);
            rows.Add("PASS: real 2-second antenna qualification and successful fixation enable SEND through existing completion/Refresh wiring.");
            // The right hand starts the packet; the left hand tries again while it is in flight.
            yield return Press(hands[1], signal);
            Require(signal.State == SignalTransmission.TransmissionState.Transmitting && signal.Progress > 0 && signal.Progress < 1, "Native press did not start packet");
            Require(signal.transmissionVoice.IsPlaying, "Outgoing carrier not playing");
            float progress = signal.Progress; tx.Refresh();
            Require(signal.status.text == "ПЕРЕДАЧА СООБЩЕНИЯ" && signal.Progress >= progress, "Transmitter refresh overwrote in-flight display");
            Require(!signal.TryTransmit(), "Duplicate programmatic send accepted");
            yield return Press(hands[0], signal);
            Fits(signal); Capture("03-Transmitting", signal);
            progress = signal.Progress;
            signal.enabled = false; yield return new WaitForSeconds(.25f);
            Require(Mathf.Abs(signal.Progress - progress) < .001f && !signal.transmissionVoice.IsPlaying, "Disabled console did not pause cleanly");
            signal.enabled = true; yield return new WaitForSeconds(.2f);
            Require(signal.Progress > progress && signal.transmissionVoice.IsPlaying, "Re-enabled console restarted/lost packet");
            // Walking away never cancels the asynchronous packet or requires holding SEND.
            origin.Camera.transform.position = new Vector3(.5f, 1.6f, -.5f);
            foreach (var hand in hands) Palm(hand, new Vector3(.5f, 1.2f, -.5f));
            float deadline = Time.time + signal.transmissionSeconds + 1;
            while (!signal.IsSent && Time.time < deadline)
            {
                Require(signal.Progress + .001f >= progress, "Packet progress went backwards");
                progress = signal.Progress; yield return null;
            }
            Require(signal.IsSent && signal.Progress == 1 && signal.CompletionCount == 1 && sent == 1 && transition == 1 && !reentrantAccepted, "Completion/events not exactly once");
            Require(!signal.transmissionVoice.IsPlaying && signal.status.text == "СООБЩЕНИЕ ОТПРАВЛЕНО", "Carrier did not stop or sent status missing");
            Fits(signal); Capture("04-Sent", signal);
            tx.Refresh(); signal.enabled = false; signal.enabled = true;
            Require(!signal.TryTransmit() && signal.status.text == "СООБЩЕНИЕ ОТПРАВЛЕНО", "Refresh/re-enable reset sent state");
            origin.Camera.transform.position = new Vector3(-.85f, 1.6f, -3.64f);
            foreach (var hand in hands) yield return Press(hand, signal);
            yield return new WaitForSeconds(.3f);
            Require(signal.CompletionCount == 1 && sent == 1 && transition == 1, "Repeated physical presses duplicate completion");
            Require(Time.frameCount > frame + 30, "No frame advancement evidence");
            rows.Add("PASS: right-hand start, left-hand repeat, continuous progress, display ownership, disable/resume and walking away.");
            rows.Add("PASS: carrier starts/stops; sent state persists; repeated physical/programmatic/reentrant requests emit exactly one Sent and one signalSent.");
            rows.Add("PASS: Cyrillic status, instruction, packet and button labels fit in every exercised state.");
            rows.Add($"Frames advanced: {frame} -> {Time.frameCount}; configured packet duration={signal.transmissionSeconds:0.0}s.");
        }
        static void Capture(string name, SignalTransmission signal)
        {
            var go = new GameObject("__Signal review camera"); var camera = go.AddComponent<Camera>();
            camera.transform.position = new Vector3(-.75f, 1.62f, -3.45f);
            camera.transform.LookAt(signal.transform.position + Vector3.down * .04f);
            camera.fieldOfView = 53; camera.nearClipPlane = .03f; camera.farClipPlane = 30;
            var target = RenderTexture.GetTemporary(1500, 1100, 24); var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
                Directory.CreateDirectory(Folder); File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(go);
            }
        }
    }
}
