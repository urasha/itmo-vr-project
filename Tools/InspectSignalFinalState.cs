var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var signal = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.SignalTransmission>();
var tx = signal.transmitter;
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty)
    throw new System.Exception("Expected saved scene in Edit Mode.");
if (signal.CompletionCount != 0 || signal.IsSent || signal.Progress != 0 || tx.IsSolved || tx.antenna.IsSolved)
    throw new System.Exception("Scene contains transient completion state.");
if (tx.signal != signal || tx.communicationScreen != signal.status || tx.antenna.transmitter != tx)
    throw new System.Exception("Invalid progress/display links.");
var refs = new UnityEngine.Object[] { signal.sendButton, signal.buttonCap, signal.progressFill, signal.status, signal.detail, signal.message,
    signal.indicator, signal.readyMaterial, signal.unavailableMaterial, signal.effectsVoice, signal.transmissionVoice,
    signal.startClick, signal.sentClick, signal.unavailableClick, signal.transmissionVoice.GetComponent<UnityEngine.AudioSource>().clip };
if (refs.Any(o => o == null)) throw new System.Exception("Console has a missing reference.");
var result = $"PASS: scene={scene.path}, playing=false, dirty=false; new/past stages unsolved in saved scene.\nPASS: new console references and existing antenna/transmitter links valid.\nSignal consoles={UnityEngine.Object.FindObjectsByType<LastSignal.Game.SignalTransmission>(UnityEngine.FindObjectsSortMode.None).Length}; XR hands={UnityEngine.Object.FindObjectsByType<LastSignal.Game.ControllerHandAlignment>(UnityEngine.FindObjectsSortMode.None).Length}.\n";
System.IO.File.WriteAllText("Artifacts/SignalTransmission/final-state.txt", result);
return result;
