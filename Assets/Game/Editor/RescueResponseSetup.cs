using System;
using LastSignal.Game.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastSignal.Game.Editor
{
    public static class RescueResponseSetup
    {
        public const string ReplyPath = "Assets/Game/Audio/Clips/Rescue_Response_RU.wav";
        [MenuItem("Last Signal/Build Rescue Response")]
        public static void Build() => Apply(UnityEngine.Object.FindFirstObjectByType<SignalTransmission>());
        public static void Apply(SignalTransmission signal, bool saveScene = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            if (signal == null) throw new InvalidOperationException("Signal console missing; build LS-01 first.");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ReplyPath);
            if (clip != null)
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(ReplyPath);
                var samples = importer.defaultSampleSettings;
                samples.loadType = AudioClipLoadType.DecompressOnLoad; samples.compressionFormat = AudioCompressionFormat.Vorbis;
                samples.quality = .7f; samples.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate; samples.sampleRateOverride = 24000;
                samples.preloadAudioData = true;
                importer.defaultSampleSettings = samples; importer.forceToMono = true;
                importer.loadInBackground = false;
                if (importer.ContainsSampleSettingsOverride("Android")) importer.ClearSampleSettingOverride("Android");
                importer.SaveAndReimport();
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ReplyPath);
            }
            var reply = signal.GetComponent<RescueResponse>();
            if (reply == null) reply = signal.gameObject.AddComponent<RescueResponse>();
            reply.transmission = signal; signal.response = reply;
            var audio = signal.transform.Find("Incoming rescue reply audio");
            if (audio == null)
            {
                audio = new GameObject("Incoming rescue reply audio").transform; audio.SetParent(signal.transform, false);
                audio.localPosition = new Vector3(0, .10f, -.12f);
            }
            var source = audio.GetComponent<AudioSource>();
            if (source == null) source = audio.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.clip = clip; source.dopplerLevel = 0;
            source.spatialBlend = .65f; source.minDistance = 1; source.maxDistance = 12;
            var voice = audio.GetComponent<StationAudioVoice>();
            if (voice == null) voice = audio.gameObject.AddComponent<StationAudioVoice>();
            voice.settings = signal.effectsVoice.settings; voice.category = StationAudioVoice.Category.Effects; voice.gain = .65f;
            reply.replyVoice = voice; reply.spokenReply = clip; reply.incomingCue = signal.sentClick;
            EndingCreditsSetup.Apply(reply, false);
            EditorUtility.SetDirty(signal); EditorUtility.SetDirty(reply); EditorUtility.SetDirty(source); EditorUtility.SetDirty(voice);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (saveScene) { EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets(); }
        }
    }
}
