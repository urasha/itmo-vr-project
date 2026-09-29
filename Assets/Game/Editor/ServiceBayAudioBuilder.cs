using System;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace LastSignal.Editor
{
    public static class ServiceBayAudioBuilder
    {
        private const string AudioPath = "Assets/Game/Audio";
        private static StationAudioSettings settings;

        [MenuItem("Last Signal/Build Service Bay Audio")]
        public static void Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype.unity outside Play Mode first.");
            var puzzle = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>();
            var rig = UnityEngine.Object.FindFirstObjectByType<XROrigin>();
            if (puzzle == null || rig == null) throw new InvalidOperationException("Prototype mechanics missing.");
            ImportClips();
            settings = AssetDatabase.LoadAssetAtPath<StationAudioSettings>(AudioPath + "/Station Audio Settings.asset");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<StationAudioSettings>();
                AssetDatabase.CreateAsset(settings, AudioPath + "/Station Audio Settings.asset");
            }
            var old = GameObject.Find("Service Bay Audio");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Service Bay Audio");
            root.SetActive(false);
            var sound = root.AddComponent<StationSoundscape>();
            sound.puzzle = puzzle;
            sound.socket = puzzle.GetComponentInChildren<XRSocketInteractor>();
            sound.incorrectModule = GameObject.Find("AUX module - incorrect").GetComponent<XRGrabInteractable>();
            sound.faultHum = Voice(root.transform, "Faulty generator", new Vector3(-2.25f,.6f,-1.5f), .24f, true, "Hum_Fault", 4);
            sound.stableHum = Voice(root.transform, "Stable generator", new Vector3(-2.25f,.6f,-1.5f), 0, true, "Hum_Stable", 4);
            sound.ventilation = Voice(root.transform, "Ceiling ventilation", new Vector3(1.6f,2.4f,.8f), .12f, true, "Ventilation", 4);
            sound.hull = Voice(root.transform, "Distant hull creaks", new Vector3(-2.3f,1.8f,1.6f), .2f, true);
            sound.duct = Voice(root.transform, "Rear duct knocks", new Vector3(1.6f,1.6f,-2.3f), .16f, true);
            sound.electrical = Voice(root.transform, "Damaged cable crackle", new Vector3(2.2f,1.9f,1.4f), .16f, true);
            sound.stationEffects = Voice(root.transform, "Power cabinet feedback", sound.socket.transform.position, .48f, false);
            sound.creak = Clip("Hull_Creak"); sound.knock = Clip("Hull_Knock"); sound.crackle = Clip("Electrical_Crackle");
            sound.reject = Clip("Socket_Reject"); sound.latch = Clip("Socket_Lock"); sound.startup = Clip("Power_Start");
            ConfigureModule(GameObject.Find("PWR module - correct"));
            ConfigureModule(sound.incorrectModule.gameObject);
            var steps = root.AddComponent<ContinuousMovementAudio>();
            steps.origin = rig.Origin.transform;
            steps.move = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
            steps.teleport = rig.GetComponentInChildren<TeleportationProvider>(true);
            steps.character = rig.GetComponent<CharacterController>();
            steps.voice = Voice(root.transform, "Deck footsteps", rig.transform.position, .25f, false);
            steps.steps = Enumerable.Range(1,3).Select(i => Clip("Deck_Step_"+i)).ToArray();
            var music = Voice(root.transform, "Optional music - no clip", Vector3.zero, .1f, false);
            music.category = StationAudioVoice.Category.Music;
            var musicSource = music.GetComponent<AudioSource>();
            musicSource.spatialBlend = 0;
            musicSource.loop = true;
            musicSource.playOnAwake = true;
            root.SetActive(true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Spatial station audio saved; gameplay references preserved.");
        }

        private static void ConfigureModule(GameObject module)
        {
            var previous = module.transform.Find("Audio - Module");
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            var feedback = module.GetComponent<ModuleInteractionAudio>();
            if (feedback == null) feedback = module.AddComponent<ModuleInteractionAudio>();
            feedback.voice = Voice(module.transform, "Audio - Module", module.transform.position, .4f, false);
            feedback.grab = Clip("Module_Grab"); feedback.release = Clip("Module_Release");
            feedback.impacts = Enumerable.Range(1,3).Select(i => Clip("Module_Impact_"+i)).ToArray();
            EditorUtility.SetDirty(feedback);
        }

        private static StationAudioVoice Voice(Transform parent, string name, Vector3 position, float gain,
            bool ambient, string loopClip = null, float fade = .15f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = loopClip != null;
            source.loop = loopClip != null;
            source.clip = loopClip == null ? null : Clip(loopClip);
            source.volume = 0;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = ambient ? 1.8f : .7f;
            source.maxDistance = 9;
            source.dopplerLevel = 0;
            source.spread = ambient ? 35 : 0;
            source.reverbZoneMix = 0;
            source.priority = ambient ? 180 : 100;
            var voice = go.AddComponent<StationAudioVoice>();
            voice.settings = settings;
            voice.category = ambient ? StationAudioVoice.Category.Atmosphere : StationAudioVoice.Category.Effects;
            voice.gain = gain;
            voice.fadeSeconds = fade;
            return voice;
        }

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath + "/Clips/" + name + ".wav")
            ?? throw new InvalidOperationException("Missing audio clip: " + name);

        private static void ImportClips()
        {
            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(AudioPath + "/Clips", "*.wav"))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
                importer.forceToMono = true;
                importer.loadInBackground = false;
                var sample = importer.defaultSampleSettings;
                bool loop = Path.GetFileName(path).StartsWith("Hum_") || Path.GetFileNameWithoutExtension(path) == "Ventilation";
                sample.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                sample.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                sample.quality = .75f;
                sample.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                sample.sampleRateOverride = 32000;
                sample.preloadAudioData = true;
                importer.defaultSampleSettings = sample;
                importer.SetOverrideSampleSettings("Android", sample);
                importer.SaveAndReimport();
            }
        }
    }
}
