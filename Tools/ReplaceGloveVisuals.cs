var hands = UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
var anchors = hands.Select(h => h.palmAnchor.GetInstanceID()).ToArray();
var policies = hands.Select(h => h.GetComponent<LastSignal.Game.EngineerGlovePose>().grabInteractor.GetInstanceID()).ToArray();
var states = hands.Select(h => UnityEditor.EditorJsonUtility.ToJson(h.GetComponent<LastSignal.Game.EngineerGlovePose>().grabInteractor)).ToArray();
var poses = hands.Select(h => new UnityEngine.Pose(h.palmAnchor.position, h.palmAnchor.rotation)).ToArray();
LastSignal.Editor.EngineerGloveBuilder.Build();
for (int i = 0; i < hands.Length; i++)
{
    if (anchors[i] != hands[i].palmAnchor.GetInstanceID()) throw new System.Exception("Palm anchor replaced");
    var interactor = hands[i].GetComponent<LastSignal.Game.EngineerGlovePose>().grabInteractor;
    if (interactor.GetInstanceID() != policies[i] || UnityEditor.EditorJsonUtility.ToJson(interactor) != states[i]) throw new System.Exception("Interactor settings changed");
    if (UnityEngine.Vector3.Distance(poses[i].position, hands[i].palmAnchor.position) > .00001f || UnityEngine.Quaternion.Angle(poses[i].rotation, hands[i].palmAnchor.rotation) > .001f) throw new System.Exception("Hand contact changed");
}
System.IO.Directory.CreateDirectory("Artifacts/HandsReplacement");
System.IO.File.WriteAllText("Artifacts/HandsReplacement/replacement-validation.txt", "PASS: both original palm anchors, their world poses, NearFarInteractor identities and serialized settings preserved; visuals replaced only.");
return "Textured left/right glove visuals built; original interaction settings preserved";
