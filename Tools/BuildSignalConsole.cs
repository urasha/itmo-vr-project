var tx = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.TransmitterPuzzle>();
var ports = tx.ports.Select(p => p.GetInstanceID()).ToArray();
var plugs = tx.plugs.Select(p => p.GetInstanceID()).ToArray();
var button = tx.checkButton.GetInstanceID();
var antenna = tx.antenna.GetInstanceID();
var handIds = UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsSortMode.None).Select(h => h.GetInstanceID()).OrderBy(i => i).ToArray();
LastSignal.Game.Editor.SignalTransmissionSetup.Apply();
LastSignal.Game.Editor.SignalTransmissionSetup.Apply();
if (!ports.SequenceEqual(tx.ports.Select(p => p.GetInstanceID())) || !plugs.SequenceEqual(tx.plugs.Select(p => p.GetInstanceID())) || button != tx.checkButton.GetInstanceID() || antenna != tx.antenna.GetInstanceID())
    throw new System.Exception("Existing puzzle objects changed.");
if (!handIds.SequenceEqual(UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsSortMode.None).Select(h => h.GetInstanceID()).OrderBy(i => i)))
    throw new System.Exception("XR hand objects changed.");
var signal = tx.signal;
if (UnityEngine.Object.FindObjectsByType<LastSignal.Game.SignalTransmission>(UnityEngine.FindObjectsSortMode.None).Length != 1 || tx.communicationScreen != signal.status)
    throw new System.Exception("Duplicate/missing console or incorrect screen owner.");
var texts = signal.GetComponentsInChildren<TMPro.TMP_Text>();
foreach (var label in texts)
{
    label.ForceMeshUpdate();
    if (label.isTextOverflowing) throw new System.Exception("Text overflow: " + label.name);
}
// Only check clearance introduced by the new assembly, not the cabinet's existing mechanics.
var cabinet = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.PowerSearchCabinet>();
var hinge = cabinet.hinge;
var inverseHinge = UnityEngine.Quaternion.Inverse(hinge.rotation);
foreach (var doorCollider in hinge.GetComponentsInChildren<UnityEngine.Collider>())
    for (float angle = 0; angle <= cabinet.maximumOpenAngle; angle += 5)
    {
        var rotation = hinge.parent.rotation * UnityEngine.Quaternion.Euler(0, angle, 0);
        var point = hinge.position + rotation * (inverseHinge * (doorCollider.transform.position - hinge.position));
        var orientation = rotation * inverseHinge * doorCollider.transform.rotation;
        foreach (var consoleCollider in signal.GetComponents<UnityEngine.BoxCollider>())
            if (UnityEngine.Physics.ComputePenetration(doorCollider, point, orientation, consoleCollider,
                consoleCollider.transform.position, consoleCollider.transform.rotation, out var direction, out var depth) && depth > .001f)
                throw new System.Exception($"New console obstructs cabinet at {angle} degrees, depth={depth}.");
    }
var result = $"PASS: targeted console authoring twice; one console; ports, plugs, CHECK, antenna and both hand instances preserved.\nPASS: communications screen owned by SignalTransmission; initial Cyrillic labels fit.\nButton world position: {signal.sendButton.transform.position}\nRenderers: {signal.GetComponentsInChildren<UnityEngine.MeshRenderer>().Length}; lights: {signal.GetComponentsInChildren<UnityEngine.Light>().Length}.\n";
result += "PASS: no console-body penetration with cabinet door colliders across its existing 0..105 degree sweep (5-degree samples).\n";
System.IO.Directory.CreateDirectory("Artifacts/SignalTransmission");
System.IO.File.WriteAllText("Artifacts/SignalTransmission/authoring-validation.txt", result);
return result;
