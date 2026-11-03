UnityEditor.AssetDatabase.Refresh();
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var signal = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.SignalTransmission>();
var reply = signal.response;
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty)
    throw new System.Exception("Expected saved scene in Edit Mode.");
if (reply == null || reply.transmission != signal || reply.HasStarted || reply.IsComplete || reply.CompletionCount != 0 || signal.IsSent)
    throw new System.Exception("Invalid ending links or saved transient state.");
if (reply.spokenReply == null || reply.replyVoice == null || reply.replyVoice.settings != signal.effectsVoice.settings)
    throw new System.Exception("Invalid Russian voice/audio settings.");
var settings = reply.replyVoice.settings;
var serialized = UnityEditor.AssetDatabase.LoadAssetAtPath<LastSignal.Game.Audio.StationAudioSettings>(UnityEditor.AssetDatabase.GetAssetPath(settings));
var text = $"PASS: scene={scene.path}; playing=false; dirty=false; ending inactive, transmission not sent.\nPASS: original console retained; responder links and Russian clip valid; effects={serialized.effects}.\nResponders={UnityEngine.Object.FindObjectsByType<LastSignal.Game.RescueResponse>(UnityEngine.FindObjectsSortMode.None).Length}; consoles={UnityEngine.Object.FindObjectsByType<LastSignal.Game.SignalTransmission>(UnityEngine.FindObjectsSortMode.None).Length}; XR hands={UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsSortMode.None).Length}.\n";
System.IO.File.WriteAllText("Artifacts/RescueResponse/final-state.txt", text);
return text;
