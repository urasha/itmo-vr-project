if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Stop Play Mode before cleanup.");
UnityEditor.SessionState.SetBool("LastSignal.KeepTutorialFailure", false);
UnityEditor.SessionState.SetBool("LastSignal.TutorialReview", false);
UnityEngine.Application.runInBackground = false;
UnityEditor.PlayerSettings.runInBackground = false;
UnityEditor.AssetDatabase.SaveAssets();
return new { dirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, playing = UnityEditor.EditorApplication.isPlaying,
    captureRate = UnityEngine.Time.captureFramerate, background = UnityEditor.PlayerSettings.runInBackground };
