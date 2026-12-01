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
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace LastSignal.Game.Editor
{
    /// <summary>Owns the power equipment art; retains all puzzle, socket, module and recovery identities.</summary>
    public static class PowerAssemblySetup
    {
        public const string RootName = "Industrial power assembly";
        const string Folder = "Assets/Game/Art/PowerAssembly";
        static Material paint, steel, rubber, deck, greenPaint, yellow, contacts, guides, interior, enamel, ivory;
        static TMP_FontAsset font, titleFont;
        static Transform root, fittings;
        static PowerStationPuzzle puzzle;
        static Transform Group(Transform p, string name, Vector3 position = default)
        { var t = new GameObject(name).transform; t.SetParent(p, false); t.localPosition = position; return t; }
        static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + n + ".mat");
        static Material Tint(string name, Material source, Color color, Color emission = default)
        {
            var path = Folder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(source);
            m.SetColor("_BaseColor", color); m.SetFloat("_BumpScale", .4f); m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = emission.maxColorComponent > 0 ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (emission.maxColorComponent > 0) m.SetTexture("_EmissionMap", null);
            if (emission.maxColorComponent > 0) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m); return m;
        }
        static Material Finish(string name, Material source, Color color, float metallic, float smooth, float bump = 0, bool textured = false, Color emission = default)
        {
            var m = Tint(name, source, color, emission);
            if (!textured) m.SetTexture("_BaseMap", null);
            m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth); m.SetFloat("_BumpScale", bump);
            if (bump == 0) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            return m;
        }
        // Eight-sided tubes supply actual rounded silhouettes without rope physics or extra colliders.
        static void Tube(Transform parent, string name, Vector3[] points, float radius, Material material)
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>(); float distance = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (i > 0) distance += Vector3.Distance(points[i], points[i - 1]);
                var tangent = (points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(0, i - 1)]).normalized;
                var axis = Vector3.Cross(tangent, Mathf.Abs(tangent.y) > .9f ? Vector3.forward : Vector3.up).normalized;
                var other = Vector3.Cross(tangent, axis).normalized;
                for (int j = 0; j < 8; j++) { float a = j * Mathf.PI / 4; var n = axis * Mathf.Cos(a) + other * Mathf.Sin(a); vertices.Add(points[i] + radius * n); normals.Add(n); uv.Add(new Vector2(j / 8f, distance * 2)); }
                if (i == 0) continue;
                for (int j = 0; j < 8; j++) { int a = (i - 1) * 8 + j, b = (i - 1) * 8 + (j + 1) % 8, c = i * 8 + j, d = i * 8 + (j + 1) % 8; triangles.AddRange(new[] { a, b, c, b, d, c }); }
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateTangents();
            var t = Group(parent, name); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
        }
        static Vector3[] Bend(Vector3 a, Vector3 b, Vector3 c, int steps = 12) => Enumerable.Range(0, steps + 1).Select(i => { float t = i / (float)steps; return (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c; }).ToArray();
        static void Stripe(Transform parent, Vector3 p, float width, float height)
        {
            // Flat paint, flush with the fascia; the alternating polygons are not protruding blocks.
            var v = new[] { new Vector3(-width/2, -height/2, 0), new Vector3(width/2, -height/2 + .014f, 0), new Vector3(width/2, height/2, 0), new Vector3(-width/2, height/2 - .014f, 0) };
            var mesh = new Mesh(); mesh.vertices = v; mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }; mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 }; mesh.RecalculateNormals();
            var t = Group(parent, "Printed caution stripe", p); t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = rubber;
        }
        static GameObject Box(Transform parent, string name, Vector3 p, Vector3 size, Material m, Quaternion? q = null)
        {
            var t = Group(parent, name, p); if (q.HasValue) t.localRotation = q.Value;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return t.gameObject;
        }
        static GameObject Ring(Transform parent, string name, Vector3 p, float radius, float inner, float depth, Material m, Quaternion? q = null)
        {
            var t = Group(parent, name, p); if (q.HasValue) t.localRotation = q.Value;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = TransmitterSetup.RingMesh(radius, inner, depth);
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return t.gameObject;
        }
        static void PlaceText(TMP_Text t, Transform parent, Vector3 p, Vector2 size, float fs, Quaternion? rotation = null, bool display = false)
        {
            t.transform.SetParent(parent, false); t.transform.localPosition = p; t.transform.localScale = Vector3.one;
            t.transform.localRotation = rotation ?? Quaternion.identity; t.font = font; t.fontSize = fs; t.rectTransform.sizeDelta = size;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.Normal;
            t.fontSharedMaterial = display ? AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Powered display lettering.mat") : FlashlightSetup.LetteringMaterial(font);
            t.color = new Color(.82f, .85f, .79f); t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        static TMP_Text Text(Transform parent, string name, Vector3 p, string value, Vector2 size, float fs, Quaternion? q = null)
        { var t = Group(parent, name).gameObject.AddComponent<TextMeshPro>(); PlaceText(t, parent, p, size, fs, q); t.text = value; return t; }
        static void Bolt(Transform parent, Vector3 p, Quaternion? q = null)
        { Ring(parent, "Captive fastener", p, .010f, .0025f, .008f, steel, q); }
        static void Batch(Transform parent, string name)
        {
            var renderers = parent.GetComponentsInChildren<MeshRenderer>().Where(r => r.GetComponent<TextMeshPro>() == null).ToArray();
            foreach (var group in renderers.GroupBy(r => r.sharedMaterial))
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt16 };
                mesh.CombineMeshes(group.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = parent.worldToLocalMatrix * r.transform.localToWorldMatrix }).ToArray());
                var t = Group(parent, name + " " + group.Key.name); t.gameObject.AddComponent<MeshFilter>().sharedMesh = TransmitterSetup.SaveMesh(name + " " + group.Key.name, mesh, Folder);
                var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = group.Key; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var r in renderers) UnityEngine.Object.DestroyImmediate(r.gameObject);
        }

        [MenuItem("Last Signal/Build Industrial Power Assembly")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity") throw new InvalidOperationException("Open Prototype in Edit Mode.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var paintedSource = Mat("PBR Blue Painted Metal"); var metalSource = Mat("PBR Worn Service Panel");
            paint = Finish("Power blue enamel", paintedSource, new Color(.18f, .27f, .30f), .55f, .24f, .15f);
            steel = Finish("Power worn edge metal", metalSource, new Color(.59f, .56f, .48f), .8f, .24f, .16f, true);
            guides = Finish("Power machined steel", metalSource, new Color(.37f, .38f, .35f), .85f, .30f, .1f);
            interior = Finish("Power internal graphite metal", metalSource, new Color(.105f, .12f, .115f), .75f, .19f, .12f);
            rubber = Finish("Power black seals", Mat("PBR Dark Rubber"), new Color(.021f, .024f, .022f), 0, .12f);
            enamel = Finish("Engraved black enamel", metalSource, new Color(.045f, .049f, .043f), .35f, .18f);
            ivory = Finish("Power ivory identification plates", metalSource, new Color(.69f, .67f, .56f), .15f, .15f, .06f);
            deck = Finish("Power matte diamond deck", Mat("PBR Diamond Steel"), new Color(.58f, .55f, .46f), .6f, .16f, .35f, true);
            greenPaint = Finish("Cart maintenance green", paintedSource, new Color(.13f, .31f, .26f), .45f, .21f, .13f);
            yellow = Finish("Power hazard enamel", metalSource, new Color(.73f, .43f, .075f), .25f, .20f);
            contacts = Finish("Power copper contacts", metalSource, new Color(.55f, .31f, .105f), .9f, .29f);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Russo One Cyrillic SDF.asset");
            puzzle = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>(); var station = puzzle.transform;
            var marking = GameObject.Find("Socket marking PWR").GetComponent<TMP_Text>(); marking.transform.SetParent(station, true);
            var screen = UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>().message; screen.transform.SetParent(station, true);
            var returnLabel = GameObject.Find("Return button marking").GetComponent<TMP_Text>(); returnLabel.transform.SetParent(station, true);
            var old = GameObject.Find(RootName); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            ClearLegacy(station);
            root = Group(station, RootName); fittings = Group(root, "Static equipment fittings");
            Cabinet(marking); Module("PWR module - correct", "PWR-II", "24 В", 2, paint);
            Module("AUX module - incorrect", "AUX-O", "12 В", 0, greenPaint);
            Module("VENT module - incorrect", "VENT-III", "48 В", 3, yellow);
            Cart(returnLabel); SideBlock(); State(screen); Batch(fittings, "Power fittings");
            TechnicalBayPass.RefreshIfPresent();
            PracticalTutorialSetup.RefreshIfPresent();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
        }
        static void ClearChildren(Transform parent)
        { if (parent == null) return; foreach (Transform child in parent.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject); }
        static void ClearLegacy(Transform station)
        {
            ClearChildren(station.Find("Art - Electrical Cabinet")); ClearChildren(GameObject.Find("Repair Console Art")?.transform);
            foreach (var name in new[] { "Power panel", "Socket recess", "Socket top rail", "Socket left rail", "Socket right rail" })
            { var t = station.Find(name); if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject); }
            foreach (var t in station.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Socket match bar").ToArray()) UnityEngine.Object.DestroyImmediate(t.gameObject);
            foreach (var name in new[] { "Auxiliary breaker bank", "Power route screen" })
            { var t = GameObject.Find(name); if (t != null) UnityEngine.Object.DestroyImmediate(t); }
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Breaker bank tie bracket").ToArray()) UnityEngine.Object.DestroyImmediate(t.gameObject);
            FilterOwned("Station surface depth", new Bounds(new Vector3(0, 1.075f, 1.3f), new Vector3(1.12f, .84f, .45f)));
            FilterOwned("Station structural finish", new Bounds(new Vector3(0, .7f, 1f), new Vector3(1.25f, .60f, 1f)));
        }
        static void FilterOwned(string groupName, Bounds envelope)
        {
            var owner = GameObject.Find(groupName); if (owner == null) return;
            foreach (var f in owner.GetComponentsInChildren<MeshFilter>())
            {
                var source = f.sharedMesh; var v = source.vertices; var t = source.triangles; var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                    if (!(envelope.Contains(f.transform.TransformPoint(v[t[i]])) && envelope.Contains(f.transform.TransformPoint(v[t[i + 1]])) && envelope.Contains(f.transform.TransformPoint(v[t[i + 2]])))) keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                if (keep.Count == t.Length) continue;
                var filtered = StructuralFinishPass.Compact(source, keep);
                f.sharedMesh = TransmitterSetup.SaveMesh("Legacy removed " + f.name, filtered, Folder);
            }
        }
        static void Cabinet(TMP_Text marking)
        {
            var title = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(t => t.name.StartsWith("Mounted sign - 01"));
            title.position = new Vector3(0, 1.77f, 1.205f);
            foreach (float x in new[] { -.35f, .35f }) Box(fittings, "Title mounting bracket", new Vector3(x, 1.75f, 1.27f), new Vector3(.035f, .13f, .17f), steel);
            var titleText = title.GetComponentInChildren<TextMeshPro>(); titleText.fontSharedMaterial = FlashlightSetup.LetteringMaterial(titleText.font);
            titleText.color = new Color(.77f, .75f, .65f); titleText.fontSize = 1.04f;
            var titleBacking = title.GetComponentsInChildren<MeshRenderer>().First(r => r.GetComponent<TextMeshPro>() == null);
            titleBacking.sharedMaterial = enamel;
            var bulkhead = GameObject.Find("Power cabinet mounting bulkhead"); if (bulkhead != null) bulkhead.GetComponent<Renderer>().sharedMaterial = paint;
            foreach (float x in new[] { -.424f, .424f }) Box(fittings, "Title folded rim", new Vector3(x, 1.77f, 1.197f), new Vector3(.012f, .19f, .018f), guides);
            foreach (float x in new[] { -.395f, .395f }) foreach (float y in new[] { 1.685f, 1.855f }) Bolt(fittings, new Vector3(x, y, 1.175f));
            Box(fittings, "Folded rear enclosure", new Vector3(0, 1.3f, 1.48f), new Vector3(.96f, .93f, .035f), paint);
            foreach (float x in new[] { -.465f, .465f }) Box(fittings, "Deep enclosure side", new Vector3(x, 1.3f, 1.36f), new Vector3(.03f, .93f, .25f), paint);
            foreach (float y in new[] { .84f, 1.765f }) Box(fittings, "Enclosure seam rail", new Vector3(0, y, 1.355f), new Vector3(.94f, .032f, .27f), steel);
            Box(fittings, "Mounting support shroud", new Vector3(0, .52f, 1.425f), new Vector3(.86f, .62f, .12f), paint);
            foreach (float x in new[] { -.36f, .36f }) Box(fittings, "Support folded channel", new Vector3(x, .49f, 1.354f), new Vector3(.05f, .55f, .024f), steel);
            foreach (float x in new[] { -.395f, .395f }) foreach (float y in new[] { .25f, .78f }) { Box(fittings, "Support anchor bracket", new Vector3(x, y, 1.36f), new Vector3(.085f, .062f, .018f), guides); Bolt(fittings, new Vector3(x, y, 1.347f)); }
            // Solid bottom, back and side liners enclose the well, outside the module sweep.
            Box(fittings, "PWR well back", new Vector3(0, 1.10f, 1.36f), new Vector3(.29f, .34f, .016f), interior);
            foreach (float x in new[] { -.151f, .151f }) { Box(fittings, "PWR well side liner", new Vector3(x, 1.10f, 1.27f), new Vector3(.012f, .35f, .18f), interior); Box(fittings, "Folded inner seam", new Vector3(x * .91f, 1.10f, 1.349f), new Vector3(.009f, .33f, .015f), guides); }
            foreach (float y in new[] { .935f, 1.277f }) Box(fittings, "PWR well horizontal liner", new Vector3(0, y, 1.27f), new Vector3(.30f, .012f, .18f), interior);
            foreach (float x in new[] { -.106f, .106f }) { Box(fittings, "Module insertion guide", new Vector3(x, .961f, 1.253f), new Vector3(.017f, .028f, .17f), guides); Box(fittings, "Guide folded foot", new Vector3(x, .949f, 1.253f), new Vector3(.034f, .008f, .17f), guides); }
            Box(fittings, "Recessed connector surround", new Vector3(0, 1.027f, 1.337f), new Vector3(.135f, .066f, .029f), guides);
            Box(fittings, "Female connector insulating recess", new Vector3(0, 1.027f, 1.32f), new Vector3(.112f, .047f, .009f), rubber);
            for (int i = 0; i < 8; i++) Box(fittings, "Protected contact socket", new Vector3(-.049f + i * .014f, 1.027f, 1.314f), new Vector3(.005f, .024f, .002f), contacts);
            foreach (float x in new[] { -.19f, .19f }) { Box(fittings, "Machined socket jamb", new Vector3(x, 1.10f, 1.219f), new Vector3(.065f, .39f, .04f), guides); Box(fittings, "Painted caution band", new Vector3(x, 1.10f, 1.1975f), new Vector3(.043f, .31f, .001f), yellow); }
            foreach (float y in new[] { .912f, 1.29f }) Box(fittings, "Socket flange", new Vector3(0, y, 1.219f), new Vector3(.43f, .035f, .04f), steel);
            foreach (float x in new[] { -.191f, .191f }) for (int i = 0; i < 6; i++)
                Stripe(fittings, new Vector3(x, .966f + i * .053f, 1.1969f), .043f, .026f);
            foreach (float x in new[] { -.191f, .191f }) foreach (float y in new[] { .917f, 1.284f }) Bolt(fittings, new Vector3(x, y, 1.192f));
            Box(fittings, "Socket upper structural crossmember", new Vector3(0, 1.342f, 1.258f), new Vector3(.89f, .092f, .031f), steel);
            Box(fittings, "Inset socket identity plate", new Vector3(0, 1.342f, 1.239f), new Vector3(.31f, .058f, .010f), enamel);
            PlaceText(marking, root, new Vector3(0, 1.342f, 1.232f), new Vector2(.27f, .048f), .38f); marking.text = "PWR-II";
            foreach (float x in new[] { -.132f, .132f }) Bolt(fittings, new Vector3(x, 1.342f, 1.23f));
            // The left louvres have a 72 mm dark well and real tilted blades.
            Box(fittings, "Cooling well back", new Vector3(-.335f, 1.09f, 1.329f), new Vector3(.13f, .22f, .012f), interior);
            foreach (float x in new[] { -.409f, -.261f }) Box(fittings, "Vent flange", new Vector3(x, 1.09f, 1.247f), new Vector3(.018f, .254f, .032f), steel);
            foreach (float y in new[] { .972f, 1.208f }) Box(fittings, "Vent flange", new Vector3(-.335f, y, 1.247f), new Vector3(.14f, .018f, .032f), steel);
            for (int i = 0; i < 6; i++) Box(fittings, "Vent blade", new Vector3(-.335f, .993f + i * .038f, 1.265f), new Vector3(.129f, .008f, .032f), steel, Quaternion.Euler(-35, 0, 0));
            Box(fittings, "Service cover gasket", new Vector3(.337f, 1.055f, 1.275f), new Vector3(.17f, .26f, .012f), rubber);
            Box(fittings, "Right removable service cover", new Vector3(.337f, 1.055f, 1.26f), new Vector3(.16f, .25f, .019f), steel);
            foreach (float y in new[] { .95f, 1.16f }) Bolt(fittings, new Vector3(.337f, y, 1.247f));
            Box(fittings, "Indicator mounting cover", new Vector3(.337f, 1.267f, 1.266f), new Vector3(.17f, .15f, .022f), steel);
            foreach (float x in new[] { -.426f, .426f }) foreach (float y in new[] { .90f, 1.40f }) Bolt(fittings, new Vector3(x, y, 1.222f));
            var lens = GameObject.Find("Status indicator"); lens.transform.localScale = Vector3.one * .068f; lens.transform.position = new Vector3(.337f, 1.267f, 1.229f);
            var pending = Finish("Emergency red lens", paint, new Color(.35f, .012f, .008f), .08f, .55f, emission: new Color(.26f, .007f, .003f));
            var ready = Finish("Power ready lens", paint, new Color(.035f, .30f, .04f), .08f, .55f, emission: new Color(.03f, .25f, .045f));
            lens.GetComponent<Renderer>().sharedMaterial = pending;
            Ring(fittings, "Protected status lamp housing", new Vector3(.337f, 1.267f, 1.247f), .054f, .034f, .036f, guides);
            Ring(fittings, "Lens retaining rim", new Vector3(.337f, 1.267f, 1.217f), .039f, .034f, .010f, steel);
            foreach (bool horizontal in new[] { false, true }) { var p = Enumerable.Range(0, 13).Select(i => { float a = Mathf.PI * i / 12; float s = Mathf.Cos(a) * .041f; return new Vector3(.337f + (horizontal ? s : 0), 1.267f + (horizontal ? 0 : s), 1.217f - Mathf.Sin(a) * .032f); }).ToArray(); Tube(fittings, "Rounded lens guard", p, .0027f, guides); }
            var serialized = new SerializedObject(puzzle); serialized.FindProperty("readyMaterial").objectReferenceValue = ready;
            var diffuser = GameObject.Find("Compartment diffuser"); diffuser.transform.localScale = Vector3.one; diffuser.transform.position = new Vector3(0, 1.256f, 1.223f);
            diffuser.GetComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(new Vector3(.25f, .008f, .014f));
            var dark = Tint("Well dark diffuser", rubber, new Color(.03f, .035f, .025f));
            var lit = Tint("Well powered diffuser", rubber, new Color(.25f, .23f, .16f), new Color(.6f, .48f, .22f));
            diffuser.GetComponent<Renderer>().sharedMaterial = dark; serialized.FindProperty("litMaterial").objectReferenceValue = lit; serialized.ApplyModifiedPropertiesWithoutUndo();
            var lamp = GameObject.Find("Compartment light").GetComponent<Light>(); lamp.intensity = .3f; lamp.range = .8f; lamp.shadows = LightShadows.None;
        }
        static void Module(string name, string code, string voltage, int bars, Material color)
        {
            var module = GameObject.Find(name).transform; var grab = module.GetComponent<XRGrabInteractable>();
            var oldArt = module.Find("Industrial module shell"); if (oldArt != null) UnityEngine.Object.DestroyImmediate(oldArt.gameObject);
            foreach (var child in module.Cast<Transform>().Where(t => t.name == "Top marking" || t.name == "Art - Energy Cell" || t.name == "Imported twin-cell casing" || t.name == "Body" || t.name.Contains("mark bar") || t.name.Contains("mark dot") || t.name == "VENT code bar").ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
            var art = Group(module, "Industrial module shell");
            Box(art, "Shielded module casing", new Vector3(0, -.015f, 0), new Vector3(.18f, .124f, .25f), color);
            Box(art, "Lid recessed gasket", new Vector3(0, .047f, 0), new Vector3(.169f, .005f, .236f), rubber);
            Box(art, "Bolted folded module lid", new Vector3(0, .051f, 0), new Vector3(.163f, .007f, .226f), color);
            foreach (float x in new[] { -.084f, .084f }) foreach (float z in new[] { -.107f, .107f })
            {
                Box(art, "Folded metal impact corner", new Vector3(x, -.014f, z), new Vector3(.022f, .122f, .028f), guides);
                Box(art, "Corner isolation foot", new Vector3(x * .90f, -.073f, z), new Vector3(.026f, .008f, .025f), rubber);
            }
            foreach (float x in new[] { -.058f, .058f })
            {
                Box(art, "Handle pivot shoe", new Vector3(x, .057f, -.027f), new Vector3(.038f, .012f, .047f), guides);
                Bolt(art, new Vector3(x, .065f, -.027f), Quaternion.Euler(90, 0, 0));
            }
            // Rounded low bridge, still leaving 56 mm clear below its insulated grip.
            Tube(art, "Bent carry handle left", Bend(new Vector3(-.058f,.065f,-.027f),new Vector3(-.070f,.123f,-.027f),new Vector3(-.036f,.123f,-.027f)), .009f, guides);
            Tube(art, "Bent carry handle right", Bend(new Vector3(.058f,.065f,-.027f),new Vector3(.070f,.123f,-.027f),new Vector3(.036f,.123f,-.027f)), .009f, guides);
            Ring(art, "Insulated carry handle", new Vector3(0, .123f, -.027f), .012f, 0, .10f, rubber, Quaternion.Euler(0, 90, 0));
            Box(art, "Rear connector insulating recess", new Vector3(0, -.027f, .126f), new Vector3(.134f, .052f, .007f), rubber);
            foreach (float x in new[] { -.073f, .073f }) Box(art, "Connector protective cheek", new Vector3(x, -.027f, .129f), new Vector3(.016f, .067f, .026f), guides);
            foreach (float y in new[] { -.057f, .003f }) Box(art, "Connector hood edge", new Vector3(0, y, .129f), new Vector3(.14f, .011f, .026f), guides);
            for (int i = 0; i < 8; i++) Box(art, "Recessed terminal", new Vector3(-.049f + i * .014f, -.027f, .131f), new Vector3(.006f, .026f, .003f), contacts);
            Box(art, "Identity plate", new Vector3(0, .055f, .070f), new Vector3(.137f, .002f, .058f), enamel);
            var label = Text(module, "Top marking", new Vector3(0, .0565f, .070f), code + "\n" + voltage, new Vector2(.131f, .052f), .17f, Quaternion.Euler(90, 0, 0));
            label.font = titleFont; label.fontSharedMaterial = FlashlightSetup.LetteringMaterial(titleFont);
            if (bars == 0) Ring(art, "AUX circle key", new Vector3(0, .055f, -.096f), .012f, .008f, .001f, yellow, Quaternion.Euler(90, 0, 0));
            else for (int i = 0; i < bars; i++) Box(art, "Printed code key", new Vector3((i - (bars - 1) * .5f) * .025f, .055f, -.096f), new Vector3(.008f, .001f, .026f), yellow);
            for (int i = 0; i < 4; i++) foreach (float x in new[] { -.0905f, .0905f }) Box(art, "Recessed cooling slit", new Vector3(x, -.02f, -.055f + i * .036f), new Vector3(.001f, .065f, .004f), interior);
            foreach (float x in new[] { -.064f, .064f }) foreach (float z in new[] { -.083f, .093f }) Bolt(art, new Vector3(x, .057f, z), Quaternion.Euler(90, 0, 0));
            var box = module.GetComponent<BoxCollider>(); box.center = new Vector3(0, -.015f, 0); box.size = new Vector3(.18f, .124f, .25f);
            var handleCollider = module.GetComponents<CapsuleCollider>().FirstOrDefault(); if (handleCollider == null) handleCollider = module.gameObject.AddComponent<CapsuleCollider>();
            handleCollider.direction = 0; handleCollider.center = new Vector3(0, .123f, -.027f); handleCollider.radius = .012f; handleCollider.height = .14f;
            if (!grab.colliders.Contains(box)) grab.colliders.Add(box);
            if (!grab.colliders.Contains(handleCollider)) grab.colliders.Add(handleCollider);
            var snap = module.Find("Model grip pose"); snap.localPosition = Vector3.zero; snap.localRotation = Quaternion.identity; grab.attachTransform = snap; grab.useDynamicAttach = false;
            var grip = module.GetComponent<PowerModuleHandle>(); if (grip == null) grip = module.gameObject.AddComponent<PowerModuleHandle>();
            var feedback = module.GetComponent<HandHoverFeedback>() ?? module.gameObject.AddComponent<HandHoverFeedback>();
            feedback.interactable = module.GetComponent<XRGrabInteractable>();
            foreach (var t in module.Cast<Transform>().Where(t => t.name == "Left handle contact" || t.name == "Right handle contact" || t.name == "Top marking").ToArray())
                if (t.name != "Top marking" || t.GetComponent<TMP_Text>() == null) UnityEngine.Object.DestroyImmediate(t.gameObject);
            var left = module.Find("Left handle contact") ?? Group(module, "Left handle contact"); var right = module.Find("Right handle contact") ?? Group(module, "Right handle contact");
            // Approach from above: forearm and thumb stay outside the lid, with the palm
            // 31 mm above the handle axis. Mirror the wrist roll for the two gloves.
            left.localPosition = right.localPosition = new Vector3(0, .154f, -.027f);
            left.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, 90);
            right.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, -90);
            grip.leftContact = left; grip.rightContact = right;
            var general = module.GetComponent<XRGeneralGrabTransformer>() ?? module.gameObject.AddComponent<XRGeneralGrabTransformer>();
            grab.addDefaultGrabTransformers = false; grab.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { general, grip };
            Batch(art, code + " shell"); EditorUtility.SetDirty(grab);
        }
        static void Cart(TMP_Text label)
        {
            var cart = GameObject.Find("Worn service work cart");
            cart.GetComponent<Renderer>().sharedMaterial = Finish("Cart worn painted frame", Mat("PH tool_cart"), new Color(.48f, .66f, .52f), .45f, .21f, .28f, true);
            var filter = cart.GetComponent<MeshFilter>(); var source = filter.sharedMesh; var v = source.vertices; var triangles = source.triangles; var keep = new List<int>();
            // Replace the imported horizontal sheet rather than z-fighting with an added deck.
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = filter.transform.TransformPoint(v[triangles[i]]); var b = filter.transform.TransformPoint(v[triangles[i+1]]); var c = filter.transform.TransformPoint(v[triangles[i+2]]); var p = (a+b+c)/3;
                bool deckFace = Mathf.Abs(a.y-.810f)<.001f && Mathf.Abs(b.y-.810f)<.001f && Mathf.Abs(c.y-.810f)<.001f && Mathf.Abs(p.x)<.48f && p.z>.60f && p.z<1.12f;
                if (!deckFace) keep.AddRange(new[] { triangles[i],triangles[i+1],triangles[i+2] });
            }
            if (keep.Count != triangles.Length) filter.sharedMesh = TransmitterSetup.SaveMesh("Cart frame without replaced deck", StructuralFinishPass.Compact(source, keep), Folder);
            Box(fittings, "Diamond plate cart deck", new Vector3(0, .806f, .87f), new Vector3(.94f, .008f, .47f), deck);
            foreach (float x in new[] { -.29f, .29f })
            {
                Box(fittings, "Recessed module cradle", new Vector3(x, .806f, .83f), new Vector3(.312f, .008f, .236f), interior);
                foreach (float z in new[] { -.060f, .060f }) Box(fittings, "Cradle isolation runner", new Vector3(x, .8104f, .83f + z), new Vector3(.264f, .0008f, .028f), rubber);
                foreach (float dx in new[] { -.15f, .15f }) Box(fittings, "Cradle end stop", new Vector3(x + dx, .826f, .83f), new Vector3(.012f, .024f, .236f), guides);
                foreach (float dz in new[] { -.114f, .114f }) Box(fittings, "Cradle keeper", new Vector3(x, .825f, .83f + dz), new Vector3(.296f, .022f, .011f), guides);
                foreach (float dx in new[] { -.135f, .135f }) foreach (float dz in new[] { -.10f, .10f }) Bolt(fittings, new Vector3(x + dx, .82f, .83f + dz), Quaternion.Euler(90, 0, 0));
            }
            foreach (float x in new[] { -.445f, .445f }) foreach (float z in new[] { .655f, 1.065f }) { Box(fittings, "Cart folded corner gusset", new Vector3(x, .822f, z), new Vector3(.052f, .027f, .052f), guides); Bolt(fittings, new Vector3(x, .840f, z), Quaternion.Euler(90, 0, 0)); }
            var go = GameObject.Find("Return modules button"); go.transform.localScale = Vector3.one; go.transform.rotation = Quaternion.Euler(90, 0, 0);
            go.transform.position = new Vector3(-.075f, .848f, .69f);
            var obsoleteMount = go.transform.Find("Return text mount"); if (obsoleteMount != null) UnityEngine.Object.DestroyImmediate(obsoleteMount.gameObject);
            go.GetComponent<MeshFilter>().sharedMesh = TransmitterSetup.RingMesh(.029f, 0, .025f); go.GetComponent<Renderer>().sharedMaterial = yellow;
            var col = go.GetComponent<BoxCollider>(); col.center = Vector3.zero; col.size = new Vector3(.068f, .068f, .038f);
            Box(fittings, "Return common mounting plate", new Vector3(0, .823f, .69f), new Vector3(.28f, .021f, .117f), guides);
            Ring(fittings, "Return switch bezel", new Vector3(-.075f, .838f, .69f), .039f, .030f, .012f, rubber, Quaternion.Euler(90, 0, 0));
            Box(fittings, "Return ivory engraved plate", new Vector3(.046f, .836f, .69f), new Vector3(.142f, .005f, .068f), ivory);
            PlaceText(label, root, new Vector3(.046f, .84f, .69f), new Vector2(.135f, .057f), .22f, Quaternion.Euler(90, 0, 0)); label.text = "ВОЗВРАТ"; label.color = new Color(.055f, .05f, .04f);
            foreach (float x in new[] { -.125f, .125f }) foreach (float z in new[] { .643f, .737f }) Bolt(fittings, new Vector3(x, .836f, z), Quaternion.Euler(90, 0, 0));
        }
        static void SideBlock()
        {
            foreach (float y in new[] { .983f, 1.252f }) Box(fittings, "Breaker mounting angle", new Vector3(.51f, y, 1.408f), new Vector3(.20f, .036f, .064f), steel);
            Box(fittings, "Side breaker enclosure", new Vector3(.638f, 1.117f, 1.415f), new Vector3(.24f, .34f, .16f), paint);
            Box(fittings, "Breaker lid seal", new Vector3(.638f, 1.117f, 1.327f), new Vector3(.223f, .323f, .007f), rubber);
            foreach (float x in new[] { .540f, .736f }) Box(fittings, "Folded breaker cover edge", new Vector3(x, 1.117f, 1.315f), new Vector3(.016f, .314f, .020f), steel);
            foreach (float y in new[] { .968f, 1.268f }) Box(fittings, "Breaker lid return lip", new Vector3(.638f, y, 1.315f), new Vector3(.20f, .016f, .020f), steel);
            Box(fittings, "Breaker recessed sealed face", new Vector3(.638f, 1.117f, 1.322f), new Vector3(.18f, .284f, .004f), interior);
            // Passive covered breaker bank; no selectable handles or new repair steps.
            for (int row = 0; row < 3; row++) for (int i = 0; i < 4; i++)
            {
                var p = new Vector3(.574f + i * .043f, 1.035f + row * .075f, 1.316f);
                Box(fittings, "Recessed breaker casing", p, new Vector3(.033f, .051f, .010f), ivory);
                Box(fittings, "Covered breaker lever", p + new Vector3(0, -.005f, -.006f), new Vector3(.017f, .015f, .006f), rubber);
            }
            foreach (float y in new[] { 1.073f, 1.148f }) Box(fittings, "Breaker bank division", new Vector3(.638f, y, 1.31f), new Vector3(.179f, .009f, .018f), guides);
            foreach (float x in new[] { .55f, .724f }) foreach (float y in new[] { .98f, 1.254f }) Bolt(fittings, new Vector3(x, y, 1.312f));
            foreach (float x in new[] { .58f, .66f })
            {
                Ring(fittings, "Breaker cable gland", new Vector3(x, .938f, 1.425f), .024f, .012f, .026f, steel, Quaternion.Euler(90, 0, 0));
                Tube(fittings, "Curved protected cable entry", Bend(new Vector3(x,.93f,1.425f),new Vector3(x,.72f,1.425f),new Vector3(.41f,.72f,1.425f)), .010f, rubber);
                Ring(fittings, "Conduit retaining collar", new Vector3(x, .899f, 1.425f), .014f, .010f, .025f, guides, Quaternion.Euler(90, 0, 0));
            }
            Box(fittings, "Breaker identity plate", new Vector3(.638f, 1.298f, 1.333f), new Vector3(.23f, .052f, .015f), rubber);
            Text(root, "Breaker service label", new Vector3(.638f, 1.298f, 1.323f), "АВАРИЙНАЯ ЦЕПЬ / 12 В", new Vector2(.22f, .044f), .13f);
        }
        static void State(TMP_Text screen)
        {
            Box(fittings, "Diagnostic display rear shell", new Vector3(0, 1.521f, 1.341f), new Vector3(.84f, .228f, .105f), paint);
            var glass = Finish("Diagnostic smoked glass", paint, new Color(.008f, .010f, .008f), .1f, .16f);
            Box(fittings, "Display recessed glass", new Vector3(0, 1.521f, 1.284f), new Vector3(.778f, .171f, .008f), glass);
            foreach (float x in new[] { -.397f, .397f }) Box(fittings, "Machined display upright", new Vector3(x, 1.521f, 1.274f), new Vector3(.035f, .212f, .025f), steel);
            foreach (float y in new[] { 1.423f, 1.619f }) Box(fittings, "Machined display edge", new Vector3(0, y, 1.274f), new Vector3(.80f, .017f, .025f), guides);
            foreach (float x in new[] { -.397f, .397f }) foreach (float y in new[] { 1.437f, 1.605f }) Bolt(fittings, new Vector3(x, y, 1.258f));
            PlaceText(screen, root, new Vector3(.067f, 1.548f, 1.273f), new Vector2(.60f, .060f), .40f, display: true);
            screen.font = titleFont; screen.enableAutoSizing = false; screen.textWrappingMode = TextWrappingModes.NoWrap; screen.alignment = TextAlignmentOptions.MidlineLeft;
            var textPath = Folder + "/Power diagnostic title lettering.mat"; var textMat = AssetDatabase.LoadAssetAtPath<Material>(textPath);
            if (textMat == null) { textMat = new Material(titleFont.material); AssetDatabase.CreateAsset(textMat, textPath); }
            textMat.SetColor("_FaceColor", Color.white); textMat.SetFloat("_OutlineWidth", 0); textMat.DisableKeyword("GLOW_ON"); screen.fontSharedMaterial = textMat;
            var detail = Text(root, "Power diagnostic caption", new Vector3(.067f, 1.485f, 1.273f), "", new Vector2(.60f, .042f), .34f);
            detail.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Powered display lettering.mat"); detail.alignment = TextAlignmentOptions.MidlineLeft; detail.textWrappingMode = TextWrappingModes.NoWrap; detail.enableAutoSizing = false;
            var go = Group(root, "Emergency task lamp state").gameObject; go.SetActive(false);
            var state = go.AddComponent<PowerEquipmentState>(); state.puzzle = puzzle; state.screen = screen; state.detail = detail;
            UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>().powerDisplay = state;
            var warning = Group(root, "Industrial warning pictogram", new Vector3(-.321f, 1.521f, 1.273f));
            var success = Group(root, "Industrial ready pictogram", warning.localPosition);
            Material Icon(string name, Color color) { var path = Folder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); } m.SetColor("_BaseColor", color); return m; }
            var amber = Icon("Power amber pictogram", new Color(.95f, .58f, .14f)); var green = Icon("Power ready pictogram", new Color(.47f, .78f, .55f));
            Tube(warning, "Warning triangle", new[] { new Vector3(0,.046f,0), new Vector3(-.048f,-.037f,0), new Vector3(.048f,-.037f,0), new Vector3(0,.046f,0) }, .0035f, amber);
            Box(warning, "Warning stroke", new Vector3(0,.007f,0), new Vector3(.006f,.03f,.001f), amber);
            Box(warning, "Warning dot", new Vector3(0,-.019f,0), new Vector3(.006f,.006f,.001f), amber);
            Tube(success, "Ready circle", Enumerable.Range(0,33).Select(i=>new Vector3(Mathf.Cos(i*Mathf.PI/16)*.046f,Mathf.Sin(i*Mathf.PI/16)*.046f,0)).ToArray(), .003f, green);
            Tube(success, "Ready check", new[] { new Vector3(-.024f,0,0),new Vector3(-.005f,-.018f,0),new Vector3(.026f,.024f,0) }, .004f, green);
            Batch(warning, "Warning pictogram"); Batch(success, "Ready pictogram"); state.warningIcon = warning.gameObject; state.successIcon = success.gameObject;
            state.socket = new SerializedObject(puzzle).FindProperty("socket").objectReferenceValue as UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor;
            var lamp = Group(go.transform, "Power bay task light", new Vector3(-.35f, 1.33f, 1.11f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot; lamp.spotAngle = 80; lamp.innerSpotAngle = 45; lamp.range = .95f; lamp.color = new Color(1, .79f, .56f); lamp.shadows = LightShadows.None;
            state.emergencyIntensity = .075f; state.poweredIntensity = .38f;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(.2f, -.35f, .19f)); state.taskLight = lamp;
            var lampRoot = Group(fittings, "Task lamp bracket", new Vector3(-.35f, 1.33f, 1.11f));
            lampRoot.rotation = lamp.transform.rotation; Ring(lampRoot, "Metal lamp shade", Vector3.zero, .034f, .027f, .07f, guides);
            Ring(lampRoot, "Reflector retaining rim", new Vector3(0,0,.034f), .036f, .029f, .012f, steel);
            Ring(lampRoot, "Polished reflector", new Vector3(0,0,.021f), .027f, .016f, .016f, guides);
            var lens = Finish("Emergency task lamp lens", glass, new Color(.65f, .52f, .29f), 0, .35f, emission: new Color(.45f,.32f,.15f));
            Ring(lampRoot, "Task lamp lens", new Vector3(0, 0, .024f), .015f, 0, .006f, lens);
            Box(fittings, "Task lamp mounting shoe", new Vector3(-.35f, 1.34f, 1.245f), new Vector3(.06f, .065f, .018f), guides);
            Tube(fittings, "Curved task lamp support", Bend(new Vector3(-.35f,1.34f,1.232f),new Vector3(-.39f,1.35f,1.14f),new Vector3(-.35f,1.33f,1.11f)), .007f, guides);
            go.SetActive(true); state.Preview(false);
        }
    }
}
