using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    /// <summary>LS-02 only: fixtures prepare earlier repairs, real LS-01 sending triggers the ending.</summary>
    public static class RescueResponseVerification
    {
        const string Folder = "Artifacts/RescueResponse";
        [MenuItem("Last Signal/Verify Rescue Response in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            SessionState.SetBool("LastSignal.RescueReview", true);
            SessionState.SetBool("LastSignal.RescueBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= Changed; EditorApplication.playModeStateChanged += Changed; }
        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.RescueReview", false)) return;
            SessionState.SetBool("LastSignal.RescueReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<SignalTransmission>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var audioSettings = UnityEngine.Object.FindFirstObjectByType<SignalTransmission>().response.replyVoice.settings;
            float originalEffects = audioSettings.effects;
            var rows = new List<string>
            {
                "LS-02 focused Play verification / " + DateTimeOffset.Now.ToString("o"),
                "Earlier repairs are fixtures, not full regression. Actual LS-01 transmission and C# Sent launch LS-02.",
                "No physical Quest, actual spoken delivery review, APK or hardware timings verified."
            };
            bool failed = false; var stack = new Stack<IEnumerator>(); stack.Push(Checks(rows));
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
            if (!failed) rows.Add("ALL LS-02 CHECKS PASSED");
            audioSettings.effects = originalEffects;
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.RescueBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Require(bool value, string text) { if (!value) throw new InvalidOperationException(text); }
        static void Fits(SignalTransmission signal)
        {
            foreach (var text in new[] { signal.status, signal.detail, signal.message })
            {
                text.ForceMeshUpdate();
                Require(!text.isTextOverflowing, "Response display text overflows: " + text.name + " / " + text.text);
            }
        }
        static IEnumerator Checks(List<string> rows)
        {
            int frame = Time.frameCount; yield return new WaitForSeconds(.5f);
            Require(Time.frameCount > frame + 4, "Player loop frozen");
            var signal = UnityEngine.Object.FindFirstObjectByType<SignalTransmission>(); var reply = signal.response;
            var tx = signal.transmitter; var antenna = tx.antenna;
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var driver = origin.Camera.GetComponent<TrackedPoseDriver>(); driver.enabled = false;
            origin.Camera.transform.SetPositionAndRotation(new Vector3(-.75f, 1.62f, -3.45f), Quaternion.LookRotation(Vector3.left));
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            foreach (var hand in UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                hand.transform.parent.gameObject.SetActive(false);
            Require(reply != null && !reply.HasStarted && !reply.Begin(), "Response started before a sent packet");
            int complete = 0, transition = 0;
            reply.Completed += () => { complete++; Require(!reply.Begin(), "Completion callback restarted rescue"); };
            reply.rescueConfirmed.AddListener(() => transition++);
            // Prepare prior progression without replaying its unchanged grab/door/wheel scenarios.
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            var module = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var body = module.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            module.transform.SetPositionAndRotation(attach.position, attach.rotation); body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms();
            yield return new WaitForSeconds(3);
            var data = tx.plugs[1]; typeof(TransmitterPort).GetProperty(nameof(TransmitterPort.Occupant)).SetValue(data.Port, null);
            data.SeatInitial(tx.FindPort(TransmitterPortRole.Data)); tx.plugs[2].SeatInitial(tx.FindPort(TransmitterPortRole.Reserve));
            Require(tx.CheckConnections(), "Transmitter fixture failed");
            var angle = typeof(StationRotaryControl).GetMethod("ApplyAngle", BindingFlags.NonPublic | BindingFlags.Instance);
            angle.Invoke(antenna.azimuth, new object[] { antenna.targetAzimuth }); angle.Invoke(antenna.elevation, new object[] { antenna.targetElevation });
            antenna.SetGuiding(true); yield return new WaitForSeconds(antenna.confirmationSeconds + .15f); antenna.SetGuiding(false);
            Require(signal.ChannelReady && !reply.Begin(), "Ready channel alone started rescue");
            Require(signal.TryTransmit(), "LS-01 did not start");
            yield return new WaitForSeconds(.25f);
            Require(!reply.HasStarted && signal.State == SignalTransmission.TransmissionState.Transmitting, "Rescue started during outgoing packet");
            float deadline = Time.time + signal.transmissionSeconds + 1;
            while (!signal.IsSent && Time.time < deadline) yield return null;
            Require(signal.IsSent && reply.State == RescueResponse.ResponseState.AwaitingReply && reply.ReplyPlaybackCount == 0, "Sent event did not begin silent response delay");
            float sentAt = Time.time;
            Fits(signal); Capture("01-AwaitingReply", signal);
            yield return new WaitForSeconds(.3f);
            Require(reply.State == RescueResponse.ResponseState.AwaitingReply && !reply.Begin() && !signal.TryTransmit(), "Delay bypass or duplicate send");
            rows.Add("PASS: no ending before send; real 6-second packet starts one silent waiting phase via Sent.");
            deadline = Time.time + reply.replyDelaySeconds + 1;
            while (reply.State == RescueResponse.ResponseState.AwaitingReply && Time.time < deadline) yield return null;
            Require(reply.State == RescueResponse.ResponseState.Receiving && Time.time - sentAt >= reply.replyDelaySeconds - .1f, "Reply delay incorrect");
            Require(reply.ReplyPlaybackCount == 1 && reply.replyVoice.IsPlaying && reply.replyVoice.LastClip == null, "One dedicated speech playback missing");
            Require(signal.message.text == reply.replyText && signal.status.text == "ВХОДЯЩЕЕ СООБЩЕНИЕ", "Russian reply not duplicated as text");
            Require(reply.spokenReply.channels == 1 && reply.ReplyDuration >= reply.spokenReply.length, "Voice cut by reading duration");
            Fits(signal); Capture("02-ReceivingReply", signal);
            tx.Refresh(); signal.RefreshDisplay();
            Require(signal.status.text == "ВХОДЯЩЕЕ СООБЩЕНИЕ", "LS-01/Transmitter overwrote response");
            yield return new WaitForSeconds(.3f);
            float elapsed = reply.Elapsed; int starts = reply.ReplyPlaybackCount;
            reply.enabled = false; yield return new WaitForSeconds(.25f);
            Require(Mathf.Abs(reply.Elapsed - elapsed) < .001f && !reply.replyVoice.IsPlaying, "Disabled response did not pause");
            reply.enabled = true; yield return new WaitForSeconds(.2f);
            Require(reply.Elapsed > elapsed && reply.ReplyPlaybackCount == starts && reply.replyVoice.IsPlaying, "Resume restarted/lost response");
            // Silence the effects group; logical completion must not depend on audible playback.
            var settings = reply.replyVoice.settings; float effects = settings.effects; settings.effects = 0;
            origin.Camera.transform.position = new Vector3(.5f, 1.6f, -.5f);
            var cameraPosition = origin.Camera.transform.position; var cameraRotation = origin.Camera.transform.rotation;
            deadline = Time.time + reply.ReplyDuration + 1;
            while (!reply.IsComplete && Time.time < deadline) yield return null;
            Require(reply.IsComplete && complete == 1 && transition == 1 && reply.CompletionCount == 1, "Ending not exactly once while muted/away");
            Require(signal.status.text == "СИГНАЛ ПРИНЯТ" && signal.detail.text.Contains("ПОМОЩЬ В ПУТИ") && signal.detail.text.Contains("ЗАДАЧА ВЫПОЛНЕНА") && signal.message.text == reply.replyText, "Persistent, sound-independent ending missing");
            Require(Vector3.Distance(cameraPosition, origin.Camera.transform.position) < .001f && Quaternion.Angle(cameraRotation, origin.Camera.transform.rotation) < .01f && !driver.enabled, "Ending moved the player's camera or re-enabled tracking");
            settings.effects = effects;
            Fits(signal); Capture("03-RescueConfirmed", signal);
            rows.Add("PASS: 2.5-second delay, Russian voice and full readable text; full clip duration respected; reply pauses/resumes without a new logical playback.");
            rows.Add("PASS: muted and away from console still completes; result/full reply persist; camera remains under player/test control.");
            for (int i = 0; i < 3; i++)
            {
                reply.enabled = false; reply.enabled = true; tx.Refresh(); signal.RefreshDisplay();
                Require(!reply.Begin() && !signal.TryTransmit(), "Completed response restarted");
            }
            Require(complete == 1 && transition == 1 && reply.ReplyPlaybackCount == 1 && signal.CompletionCount == 1, "Re-enable/refresh duplicated completion/audio/send");
            // Independent fixture proves no-clip fallback and enabling after the Sent event.
            var fixture = new GameObject("__Rescue text-only fixture");
            var fallbackSignal = fixture.AddComponent<SignalTransmission>();
            var fallback = fixture.AddComponent<RescueResponse>(); fallback.enabled = false;
            fallback.transmission = fallbackSignal; fallback.replyDelaySeconds = .1f; fallback.minimumReadingSeconds = .2f;
            typeof(SignalTransmission).GetProperty(nameof(SignalTransmission.IsSent)).SetValue(fallbackSignal, true);
            fallback.enabled = true;
            Require(fallback.HasStarted, "Late enable missed an already sent packet");
            yield return new WaitForSeconds(.5f);
            Require(fallback.IsComplete && fallback.CompletionCount == 1 && fallback.ReplyPlaybackCount == 0, "Missing audio clip blocked text-only ending");
            UnityEngine.Object.Destroy(fixture);
            rows.Add("PASS: repeated enables/requests/refreshes preserve one completion; late-enable and missing-voice fallback also finish once.");
            rows.Add($"Frames advanced: {frame} -> {Time.frameCount}; speech={reply.spokenReply.length:F3}s; reply text fits all states.");
        }
        static void Capture(string name, SignalTransmission signal)
        {
            var go = new GameObject("__Rescue review camera"); var camera = go.AddComponent<Camera>();
            camera.transform.position = new Vector3(-.75f, 1.62f, -3.45f);
            camera.transform.LookAt(signal.transform.position + Vector3.down * .04f);
            camera.fieldOfView = 53; camera.nearClipPlane = .03f; camera.farClipPlane = 30;
            var rt = RenderTexture.GetTemporary(1500, 1100, 24); var previous = RenderTexture.active;
            var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); texture.Apply();
                Directory.CreateDirectory(Folder); File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(go);
            }
        }
    }
}
