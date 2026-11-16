using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastSignal.Game.Editor
{
    public static class FlashlightSetup
    {
        const string RootName = "Flashlight and power startup";
        const string Folder = "Assets/Game/Art/Flashlight";
        const string PrefabPath = "Assets/Game/Prefabs/Industrial flashlight.prefab";
        static Material paint, rubber, steel, lensOn, lensOff;

        [MenuItem("Last Signal/Build Flashlight and Dark Power State")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode first.");
            Directory.CreateDirectory(Folder); Directory.CreateDirectory("Assets/Game/Prefabs"); AssetDatabase.Refresh();
            var old = GameObject.Find(RootName); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            paint = Mat("PBR Blue Painted Metal"); rubber = Mat("Grip Rubber"); steel = Mat("Exposed Brushed Steel");
            lensOn = LensMaterial("Flashlight lens on", true); lensOff = LensMaterial("Flashlight lens off", false);
            CreatePrefab();
            var root = new GameObject(RootName).transform;
            var origin = UnityEngine.Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var stand = new GameObject("Flashlight start stand").transform; stand.SetParent(root); stand.position = new Vector3(-.78f, 0, .12f);
            stand.rotation = Quaternion.Euler(0,-90,0);
            Box(stand, "Stand foot", new Vector3(0, .035f, 0), new Vector3(.32f, .07f, .28f), steel, true);
            Box(stand, "Stand upright", new Vector3(0, .47f, 0), new Vector3(.065f, .88f, .065f), paint, true);
            Box(stand, "Stand top tray", new Vector3(0, .93f, 0), new Vector3(.36f, .035f, .31f), paint, true);
            Box(stand, "Instructions bracket", new Vector3(0, .84f, -.071f), new Vector3(.035f, .035f, .142f), steel, false);
            Box(stand, "Instructions plate", new Vector3(0, .84f, -.136f), new Vector3(.34f, .17f, .012f), paint, false);
            foreach (float x in new[] { -.035f, .035f }) Box(stand, "Flashlight cradle", new Vector3(x, .961f, -.025f), new Vector3(.016f, .032f, .20f), rubber, false);
            var home = new GameObject("Flashlight start pose").transform; home.SetParent(stand, false);
            home.localPosition = new Vector3(0, .990f, -.025f); home.localRotation = Quaternion.identity;
            var returnGo = Box(stand, "Return flashlight button", new Vector3(.115f, .973f, .108f), new Vector3(.10f, .045f, .075f), Mat("Warning Orange"), true);
            var returnButton = returnGo.AddComponent<XRSimpleInteractable>(); returnButton.colliders.Add(returnGo.GetComponent<BoxCollider>());
            var feedback = returnGo.AddComponent<HandHoverFeedback>(); feedback.interactable = returnButton;
            Label(stand, "Flashlight stand instructions", new Vector3(0, .84f, -.143f), "ФОНАРЬ Ф-01\nХВАТ: ВЗЯТЬ\nКУРОК: СВЕТ", new Vector2(.35f, .17f), .032f, Quaternion.identity);
            Label(stand, "Flashlight recovery label", new Vector3(.115f, .998f, .108f), "ВОЗВРАТ", new Vector2(.095f, .06f), .015f, Quaternion.Euler(90, 0, 0));

            var torch = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), root);
            torch.transform.SetPositionAndRotation(home.position, home.rotation);
            var flashlight = torch.GetComponent<HandheldFlashlight>(); flashlight.home = home; flashlight.sceneParent = root;
            flashlight.playerHead = origin.Camera.transform; flashlight.recoveryButton = returnButton;
            flashlight.SetOn(true);
            root.gameObject.AddComponent<StationPowerSequence>(); ApplyLighting();
            var route = new GameObject("Stair emergency guide fixture").transform; route.SetParent(root, false); route.position = new Vector3(5.36f, 2.05f, -1.9f);
            Box(route, "Emergency fixture casing", Vector3.zero, new Vector3(.18f,.12f,.25f), paint, false);
            Box(route, "Emergency guide lens", new Vector3(-.09f,-.055f,0), new Vector3(.012f,.018f,.18f), Mat("Warning Orange"), false);
            var guideGo = new GameObject("Fixed stair emergency guide light"); guideGo.transform.SetParent(route, false); guideGo.transform.localPosition = new Vector3(-.20f,-.06f,0);
            var guide = guideGo.AddComponent<Light>(); guide.type = LightType.Point; guide.range = 1.5f; guide.intensity = .012f; guide.color = new Color(.55f,.72f,.86f); guide.shadows = LightShadows.None;
            PracticalTutorialSetup.RefreshIfPresent();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            Debug.Log("[Last Signal] Surface glove grip, luminous lens, switch clicks, lit lettering and dark power state saved; no holster.");
        }

        public static void ApplyLighting()
        {
            var go = GameObject.Find(RootName); if (go == null) return;
            var sequence = go.GetComponent<StationPowerSequence>(); if (sequence == null) return;
            sequence.puzzle = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>();
            sequence.repair = GameObject.Find("White blue repair lighting").GetComponent<Light>();
            sequence.upper = GameObject.Find("Upper and rear work light").GetComponent<Light>();
            sequence.inspection = GameObject.Find("Spare storage inspection light").GetComponent<Light>();
            sequence.fill = GameObject.Find("Directional Light").GetComponent<Light>();
            sequence.emergency = GameObject.Find("Red emergency pool").GetComponent<Light>();
            var compartment = GameObject.Find("Compartment light")?.GetComponent<Light>();
            if (compartment != null) { compartment.intensity = .015f; EditorUtility.SetDirty(compartment); }
            foreach (var controller in UnityEngine.Object.FindObjectsByType<ServiceBayLighting>(FindObjectsSortMode.None))
            {
                var so = new SerializedObject(controller); so.FindProperty("sequenceControlsLights").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo();
            }
            sequence.ApplyPreview(false); EditorUtility.SetDirty(sequence);
            ApplyLettering();
        }

        static void CreatePrefab()
        {
            var go = new GameObject("Industrial flashlight");
            try
            {
                var paintParts = new List<CombineInstance>(); var rubberParts = new List<CombineInstance>(); var steelParts = new List<CombineInstance>();
                Add(paintParts, Lathe(new[] { new Vector2(-.14f,.020f), new Vector2(-.135f,.024f), new Vector2(.070f,.024f), new Vector2(.086f,.034f), new Vector2(.105f,.043f), new Vector2(.136f,.043f), new Vector2(.140f,.039f) }));
                Add(rubberParts, Lathe(new[] { new Vector2(-.114f,.024f), new Vector2(-.108f,.027f), new Vector2(.045f,.027f), new Vector2(.052f,.024f) }));
                for (int i = 0; i < 8; i++) Add(rubberParts, Lathe(new[] { new Vector2(-.103f+i*.019f,.027f), new Vector2(-.101f+i*.019f,.029f), new Vector2(-.096f+i*.019f,.029f), new Vector2(-.094f+i*.019f,.027f) }));
                Add(steelParts, Lathe(new[] { new Vector2(.134f,.0435f), new Vector2(.140f,.045f), new Vector2(.147f,.041f), new Vector2(.147f,.034f), new Vector2(.134f,.027f), new Vector2(.128f,.005f) }));
                Add(steelParts, Lathe(new[] { new Vector2(-.144f,0), new Vector2(-.144f,.020f), new Vector2(-.141f,.019f) }));
                Add(paintParts, LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.022f,.009f,.031f)), Matrix4x4.Translate(new Vector3(0,.030f,-.005f)));
                Add(steelParts, LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.009f,.008f,.006f)), Matrix4x4.Translate(new Vector3(0,.033f,-.005f)));
                Surface(go.transform, "Flashlight painted housing", paintParts, paint);
                Surface(go.transform, "Flashlight ribbed grip", rubberParts, rubber);
                Surface(go.transform, "Flashlight metal rim and reflector", steelParts, steel);
                var lens = Surface(go.transform, "Flashlight LED lens", new List<CombineInstance> { new CombineInstance { mesh = Lathe(new[] { new Vector2(.147f,.032f), new Vector2(.149f,.031f), new Vector2(.150f,0) }), transform = Matrix4x4.identity } }, lensOn).GetComponent<MeshRenderer>();
                var cap = go.AddComponent<CapsuleCollider>(); cap.direction = 2; cap.height = .27f; cap.radius = .024f;
                var head = go.AddComponent<SphereCollider>(); head.radius = .042f; head.center = new Vector3(0,0,.109f);
                var body = go.AddComponent<Rigidbody>(); body.mass = .35f; body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var grip = new GameObject("Flashlight glove grip").transform; grip.SetParent(go.transform, false); grip.localPosition = new Vector3(.034f,0,-.028f);
                grip.localRotation = Quaternion.Euler(0,0,-90);
                var grab = go.AddComponent<FlashlightGrabInteractable>(); grab.attachTransform = grip; grab.useDynamicAttach = false;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking; grab.attachEaseInTime = .10f; grab.retainTransformParent = false;
                grab.colliders.Add(cap); grab.colliders.Add(head);
                var hover = go.AddComponent<HandHoverFeedback>(); hover.interactable = grab;
                var lamp = new GameObject("Flashlight single movable spot"); lamp.transform.SetParent(go.transform, false); lamp.transform.localPosition = new Vector3(0,0,.156f);
                var beam = lamp.AddComponent<Light>(); beam.type = LightType.Spot; beam.range = 7; beam.spotAngle = 50; beam.innerSpotAngle = 26;
                beam.intensity = 3.2f; beam.color = new Color(1,.94f,.82f); beam.shadows = LightShadows.None; beam.renderMode = LightRenderMode.ForcePixel;
                beam.shadowCustomResolution = 256;
                var data = lamp.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() ?? lamp.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                var lightSettings = new SerializedObject(data); lightSettings.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = -1; lightSettings.ApplyModifiedPropertiesWithoutUndo();
                var torch = go.AddComponent<HandheldFlashlight>(); torch.grab = grab; torch.body = body; torch.beam = beam; torch.lens = lens; torch.onLens = lensOn; torch.offLens = lensOff;
                var audio = go.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 1;
                audio.minDistance = .35f; audio.maxDistance = 3.5f; audio.dopplerLevel = 0; audio.reverbZoneMix = 0;
                var voice = go.AddComponent<Audio.StationAudioVoice>(); voice.category = Audio.StationAudioVoice.Category.Effects;
                voice.settings = AssetDatabase.LoadAssetAtPath<Audio.StationAudioSettings>("Assets/Game/Audio/Station Audio Settings.asset"); voice.gain = .45f;
                torch.switchVoice = voice; torch.switchOn = SwitchClip(true); torch.switchOff = SwitchClip(false);
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/"+name+".mat") ?? throw new InvalidOperationException("Missing "+name);
        static Material LensMaterial(string name, bool on)
        {
            string path = Folder+"/"+name+".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat,path); }
            mat.SetColor("_BaseColor",on ? new Color(.72f,.76f,.70f) : new Color(.15f,.20f,.22f)); mat.SetFloat("_Smoothness",.45f);
            mat.SetColor("_EmissionColor",on ? new Color(4f,3.65f,2.8f) : Color.black);
            // URP material validation clears _EMISSION when the old EmissiveIsBlack flag remains.
            mat.globalIlluminationFlags = on ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (on) mat.EnableKeyword("_EMISSION"); else mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat); return mat;
        }
        static AudioClip SwitchClip(bool on)
        {
            const int rate = 22050, count = 1984;
            string path = Folder + (on ? "/Flashlight switch on.wav" : "/Flashlight switch off.wav");
            // Original short mechanical contact, deterministic and inexpensive PCM; no external asset.
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + count * 2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(count * 2);
                var random = new System.Random(on ? 71 : 83);
                for (int i = 0; i < count; i++)
                {
                    double t = i / (double)rate, second = t - (on ? .016 : .022);
                    double envelope = Math.Exp(-t * 210) + (second >= 0 ? .65 * Math.Exp(-second * 320) : 0);
                    double sample = envelope * (.55 * (random.NextDouble() * 2 - 1) + .30 * Math.Sin(t * (on ? 2100 : 1500) * Math.PI * 2));
                    w.Write((short)(Math.Max(-1, Math.Min(1, sample)) * 24000));
                }
            }
            AssetDatabase.ImportAsset(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path); importer.forceToMono = true;
            var sampleSettings = importer.defaultSampleSettings; sampleSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            sampleSettings.compressionFormat = AudioCompressionFormat.PCM; importer.defaultSampleSettings = sampleSettings; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        public static Material LetteringMaterial(TMP_FontAsset font)
        {
            string path = "Assets/Game/Art/Fonts/" + font.name + " Lit.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(font.material); AssetDatabase.CreateAsset(mat,path); }
            mat.shader = Shader.Find("LastSignal/Lit SDF Lettering"); mat.mainTexture = font.atlasTexture;
            EditorUtility.SetDirty(mat); return mat;
        }
        public static void ApplyLettering()
        {
            var emergencyDisplays = UnityEngine.Object.FindObjectsByType<PowerEquipmentState>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (text.font == null) continue;
                if (System.Array.Exists(emergencyDisplays, state => state.screen == text || state.detail == text)) continue;
                var antenna = text.GetComponentInParent<AntennaPuzzle>();
                if (antenna != null && (text == antenna.status || text == antenna.readings)) continue;
                var transmitter = text.GetComponentInParent<TransmitterPuzzle>();
                if (transmitter != null && (text == transmitter.screen || text == transmitter.communicationScreen)) continue;
                var signal = text.GetComponentInParent<SignalTransmission>();
                if (signal != null && (text == signal.status || text == signal.detail || text == signal.message)) continue;
                text.fontSharedMaterial = LetteringMaterial(text.font); text.ForceMeshUpdate(); EditorUtility.SetDirty(text);
            }
        }
        static GameObject Box(Transform parent,string name,Vector3 position,Vector3 size,Material mat,bool collision)
        {
            var go = new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size); go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if(collision) go.AddComponent<BoxCollider>().size = size; return go;
        }
        static void Label(Transform parent,string name,Vector3 position,string text,Vector2 size,float fontSize,Quaternion rotation)
        {
            var go = new GameObject(name); go.transform.SetParent(parent,false); go.transform.localPosition = position; go.transform.localRotation = rotation;
            var tmp = go.AddComponent<TextMeshPro>(); tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            tmp.text = text; tmp.fontSize = fontSize * 8; tmp.rectTransform.sizeDelta = size; tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(.72f,.84f,.86f); tmp.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        static void Add(List<CombineInstance> list,Mesh mesh,Matrix4x4? matrix=null) => list.Add(new CombineInstance { mesh=mesh,transform=matrix??Matrix4x4.identity });
        static GameObject Surface(Transform parent,string name,List<CombineInstance> parts,Material material)
        {
            var mesh = new Mesh { name=name,indexFormat=IndexFormat.UInt16 }; mesh.CombineMeshes(parts.ToArray(),true,true);
            string path = Folder+"/"+name+".asset"; var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing == null) AssetDatabase.CreateAsset(mesh,path);
            else { existing.Clear(); EditorUtility.CopySerialized(mesh,existing); existing.UploadMeshData(false); UnityEngine.Object.DestroyImmediate(mesh); mesh=existing; EditorUtility.SetDirty(mesh); }
            foreach(var part in parts) if(!AssetDatabase.Contains(part.mesh)) UnityEngine.Object.DestroyImmediate(part.mesh);
            var go = new GameObject(name); go.transform.SetParent(parent,false); go.AddComponent<MeshFilter>().sharedMesh=mesh; go.AddComponent<MeshRenderer>().sharedMaterial=material; return go;
        }
        static Mesh Lathe(Vector2[] profile)
        {
            const int sides=16; var v=new List<Vector3>(); var uv=new List<Vector2>(); var triangles=new List<int>();
            float distance=0;
            for(int p=0;p<profile.Length;p++)
            {
                if(p>0) distance+=Vector2.Distance(profile[p-1],profile[p]);
                for(int i=0;i<=sides;i++) { float angle=i*Mathf.PI*2/sides; v.Add(new Vector3(Mathf.Cos(angle)*profile[p].y,Mathf.Sin(angle)*profile[p].y,profile[p].x)); uv.Add(new Vector2(i/(float)sides*.25f,distance*2)); }
            }
            for(int p=0;p<profile.Length-1;p++)for(int i=0;i<sides;i++)
            {
                int a=p*(sides+1)+i,b=a+sides+1;
                triangles.AddRange(new[]{a,a+1,b,a+1,b+1,b});
            }
            var mesh=new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
