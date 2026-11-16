using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastSignal.Game.Audio;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;


namespace LastSignal.Game.Editor
{
    /// <summary>Authors only the existing upper-deck antenna position; static meshes are batched.</summary>
    public static class AntennaSetup
    {
        const string Folder = "Assets/Game/Art/Antenna";
        const string RootName = "Antenna alignment console";
        static Transform root, fittings;
        static Material paint, metal, rubber, edge, paper, screen, amber, phosphor;
        static TMP_FontAsset font;
        static AntennaPuzzle puzzle;
        [MenuItem("Last Signal/Build Antenna Console")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            RemovePlaceholder();
            var old = GameObject.Find(RootName); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            paint = PowerMaterial("Power blue enamel"); metal = PowerMaterial("Power machined steel");
            rubber = PowerMaterial("Power black seals"); edge = PowerMaterial("Power worn edge metal");
            paper = PowerMaterial("Power ivory identification plates"); amber = PowerMaterial("Power hazard enamel");
            screen = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/PowerAssembly/Diagnostic smoked glass.mat");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            phosphor = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Instrument phosphor.mat");
            if (phosphor == null) { phosphor = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(phosphor, Folder + "/Instrument phosphor.mat"); }
            phosphor.SetColor("_BaseColor", new Color(.15f, .42f, .30f)); phosphor.EnableKeyword("_EMISSION");
            phosphor.SetColor("_EmissionColor", new Color(.15f, .55f, .36f)); EditorUtility.SetDirty(phosphor);
            root = Group(null, RootName); root.position = new Vector3(2, 3.55f, -6.8f); root.rotation = Quaternion.Euler(0, 180, 0);
            puzzle = root.gameObject.AddComponent<AntennaPuzzle>();
            puzzle.transmitter = UnityEngine.Object.FindFirstObjectByType<TransmitterPuzzle>();
            if (puzzle.transmitter == null) throw new InvalidOperationException("Transmitter is missing.");
            puzzle.transmitter.antenna = puzzle; EditorUtility.SetDirty(puzzle.transmitter);
            fittings = Group(root, "Static castings and fittings");
            Frame(); Display();
            puzzle.azimuth = Wheel("Azimuth handwheel", new Vector3(-.48f, -.13f, -.27f), .25f, -120, 120, -75);
            puzzle.elevation = Wheel("Elevation handwheel", new Vector3(.15f, -.13f, -.27f), .215f, -10, 70, -8);
            puzzle.latch = Lever();
            puzzle.azimuth.PreviewInitial(); puzzle.elevation.PreviewInitial(); puzzle.latch.PreviewInitial();
            Label(root, "Azimuth plate lettering", new Vector3(-.48f, -.46f, -.224f), "АЗИМУТ", new Vector2(.49f, .10f), .32f);
            Label(root, "Elevation plate lettering", new Vector3(.15f, -.46f, -.224f), "УГОЛ МЕСТА", new Vector2(.49f, .10f), .27f);
            Box(fittings, "Service plate", new Vector3(.60f, .50f, -.217f), new Vector3(.43f, .54f, .019f), paper);
            puzzle.serviceNote = Label(root, "Antenna service ranges", new Vector3(.60f, .50f, -.230f), "", new Vector2(.395f, .50f), .21f);
            puzzle.serviceNote.color = new Color(.1f, .12f, .11f); puzzle.RefreshServiceNote();
            Audio(); Batch(fittings, "Console castings");
            puzzle.Refresh();
            PracticalTutorialSetup.RefreshIfPresent();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
        }
        static Material PowerMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/PowerAssembly/" + name + ".mat") ?? throw new InvalidOperationException(name);
        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform; if (parent != null) t.SetParent(parent, false); return t;
        }
        static GameObject MeshObject(Transform parent, string name, Vector3 position, Mesh mesh, Material material)
        {
            var t = Group(parent, name); t.localPosition = position;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
            return t.gameObject;
        }
        static GameObject Box(Transform parent, string name, Vector3 p, Vector3 size, Material mat) =>
            MeshObject(parent, name, p, LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size), mat);
        static GameObject Ring(Transform parent, string name, Vector3 p, float outside, float inside, float depth, Material mat) =>
            MeshObject(parent, name, p, TransmitterSetup.RingMesh(outside, inside, depth), mat);
        static TMP_Text Label(Transform parent, string name, Vector3 p, string text, Vector2 size, float fontSize, bool display = false)
        {
            var t = Group(parent, name); t.localPosition = p;
            var label = t.gameObject.AddComponent<TextMeshPro>(); label.font = font; label.fontSize = fontSize; label.text = text;
            label.rectTransform.sizeDelta = size; label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.color = new Color(.75f, .80f, .73f);
            label.fontSharedMaterial = display ? font.material : FlashlightSetup.LetteringMaterial(font);
            label.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; return label;
        }
        static void Frame()
        {
            Box(fittings, "Cast service housing", new Vector3(0, .14f, 0), new Vector3(1.82f, 1.28f, .38f), paint);
            Box(fittings, "Pedestal column", new Vector3(0, -.63f, .035f), new Vector3(1.35f, .90f, .40f), paint);
            Box(fittings, "Deck mounting shoe", new Vector3(0, -1.025f, .01f), new Vector3(1.63f, .08f, .62f), edge);
            // Two structural body colliders; decorative screws and scales never obstruct hands.
            var body = root.gameObject.AddComponent<BoxCollider>(); body.center = new Vector3(0, .14f, 0); body.size = new Vector3(1.82f, 1.28f, .38f);
            var baseCollider = root.gameObject.AddComponent<BoxCollider>(); baseCollider.center = new Vector3(0, -.68f, .035f); baseCollider.size = new Vector3(1.45f, .8f, .5f);
            foreach (float x in new[] { -.87f, .87f })
            {
                Box(fittings, "Steel flange", new Vector3(x, .14f, -.208f), new Vector3(.04f, 1.18f, .05f), edge);
                foreach (float y in new[] { -.37f, .13f, .68f }) Ring(fittings, "Hex panel fastener", new Vector3(x, y, -.243f), .012f, .004f, .009f, metal);
            }
            Box(fittings, "Caution fascia", new Vector3(0, .755f, -.202f), new Vector3(1.65f, .055f, .017f), rubber);
            Label(root, "Console title", new Vector3(-.08f, .68f, -.220f), "03 / АНТЕННА   •   РУЧНОЕ НАВЕДЕНИЕ", new Vector2(1.55f, .09f), .235f);
            for (int i = 0; i < 8; i++) Box(fittings, "Vent louver", new Vector3(-.54f + i * .065f, -.70f, -.179f), new Vector3(.035f, .12f, .014f), rubber);
            Box(fittings, "Pedestal inspection hatch", new Vector3(.42f, -.74f, -.176f), new Vector3(.38f, .35f, .025f), edge);
            Label(root, "Inspection stencil", new Vector3(.42f, -.75f, -.193f), "АНТ-03\nРЕДУКТОР / 2 ОСИ", new Vector2(.33f, .14f), .15f);
            Box(fittings, "Instrument lamp housing", new Vector3(0, .80f, -.25f), new Vector3(.48f, .055f, .14f), metal);
            Box(fittings, "Instrument lamp diffuser", new Vector3(0, .769f, -.25f), new Vector3(.39f, .009f, .09f), paper);
            var lamp = Group(root, "Antenna task lamp"); lamp.localPosition = new Vector3(0, .77f, -.39f);
            puzzle.taskLight = lamp.gameObject.AddComponent<Light>(); puzzle.taskLight.type = LightType.Point;
            puzzle.taskLight.range = 1.6f; puzzle.taskLight.intensity = puzzle.emergencyLightIntensity;
            puzzle.taskLight.color = new Color(.73f, .85f, 1); puzzle.taskLight.shadows = LightShadows.None;
        }
        static void Display()
        {
            var p = new Vector3(-.29f, .425f, -.214f);
            Box(fittings, "Recessed instrument glass", p, new Vector3(.98f, .40f, .019f), screen);
            foreach (float x in new[] { -.80f, .22f }) Box(fittings, "Screen bezel side", new Vector3(x, .425f, -.225f), new Vector3(.035f, .46f, .056f), rubber);
            foreach (float y in new[] { .202f, .648f }) Box(fittings, "Screen bezel edge", new Vector3(-.29f, y, -.225f), new Vector3(1.055f, .035f, .056f), edge);
            puzzle.status = Label(root, "Antenna status display", new Vector3(-.30f, .546f, -.228f), "", new Vector2(.92f, .105f), .34f, true);
            puzzle.readings = Label(root, "Antenna readings display", new Vector3(-.45f, .39f, -.228f), "", new Vector2(.55f, .20f), .30f, true);
            puzzle.readings.color = new Color(.48f, .75f, .68f);
            // The two pointers depict measured direction only. There is no target marker.
            var gauge = Group(root, "Measured direction schematic"); gauge.localPosition = new Vector3(.065f, .395f, -.230f);
            Ring(gauge, "Azimuth compass", Vector3.zero, .055f, .051f, .003f, metal);
            puzzle.directionNeedle = Group(gauge, "Azimuth measured needle");
            Box(puzzle.directionNeedle, "Compass needle", new Vector3(0, .025f, -.002f), new Vector3(.006f, .045f, .004f), phosphor);
            var e = Group(root, "Measured elevation schematic"); e.localPosition = new Vector3(-.085f, .355f, -.230f);
            Box(e, "Horizon reference", new Vector3(.027f, 0, 0), new Vector3(.067f, .003f, .004f), metal);
            puzzle.elevationNeedle = Group(e, "Elevation measured needle");
            Box(puzzle.elevationNeedle, "Elevation needle", new Vector3(.03f, 0, -.004f), new Vector3(.06f, .005f, .004f), phosphor);
            Box(fittings, "Quality bar track", new Vector3(-.30f, .257f, -.228f), new Vector3(.89f, .017f, .004f), rubber);
            puzzle.qualityFill = Group(root, "Signal strength fill"); puzzle.qualityFill.localPosition = new Vector3(-.745f, .257f, -.232f);
            Box(puzzle.qualityFill, "Quality fill", new Vector3(.445f, 0, 0), new Vector3(.89f, .012f, .003f), phosphor);
        }
        static StationRotaryControl Wheel(string name, Vector3 p, float radius, float min, float max, float initial)
        {
            Ring(fittings, name + " fixed bearing", p + Vector3.forward * .06f, .082f, .025f, .055f, edge);
            var t = Group(root, name); t.localPosition = p;
            var visual = Group(t, "Wheel casting");
            Ring(visual, "Machined rim", Vector3.zero, radius, radius - .029f, .036f, metal);
            Ring(visual, "Black enamel rim face", Vector3.back * .022f, radius - .003f, radius - .018f, .009f, rubber);
            Ring(visual, "Cast hub", Vector3.zero, .056f, .014f, .05f, paint);
            for (int i = 0; i < 3; i++)
            {
                var spoke = Box(visual, "Cast radial spoke", Vector3.zero, new Vector3(.028f, radius - .044f, .025f), paint).transform;
                var q = Quaternion.Euler(0, 0, i * 120); spoke.localRotation = q; spoke.localPosition = q * new Vector3(0, (radius + .035f) * .5f, 0);
            }
            Batch(visual, name + " casting");
            var control = t.gameObject.AddComponent<StationRotaryControl>(); control.puzzle = puzzle;
            control.minimumAngle = min; control.maximumAngle = max; control.initialAngle = initial;
            var grip = Ring(t, "Protruding crank grip", new Vector3(0, radius - .04f, -.09f), .021f, 0, .12f, rubber).transform;
            Ring(t, "Crank steel pin", new Vector3(0, radius - .04f, -.026f), .011f, 0, .036f, metal);
            var col = grip.gameObject.AddComponent<CapsuleCollider>(); col.direction = 2; col.radius = .024f; col.height = .13f;
            control.colliders.Clear(); control.colliders.Add(col); control.grip = grip;
            Contacts(control, grip, .043f);
            for (int i = 0; i < 13; i++)
            {
                float angle = Mathf.Lerp(min, max, i / 12f);
                var q = Quaternion.Euler(0, 0, angle);
                var tick = Box(fittings, name + " stationary scale tick", p + q * new Vector3(0, radius + .04f, .06f), new Vector3(.008f, .02f, .008f), paper).transform;
                tick.localRotation = q;
            }
            Label(root, name + " range engraving", p + new Vector3(0, -.19f, .053f), $"{min:0}° … {max:0}°", new Vector2(.31f, .06f), .15f);
            return control;
        }
        static StationRotaryControl Lever()
        {
            var position = new Vector3(.70f, -.19f, -.36f);
            Box(fittings, "Latch quadrant plate", new Vector3(.70f, -.19f, -.216f), new Vector3(.21f, .56f, .035f), edge);
            Ring(fittings, "Latch shaft bearing", new Vector3(.70f, -.19f, -.29f), .055f, .025f, .13f, metal);
            var t = Group(root, "Stop guidance detent lever"); t.localPosition = position;
            var control = t.gameObject.AddComponent<StationRotaryControl>(); control.puzzle = puzzle; control.isLatch = true;
            control.localAxis = Vector3.right; control.minimumAngle = -28; control.maximumAngle = 28; control.initialAngle = -28;
            Box(t, "Forged lever stem", new Vector3(0, .12f, -.055f), new Vector3(.021f, .23f, .03f), metal);
            var grip = Ring(t, "Latch cylindrical handgrip", new Vector3(0, .25f, -.08f), .024f, 0, .12f, rubber).transform;
            grip.localRotation = Quaternion.Euler(0, 90, 0);
            var col = grip.gameObject.AddComponent<CapsuleCollider>(); col.direction = 2; col.height = .14f; col.radius = .027f;
            control.colliders.Clear(); control.colliders.Add(col); control.grip = grip; Contacts(control, grip, .045f);
            Label(root, "Latch stop legend", new Vector3(.70f, .14f, -.214f), "СТОПОР", new Vector2(.30f, .08f), .235f);
            Label(root, "Latch guidance legend", new Vector3(.70f, -.475f, -.239f), "НАВЕДЕНИЕ", new Vector2(.29f, .075f), .21f);
            return control;
        }
        static void Contacts(StationRotaryControl control, Transform grip, float offset)
        {
            control.selectMode = UnityEngine.XR.Interaction.Toolkit.Interactables.InteractableSelectMode.Single;
            control.leftContact = Group(grip, "Left glove contact"); control.rightContact = Group(grip, "Right glove contact");
            control.leftContact.localPosition = new Vector3(-offset, 0, -.01f); control.rightContact.localPosition = new Vector3(offset, 0, -.01f);
            control.leftContact.localRotation = Quaternion.Euler(0, 0, 90); control.rightContact.localRotation = Quaternion.Euler(0, 0, -90);
        }
        static StationAudioVoice Voice(string name, AudioClip loop = null)
        {
            var t = Group(root, name); t.localPosition = new Vector3(0, .35f, -.20f);
            var source = t.gameObject.AddComponent<AudioSource>(); source.spatialBlend = 1; source.playOnAwake = loop != null;
            source.clip = loop; source.loop = loop != null; source.dopplerLevel = 0; source.minDistance = .55f; source.maxDistance = 5;
            var voice = t.gameObject.AddComponent<StationAudioVoice>(); voice.category = StationAudioVoice.Category.Effects; voice.gain = loop == null ? .3f : 0;
            voice.settings = AssetDatabase.LoadAssetAtPath<StationAudioSettings>("Assets/Game/Audio/Station Audio Settings.asset"); return voice;
        }
        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/" + name + ".wav");
        static void Audio()
        {
            puzzle.mechanicalVoice = Voice("Antenna mechanical sounds");
            puzzle.rotationClick = Clip("Module_Grab"); puzzle.leverClick = Clip("Socket_Lock");
            puzzle.lockClick = Clip("Socket_Lock"); puzzle.rejectClick = Clip("Socket_Reject");
            puzzle.noiseVoice = Voice("Radio interference", AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Radio noise.wav"));
            puzzle.toneVoice = Voice("Service carrier tone", AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Service tone.wav"));
        }
        static void Batch(Transform parent, string name)
        {
            var renderers = parent.GetComponentsInChildren<MeshRenderer>();
            foreach (var group in renderers.GroupBy(r => r.sharedMaterial))
            {
                var mesh = new Mesh(); mesh.CombineMeshes(group.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh,
                    transform = parent.worldToLocalMatrix * r.transform.localToWorldMatrix }).ToArray());
                MeshObject(parent, name + " " + group.Key.name, Vector3.zero, TransmitterSetup.SaveMesh(name + " " + group.Key.name, mesh, Folder), group.Key);
            }
            foreach (var r in renderers) UnityEngine.Object.DestroyImmediate(r.gameObject);
        }
        static void RemovePlaceholder()
        {
            var expansion = GameObject.Find("Station Expansion"); if (expansion == null) throw new InvalidOperationException("Station Expansion missing.");
            var markers = expansion.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Antenna service pedestal" || f.name == "Antenna covered interface").ToArray();
            var removed = new HashSet<string>();
            foreach (var marker in markers)
            {
                var v = marker.sharedMesh.vertices; var indices = marker.sharedMesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    removed.Add(StructuralFinishPass.TriangleKey(marker.transform.TransformPoint(v[indices[i]]), marker.transform.TransformPoint(v[indices[i + 1]]), marker.transform.TransformPoint(v[indices[i + 2]])));
            }
            foreach (var f in expansion.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Expansion ") && f.GetComponent<Renderer>().enabled))
            {
                var v = f.sharedMesh.vertices; var indices = f.sharedMesh.triangles; var keep = new List<int>();
                for (int i = 0; i < indices.Length; i += 3)
                    if (!removed.Contains(StructuralFinishPass.TriangleKey(f.transform.TransformPoint(v[indices[i]]), f.transform.TransformPoint(v[indices[i + 1]]), f.transform.TransformPoint(v[indices[i + 2]]))))
                        keep.AddRange(new[] { indices[i], indices[i + 1], indices[i + 2] });
                if (keep.Count == indices.Length) continue;
                var mesh = UnityEngine.Object.Instantiate(f.sharedMesh); mesh.triangles = keep.ToArray(); mesh.RecalculateBounds();
                f.sharedMesh = TransmitterSetup.SaveMesh("Antenna filtered " + f.name, mesh, Folder);
            }
            foreach (var marker in markers) UnityEngine.Object.DestroyImmediate(marker.gameObject);
            var sign = expansion.transform.Find("Mounted sign - 03  ANTENNA"); if (sign != null) UnityEngine.Object.DestroyImmediate(sign.gameObject);
        }
    }
}
