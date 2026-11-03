using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game.Editor
{
    /// <summary>Editor-only staged capture of real scene rendering and XRI interaction. Never saves gameplay changes.</summary>
    public static class GameplayDemoRecording
    {
        public const string Folder = "Artifacts/GameplayDemo";
        [Serializable] public class Cue { public string name; public int frame; public float seconds; }
        [Serializable] public class Manifest
        {
            public int fps = 30, width = 1920, height = 1080, frames;
            public string capture = "Unity Editor; staged controller poses; prior repairs prepared off camera; audio mixed from game clips at recorded cue frames";
            public List<Cue> cues = new List<Cue>();
        }
        static Manifest manifest;
        static Camera head, output;
        static RenderTexture target;
        static Texture2D pixels;
        static SignalTransmission signal;
        static HandGrabPolicy[] hands;
        static ControllerHandAlignment[] gloves;
        static bool recording, captureStopped;
        static int oldCaptureRate;
        static RescueResponse.ResponseState previousReply;
        static SignalTransmission.TransmissionState previousSend;

        [MenuItem("Last Signal/Record Updated Features Demo")]
        public static void Record()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start from Edit Mode.");
            if (File.Exists(Folder + "/manifest.json")) throw new InvalidOperationException("Previous capture exists; archive it first.");
            Directory.CreateDirectory(Folder + "/Frames");
            SessionState.SetBool("LastSignal.DemoRecord", true);
            SessionState.SetBool("LastSignal.DemoBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= Changed; EditorApplication.playModeStateChanged += Changed; }
        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.DemoRecord", false)) return;
            SessionState.SetBool("LastSignal.DemoRecord", false); Application.runInBackground = true;
            signal = UnityEngine.Object.FindFirstObjectByType<SignalTransmission>(); signal.StartCoroutine(Run());
        }
        static IEnumerator Run()
        {
            var stack = new Stack<IEnumerator>(); stack.Push(Sequence()); Exception failure = null;
            while (stack.Count > 0)
            {
                bool more = false; object current = null;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { failure = e; break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            recording = false; yield return new WaitForEndOfFrame();
            Cleanup();
            if (failure == null)
            {
                File.WriteAllText(Folder + "/manifest.json", JsonUtility.ToJson(manifest, true));
                File.WriteAllText(Folder + "/status.txt", "COMPLETE / " + manifest.frames + " frames");
            }
            else { File.WriteAllText(Folder + "/status.txt", "FAILED / " + failure); Debug.LogException(failure); }
            Application.runInBackground = SessionState.GetBool("LastSignal.DemoBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Mark(string name)
        {
            if (manifest.cues.Any(c => c.name == name)) return;
            manifest.cues.Add(new Cue { name = name, frame = manifest.frames, seconds = manifest.frames / 30f });
        }
        static IEnumerator CaptureFrames()
        {
            captureStopped = false;
            while (recording)
            {
                yield return new WaitForEndOfFrame(); if (!recording) break;
                output.transform.SetPositionAndRotation(head.transform.position, head.transform.rotation);
                if (signal.State != previousSend)
                { previousSend = signal.State; if (signal.State == SignalTransmission.TransmissionState.Transmitting) Mark("send"); if (signal.IsSent) Mark("sent"); }
                if (signal.response.State != previousReply)
                { previousReply = signal.response.State; if (previousReply == RescueResponse.ResponseState.Receiving) Mark("voice"); }
                if (signal.GetComponent<EndingCredits>().HasShown) Mark("credits");
                var previous = RenderTexture.active;
                try
                {
                    output.Render(); RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, manifest.width, manifest.height), 0, 0); pixels.Apply();
                    File.WriteAllBytes(Folder + "/Frames/frame_" + manifest.frames.ToString("D5") + ".jpg", pixels.EncodeToJPG(94));
                }
                finally { RenderTexture.active = previous; }
                manifest.frames++;
                if (manifest.frames % 90 == 0) File.WriteAllText(Folder + "/status.txt", $"Recording {manifest.frames / 30f:0.0}s / {signal.State} / {signal.response.State}");
            }
            captureStopped = true;
        }
        static void Cleanup()
        {
            Time.captureFramerate = oldCaptureRate;
            if (output != null) UnityEngine.Object.Destroy(output.gameObject);
            if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
            if (pixels != null) UnityEngine.Object.Destroy(pixels);
        }
        static void Palm(HandGrabPolicy hand, Vector3 position) { hand.transform.parent.position += position - hand.palm.position; Physics.SyncTransforms(); }
        static void PoseHand(int i, Vector3 wrist, Vector3 fingerDirection, Vector3 normal)
        {
            var glove = gloves[i]; var pose = glove.GetComponent<EngineerGlovePose>();
            var tip = glove.model.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("finger_middle_") && t.name.EndsWith("_end"));
            var direction = (tip.position - glove.wrist.position).normalized;
            var across = (pose.index[0].position - pose.pinky[0].position).normalized;
            var sourceNormal = Vector3.Cross(across, direction).normalized;
            var delta = Quaternion.LookRotation(normal, fingerDirection) * Quaternion.Inverse(Quaternion.LookRotation(sourceNormal, direction));
            hands[i].transform.parent.rotation = delta * hands[i].transform.parent.rotation;
            hands[i].transform.parent.position += wrist - glove.wrist.position;
            Physics.SyncTransforms();
        }
        static void IdleHands()
        {
            for (int i = 0; i < 2; i++)
                PoseHand(i, head.transform.position + head.transform.forward * .55f + head.transform.right * (i == 0 ? -.26f : .26f) - Vector3.up * .48f,
                    head.transform.forward - Vector3.up * .3f, i == 0 ? head.transform.right : -head.transform.right);
        }
        static IEnumerator MoveView(Vector3 position, Vector3 lookAt, float seconds)
        {
            var from = head.transform.position; var fromRotation = head.transform.rotation; var rotation = Quaternion.LookRotation(lookAt - position);
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0, 1, elapsed / seconds);
                head.transform.SetPositionAndRotation(Vector3.Lerp(from, position, amount), Quaternion.Slerp(fromRotation, rotation, amount));
                IdleHands(); yield return null;
            }
            head.transform.SetPositionAndRotation(position, rotation);
        }
        static IEnumerator Sequence()
        {
            yield return new WaitForSeconds(.5f);
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(); head = origin.Camera;
            head.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(p => p.transform.parent.GetComponentInChildren<ControllerHandAlignment>(true).leftHand ? 0 : 1).ToArray();
            gloves = new ControllerHandAlignment[2];
            for (int i = 0; i < 2; i++)
            {
                var controller = hands[i].transform.parent; controller.gameObject.SetActive(true); controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hands[i].teleportInteractor.gameObject.SetActive(false); hands[i].interactor.gameObject.SetActive(true);
                hands[i].interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hands[i].interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                gloves[i] = controller.GetComponentInChildren<ControllerHandAlignment>();
                Palm(hands[i], new Vector3(0, 1.1f, -3));
            }
            head.transform.SetPositionAndRotation(new Vector3(-.50f, 1.63f, -3.5f), Quaternion.LookRotation(new Vector3(-2.10f, 1.45f, -4.15f) - new Vector3(-.50f, 1.63f, -3.5f)));
            var tx = signal.transmitter; var antenna = tx.antenna;
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            var module = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var body = module.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            module.transform.SetPositionAndRotation(attach.position, attach.rotation); body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms(); yield return new WaitForSeconds(3);
            var data = tx.plugs[1]; typeof(TransmitterPort).GetProperty(nameof(TransmitterPort.Occupant)).SetValue(data.Port, null);
            data.SeatInitial(tx.FindPort(TransmitterPortRole.Data)); tx.plugs[2].SeatInitial(tx.FindPort(TransmitterPortRole.Reserve));
            if (!tx.CheckConnections()) throw new InvalidOperationException("Transmitter fixture failed.");
            var angle = typeof(StationRotaryControl).GetMethod("ApplyAngle", BindingFlags.NonPublic | BindingFlags.Instance);
            angle.Invoke(antenna.azimuth, new object[] { antenna.targetAzimuth }); angle.Invoke(antenna.elevation, new object[] { antenna.targetElevation });
            antenna.SetGuiding(true); yield return new WaitForSeconds(antenna.confirmationSeconds + .2f); antenna.SetGuiding(false);
            if (!signal.ChannelReady) throw new InvalidOperationException("Channel not ready.");
            UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>().ApplyPreview(true);
            IdleHands(); yield return null;
            manifest = new Manifest(); oldCaptureRate = Time.captureFramerate; Time.captureFramerate = manifest.fps;
            var go = new GameObject("__Gameplay capture camera"); output = go.AddComponent<Camera>(); output.CopyFrom(head);
            output.enabled = false; output.stereoTargetEye = StereoTargetEyeMask.None; output.fieldOfView = 54; output.aspect = 16f / 9;
            target = new RenderTexture(manifest.width, manifest.height, 24); target.Create(); output.targetTexture = target;
            pixels = new Texture2D(manifest.width, manifest.height, TextureFormat.RGB24, false);
            previousSend = signal.State; previousReply = signal.response.State;
            recording = true; signal.StartCoroutine(CaptureFrames()); Mark("overview");
            yield return new WaitForSeconds(3);
            Mark("hands");
            yield return MoveView(new Vector3(-.50f, 1.62f, -3.64f), signal.transform.position + Vector3.up * .03f, 1);
            for (float elapsed = 0; elapsed < 7; elapsed += Time.deltaTime)
            {
                for (int i = 0; i < 2; i++)
                {
                    float turn = Mathf.SmoothStep(0, 180, Mathf.Clamp01((elapsed - 2) / 3));
                    var normal = Quaternion.AngleAxis(i == 0 ? turn : -turn, Vector3.up) * -head.transform.forward;
                    PoseHand(i, head.transform.position + head.transform.forward * .48f + head.transform.right * (i == 0 ? -.14f : .14f) - Vector3.up * .13f,
                        Vector3.up + head.transform.forward * .15f, normal);
                }
                yield return null;
            }
            Mark("console");
            yield return MoveView(new Vector3(-1.03f, 1.56f, -3.64f), signal.transform.position + Vector3.up * .02f, 2);
            yield return new WaitForSeconds(2);
            var right = hands[1];
            var from = right.palm.position; var finish = signal.sendButton.transform.position - signal.transform.forward * .045f;
            for (float elapsed = 0; elapsed < 1; elapsed += Time.deltaTime)
            { Palm(right, Vector3.Lerp(from, finish, Mathf.SmoothStep(0, 1, elapsed))); yield return null; }
            yield return new WaitForSeconds(.2f);
            if (!right.Allows(signal.sendButton)) throw new InvalidOperationException("SEND inaccessible in recorded pose.");
            right.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            if (!right.interactor.IsSelecting(signal.sendButton) || signal.State != SignalTransmission.TransmissionState.Transmitting)
                throw new InvalidOperationException("Native SEND press failed.");
            right.interactor.selectInput.QueueManualState(false, 0);
            yield return new WaitForSeconds(.2f);
            from = right.palm.position;
            for (float elapsed = 0; elapsed < .8f; elapsed += Time.deltaTime)
            { Palm(right, Vector3.Lerp(from, head.transform.position + head.transform.forward * .55f + head.transform.right * .24f - Vector3.up * .45f, elapsed / .8f)); yield return null; }
            IdleHands();
            while (!signal.response.IsComplete) yield return null;
            while (!signal.GetComponent<EndingCredits>().HasShown) yield return null;
            // Clear both wrists before the veil; the card is the real runtime ending, not an edit overlay.
            foreach (var hand in hands) Palm(hand, head.transform.position + Vector3.down * .8f);
            yield return new WaitForSeconds(8);
            recording = false; while (!captureStopped) yield return null;
        }
    }
}
