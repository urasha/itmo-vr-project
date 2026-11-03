using System;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace LastSignal.Game.Editor
{
    /// <summary>Replaces only the existing communications assembly; all repair controls survive.</summary>
    public static class SignalTransmissionSetup
    {
        const string Folder = "Assets/Game/Art/SignalTransmission";
        static Transform root, fittings;
        static Material paint, steel, rubber, paper, glass, amber, green;
        static TMP_FontAsset font;

        [MenuItem("Last Signal/Build Distress Signal Console")]
        public static void Build() => Apply();

        public static void Apply(bool saveScene = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            var tx = UnityEngine.Object.FindFirstObjectByType<TransmitterPuzzle>();
            if (tx == null) throw new InvalidOperationException("Transmitter repair puzzle missing.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            paint = PowerMaterial("Power blue enamel"); steel = PowerMaterial("Power worn edge metal");
            rubber = PowerMaterial("Power black seals"); paper = PowerMaterial("Power ivory identification plates");
            glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/PowerAssembly/Diagnostic smoked glass.mat");
            amber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Transmitter warning indicator.mat");
            green = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Transmitter ready indicator.mat");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            var old = tx.transform.Find("Communications panel");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            root = Group(tx.transform, "Communications panel");
            // The previous display was 2.32 m above the floor. This sidecar is reachable
            // beside the bench without moving the transmitter, its ports or the cabinet.
            root.localPosition = new Vector3(1.16f, -.10f, .04f);
            fittings = Group(root, "Static console castings");
            var signal = root.gameObject.AddComponent<SignalTransmission>(); signal.transmitter = tx;
            tx.signal = signal;
            Body();
            Screen(signal);
            Button(signal);
            Audio(signal);
            Batch();
            tx.communicationScreen = signal.status;
            RescueResponseSetup.Apply(signal, false);
            signal.RefreshDisplay(); EditorUtility.SetDirty(tx);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (saveScene)
            {
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            }
        }
        static Material PowerMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/PowerAssembly/" + name + ".mat") ?? throw new InvalidOperationException(name);
        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); return t;
        }
        static GameObject MeshObject(Transform parent, string name, Vector3 p, Mesh mesh, Material material)
        {
            var t = Group(parent, name); t.localPosition = p;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; return t.gameObject;
        }
        static GameObject Box(Transform parent, string name, Vector3 p, Vector3 size, Material material) =>
            MeshObject(parent, name, p, LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size), material);
        static GameObject Ring(Transform parent, string name, Vector3 p, float radius, float inside, float depth, Material material) =>
            MeshObject(parent, name, p, TransmitterSetup.RingMesh(radius, inside, depth), material);
        static TMP_Text Label(Transform parent, string name, Vector3 p, string text, Vector2 size, float fontSize, bool display = false)
        {
            var t = Group(parent, name); t.localPosition = p;
            var label = t.gameObject.AddComponent<TextMeshPro>(); label.font = font; label.text = text; label.fontSize = fontSize;
            label.rectTransform.sizeDelta = size; label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.fontSharedMaterial = display ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Powered display lettering.mat") : FlashlightSetup.LetteringMaterial(font);
            label.color = new Color(.80f, .84f, .77f);
            label.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; return label;
        }
        static void Body()
        {
            Box(fittings, "Blue enamel cast housing", Vector3.zero, new Vector3(.74f, .70f, .18f), paint);
            Box(fittings, "Floor pedestal", new Vector3(0, -.86f, .065f), new Vector3(.24f, 1.05f, .22f), paint);
            Box(fittings, "Deck mounting shoe", new Vector3(0, -1.40f, .065f), new Vector3(.60f, .08f, .40f), steel);
            Box(fittings, "Pedestal service hatch", new Vector3(0, -.85f, -.051f), new Vector3(.19f, .35f, .015f), steel);
            Label(root, "Pedestal equipment number", new Vector3(0, -.85f, -.062f), "СВ-04\nАВАРИЙНАЯ СВЯЗЬ", new Vector2(.17f, .14f), .12f);
            foreach (float x in new[] { -.36f, .36f })
            {
                Box(fittings, "Protective flange", new Vector3(x, 0, -.104f), new Vector3(.027f, .69f, .045f), steel);
                foreach (float y in new[] { -.31f, .31f })
                    Ring(fittings, "Panel captive screw", new Vector3(x, y, -.130f), .012f, .003f, .009f, steel);
            }
            foreach (float x in new[] { -.24f, .24f })
                foreach (float z in new[] { -.06f, .19f })
                {
                    var bolt = Ring(fittings, "Deck anchor bolt", new Vector3(x, -1.353f, z), .013f, .004f, .012f, steel);
                    bolt.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
            Box(fittings, "Fixed title plate", new Vector3(0, .395f, 0), new Vector3(.74f, .075f, .024f), paint);
            foreach (float x in new[] { -.27f, .27f }) Box(fittings, "Title plate mounting ear", new Vector3(x, .35f, .01f), new Vector3(.035f, .06f, .02f), steel);
            Label(root, "Communications title", new Vector3(0, .395f, -.015f), "04 / ПУЛЬТ СВЯЗИ", new Vector2(.68f, .065f), .28f);
            var body = root.gameObject.AddComponent<BoxCollider>(); body.size = new Vector3(.74f, .70f, .18f);
            var pedestal = root.gameObject.AddComponent<BoxCollider>(); pedestal.center = new Vector3(0, -.86f, .065f); pedestal.size = new Vector3(.24f, 1.05f, .22f);
            // No collider on trim, screws, lettering or glass.
        }
        static void Screen(SignalTransmission signal)
        {
            Box(fittings, "Recessed smoked instrument glass", new Vector3(0, .10f, -.098f), new Vector3(.65f, .44f, .012f), glass);
            foreach (float x in new[] { -.334f, .334f }) Box(fittings, "Instrument side seal", new Vector3(x, .10f, -.111f), new Vector3(.021f, .46f, .029f), rubber);
            foreach (float y in new[] { -.13f, .33f }) Box(fittings, "Instrument edge seal", new Vector3(0, y, -.111f), new Vector3(.688f, .021f, .029f), rubber);
            signal.status = Label(root, "Signal status display", new Vector3(0, .265f, -.106f), "", new Vector2(.62f, .066f), .24f, true);
            signal.detail = Label(root, "Transmission detail display", new Vector3(0, .185f, -.106f), "", new Vector2(.61f, .075f), .17f, true);
            signal.detail.color = new Color(.65f, .83f, .72f);
            signal.message = Label(root, "Prepared distress packet display", new Vector3(0, .052f, -.106f), "", new Vector2(.60f, .15f), .175f, true);
            signal.message.color = new Color(.65f, .83f, .72f);
            Box(fittings, "Packet progress track", new Vector3(0, -.093f, -.109f), new Vector3(.59f, .016f, .005f), rubber);
            signal.progressFill = Group(root, "Packet progress fill"); signal.progressFill.localPosition = new Vector3(-.29f, -.093f, -.113f);
            Box(signal.progressFill, "Packet phosphor strip", new Vector3(.29f, 0, 0), new Vector3(.58f, .01f, .003f), green);
            signal.unavailableMaterial = amber; signal.readyMaterial = green;
            signal.indicator = Ring(root, "Channel indicator lens", new Vector3(.27f, -.235f, -.105f), .018f, 0, .012f, amber).GetComponent<Renderer>();
            Ring(fittings, "Channel lamp bezel", new Vector3(.27f, -.235f, -.104f), .025f, .018f, .018f, steel);
            Label(root, "Emergency channel legend", new Vector3(-.245f, -.23f, -.098f), "АВАРИЙНЫЙ\nКАНАЛ", new Vector2(.17f, .09f), .15f);
        }
        static void Button(SignalTransmission signal)
        {
            var t = Group(root, "Physical SEND button"); t.localPosition = new Vector3(0, -.23f, -.127f);
            Box(fittings, "Send switch mounting socket", t.localPosition, new Vector3(.25f, .12f, .055f), steel);
            signal.buttonCap = Box(t, "Send switch cap", Vector3.back * .031f, new Vector3(.20f, .082f, .03f), rubber).transform;
            Label(signal.buttonCap, "Send button lettering", Vector3.back * .017f, "ОТПРАВИТЬ", new Vector2(.185f, .066f), .235f);
            var collider = t.gameObject.AddComponent<BoxCollider>(); collider.center = Vector3.back * .034f;
            collider.size = new Vector3(.23f, .105f, .082f); collider.contactOffset = .002f;
            signal.sendButton = t.gameObject.AddComponent<SignalTransmitButton>(); signal.sendButton.colliders.Add(collider);
            signal.sendButton.pressPlane = Group(t, "Poke press plane"); signal.sendButton.pressPlane.localPosition = Vector3.back * .047f;
            var poke = t.gameObject.AddComponent<XRPokeFilter>(); poke.pokeInteractable = signal.sendButton; poke.pokeCollider = collider;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z, interactionDepthOffset = .004f, pokeAngleThreshold = 65 });
            t.gameObject.AddComponent<HandHoverFeedback>().interactable = signal.sendButton;
        }
        static StationAudioVoice Voice(string name, AudioClip loop = null)
        {
            var t = Group(root, name); t.localPosition = new Vector3(0, .10f, -.12f);
            var source = t.gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.loop = loop != null; source.clip = loop;
            source.spatialBlend = 1; source.dopplerLevel = 0; source.minDistance = .45f; source.maxDistance = 5;
            var voice = t.gameObject.AddComponent<StationAudioVoice>(); voice.category = StationAudioVoice.Category.Effects;
            voice.gain = loop == null ? .28f : .055f;
            voice.settings = AssetDatabase.LoadAssetAtPath<StationAudioSettings>("Assets/Game/Audio/Station Audio Settings.asset"); return voice;
        }
        static void Audio(SignalTransmission signal)
        {
            signal.effectsVoice = Voice("Signal switch and confirmation audio");
            signal.startClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/Socket_Lock.wav");
            signal.sentClick = signal.startClick;
            signal.unavailableClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/Socket_Reject.wav");
            signal.transmissionVoice = Voice("Outgoing packet carrier", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Art/Antenna/Service tone.wav"));
        }
        static void Batch()
        {
            var renderers = fittings.GetComponentsInChildren<MeshRenderer>();
            var intermediate = renderers.Select(r => r.GetComponent<MeshFilter>().sharedMesh).Distinct().ToArray();
            foreach (var group in renderers.GroupBy(r => r.sharedMaterial))
            {
                var mesh = new Mesh(); mesh.CombineMeshes(group.Select(r => new CombineInstance
                {
                    mesh = r.GetComponent<MeshFilter>().sharedMesh,
                    transform = fittings.worldToLocalMatrix * r.transform.localToWorldMatrix
                }).ToArray());
                MeshObject(fittings, "Signal console " + group.Key.name, Vector3.zero,
                    TransmitterSetup.SaveMesh("Signal console " + group.Key.name, mesh, Folder), group.Key);
            }
            foreach (var r in renderers) UnityEngine.Object.DestroyImmediate(r.gameObject);
            foreach (var mesh in intermediate) if (!EditorUtility.IsPersistent(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
