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
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace LastSignal.Game.Editor
{
    /// <summary>Repeatable authoring pass: replaces the rack blanks and bench source surfaces, retaining the station.</summary>
    public static class TransmitterSetup
    {
        const string Name = "Transmitter repair puzzle";
        const string Folder = "Assets/Game/Art/Transmitter";
        static Material paint, steel, rubber, deck, paper, ink, amber, green, off, scorched;
        static TMP_FontAsset font;
        static Transform root, decoration;
        static TransmitterPuzzle puzzle;

        [MenuItem("Last Signal/Build Transmitter Repair")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            paint = Mat("PBR Blue Painted Metal"); steel = Mat("PBR Worn Service Panel");
            rubber = Mat("PBR Dark Rubber"); deck = Mat("PBR Diamond Steel"); scorched = Mat("Heat Scorched Metal");
            paper = ColorMat("Old maintenance paper", new Color(.58f, .49f, .31f), 0);
            ink = ColorMat("Schematic ink", new Color(.025f, .032f, .03f), 0);
            off = ColorMat("Unpowered indicator", new Color(.026f, .038f, .025f), .2f);
            green = ColorMat("Transmitter ready indicator", new Color(.09f, .36f, .10f), .3f, new Color(.12f, 1.3f, .16f));
            amber = ColorMat("Transmitter warning indicator", new Color(.38f, .16f, .018f), .3f, new Color(1.3f, .39f, .02f));
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            ReplaceBlanksAndBench();
            var old = GameObject.Find(Name); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            root = Group(null, Name); root.position = new Vector3(-2.10f, 1.55f, -4.8f); root.rotation = Quaternion.Euler(0, -90, 0);
            decoration = Group(root, "Panel static fittings");
            puzzle = root.gameObject.AddComponent<TransmitterPuzzle>();
            puzzle.power = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>();
            puzzle.antenna = UnityEngine.Object.FindFirstObjectByType<AntennaPuzzle>();
            if (puzzle.antenna != null) { puzzle.antenna.transmitter = puzzle; EditorUtility.SetDirty(puzzle.antenna); }
            puzzle.guidance = UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>();
            Frame(); Display();
            puzzle.ports = new TransmitterPort[4];
            for (int i = 0; i < 4; i++) puzzle.ports[i] = Port((TransmitterPortRole)i, -.49f + i * .325f);
            Documents(); CheckButton();
            puzzle.plugs = new TetheredPlug[3];
            for (int i = 0; i < 3; i++) puzzle.plugs[i] = Plug((TransmitterLine)i, -.42f + i * .42f);
            puzzle.plugs[0].initialPort = puzzle.ports[0]; puzzle.plugs[1].initialPort = puzzle.ports[3];
            foreach (var plug in puzzle.plugs)
            {
                if (plug.initialPort != null) plug.transform.SetPositionAndRotation(plug.initialPort.seat.position, plug.initialPort.seat.rotation);
                else plug.transform.SetPositionAndRotation(plug.home.position, plug.home.rotation);
                var rb = plug.GetComponent<Rigidbody>(); rb.position = plug.transform.position; rb.rotation = plug.transform.rotation;
                // Runtime Start owns occupancy, so scene serialization never stores transient puzzle progress.
                rb.isKinematic = plug.initialPort != null; rb.useGravity = plug.initialPort == null;
            }
            Audio(); CommunicationAndRoute(); Batch(decoration, "Panel fittings");
            puzzle.screen.enabled = false; puzzle.communicationScreen.enabled = false;
            puzzle.displaySurface.sharedMaterial = puzzle.screenOff;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
        }
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + name + ".mat") ?? throw new InvalidOperationException("Material missing: " + name);
        static Material ColorMat(string name, Color color, float metallic, Color emission = default)
        {
            var path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetColor("_BaseColor", color); material.SetFloat("_Metallic", metallic); material.SetFloat("_Smoothness", .26f);
            material.SetColor("_EmissionColor", emission);
            if (emission.maxColorComponent > 0) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = emission.maxColorComponent > 0 ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material); return material;
        }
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
            MeshObject(parent, name, p, RingMesh(outside, inside, depth), mat);
        internal static Mesh RingMesh(float outside, float inside, float depth)
        {
            string name = "Ring " + outside.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " " + inside.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " " + depth.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
            var found = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/" + name + ".asset"); if (found != null) return found;
            const int sides = 16; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int side = 0; side < sides; side++)
            {
                float a = side * Mathf.PI * 2 / sides, b = (side + 1) * Mathf.PI * 2 / sides;
                Vector3 oa = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * outside, ob = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * outside;
                Vector3 ia = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * inside, ib = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * inside;
                Vector3 front = Vector3.back * depth * .5f, back = -front;
                Quad(v, uv, tris, oa + front, ia + front, ib + front, ob + front);
                Quad(v, uv, tris, oa + back, ob + back, ib + back, ia + back);
                Quad(v, uv, tris, oa + front, ob + front, ob + back, oa + back);
                Quad(v, uv, tris, ia + front, ia + back, ib + back, ib + front);
            }
            var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); return SaveMesh(name, mesh);
        }
        static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tris, params Vector3[] points)
        {
            int n = v.Count; v.AddRange(points); foreach (var p in points) uv.Add(new Vector2(p.x * 3, p.y * 3));
            tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
        static TMP_Text Label(Transform parent, string name, Vector3 p, string text, Vector2 size, float fontSize, Color? color = null, bool display = false)
        {
            var t = Group(parent, name); t.localPosition = p;
            var tmp = t.gameObject.AddComponent<TextMeshPro>(); tmp.font = font; tmp.text = text; tmp.fontSize = fontSize;
            tmp.rectTransform.sizeDelta = size; tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color ?? new Color(.81f, .83f, .77f);
            tmp.fontSharedMaterial = display ? DisplayTextMaterial() : FlashlightSetup.LetteringMaterial(font);
            tmp.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; return tmp;
        }
        static Material DisplayTextMaterial()
        {
            string path = Folder + "/Powered display lettering.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(font.material) { name = "Powered display lettering" }; AssetDatabase.CreateAsset(mat, path); }
            return mat;
        }
        static void Frame()
        {
            foreach (var obsolete in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name.StartsWith("Mounted sign - 02")).ToArray()) UnityEngine.Object.DestroyImmediate(obsolete.gameObject);
            Box(decoration, "Folded depth chassis", new Vector3(0, 0, .20f), new Vector3(1.44f, .90f, .51f), paint);
            Box(decoration, "Panel perimeter gasket", new Vector3(0, 0, -.063f), new Vector3(1.39f, .86f, .018f), rubber);
            Box(decoration, "Bevelled removable front", new Vector3(0, 0, -.078f), new Vector3(1.36f, .83f, .025f), steel);
            Box(decoration, "Bolted lower cable gland rail", new Vector3(0, -.51f, .10f), new Vector3(1.12f, .18f, .075f), paint);
            var solid = root.gameObject.AddComponent<BoxCollider>(); solid.center = new Vector3(0, 0, .21f); solid.size = new Vector3(1.44f, .9f, .51f); solid.contactOffset = .003f;
            foreach (float x in new[] { -.68f, .68f }) foreach (float y in new[] { -.39f, .39f })
            {
                Ring(decoration, "Captive panel fastener", new Vector3(x, y, -.104f), .012f, .003f, .010f, steel);
                Box(decoration, "Driver slot", new Vector3(x, y, -.111f), new Vector3(.014f, .003f, .002f), rubber);
            }
            foreach (float x in new[] { -.60f, .60f })
            {
                Box(decoration, "Title mounting tab", new Vector3(x, .47f, -.005f), new Vector3(.065f, .15f, .035f), steel);
                Box(decoration, "Rack mounting angle", new Vector3(x, 0, .485f), new Vector3(.08f, 1.04f, .08f), steel);
                foreach (float y in new[] { -.49f, .49f }) Ring(decoration, "Rack bolt", new Vector3(x, y, .449f), .019f, .005f, .02f, steel);
            }
            Box(decoration, "Stage title plate", new Vector3(0, .56f, -.025f), new Vector3(1.42f, .18f, .04f), rubber);
            Label(root, "Transmitter stage title", new Vector3(0, .56f, -.047f), "02  ПЕРЕДАТЧИК", new Vector2(1.30f, .14f), .70f);
            // Existing title lived behind the newly fitted service face; replace that lettering at its source.
            foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.transform.root != root && t.text.Contains("02") && t.text.Contains("ПЕРЕДАТЧИК")).ToArray()) UnityEngine.Object.DestroyImmediate(text.gameObject);
            Box(decoration, "Old repair strap", new Vector3(.64f, -.055f, -.1f), new Vector3(.038f, .18f, .008f), paint);
            for (int i = 0; i < 3; i++) Box(decoration, "Maintenance scuff", new Vector3(.61f + i * .008f, .1f + i * .02f, -.093f), new Vector3(.07f, .003f, .002f), rubber);
        }
        static void Display()
        {
            Vector3 p = new Vector3(-.30f, .19f, -.101f);
            Box(decoration, "Screen recessed gasket", p, new Vector3(.74f, .43f, .027f), rubber);
            foreach (float x in new[] { -.663f, .063f }) Box(decoration, "Screen raised bezel", new Vector3(x, p.y, -.129f), new Vector3(.017f, .43f, .04f), paint);
            foreach (float y in new[] { -.017f, .397f }) Box(decoration, "Screen raised bezel", new Vector3(p.x, y, -.129f), new Vector3(.72f, .017f, .04f), paint);
            puzzle.screenOff = ColorMat("Display dark glass", new Color(.009f, .013f, .012f), .05f);
            puzzle.screenOn = ColorMat("Display active glass", new Color(.013f, .028f, .023f), .05f, new Color(.009f, .035f, .019f));
            puzzle.displaySurface = Box(root, "Diagnostic glass", p + Vector3.back * .012f, new Vector3(.69f, .386f, .004f), puzzle.screenOff).GetComponent<Renderer>();
            puzzle.screen = Label(root, "Powered diagnostic display", p + Vector3.back * .016f, "", new Vector2(.66f, .367f), .185f, new Color(.50f, 1, .62f), true);
            puzzle.screen.alignment = TextAlignmentOptions.TopLeft; puzzle.screen.margin = new Vector4(.01f, .007f, .005f, .003f);
        }
        static TransmitterPort Port(TransmitterPortRole role, float x)
        {
            var t = Group(root, "Port " + role); t.localPosition = new Vector3(x, -.26f, 0);
            var port = t.gameObject.AddComponent<TransmitterPort>(); port.role = role;
            port.seat = Group(t, "Release seating pose"); port.seat.localPosition = Vector3.back * .185f;
            port.offMaterial = off; port.readyMaterial = green; port.warningMaterial = amber;
            var plate = Box(decoration, "Port mounting plate", t.localPosition + Vector3.back * .105f, new Vector3(.235f, .197f, .026f), role == TransmitterPortRole.Output ? scorched : paint);
            Ring(decoration, "Port steel collar", t.localPosition + Vector3.back * .13f, .049f, .033f, .032f, role == TransmitterPortRole.Output ? scorched : steel);
            Box(decoration, "Dark connector recess", t.localPosition + Vector3.back * .106f, new Vector3(.056f, .056f, .004f), rubber);
            foreach (float pinX in new[] { -.012f, .012f }) foreach (float pinY in new[] { -.012f, .012f })
                Ring(decoration, "Recessed pin socket", t.localPosition + new Vector3(pinX, pinY, -.118f), .006f, .0035f, .003f, steel);
            foreach (float dx in new[] { -.093f, .093f }) foreach (float dy in new[] { -.075f, .075f })
                Ring(decoration, "Port plate bolt", t.localPosition + new Vector3(dx, dy, -.124f), .007f, .002f, .005f, steel);
            port.indicator = Box(t, "Connection indicator", new Vector3(0, .081f, -.128f), new Vector3(.044f, .014f, .009f), off).GetComponent<Renderer>();
            Label(root, "Port label " + role, new Vector3(x, -.11f, -.092f), TransmitterPuzzle.PortName(role), new Vector2(.275f, .04f), .27f);
            Symbol(decoration, role == TransmitterPortRole.Power ? 0 : role == TransmitterPortRole.Data ? 1 : 2, new Vector3(x - .087f, -.26f, -.129f), .014f, steel);
            if (role == TransmitterPortRole.Output)
            {
                for (int i = 0; i < 5; i++) Box(decoration, "Burnt port crack", new Vector3(x + .025f + i * .011f, -.25f + i * .009f, -.121f), new Vector3(.017f, .009f, .003f), rubber);
                Label(root, "Burn warning", new Vector3(x, -.386f, -.092f), "ОБГОРЕЛ", new Vector2(.24f, .03f), .19f, new Color(.70f, .45f, .25f));
            }
            return port;
        }
        static void Symbol(Transform parent, int shape, Vector3 p, float radius, Material material)
        {
            if (shape == 1) { Ring(parent, "Data circle", p, radius, radius - .003f, .002f, material); return; }
            int count = shape == 0 ? 3 : 4;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * .5f + i * Mathf.PI * 2 / count, b = Mathf.PI * .5f + (i + 1) * Mathf.PI * 2 / count;
                if (shape == 2) { a += Mathf.PI * .25f; b += Mathf.PI * .25f; }
                var start = p + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius;
                var end = p + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * radius;
                var go = Box(parent, "Cable line symbol", (start + end) * .5f, new Vector3(Vector3.Distance(start, end), .003f, .002f), material);
                go.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg);
            }
        }
        static void Documents()
        {
            Box(decoration, "Old schematic aluminium holder", new Vector3(.375f, .24f, -.103f), new Vector3(.43f, .28f, .026f), paint);
            Box(decoration, "Old schematic paper", new Vector3(.375f, .24f, -.119f), new Vector3(.40f, .253f, .002f), paper);
            Label(root, "Outdated wiring diagram", new Vector3(.375f, .24f, -.123f), "СХЕМА ЛИНИЙ / РЕВ. 1\n\nПИТАНИЕ → ПИТАНИЕ\nДАННЫЕ → ДАННЫЕ\nВЫХОД → ВЫХОД", new Vector2(.38f, .23f), .185f, new Color(.06f, .065f, .05f));
            Box(decoration, "Maintenance note", new Vector3(.365f, .019f, -.113f), new Vector3(.45f, .134f, .006f), paper);
            Box(decoration, "Maintenance note backing", new Vector3(.365f, .019f, -.100f), new Vector3(.45f, .134f, .021f), paint);
            Label(root, "Maintenance note lettering", new Vector3(.365f, .02f, -.118f), "Схема старая.\nСмотри диагностику", new Vector2(.43f, .124f), .245f, new Color(.055f, .063f, .044f));
            foreach (float x in new[] { .17f, .55f }) Box(decoration, "Note retaining clip", new Vector3(x, .075f, -.12f), new Vector3(.04f, .022f, .006f), steel);
        }
        static void CheckButton()
        {
            Box(decoration, "Check switch mounting housing", new Vector3(.02f, -.515f, -.014f), new Vector3(.24f, .089f, .19f), paint);
            var t = Group(root, "Physical CHECK button"); t.localPosition = new Vector3(.02f, -.515f, -.12f);
            Box(t, "Switch raised bezel", Vector3.zero, new Vector3(.24f, .089f, .052f), paint);
            puzzle.buttonCap = Box(t, "Check switch cap", Vector3.back * .032f, new Vector3(.19f, .065f, .03f), rubber).transform;
            Label(puzzle.buttonCap, "Check button lettering", Vector3.back * .017f, "ПРОВЕРКА", new Vector2(.18f, .057f), .26f);
            var c = t.gameObject.AddComponent<BoxCollider>(); c.center = Vector3.back * .036f; c.size = new Vector3(.23f, .095f, .085f); c.contactOffset = .002f;
            var physical = t.gameObject.AddComponent<TransmitterCheckButton>(); physical.pressPlane = Group(t, "Poke press plane"); physical.pressPlane.localPosition = Vector3.back * .047f;
            puzzle.checkButton = physical; puzzle.checkButton.colliders.Add(c);
            var poke = t.gameObject.AddComponent<XRPokeFilter>(); poke.pokeInteractable = puzzle.checkButton; poke.pokeCollider = c;
            poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.Z, interactionDepthOffset = .004f, pokeAngleThreshold = 65 });
            var feedback = t.gameObject.AddComponent<HandHoverFeedback>(); feedback.interactable = puzzle.checkButton;
        }
        static TetheredPlug Plug(TransmitterLine line, float x)
        {
            var t = Group(root, "Tethered " + line + " plug"); var visual = Group(t, "Connector mesh");
            var accent = ColorMat(line + " cable collar", line == TransmitterLine.Power ? new Color(.44f, .58f, .38f) : line == TransmitterLine.Data ? new Color(.18f, .45f, .56f) : new Color(.58f, .38f, .16f), .3f);
            Ring(visual, "Plug grip rubber", new Vector3(0, 0, -.012f), .026f, .004f, .065f, rubber);
            Ring(visual, "Steel bayonet rim", new Vector3(0, 0, .031f), .031f, .022f, .024f, steel);
            Ring(visual, "Line colour band", new Vector3(0, 0, -.047f), .027f, .009f, .015f, accent);
            for (int i = 0; i < 3; i++) Ring(visual, "Strain relief rib", new Vector3(0, 0, -.064f - i * .007f), .016f - i * .002f, .007f, .005f, rubber);
            foreach (float a in new[] { -.012f, .012f }) foreach (float b in new[] { -.012f, .012f })
                Box(visual, "Connector pin", new Vector3(a, b, .047f), new Vector3(.005f, .005f, .019f), steel);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                var rib = Box(visual, "Axial grip rib", new Vector3(Mathf.Cos(angle) * .025f, Mathf.Sin(angle) * .025f, -.012f), new Vector3(.004f, .007f, .045f), rubber);
                rib.transform.localRotation = Quaternion.Euler(0, 0, i * 45f);
            }
            // Low-profile identification plate runs along the underside of the grip.
            // The previous wide flag crossed the thumb's grasp volume on both hands.
            var tag = Group(visual, "Grip identification plate");
            tag.localPosition = new Vector3(0, -.025f, -.012f); tag.localRotation = Quaternion.Euler(-90, 0, 90);
            Box(tag, "Riveted line identification", Vector3.zero, new Vector3(.08f, .025f, .003f), paper);
            Symbol(tag, (int)line, new Vector3(-.03f, 0, -.002f), .009f, ink);
            var lettering = Group(t, "Grip identification lettering");
            lettering.localPosition = tag.localPosition; lettering.localRotation = tag.localRotation;
            Label(lettering, "Plug label " + line, new Vector3(.012f, 0, -.002f), TransmitterPuzzle.LineName(line), new Vector2(.052f, .023f), .09f, new Color(.05f, .061f, .046f));
            Batch(visual, line + " connector");
            var rb = t.gameObject.AddComponent<Rigidbody>(); rb.mass = .16f; rb.linearDamping = .7f; rb.angularDamping = 2;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.maxLinearVelocity = 4; rb.maxAngularVelocity = 12;
            var collider = t.gameObject.AddComponent<CapsuleCollider>(); collider.direction = 2; collider.radius = .032f; collider.height = .143f; collider.center = new Vector3(0, 0, -.016f); collider.contactOffset = .002f;
            var plug = t.gameObject.AddComponent<TetheredPlug>(); plug.line = line; plug.puzzle = puzzle;
            plug.colliders.Add(collider); plug.selectMode = InteractableSelectMode.Single; plug.throwOnDetach = false;
            plug.movementType = XRBaseInteractable.MovementType.Kinematic; plug.useDynamicAttach = false;
            plug.attachEaseInTime = .1f; plug.attachTransform = Group(t, "Glove contact grip");
            plug.tip = Group(t, "Plug tip"); plug.tip.localPosition = Vector3.forward * .060f;
            plug.cableEnd = Group(t, "Cable strain relief"); plug.cableEnd.localPosition = Vector3.back * .079f;
            plug.cableAnchor = Group(root, line + " fixed cable gland"); plug.cableAnchor.localPosition = new Vector3(x, -.56f, .10f);
            Ring(decoration, "Fixed chassis cable gland", plug.cableAnchor.localPosition, .024f, .01f, .035f, steel);
            plug.home = Group(root, line + " tabletop home"); plug.home.position = new Vector3(-1.86f, .95f, -4.8f - x);
            plug.home.rotation = Quaternion.Euler(0, -30, 90); plug.cableLength = 1.20f;
            // Explicit ordering avoids a lone custom constraint replacing XRI's ordinary hand pose transformer.
            var general = t.gameObject.AddComponent<XRGeneralGrabTransformer>(); general.permittedDisplacementAxes = XRGeneralGrabTransformer.ManipulationAxes.All;
            var constraint = t.gameObject.AddComponent<CableLengthGrabTransformer>(); constraint.plug = plug;
            plug.addDefaultGrabTransformers = false; plug.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { general, constraint };
            var hover = t.gameObject.AddComponent<HandHoverFeedback>(); hover.interactable = plug;
            var cable = Group(root, line + " tether tube").gameObject.AddComponent<TetheredCableVisual>();
            cable.anchor = plug.cableAnchor; cable.end = plug.cableEnd; cable.rubber = rubber; cable.plug = plug;
            cable.benchBounds = new Bounds(new Vector3(-2.05f, .83f, -4.8f), new Vector3(.7f, .14f, 1.5f));
            return plug;
        }
        static void Audio()
        {
            var t = Group(root, "Transmitter mechanical audio");
            var source = t.gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Logarithmic; source.minDistance = .7f; source.maxDistance = 7; source.dopplerLevel = 0;
            puzzle.voice = t.gameObject.AddComponent<StationAudioVoice>(); puzzle.voice.category = StationAudioVoice.Category.Effects; puzzle.voice.gain = .4f;
            puzzle.voice.settings = AssetDatabase.LoadAssetAtPath<StationAudioSettings>("Assets/Game/Audio/Station Audio Settings.asset");
            puzzle.connectionClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/Socket_Lock.wav");
            puzzle.warningClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/Socket_Reject.wav");
            puzzle.startup = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Audio/Clips/Power_Start.wav");
        }
        static void CommunicationAndRoute()
        {
            var display = Group(root, "Communications panel"); display.localPosition = new Vector3(.42f, .77f, .07f);
            Box(display, "Communications display bezel", Vector3.zero, new Vector3(.55f, .21f, .065f), paint);
            foreach (float x in new[] { -.20f, .20f }) Box(display, "Communications rack standoff", new Vector3(x, 0, .24f), new Vector3(.027f, .027f, .47f), steel);
            Box(display, "Communications glass", Vector3.back * .036f, new Vector3(.51f, .176f, .006f), puzzle.screenOff);
            Box(display, "Communications title plate", new Vector3(0, .127f, 0), new Vector3(.56f, .073f, .02f), paint);
            Label(display, "Communications title", new Vector3(0, .13f, -.012f), "ПУЛЬТ СВЯЗИ", new Vector2(.54f, .065f), .33f);
            puzzle.communicationScreen = Label(display, "Powered communications display", Vector3.back * .04f, "", new Vector2(.49f, .164f), .21f, new Color(.5f, 1, .7f), true);
            var lights = new List<Light>(); var indicators = new List<Renderer>();
            var placements = new[] { (new Vector3(3.02f, 1.04f, -.25f), Quaternion.Euler(0, 180, 0)), (new Vector3(3.365f, 2.46f, -2.9167f), Quaternion.Euler(0, -90, 0)) };
            for (int i = 0; i < placements.Length; i++)
            {
                var lamp = Group(root, "Antenna route marker"); lamp.position = placements[i].Item1; lamp.rotation = placements[i].Item2;
                Box(lamp, "Route lamp frame", Vector3.zero, new Vector3(.13f, .20f, .06f), paint);
                indicators.Add(Box(lamp, "Route lamp diffuser", Vector3.back * .034f, new Vector3(.075f, .13f, .012f), off).GetComponent<Renderer>());
                foreach (float y in new[] { -.073f, .073f }) Ring(lamp, "Route post clamp bolt", new Vector3(0, y, -.034f), .009f, .003f, .006f, steel);
                var lightTransform = Group(lamp, "Unshadowed route light"); lightTransform.localPosition = Vector3.back * .13f;
                var light = lightTransform.gameObject.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(.40f, .86f, .65f);
                light.intensity = .48f; light.range = 2.6f; light.shadows = LightShadows.None; light.enabled = false;
                lights.Add(light);
                if (i == 0)
                {
                    var sign = GameObject.Find("Mounted sign - UPPER DECK");
                    var existing = sign.GetComponentInChildren<TMP_Text>();
                    if (existing == null)
                    {
                        var legacy = sign.GetComponentInChildren<TextMesh>(); if (legacy != null) legacy.GetComponent<Renderer>().enabled = false;
                        existing = Label(sign.transform, "Antenna route lettering", new Vector3(0, 0, -.023f), "", new Vector2(.64f, .19f), .35f);
                    }
                    existing.text = "03 АНТЕННА\nВЕРХНЯЯ ПЛОЩАДКА"; existing.fontSize = .35f;
                    existing.rectTransform.sizeDelta = new Vector2(.64f, .19f); existing.transform.localScale = Vector3.one;
                }
                else
                {
                    Box(lamp, "Bolted upper route plate", new Vector3(0, .19f, 0), new Vector3(.43f, .14f, .014f), paint);
                    Label(lamp, "Route label", new Vector3(0, .19f, -.009f), "03 АНТЕННА / НАВЕРХ", new Vector2(.41f, .13f), .24f);
                }
            }
            puzzle.antennaRouteLights = lights.ToArray(); puzzle.routeIndicators = indicators.ToArray(); puzzle.routeReady = green;
        }
        internal static Mesh SaveMesh(string name, Mesh mesh, string folder = Folder)
        {
            string path = folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (old == null) AssetDatabase.CreateAsset(mesh, path);
            else
            {
                // Use native mesh setters: CopySerialized can leave previously rendered
                // vertex/index buffers stale even though bounds and CPU arrays changed.
                old.Clear(); old.indexFormat = mesh.indexFormat;
                old.vertices = mesh.vertices; old.normals = mesh.normals; old.tangents = mesh.tangents;
                old.colors32 = mesh.colors32;
                for (int channel = 0; channel < 8; channel++)
                {
                    var coordinates = new List<Vector2>(); mesh.GetUVs(channel, coordinates);
                    if (coordinates.Count > 0) old.SetUVs(channel, coordinates);
                }
                old.subMeshCount = mesh.subMeshCount;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++) old.SetTriangles(mesh.GetTriangles(submesh), submesh);
                old.bounds = mesh.bounds; old.name = name;
                UnityEngine.Object.DestroyImmediate(mesh); mesh = old; EditorUtility.SetDirty(old);
            }
            mesh.UploadMeshData(false);
            return mesh;
        }
        static void Batch(Transform parent, string name)
        {
            var rs = parent.GetComponentsInChildren<MeshRenderer>();
            foreach (var group in rs.GroupBy(r => r.sharedMaterial))
            {
                var mesh = new Mesh { indexFormat = group.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.vertexCount) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.CombineMeshes(group.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = parent.worldToLocalMatrix * r.transform.localToWorldMatrix }).ToArray());
                MeshObject(parent, name + " " + group.Key.name, Vector3.zero, SaveMesh(name + " " + group.Key.name, mesh), group.Key);
            }
            foreach (var r in rs) UnityEngine.Object.DestroyImmediate(r.gameObject);
        }
        static void ReplaceBlanksAndBench()
        {
            var markers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.name == "Rack blanking plate" || r.name == "Future service bench" || r.name == "Service bench foot").ToArray();
            // Remove the actual source triangles. Bounds/centroid deletion also punched holes
            // in the cabinet behind the blanks, whose front shares the same plane.
            var removed = new HashSet<string>();
            void Include(Mesh mesh, Matrix4x4 matrix)
            {
                var vertices = mesh.vertices; var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                    removed.Add(StructuralFinishPass.TriangleKey(matrix.MultiplyPoint3x4(vertices[indices[i]]),
                        matrix.MultiplyPoint3x4(vertices[indices[i + 1]]), matrix.MultiplyPoint3x4(vertices[indices[i + 2]])));
            }
            foreach (var marker in markers) Include(marker.GetComponent<MeshFilter>().sharedMesh, marker.transform.localToWorldMatrix);
            // Older scenes retain pre-repair batch backups; match their original bench too.
            Include(LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(1, .14f, 1.5f)), Matrix4x4.Translate(new Vector3(-1.9f, .83f, -5.1f)));
            foreach (float z in new[] { -5.7f, -4.5f })
                Include(LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.75f, .8f, .12f)), Matrix4x4.Translate(new Vector3(-1.9f, .4f, z)));
            foreach (var batch in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.enabled && r.name.StartsWith("Expansion ")))
            {
                var filter = batch.GetComponent<MeshFilter>(); string originalPath = Folder + "/Before transmitter " + batch.name + ".asset";
                if (!markers.Any(r => r.sharedMaterial == batch.sharedMaterial) && AssetDatabase.LoadAssetAtPath<Mesh>(originalPath) == null) continue;
                var original = AssetDatabase.LoadAssetAtPath<Mesh>(originalPath);
                if (original == null || AssetDatabase.GetAssetPath(filter.sharedMesh) != Folder + "/Transmitter filtered " + batch.name + ".asset")
                    original = SaveMesh("Before transmitter " + batch.name, UnityEngine.Object.Instantiate(filter.sharedMesh));
                var v = original.vertices; var triangles = original.triangles; var keep = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var key = StructuralFinishPass.TriangleKey(batch.transform.TransformPoint(v[triangles[i]]), batch.transform.TransformPoint(v[triangles[i + 1]]), batch.transform.TransformPoint(v[triangles[i + 2]]));
                    if (!removed.Contains(key)) keep.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
                }
                var result = UnityEngine.Object.Instantiate(original); result.triangles = keep.ToArray(); result.RecalculateBounds();
                filter.sharedMesh = SaveMesh("Transmitter filtered " + batch.name, result);
            }
            var bench = GameObject.Find("Future service bench");
            bench.transform.position = new Vector3(-2.05f, .83f, -4.8f); SetBox(bench, new Vector3(.70f, .14f, 1.5f), deck);
            var feet = markers.Where(r => r.name == "Service bench foot").OrderBy(r => r.transform.position.z).ToArray();
            for (int i = 0; i < feet.Length; i++)
            {
                feet[i].transform.position = new Vector3(-2.05f, .4f, -5.4f + i * 1.2f);
                SetBox(feet[i].gameObject, new Vector3(.59f, .8f, .12f), paint);
            }
        }
        static void SetBox(GameObject go, Vector3 size, Material material)
        {
            go.GetComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
            go.GetComponent<MeshRenderer>().sharedMaterial = material; go.GetComponent<MeshRenderer>().enabled = true;
            go.GetComponent<BoxCollider>().size = size;
        }
    }
}
