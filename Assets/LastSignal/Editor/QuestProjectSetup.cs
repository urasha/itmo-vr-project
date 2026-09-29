using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace LastSignal.Editor
{
    public static class QuestProjectSetup
    {
        private const string SettingsPath = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";

        [MenuItem("Last Signal/Configure Quest 3S XR")]
        public static void Configure()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                    out XRGeneralSettingsPerBuildTarget settings) || settings == null)
            {
                settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(SettingsPath);
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(settings, SettingsPath);
                }

                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, settings, true);
            }

            if (!settings.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                settings.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

            var manager = settings.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName,
                    BuildTargetGroup.Android))
                throw new InvalidOperationException("Could not assign the OpenXR loader to Android.");
            manager.automaticLoading = true;
            manager.automaticRunning = true;

            var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (openXR == null)
                throw new InvalidOperationException("Android OpenXR settings are missing.");

            EnableFeature<MetaQuestFeature>(openXR);
            EnableFeature<MetaQuestTouchPlusControllerProfile>(openXR);
            EnableFeature<OculusTouchControllerProfile>(openXR);

            settings.SettingsForBuildTarget(BuildTargetGroup.Android).InitManagerOnStart = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            EditorUtility.SetDirty(settings.SettingsForBuildTarget(BuildTargetGroup.Android));
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(openXR);
            AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Android OpenXR, Meta Quest and Touch Plus controllers configured.");
        }

        private static void EnableFeature<T>(OpenXRSettings settings) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (feature == null)
                throw new InvalidOperationException($"OpenXR feature is missing: {typeof(T).Name}");

            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }
    }
}
