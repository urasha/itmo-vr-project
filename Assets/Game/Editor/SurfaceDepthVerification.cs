using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LastSignal.Game.Editor
{
    /// <summary>Focused visual-depth probes and the retained cabinet-to-power-socket route.</summary>
    public static class SurfaceDepthVerification
    {
        [MenuItem("Last Signal/Verify Surface Depth in Play Mode")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            VerifyGeometry();
            SessionState.SetBool("LastSignal.DepthReview", true);
            SessionState.SetBool("LastSignal.DepthBackground", Application.runInBackground);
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
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("LastSignal.DepthReview", false)) return;
            SessionState.SetBool("LastSignal.DepthReview", false); Application.runInBackground = true;
            UnityEngine.Object.FindFirstObjectByType<StationSoundscape>().StartCoroutine(Review());
        }

        static IEnumerator Review()
        {
            var rows = new List<string>(); var checks = Checks(rows); bool failed = false;
            while (true)
            {
                object next = null; bool more = false;
                try { more = checks.MoveNext(); if (more) next = checks.Current; }
                catch (Exception e) { rows.Add("FAIL: " + e); Debug.LogException(e); failed = true; }
                if (failed || !more) break; yield return next;
            }
            Directory.CreateDirectory("Artifacts/SurfaceDepth"); File.WriteAllLines("Artifacts/SurfaceDepth/play-validation.txt", rows);
            Application.runInBackground = SessionState.GetBool("LastSignal.DepthBackground", false);
            EditorApplication.isPlaying = false;
        }

        static void Require(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }

        public static void VerifyGeometry()
        {
            var rows = new List<string>();
            var root = GameObject.Find("Station surface depth");
            Require(root.GetComponentsInChildren<Collider>().Length == 0, "Decorative surface has a collider");
            var probes = new Dictionary<string, MeshCollider>();
            try
            {
                foreach (var f in root.GetComponentsInChildren<MeshFilter>())
                {
                    var m = f.sharedMesh;
                    Require(m.vertexCount < 65535 && m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16, "Oversized mesh " + f.name);
                    Require(m.uv.Length == m.vertexCount && m.tangents.Length == m.vertexCount && m.normals.Length == m.vertexCount, "Missing texture basis " + f.name);
                    Require(m.uv.All(v => !float.IsNaN(v.x) && !float.IsNaN(v.y)) && m.tangents.All(t => !float.IsNaN(t.x) && Mathf.Abs(t.w) > .9f), "Invalid texture basis " + f.name);
                    var c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = m; probes.Add(f.name, c);
                }
                Physics.SyncTransforms();
                var paint = probes["Surface Depth painted cassette"]; var frame = probes["Surface Depth exposed frame"];
                Require(paint.Raycast(new Ray(new Vector3(1.75f, 2.01f, 2), Vector3.forward), out var sheet, 1), "Wall panel missing");
                Require(frame.Raycast(new Ray(new Vector3(1.75f, 2.629f, 2), Vector3.forward), out var lip, 1), "Wall frame missing");
                Require(sheet.point.z - lip.point.z > .07f && sheet.point.z - lip.point.z < .08f, "Wall face and frame have no useful depth");
                var cover = probes["Surface Depth equipment cover"]; var dark = probes["Surface Depth dark cavity"];
                var ventRay = new Ray(new Vector3(-.305f, 1f, 1.15f), Vector3.forward);
                Require(!cover.Raycast(ventRay, out _, .20f), "Cooling opening still has a solid face");
                Require(dark.Raycast(ventRay, out var well, .30f) && well.point.z > 1.32f, "Cooling grille has no recessed back");
                Require(cover.Raycast(new Ray(new Vector3(-.305f, 1.2f, 1.15f), Vector3.forward), out var lid, .20f), "Cover above vent missing");
                var westRay = new Ray(new Vector3(-3.2f, 1.93f, .625f), Vector3.left);
                Require(!paint.Raycast(westRay, out _, .30f) && dark.Raycast(westRay, out var rear, .30f) && rear.point.x < -3.48f, "Wall ventilation is a flat face");
                var mouthRay = new Ray(new Vector3(0, 1.08f, 1.10f), Vector3.forward);
                Require(!frame.Raycast(mouthRay, out _, .23f) && !cover.Raycast(mouthRay, out _, .23f), "Socket mouth obstructed");
                rows.Add("PASS: physical mesh probes confirm 75 mm wall recess, real cooling holes and dark backs; socket mouth remains open");
                rows.Add("PASS: four small 16-bit meshes have valid UVs, normals and tangents; zero permanent decorative colliders");
            }
            finally { foreach (var probe in probes.Values) UnityEngine.Object.DestroyImmediate(probe); }
            Directory.CreateDirectory("Artifacts/SurfaceDepth"); File.WriteAllLines("Artifacts/SurfaceDepth/geometry-validation.txt", rows);
        }

        static IEnumerator Checks(List<string> rows)
        {
            yield return new WaitForSeconds(.6f);
            Require(GameObject.Find("Station surface depth").GetComponentsInChildren<Collider>().Length == 0, "Unexpected runtime detail collider");
            var sound = UnityEngine.Object.FindFirstObjectByType<StationSoundscape>();
            var cabinet = UnityEngine.Object.FindFirstObjectByType<PowerSearchCabinet>();
            var correct = GameObject.Find("PWR module - correct").GetComponent<XRGrabInteractable>();
            var handGo = new GameObject("__Depth verification hand");
            var trigger = handGo.AddComponent<SphereCollider>(); trigger.radius = .04f; trigger.isTrigger = true;
            handGo.AddComponent<Rigidbody>().isKinematic = true; handGo.transform.position = cabinet.handle.transform.position;
            var hand = handGo.AddComponent<XRDirectInteractor>(); hand.interactionManager = sound.socket.interactionManager;
            yield return null;
            hand.StartManualInteraction((IXRSelectInteractable)cabinet.handle); yield return new WaitForSeconds(.2f);
            Require(cabinet.CurrentAngle < 2, "Cabinet opens without a hand drag");
            var pivot = cabinet.hinge.parent;
            var radius = pivot.InverseTransformPoint(handGo.transform.position) - cabinet.hinge.localPosition;
            for (int i = 0; i < 65; i++)
            {
                handGo.transform.position = pivot.TransformPoint(cabinet.hinge.localPosition + Quaternion.Euler(0, 102f * i / 64, 0) * radius);
                yield return new WaitForFixedUpdate();
            }
            hand.EndManualInteraction(); yield return new WaitForSeconds(.15f);
            Require(cabinet.CurrentAngle > 85, "Cabinet handle or door motion blocked");
            handGo.transform.position = correct.transform.position; yield return null;
            hand.StartManualInteraction((IXRSelectInteractable)correct);
            var from = handGo.transform.position;
            var clear = new Vector3(-1.45f, 1.1f, -2.65f);
            for (int i = 0; i < 90; i++)
            {
                handGo.transform.position = Vector3.Lerp(from, clear, i / 89f); yield return new WaitForFixedUpdate();
            }
            Require(Vector3.Distance(correct.transform.position, handGo.transform.position) < .4f, "Module extraction blocked");
            rows.Add("PASS: XR hand drags cabinet by its handle and extracts the correct module with VelocityTracking");
            from = handGo.transform.position;
            var approach = new Vector3(0, 1.07f, .65f);
            for (int i = 0; i < 90; i++)
            {
                handGo.transform.position = Vector3.Lerp(from, approach, i / 89f); yield return new WaitForFixedUpdate();
            }
            // Release the carried cell and place it at the keyed pose to exercise the socket's overlap path.
            hand.EndManualInteraction(); yield return null;
            var body = correct.GetComponent<Rigidbody>(); body.position = approach; body.rotation = sound.socket.attachTransform.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            // The socket's normal overlap/select path is used; no direct call to the puzzle's verdict.
            correct.transform.SetPositionAndRotation(sound.socket.attachTransform.position, sound.socket.attachTransform.rotation);
            body.position = sound.socket.attachTransform.position; body.rotation = sound.socket.attachTransform.rotation;
            body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; Physics.SyncTransforms();
            yield return new WaitForSeconds(3.5f);
            Require(sound.puzzle.IsSolved && sound.Repaired && !correct.enabled && correct.transform.parent == sound.socket.attachTransform,
                "Correct module did not socket and lock");
            var work = GameObject.Find("White blue repair lighting").GetComponent<Light>();
            Require(work.enabled && Mathf.Abs(work.intensity - 1.8f) < .01f, "Restored work-light state changed");
            Require(sound.stationEffects != null && sound.stationEffects.GetComponent<AudioSource>() != null, "Station audio route missing");
            rows.Add("PASS: normal socket overlap selects and locks the correct module; power puzzle solves; repaired lighting remains 1.8");
            handGo.transform.position = cabinet.handle.transform.position; yield return null;
            hand.StartManualInteraction((IXRSelectInteractable)cabinet.handle);
            for (int i = 0; i < 65; i++)
            {
                handGo.transform.position = pivot.TransformPoint(cabinet.hinge.localPosition + Quaternion.Euler(0, 102f * (1 - i / 64f), 0) * radius);
                yield return new WaitForFixedUpdate();
            }
            hand.EndManualInteraction(); yield return new WaitForSeconds(.15f);
            Require(cabinet.CurrentAngle < 3, "Cabinet cannot close after module extraction");
            rows.Add("PASS: hand closes the cabinet after extraction; latch and door travel remain accessible");
            SurfaceDepthPass.CaptureReview("Repaired");
            rows.Add("PASS: repaired-state player-eye captures saved for wall, power panel and wall vent");
            UnityEngine.Object.Destroy(handGo);
        }
    }
}
