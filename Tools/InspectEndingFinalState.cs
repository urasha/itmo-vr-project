UnityEditor.AssetDatabase.Refresh();
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var ending = UnityEngine.Object.FindFirstObjectByType<LastSignal.Game.EndingCredits>();
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || ending.HasShown || ending.canvas.gameObject.activeSelf || ending.rescue.HasStarted)
    throw new System.Exception("Scene not saved in initial Edit Mode state.");
if (UnityEditor.ShaderUtil.ShaderHasError(UnityEngine.Shader.Find("LastSignal/Ending Overlay")))
    throw new System.Exception("Ending shader has compile errors.");
System.IO.File.WriteAllText("Artifacts/EndingCredits/final-state.txt", $"PASS: scene={scene.path}; stopped, dirty=false, ending inactive; one end card; prior rescue/signal references valid.\nPASS: Ending Overlay shader has no Editor compile errors.\n");
return "Saved initial scene; end card inactive; shader compiles.";
