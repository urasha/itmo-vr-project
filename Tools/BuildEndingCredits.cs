var rescue = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.RescueResponse>();
int id = rescue.GetInstanceID(), signalId = rescue.transmission.GetInstanceID(), buttonId = rescue.transmission.sendButton.GetInstanceID();
LastSignal.Game.Editor.EndingCreditsSetup.Apply(rescue);
LastSignal.Game.Editor.EndingCreditsSetup.Apply(rescue);
var ending = rescue.GetComponent<LastSignal.Game.EndingCredits>();
if (ending == null || ending.rescue != rescue || ending.head == null || ending.canvas.gameObject.activeSelf ||
    rescue.GetInstanceID() != id || rescue.transmission.GetInstanceID() != signalId || rescue.transmission.sendButton.GetInstanceID() != buttonId)
    throw new System.Exception("Invalid end card authoring or changed prior objects.");
foreach (var text in ending.canvas.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
    text.ForceMeshUpdate(true);
    if (text.isTextOverflowing) throw new System.Exception("Credits overflow: " + text.name);
}
if (!UnityEditor.EditorBuildSettings.scenes.Any(s => s.enabled && s.path == rescue.gameObject.scene.path))
    throw new System.Exception("Current scene unavailable for a new game in Player builds.");
System.IO.Directory.CreateDirectory("Artifacts/EndingCredits");
System.IO.File.WriteAllText("Artifacts/EndingCredits/authoring-validation.txt", "PASS: two authoring calls; one inactive end card; rescue, signal and SEND instances retained; all text fits; current scene is enabled in build settings.\n");
return "Ending authored; prior console preserved; credits fit.";
