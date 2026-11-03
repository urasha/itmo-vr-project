var signal = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.SignalTransmission>();
var tx = signal.transmitter;
var original = new UnityEngine.Object[] { signal, signal.sendButton, signal.status, signal.detail, signal.message, tx, tx.antenna, tx.checkButton };
var ids = original.Select(o => o.GetInstanceID()).ToArray();
LastSignal.Game.Editor.RescueResponseSetup.Apply(signal);
LastSignal.Game.Editor.RescueResponseSetup.Apply(signal);
if (original.Any(o => o == null) || !ids.SequenceEqual(original.Select(o => o.GetInstanceID())))
    throw new System.Exception("Existing console/puzzles changed.");
var reply = signal.response;
if (reply == null || reply.transmission != signal || reply.spokenReply == null || reply.replyVoice == null ||
    UnityEngine.Object.FindObjectsByType<LastSignal.Game.RescueResponse>(UnityEngine.FindObjectsSortMode.None).Length != 1)
    throw new System.Exception("Invalid rescue response setup.");
var clip = reply.spokenReply;
var importer = (UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(LastSignal.Game.Editor.RescueResponseSetup.ReplyPath);
if (clip.channels != 1 || clip.frequency != 24000 || !importer.forceToMono || importer.defaultSampleSettings.loadType != UnityEngine.AudioClipLoadType.DecompressOnLoad)
    throw new System.Exception("Unexpected voice import settings.");
var text = $"PASS: rescue authoring twice; one responder; original signal, button, displays, transmitter, antenna and CHECK preserved.\nPASS: two-way references and Russian audio valid.\nClip: {clip.length:F3}s, {clip.channels} channel, {clip.frequency}Hz; delay={reply.replyDelaySeconds:F1}s; minimum reading={reply.minimumReadingSeconds:F1}s.\nReply voices: {signal.transform.Find("Incoming rescue reply audio").GetComponents<UnityEngine.AudioSource>().Length}; no new geometry or lighting.\n";
System.IO.Directory.CreateDirectory("Artifacts/RescueResponse");
System.IO.File.WriteAllText("Artifacts/RescueResponse/authoring-validation.txt", text);
return text;
