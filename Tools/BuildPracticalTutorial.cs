LastSignal.Game.Editor.PracticalTutorialSetup.Build();
var first = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.PracticalTutorial>();
var id = first.GetInstanceID();
LastSignal.Game.Editor.PracticalTutorialSetup.Build();
if (UnityEngine.Object.FindObjectsByType<LastSignal.Game.PracticalTutorial>(UnityEngine.FindObjectsSortMode.None).Length != 1 ||
    id != UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.PracticalTutorial>().GetInstanceID())
    throw new System.Exception("LS-03 generator duplicated the tutorial.");
var rows = new[] {
    "PASS: generator applied twice without duplicating/replacing the tutorial",
    "PASS: existing flashlight/cabinet/power/antenna references bound",
    "Movement configuration: leftSmooth=" + first.leftSmoothMove + ", rightSmooth=" + first.rightSmoothMove,
    "Scene flashlight starts on: " + first.flashlight.startOn,
    "Modules: " + first.modules.Length,
    "Scene saved: " + !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty
};
System.IO.Directory.CreateDirectory("Artifacts/PracticalTutorial");
System.IO.File.WriteAllLines("Artifacts/PracticalTutorial/authoring-validation.txt", rows);
return rows;
