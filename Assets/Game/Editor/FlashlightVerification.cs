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
    /// <summary>Only the flashlight, glove grip, recovery and cabinet-to-power route. Simulated controller poses/input.</summary>
    public static class FlashlightVerification
    {
        const string Folder = "Artifacts/FlashlightRepair";
        public static void VerifyGrips() { SessionState.SetBool("LastSignal.FlashlightGripsOnly", true); Verify(); }
        [MenuItem("Last Signal/Verify Flashlight in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("LastSignal.FlashlightReview", true);
            SessionState.SetBool("LastSignal.FlashlightBackground", Application.runInBackground);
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.FlashlightReview", false)) return;
            SessionState.SetBool("LastSignal.FlashlightReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>().StartCoroutine(Review());
        }
        static IEnumerator Review()
        {
            var rows = new List<string> { "Flashlight focused Play review " + DateTime.Now.ToString("s"), "Controller poses/buttons simulated; no physical headset or haptic perception tested." };
            var checks = Checks(rows); bool failed = false;
            while (true)
            {
                object next = null; bool more = false;
                try { more = checks.MoveNext(); if (more) next = checks.Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed || !more) break; yield return next;
            }
            Directory.CreateDirectory(Folder); File.WriteAllLines(Folder + "/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.FlashlightBackground", false);
            EditorApplication.isPlaying = false;
        }
        static void Require(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }
        static void Palm(HandGrabPolicy hand, Vector3 point)
        {
            hand.transform.parent.position += point - hand.palm.position; Physics.SyncTransforms();
        }
        static void Place(HandheldFlashlight torch, Vector3 position, Quaternion rotation)
        {
            torch.body.useGravity = false; // Stable setup pose; production release restores gravity.
            torch.body.position = position; torch.body.rotation = rotation;
            torch.transform.SetPositionAndRotation(position, rotation);
            if (!torch.body.isKinematic) { torch.body.linearVelocity = Vector3.zero; torch.body.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();
        }
        static IEnumerator Checks(List<string> rows)
        {
            int firstFrame = Time.frameCount; yield return new WaitForSeconds(.6f);
            Require(Time.frameCount > firstFrame + 5, "Play frames are frozen");
            rows.Add("PASS: live Play frames " + firstFrame + " -> " + Time.frameCount);
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>();
            var sequence = UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>();
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var hands = UnityEngine.Object.FindObjectsByType<HandGrabPolicy>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderByDescending(p => p.transform.parent.GetComponentInChildren<ControllerHandAlignment>().leftHand).ToArray();
            origin.Camera.GetComponent<TrackedPoseDriver>().enabled = false;
            foreach (var b in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if (b.GetType().Name == "XRInputModalityManager" || b.GetType().Name == "ControllerInputActionManager") b.enabled = false;
            foreach (var hand in hands)
            {
                var controller = hand.transform.parent; controller.gameObject.SetActive(true); controller.GetComponent<TrackedPoseDriver>().enabled = false;
                foreach (var poke in controller.GetComponentsInChildren<XRPokeInteractor>(true)) poke.gameObject.SetActive(false);
                hand.teleportInteractor.gameObject.SetActive(false); hand.interactor.gameObject.SetActive(true);
                hand.interactor.activateInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                hand.interactor.selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
                controller.SetPositionAndRotation(new Vector3(1.5f, 1.5f, -3), Quaternion.identity);
            }
            origin.Camera.transform.SetPositionAndRotation(new Vector3(0, 1.65f, -1), Quaternion.identity);
            yield return null;
            Require(!sequence.Powered && sequence.repair.intensity == sequence.repairEmergency && sequence.upper.intensity == sequence.upperEmergency, "Initial dark state overridden");
            Require(torch.beam.shadows == LightShadows.None && torch.grab.colliders.Count == 2, "Unexpected flashlight shadow/collider budget");
            Require(!torch.Process(sound.socket, torch.grab), "Flashlight may enter power socket");
            rows.Add("PASS: initial real emergency lights, one unshadowed moving spot, two item colliders; power socket rejects torch");
            Require(RenderSettings.ambientLight == sequence.ambientEmergency && RenderSettings.reflectionIntensity == 0, "Emergency ambient/reflection differs from configured state");
            Require(UnityEngine.Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(t=>
            {
                var transmitter = t.GetComponentInParent<TransmitterPuzzle>();
                var antenna = t.GetComponentInParent<AntennaPuzzle>();
                var signal = t.GetComponentInParent<SignalTransmission>();
                return transmitter != null && (t == transmitter.screen || t == transmitter.communicationScreen)
                    || antenna != null && (t == antenna.status || t == antenna.readings)
                    || signal != null && (t == signal.status || t == signal.detail || t == signal.message)
                    || UnityEngine.Object.FindObjectsByType<PowerEquipmentState>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(state => state.screen == t || state.detail == t)
                    || t.fontSharedMaterial.shader.name == "LastSignal/Lit SDF Lettering";
            }), "Unlit world lettering remains");
            Require(torch.switchOn != null && torch.switchOff != null && torch.switchVoice != null, "Switch audio missing");
            Require(torch.onLens.GetColor("_EmissionColor").maxColorComponent >= 4 && torch.offLens.GetColor("_EmissionColor").maxColorComponent == 0, "Lens emission states incorrect");
            Require(torch.onLens.IsKeywordEnabled("_EMISSION") && !torch.offLens.IsKeywordEnabled("_EMISSION"), "URP disabled lens emission variant");
            rows.Add("PASS: dark actual ambient, zero pre-power reflections, lit TMP lettering, emissive on lens/nonemissive off lens and two switch clips");
            CaptureReview("Emergency");
            var initialPosition = torch.transform.position;
            Require(Vector3.Distance(initialPosition, torch.home.position) < .09f, "Flashlight fell through start stand");
            foreach (var hand in hands)
            {
                foreach (var other in hands) if (other != hand) Palm(other, new Vector3(1.4f, 1.4f, -2));
                var glovePose = hand.transform.parent.GetComponentInChildren<EngineerGlovePose>();
                var palmRest = glovePose.middle[0].localRotation;
                if (hand != hands[0]) Place(torch, new Vector3(0, 1.35f, -.9f), Quaternion.identity);
                Palm(hand, torch.grab.attachTransform.position - Vector3.forward * .04f);
                yield return new WaitForSeconds(.12f);
                var targets = new List<IXRInteractable>(); hand.interactor.GetValidTargets(targets);
                rows.Add("Pickup diagnostic " + hand.transform.parent.name + ": torch=" + torch.transform.position + " palm=" + hand.palm.position + " distance=" + hand.SurfaceDistance(torch.grab) + " allowed=" + hand.Allows(torch.grab) + " nativeTarget=" + targets.Contains(torch.grab));
                hand.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.35f);
                Require(hand.interactor.IsSelecting(torch.grab), "Native flashlight pickup failed: " + hand.transform.parent.name);
                if (hand == hands[0])
                {
                    rows.Add("PASS: native pickup from the actual physical start stand");
                    Palm(hand,new Vector3(0,1.35f,-.968f)); yield return new WaitForSeconds(.35f);
                }
                Require(Vector3.Distance(torch.grab.attachTransform.position, hand.palm.position) < .08f, "Grip is not at glove palm");
                Require(Quaternion.Angle(torch.grab.attachTransform.rotation, hand.interactor.GetAttachTransform(torch.grab).rotation) < 4, "Authored flashlight grip rotation lost: " + Quaternion.Angle(torch.grab.attachTransform.rotation, hand.interactor.GetAttachTransform(torch.grab).rotation));
                bool before = torch.IsOn;
                hand.interactor.activateInput.QueueManualState(true, 1); yield return new WaitForSeconds(.12f);
                Require(torch.IsOn != before && torch.beam.enabled == torch.IsOn, "Trigger did not switch selected flashlight");
                hand.interactor.activateInput.QueueManualState(false, 0); yield return null;
                hand.interactor.activateInput.QueueManualState(true, 1); yield return new WaitForSeconds(.1f);
                hand.interactor.activateInput.QueueManualState(false, 0); yield return null;
                Require(torch.IsOn == before && !hand.pointer.enabled, "Toggle conflicts with held remote pointer");
                Require(torch.switchVoice.PlayCount >= 2 && torch.switchVoice.LastClip == (torch.IsOn ? torch.switchOn.name : torch.switchOff.name), "Switch clicks not dispatched");
                Require(!torch.TryRecover(), "Held flashlight recovered");
                Capture("Grip" + hand.transform.parent.name.Replace(" ", ""), origin.Camera.transform.position, torch.transform.position);
                sequence.ApplyPreview(true);
                Capture("GripLit" + hand.transform.parent.name.Replace(" ", ""), torch.transform.position + new Vector3(.32f,.18f,-.40f), torch.transform.position);
                Capture("GripInner" + hand.transform.parent.name.Replace(" ", ""), torch.transform.position + new Vector3(-.28f,.10f,-.30f), torch.transform.position);
                var authoredGrip = torch.grab as FlashlightGrabInteractable;
                Require(authoredGrip != null && Mathf.Abs(torch.grab.attachTransform.localPosition.x) > .029f, "Grip remains inside handle mesh");
                Require(Quaternion.Angle(glovePose.middle[0].localRotation, palmRest) < 1f, "Flashlight pose bends metacarpal/palm");
                sequence.ApplyPreview(false);
                rows.Add("Glove renderers " + hand.transform.parent.name + ": " + string.Join(", ", hand.transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.name + " active=" + r.gameObject.activeInHierarchy + " enabled=" + r.enabled)));
                hand.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.16f);
                for (int frame = 0; frame < 4; frame++) yield return null;
                Require(!torch.grab.isSelected && !torch.body.isKinematic && torch.body.useGravity, "Normal release failed: selected=" + torch.grab.isSelected + " kinematic=" + torch.body.isKinematic + " gravity=" + torch.body.useGravity + " pose=" + torch.transform.position + " pending=" + torch.ReleasePending + " timeScale=" + Time.timeScale + " fixed=" + Time.fixedTime + " frame=" + Time.frameCount);
                rows.Add("PASS: " + hand.transform.parent.name + " native near grip, glove attach, trigger on/off, free physical release; held recovery blocked");
            }
            if (SessionState.GetBool("LastSignal.FlashlightGripsOnly", false))
            {
                SessionState.SetBool("LastSignal.FlashlightGripsOnly", false); yield break;
            }
            var left = hands[0]; var right = hands[1];
            Place(torch, new Vector3(0, 1.35f, -.9f), Quaternion.identity); Palm(left, torch.grab.attachTransform.position);
            yield return new WaitForSeconds(.1f); left.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            Palm(right, torch.grab.attachTransform.position + Vector3.right * .035f); yield return new WaitForSeconds(.15f);
            right.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            Require(right.interactor.IsSelecting(torch.grab) && !left.interactor.IsSelecting(torch.grab), "Native hand-to-hand transfer failed");
            left.interactor.selectInput.QueueManualState(false, 0); Palm(left, new Vector3(1.4f, 1.4f, -2));
            rows.Add("PASS: direct hand-to-hand transfer retains a single held flashlight");
            right.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.25f);
            foreach (var hand in hands) Palm(hand, new Vector3(1.4f, 1.4f, -2));
            Require(GameObject.Find("Flashlight belt holster") == null, "Unexpected belt holster");
            Require(torch.TryRecover(), "Start-stand return failed");
            yield return new WaitForSeconds(.15f); Require(Vector3.Distance(torch.transform.position, torch.home.position) < .09f, "Home pose incorrect");
            int recovered = torch.RecoveryCount; Palm(right, torch.recoveryButton.transform.position + Vector3.up * .06f);
            origin.Camera.transform.position = new Vector3(-.5f, 1.65f, -.95f); yield return new WaitForSeconds(.1f);
            right.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.16f);
            Require(torch.RecoveryCount > recovered && Vector3.Distance(torch.transform.position, torch.home.position) < .09f, "Manual recovery button failed");
            right.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.1f); Palm(right, new Vector3(1.4f, 1.4f, -2));
            // Pick up through the actual hand before forcing the unheld body out of bounds.
            Palm(right, torch.grab.attachTransform.position); yield return new WaitForSeconds(.1f);
            right.interactor.selectInput.QueueManualState(true, 1); yield return new WaitForSeconds(.3f);
            Require(right.interactor.IsSelecting(torch.grab), "Pickup before bounds probe failed");
            Palm(right, new Vector3(0, 1.4f, -1)); yield return new WaitForSeconds(.3f);
            right.interactor.selectInput.QueueManualState(false, 0); yield return new WaitForSeconds(.15f);
            recovered = torch.RecoveryCount; Place(torch, new Vector3(0, -4, -1), Quaternion.identity); yield return new WaitForSeconds(.65f);
            Require(torch.RecoveryCount > recovered && Vector3.Distance(torch.transform.position, torch.home.position) < .09f && UnityEngine.Object.FindObjectsByType<HandheldFlashlight>(FindObjectsSortMode.None).Length == 1, "Bounds recovery duplicates or loses flashlight");
            rows.Add("PASS: interactable manual return to stand, automatic out-of-bounds recovery of the same single instance");
            Require(torch.TryRecover(), "Free-body setup before floor recovery failed");
            recovered = torch.RecoveryCount;
            float oldTimeout = torch.unattendedGroundSeconds; torch.unattendedGroundSeconds = 1;
            Place(torch, new Vector3(1.7f,.11f,-5.5f), Quaternion.identity); torch.body.useGravity = true;
            yield return new WaitForSeconds(5f);
            Require(torch.RecoveryCount > recovered && Vector3.Distance(torch.transform.position, torch.home.position) < .09f, "Abandoned floor flashlight not recovered: pos=" + torch.transform.position + " velocity=" + torch.body.linearVelocity + " head=" + torch.playerHead.position);
            torch.unattendedGroundSeconds = oldTimeout;
            rows.Add("PASS: stationary abandoned floor item auto-recovers (timer shortened to 1 s for test, production 25 s)");
            // Aim the flashlight outside the cabinet extraction path and exercise only the affected cabinet and power socket route.
            torch.SetOn(true); foreach (var hand in hands) { hand.interactor.gameObject.SetActive(false); }
            var cabinet = UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            // Stand outside the extraction path; the player's capsule must not be used as a blocker.
            origin.transform.rotation = Quaternion.Euler(0,-45,0);
            origin.Camera.transform.SetPositionAndRotation(new Vector3(-1.45f, 1.65f, -3.5f), Quaternion.Euler(0,-45,0));
            Place(torch, new Vector3(-1.45f, 1.3f, -3.5f), Quaternion.LookRotation(correct.transform.position-new Vector3(-1.45f,1.3f,-3.5f)));
            var handGo = new GameObject("__Flashlight cabinet probe"); var trigger = handGo.AddComponent<SphereCollider>(); trigger.radius = .04f; trigger.isTrigger = true;
            handGo.AddComponent<Rigidbody>().isKinematic = true; handGo.transform.position = cabinet.handle.transform.position;
            var direct = handGo.AddComponent<XRDirectInteractor>(); direct.interactionManager = sound.socket.interactionManager; yield return null;
            direct.StartManualInteraction((IXRSelectInteractable)cabinet.handle); yield return new WaitForSeconds(.2f);
            Require(cabinet.CurrentAngle < 2, "Door opens without hand motion");
            var pivot = cabinet.hinge.parent; var radius = pivot.InverseTransformPoint(handGo.transform.position) - cabinet.hinge.localPosition;
            for (int i = 0; i < 65; i++) { handGo.transform.position = pivot.TransformPoint(cabinet.hinge.localPosition + Quaternion.Euler(0, 102f * i / 64, 0) * radius); yield return new WaitForFixedUpdate(); }
            direct.EndManualInteraction(); yield return new WaitForSeconds(.15f);
            Require(cabinet.CurrentAngle > 85 && !sequence.Powered, "Cabinet blocked in dark state");
            CaptureReview("OpenCabinet");
            handGo.transform.position = correct.transform.position; yield return null; direct.StartManualInteraction((IXRSelectInteractable)correct);
            var from = handGo.transform.position;
            for (int i = 0; i < 90; i++) { handGo.transform.position = Vector3.Lerp(from, new Vector3(-1.45f, 1.1f, -2.65f), i / 89f); yield return new WaitForFixedUpdate(); }
            Require(Vector3.Distance(correct.transform.position, handGo.transform.position) < .4f, "Module extraction blocked: module=" + correct.transform.position + " hand=" + handGo.transform.position + " selected=" + direct.IsSelecting(correct));
            rows.Add("PASS: cabinet requires handle drag, opens and releases correct module in emergency state with a positioned flashlight (synthetic pose)");
            direct.EndManualInteraction(); yield return null;
            int audioBefore = sound.stationEffects.PlayCount;
            var body = correct.GetComponent<Rigidbody>(); var attach = sound.socket.attachTransform;
            correct.transform.SetPositionAndRotation(attach.position, attach.rotation); body.position = attach.position; body.rotation = attach.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms();
            yield return new WaitForSeconds(.35f);
            Require(sound.puzzle.IsSolved && sequence.Starting && !sequence.Powered, "Startup sequence missing after normal socket selection");
            Require(sequence.repair.intensity < sequence.repairPowered && sequence.upper.intensity == sequence.upperEmergency, "Main lights switched instantly");
            yield return new WaitForSeconds(2.1f);
            Require(sequence.Powered && !sequence.Starting && Mathf.Abs(sequence.repair.intensity - sequence.repairPowered) < .01f && Mathf.Abs(sequence.upper.intensity - sequence.upperPowered) < .01f && !sequence.emergency.enabled && sequence.taskLights.All(light => light.enabled && Mathf.Abs(light.intensity - sequence.taskIntensity) < .01f), "Startup final light state incorrect");
            Require(sound.stationEffects.PlayCount >= audioBefore + 2 && sound.stationEffects.LastClip == sound.startup.name && !correct.enabled && correct.transform.parent == attach, "Power audio/locked module lost");
            rows.Add("PASS: socket overlap locks module and solves existing puzzle; staged 1.9 s real-light ramp and original latch/startup sounds");
            CaptureReview("Powered");
            handGo.transform.position = cabinet.handle.transform.position; yield return null; direct.StartManualInteraction((IXRSelectInteractable)cabinet.handle);
            for (int i = 0; i < 65; i++) { handGo.transform.position = pivot.TransformPoint(cabinet.hinge.localPosition + Quaternion.Euler(0, 102f * (1 - i / 64f), 0) * radius); yield return new WaitForFixedUpdate(); }
            direct.EndManualInteraction(); yield return new WaitForSeconds(.15f); Require(cabinet.CurrentAngle < 3, "Cabinet no longer closes");
            rows.Add("PASS: cabinet closes after extraction; rendered player-eye emergency/beam/powered comparison captures saved");
            UnityEngine.Object.Destroy(handGo);
            CaptureLens();
        }
        public static void CaptureLens()
        {
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>();
            bool wasOn = torch.IsOn; var center = torch.beam.transform.position;
            var eye = center + torch.transform.forward * .38f + torch.transform.up * .05f;
            try
            {
                torch.SetOn(false); Capture("LensOff", eye, center);
                torch.SetOn(true); Capture("LensOn", eye, center);
            }
            finally { torch.SetOn(wasOn); }
        }
        public static void CaptureReview(string prefix)
        {
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>();
            var pos = torch.transform.position; var rot = torch.transform.rotation; bool on = torch.IsOn;
            var views = new[] { ("Start", new Vector3(0,1.65f,0), UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>().home.position), ("Passage", new Vector3(.8f,1.65f,-.5f), new Vector3(.6f,1.35f,-4.8f)), ("Stairs", new Vector3(4.18f,1.65f,.30f), new Vector3(4.18f,1.4f,-2.4f)), ("Cabinet", new Vector3(-1.65f,1.65f,-2.5f), new Vector3(-2.75f,1.05f,-2.65f)), ("PowerPanel", new Vector3(.25f,1.55f,.1f), new Vector3(0,1.08f,1.34f)) };
            try
            {
                foreach (var view in views)
                {
                    torch.SetOn(false); Capture(prefix + view.Item1 + "Ambient", view.Item2, view.Item3);
                    var lampPos = view.Item2 + Vector3.down * .35f + Vector3.right * .20f;
                    var direction = Quaternion.LookRotation(view.Item3 - lampPos);
                    torch.transform.SetPositionAndRotation(lampPos, direction); torch.SetOn(true);
                    Capture(prefix + view.Item1 + "Beam", view.Item2, view.Item3);
                }
            }
            finally { torch.transform.SetPositionAndRotation(pos, rot); torch.SetOn(on); }
        }
        public static void Capture(string name, Vector3 position, Vector3 target)
        {
            Directory.CreateDirectory(Folder);
            var go = new GameObject("Flashlight review camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().allowXRRendering = false;
            cam.fieldOfView = 65; go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            var rt = new RenderTexture(1280, 960, 24); var frame = new Texture2D(1280, 960, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            try { cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0); frame.Apply(); File.WriteAllBytes(Folder + "/" + name + ".png", frame.EncodeToPNG()); }
            finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(frame); UnityEngine.Object.DestroyImmediate(rt); }
        }
        public static void CompareShadows()
        {
            var torch = UnityEngine.Object.FindFirstObjectByType<HandheldFlashlight>(); var beam = torch.beam;
            var pos = torch.transform.position; var rotation = torch.transform.rotation; bool on = torch.IsOn;
            var originalShadows = beam.shadows; int originalResolution = beam.shadowCustomResolution;
            try
            {
                var eye = new Vector3(.5f,1.55f,.10f); var target = new Vector3(0,1.07f,1.32f);
                var lamp = eye + new Vector3(.18f,-.35f,0); torch.transform.SetPositionAndRotation(lamp,Quaternion.LookRotation(target-lamp)); torch.SetOn(true);
                beam.shadows = LightShadows.None; Capture("ShadowsOff",eye,target);
                beam.shadows = LightShadows.Hard; beam.shadowCustomResolution = 256; Capture("ShadowsHard256",eye,target);
                var profiles = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Select(id => AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
                File.WriteAllLines(Folder + "/shadow-review.txt", profiles.Select(a => a.name + ": additional shadows=" + a.supportsAdditionalLightShadows + ", atlas=" + a.additionalLightsShadowmapResolution + ", per-object additional lights=" + a.maxAdditionalLightsCount).Concat(new[] {
                    "Comparison uses real player-eye Camera.Render in Editor, one spot; no camera darkening.",
                    "Hard 256 shadows visibly add socket/trim contact occlusion in Editor, with coarse edges. Expected cost: one moving shadow-map render pass for cone casters every frame, plus sampling. No soft filtering.",
                    "Default remains None: navigation and inspection already readable. Quest GPU/frame cost has NOT been measured; 256 hard shadows are only an optional device-profile experiment.",
                    "No additional moving light or beam transparency/volumetric shader introduced."
                }));
            }
            finally { torch.transform.SetPositionAndRotation(pos,rotation); torch.SetOn(on); beam.shadows = originalShadows; beam.shadowCustomResolution = originalResolution; }
        }
        public static void CaptureMobileReview()
        {
            int quality = QualitySettings.GetQualityLevel(); var sequence = UnityEngine.Object.FindFirstObjectByType<StationPowerSequence>();
            // Switching URP quality can serialize MSAA and migrate QualitySettings. Restore exact pre-review bytes.
            const string settingsPath = "ProjectSettings/QualitySettings.asset"; var settingsBackup = File.ReadAllBytes(settingsPath);
            bool powered = sequence.Powered;
            try
            {
                int mobile = Array.IndexOf(QualitySettings.names,"Mobile"); Require(mobile >= 0,"Missing Mobile quality profile");
                QualitySettings.SetQualityLevel(mobile,true);
                sequence.ApplyPreview(false); CaptureReview("MobileEmergency");
                sequence.ApplyPreview(true); CaptureReview("MobilePowered");
            }
            finally { sequence.ApplyPreview(powered); QualitySettings.SetQualityLevel(quality,true); File.WriteAllBytes(settingsPath,settingsBackup); }
        }
    }
}
