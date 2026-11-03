using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace LastSignal.Game.Editor
{
    public static class EndingCreditsVerification
    {
        const string Folder = "Artifacts/EndingCredits";
        static List<string> rows;
        [MenuItem("Last Signal/Verify Ending Credits in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            SessionState.SetBool("LastSignal.CreditsReview", true);
            SessionState.SetBool("LastSignal.CreditsBackground", Application.runInBackground);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        static void Register() { EditorApplication.playModeStateChanged -= Changed; EditorApplication.playModeStateChanged += Changed; }
        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.CreditsReview", false)) return;
            SessionState.SetBool("LastSignal.CreditsReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<EndingCredits>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            rows = new List<string> { "Ending credits focused review " + DateTimeOffset.Now.ToString("o"),
                "Prior sending is a fixture; actual RescueResponse completion schedules the credits. No headset validation." };
            var stack = new Stack<IEnumerator>(); stack.Push(Checks()); bool failed = false;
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
            if (failed) Finish(false);
            // Success is recorded by the sceneLoaded callback after a real restart.
        }
        static void Require(bool condition, string text) { if (!condition) throw new InvalidOperationException(text); }
        static IEnumerator Checks()
        {
            int firstFrame = Time.frameCount; yield return new WaitForSeconds(.4f);
            Require(Time.frameCount > firstFrame + 3, "Play loop frozen");
            var ending = UnityEngine.Object.FindFirstObjectByType<EndingCredits>(); var reply = ending.rescue;
            var signal = reply.transmission;
            var camera = ending.head.GetComponent<Camera>();
            var driver = camera.GetComponent<TrackedPoseDriver>(); driver.enabled = false;
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            foreach (var hand in UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None)) hand.transform.parent.gameObject.SetActive(false);
            Require(!ending.HasShown && !ending.canvas.gameObject.activeSelf && !ending.TryShow() && !ending.RequestRestart(), "Credits/restart before ending");
            var providers = UnityEngine.Object.FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int enabledBefore = providers.Count(p => p.enabled); Require(enabledBefore > 0, "No active locomotion fixture");
            typeof(SignalTransmission).GetProperty(nameof(SignalTransmission.IsSent)).SetValue(signal, true);
            reply.spokenReply = null; reply.minimumReadingSeconds = .2f; reply.replyDelaySeconds = .1f;
            Require(reply.Begin(), "Reply fixture did not begin");
            yield return new WaitForSeconds(.4f);
            Require(reply.IsComplete && !ending.HasShown, "Credits missing response guard or delay");
            yield return new WaitForSeconds(ending.delayAfterReply + ending.fadeSeconds + .3f);
            Require(ending.HasShown && ending.ShowCount == 1 && ending.canvas.gameObject.activeSelf && ending.group.alpha >= .99f, "Credits not visible after completion");
            Require(providers.All(p => !p.enabled) && Time.timeScale == 1, "Ending failed to stop locomotion or paused the entire game");
            Require(Vector3.Distance(position, camera.transform.position) < .001f && Quaternion.Angle(rotation, camera.transform.rotation) < .01f && !driver.enabled, "Ending modified camera/tracking");
            Require(Mathf.Abs(Vector3.Distance(ending.canvas.transform.position, position) - ending.viewingDistance) < .01f, "Incorrect VR reading distance");
            Require(!ending.TryShow(), "Duplicate credits");
            ending.ProcessRestartInput(false, 0);
            Require(!ending.ProcessRestartInput(true, .3f), "Short accidental press restarted game");
            ending.ProcessRestartInput(false, 0);
            foreach (var text in ending.canvas.GetComponentsInChildren<TMP_Text>())
            { text.ForceMeshUpdate(); Require(!text.isTextOverflowing, "Credits text overflow: " + text.name); }
            rows.Add("PASS: actual reply completion and delay reveal one end card; text fits; world locomotion stops, camera/tracking and game time remain unchanged.");
            rows.Add("PASS: short synthetic A/X input does not restart; release clears hold progress.");
            yield return new WaitForEndOfFrame(); Capture(camera, "Ending-Credits");
            // Input routes and collision rules are device checks; verify the real uGUI click callback here.
            var eventSystem = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            Require(eventSystem != null, "XR UI event system missing");
            SceneManager.sceneLoaded += Reloaded;
            ExecuteEvents.Execute(ending.restartButton.gameObject, new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            Require(ending.IsRestarting && ending.RestartRequestCount == 1 && !ending.RequestRestart(), "Restart button/duplicate request guard failed");
            rows.Add("PASS: uGUI restart button requests exactly one real scene reload.");
            // The owning console is destroyed on reload; the static callback verifies the new scene.
        }
        static void Reloaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= Reloaded;
            try
            {
                var ending = UnityEngine.Object.FindFirstObjectByType<EndingCredits>();
                var signal = ending.rescue.transmission;
                Require(scene.path == "Assets/Game/Scenes/Prototype.unity" && !ending.HasShown && !ending.canvas.gameObject.activeSelf &&
                    !signal.IsSent && !ending.rescue.HasStarted && !signal.transmitter.IsSolved && !signal.transmitter.antenna.IsSolved && !signal.transmitter.power.IsSolved,
                    "New game retained ending or solved progression");
                Require(UnityEngine.Object.FindObjectsByType<EndingCredits>(FindObjectsSortMode.None).Length == 1 &&
                    UnityEngine.Object.FindObjectsByType<LocomotionProvider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(p => p.enabled), "Duplicate ending or movement disabled in new game");
                rows.Add("PASS: actual new game resets power/transmitter/antenna/signal/response/credits and restores authored locomotion; one ending instance.");
                Finish(true);
            }
            catch (Exception e) { rows.Add("FAIL: " + e); Finish(false); }
        }
        static void Finish(bool passed)
        {
            SceneManager.sceneLoaded -= Reloaded;
            if (passed) rows.Add("ALL ENDING CREDITS CHECKS PASSED");
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.CreditsBackground", false);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
        static void Capture(Camera head, string name)
        {
            var go = new GameObject("__End card review camera"); var camera = go.AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(head.transform.position, head.transform.rotation);
            camera.fieldOfView = 60; camera.nearClipPlane = .03f; camera.farClipPlane = 30;
            var target = RenderTexture.GetTemporary(1500, 1100, 24); var old = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
                Directory.CreateDirectory(Folder); File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = old; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(texture); UnityEngine.Object.Destroy(go);
            }
        }
    }
}
