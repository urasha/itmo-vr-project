var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var transmitter = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.TransmitterPuzzle>();
var power = UnityEngine.Object.FindFirstObjectByType<LastSignal.PowerStationPuzzle>();
var torch = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.HandheldFlashlight>();
var ids = new[] { transmitter.GetInstanceID(), power.GetInstanceID(), torch.GetInstanceID() };
var unaffected = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<UnityEngine.Transform>(true))
    .Where(t => t.GetComponentInParent<LastSignal.Game.AntennaPuzzle>() == null).ToDictionary(t => t.GetInstanceID(), t => new UnityEngine.Pose(t.position, t.rotation));
LastSignal.Game.Editor.AntennaSetup.Apply();
var antenna = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.AntennaPuzzle>();
if (UnityEngine.Object.FindObjectsByType<LastSignal.Game.AntennaPuzzle>(UnityEngine.FindObjectsSortMode.None).Length != 1) throw new System.Exception("Duplicate antenna");
if (antenna.transmitter != transmitter || transmitter.antenna != antenna) throw new System.Exception("Broken event wiring");
if (ids[0] != transmitter.GetInstanceID() || ids[1] != power.GetInstanceID() || ids[2] != torch.GetInstanceID()) throw new System.Exception("Other puzzle/torch replaced");
foreach (var pair in unaffected)
{
    var t = UnityEditor.EditorUtility.InstanceIDToObject(pair.Key) as UnityEngine.Transform;
    if (t == null || UnityEngine.Vector3.Distance(pair.Value.position, t.position) > .00001f || UnityEngine.Quaternion.Angle(pair.Value.rotation, t.rotation) > .001f)
        throw new System.Exception("Unrelated scene transform changed: " + pair.Key);
}
foreach (var control in new[] { antenna.azimuth, antenna.elevation, antenna.latch })
{
    if (control.minimumAngle > control.initialAngle || control.initialAngle > control.maximumAngle || control.colliders.Count != 1) throw new System.Exception("Invalid mechanism: " + control.name);
}
antenna.serviceNote.ForceMeshUpdate();
antenna.status.text = "НЕТ СИГНАЛА ОТ ПЕРЕДАТЧИКА"; antenna.status.ForceMeshUpdate();
if (antenna.status.isTextOverflowing || antenna.serviceNote.isTextOverflowing) throw new System.Exception("Instrument text overflow");
var body = antenna.GetComponents<UnityEngine.BoxCollider>()[0];
foreach (float detent in new[] { antenna.latch.minimumAngle, antenna.latch.maximumAngle })
{
    var center = antenna.transform.InverseTransformPoint(antenna.latch.transform.position) + UnityEngine.Quaternion.AngleAxis(detent, antenna.latch.localAxis) * antenna.latch.grip.localPosition;
    if (center.z + .03f >= body.center.z - body.size.z * .5f) throw new System.Exception("Lever handgrip penetrates housing");
}
var audio = new[] { antenna.noiseVoice, antenna.toneVoice };
foreach (var voice in audio)
{
    var source = voice.GetComponent<UnityEngine.AudioSource>();
    if (source.clip == null || source.clip.channels != 1 || !source.loop || source.spatialBlend != 1 || source.dopplerLevel != 0) throw new System.Exception("Missing/incorrect radio audio");
}
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
System.IO.Directory.CreateDirectory("Artifacts/Antenna");
var result = "PASS: repeat Apply creates one console, retains " + unaffected.Count + " unrelated transforms, transmitter/power/torch identities and event references; text fits; both lever grips clear housing; mono spatial radio sources present.";
System.IO.File.WriteAllText("Artifacts/Antenna/authoring-validation.txt", result);
return result;
