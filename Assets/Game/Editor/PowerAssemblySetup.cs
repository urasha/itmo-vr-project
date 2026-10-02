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
        static Material paint, steel, rubber, deck, greenPaint, yellow, contacts;
        static TMP_FontAsset font;
        static Transform root, fittings;
        static PowerStationPuzzle puzzle;
        static Transform Group(Transform p, string name, Vector3 position = default)
        { var t = new GameObject(name).transform; t.SetParent(p, false); t.localPosition = position; return t; }
        static Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + n + ".mat");
        static Material Tint(string name, Material source, Color color, Color emission = default)
        {
            var path = Folder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_BumpScale", .4f); m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = emission.maxColorComponent > 0 ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (emission.maxColorComponent > 0) m.SetTexture("_EmissionMap", null);
            if (emission.maxColorComponent > 0) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m); return m;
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
            paint = Mat("PBR Blue Painted Metal"); steel = Mat("PBR Worn Service Panel"); rubber = Mat("PBR Dark Rubber"); deck = Mat("PBR Diamond Steel");
            greenPaint = Tint("Cart maintenance green", paint, new Color(.32f, .48f, .37f)); yellow = Tint("Power hazard enamel", steel, new Color(.71f, .44f, .09f));
            contacts = Tint("Power copper contacts", steel, new Color(.57f, .36f, .17f));
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Game/Art/Fonts/Play Cyrillic SDF.asset");
            puzzle = UnityEngine.Object.FindFirstObjectByType<PowerStationPuzzle>(); var station = puzzle.transform;
            var marking = GameObject.Find("Socket marking PWR").GetComponent<TMP_Text>(); marking.transform.SetParent(station, true);
            var screen = UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>().message; screen.transform.SetParent(station, true);
            var returnLabel = GameObject.Find("Return button marking").GetComponent<TMP_Text>(); returnLabel.transform.SetParent(station, true);
            var old = GameObject.Find(RootName); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            ClearLegacy(station);
            root = Group(station, RootName); fittings = Group(root, "Static equipment fittings");
            Cabinet(marking); Module("PWR module - correct", "PWR-II", "ШИНА / 24 В", 2, paint);
            Module("AUX module - incorrect", "AUX-O", "РЕЗЕРВ / 12 В", 0, greenPaint);
            Module("VENT module - incorrect", "VENT-III", "ВЕНТ / 48 В", 3, yellow);
            Cart(returnLabel); SideBlock(); State(screen); Batch(fittings, "Power fittings");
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
            var titleBacking = title.GetComponentsInChildren<MeshRenderer>().First(r => r.GetComponent<TextMeshPro>() == null);
            titleBacking.sharedMaterial = Tint("Engraved black enamel", steel, new Color(.20f, .22f, .19f));
            foreach (float x in new[] { -.395f, .395f }) foreach (float y in new[] { 1.685f, 1.855f }) Bolt(fittings, new Vector3(x, y, 1.175f));
            Box(fittings, "Folded rear enclosure", new Vector3(0, 1.3f, 1.48f), new Vector3(.96f, .93f, .035f), paint);
            foreach (float x in new[] { -.465f, .465f }) Box(fittings, "Deep enclosure side", new Vector3(x, 1.3f, 1.36f), new Vector3(.03f, .93f, .25f), paint);
            foreach (float y in new[] { .84f, 1.765f }) Box(fittings, "Enclosure seam rail", new Vector3(0, y, 1.355f), new Vector3(.94f, .032f, .27f), steel);
            Box(fittings, "Mounting support shroud", new Vector3(0, .52f, 1.425f), new Vector3(.86f, .62f, .12f), paint);
            foreach (float x in new[] { -.36f, .36f }) Box(fittings, "Support folded channel", new Vector3(x, .49f, 1.354f), new Vector3(.05f, .55f, .024f), steel);
            // Solid bottom, back and side liners enclose the well, outside the module sweep.
            Box(fittings, "PWR well back", new Vector3(0, 1.10f, 1.36f), new Vector3(.29f, .34f, .016f), rubber);
            foreach (float x in new[] { -.151f, .151f }) Box(fittings, "PWR well side liner", new Vector3(x, 1.10f, 1.27f), new Vector3(.012f, .35f, .18f), steel);
            foreach (float y in new[] { .935f, 1.277f }) Box(fittings, "PWR well horizontal liner", new Vector3(0, y, 1.27f), new Vector3(.30f, .012f, .18f), steel);
            foreach (float x in new[] { -.106f, .106f }) Box(fittings, "Module insertion guide", new Vector3(x, .961f, 1.253f), new Vector3(.017f, .028f, .17f), steel);
            Box(fittings, "Female contact block", new Vector3(0, 1.039f, 1.341f), new Vector3(.122f, .052f, .022f), paint);
            for (int i = 0; i < 8; i++) Box(fittings, "Contact socket", new Vector3(-.049f + i * .014f, 1.039f, 1.327f), new Vector3(.007f, .028f, .006f), contacts);
            foreach (float x in new[] { -.19f, .19f }) Box(fittings, "Machined socket jamb", new Vector3(x, 1.10f, 1.219f), new Vector3(.065f, .39f, .04f), paint);
            foreach (float y in new[] { .912f, 1.29f }) Box(fittings, "Socket flange", new Vector3(0, y, 1.219f), new Vector3(.43f, .035f, .04f), steel);
            foreach (float x in new[] { -.191f, .191f }) for (int i = 0; i < 6; i++)
                Box(fittings, "Socket caution inlay", new Vector3(x, .954f + i * .053f, 1.197f), new Vector3(.035f, .014f, .004f), yellow, Quaternion.Euler(0, 0, -25));
            foreach (float x in new[] { -.191f, .191f }) foreach (float y in new[] { .917f, 1.284f }) Bolt(fittings, new Vector3(x, y, 1.192f));
            Box(fittings, "Socket code plate", new Vector3(0, 1.343f, 1.24f), new Vector3(.31f, .067f, .028f), rubber);
            PlaceText(marking, root, new Vector3(0, 1.343f, 1.224f), new Vector2(.28f, .055f), .38f); marking.text = "PWR-II  |  24 В";
            // The left louvres have a 72 mm dark well and real tilted blades.
            Box(fittings, "Cooling well back", new Vector3(-.335f, 1.09f, 1.329f), new Vector3(.13f, .22f, .012f), rubber);
            foreach (float x in new[] { -.409f, -.261f }) Box(fittings, "Vent flange", new Vector3(x, 1.09f, 1.247f), new Vector3(.018f, .254f, .032f), steel);
            foreach (float y in new[] { .972f, 1.208f }) Box(fittings, "Vent flange", new Vector3(-.335f, y, 1.247f), new Vector3(.14f, .018f, .032f), steel);
            for (int i = 0; i < 6; i++) Box(fittings, "Vent blade", new Vector3(-.335f, .993f + i * .038f, 1.265f), new Vector3(.129f, .008f, .032f), steel, Quaternion.Euler(-35, 0, 0));
            Box(fittings, "Right service cover", new Vector3(.337f, 1.055f, 1.263f), new Vector3(.16f, .25f, .028f), paint);
            Box(fittings, "Indicator mounting cover", new Vector3(.337f, 1.267f, 1.266f), new Vector3(.17f, .15f, .022f), paint);
            Box(fittings, "Socket upper service fascia", new Vector3(0, 1.39f, 1.261f), new Vector3(.90f, .102f, .02f), steel);
            foreach (float x in new[] { -.426f, .426f }) foreach (float y in new[] { .90f, 1.40f }) Bolt(fittings, new Vector3(x, y, 1.222f));
            var lens = GameObject.Find("Status indicator"); lens.transform.localScale = Vector3.one * .068f; lens.transform.position = new Vector3(.337f, 1.267f, 1.229f);
            var pending = Tint("Emergency red lens", rubber, new Color(.48f, .015f, .01f), new Color(.7f, .012f, .007f));
            var ready = Tint("Power ready lens", rubber, new Color(.06f, .37f, .07f), new Color(.08f, .6f, .10f));
            lens.GetComponent<Renderer>().sharedMaterial = pending;
            Ring(fittings, "Protected status lamp housing", new Vector3(.337f, 1.267f, 1.247f), .054f, .034f, .036f, steel);
            foreach (float x in new[] { -.018f, .018f }) Box(fittings, "Lamp guard upright", new Vector3(.337f + x, 1.267f, 1.190f), new Vector3(.004f, .08f, .007f), steel);
            Box(fittings, "Lamp guard crossbar", new Vector3(.337f, 1.267f, 1.188f), new Vector3(.08f, .004f, .007f), steel);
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
            Box(art, "Shielded module casing", new Vector3(0, -.007f, 0), new Vector3(.18f, .14f, .25f), color);
            Box(art, "Bolted module lid", new Vector3(0, .066f, 0), new Vector3(.16f, .009f, .224f), steel);
            foreach (float x in new[] { -.085f, .085f }) Box(art, "Impact corner rail", new Vector3(x, -.008f, 0), new Vector3(.017f, .14f, .24f), rubber);
            foreach (float x in new[] { -.058f, .058f })
            {
                Box(art, "Handle attachment", new Vector3(x, .098f, -.027f), new Vector3(.019f, .067f, .027f), steel);
                Bolt(art, new Vector3(x, .132f, -.027f), Quaternion.Euler(90, 0, 0));
            }
            // Solid tube along X, with an 80 mm gap over the lid for gloved fingers.
            Ring(art, "Insulated carry handle", new Vector3(0, .145f, -.027f), .014f, 0, .133f, rubber, Quaternion.Euler(0, 90, 0));
            Box(art, "Rear contact guard", new Vector3(0, -.014f, .130f), new Vector3(.139f, .062f, .016f), rubber);
            for (int i = 0; i < 8; i++) Box(art, "Recessed terminal", new Vector3(-.049f + i * .014f, -.014f, .139f), new Vector3(.008f, .032f, .006f), contacts);
            Box(art, "Identity plate", new Vector3(0, .073f, .065f), new Vector3(.139f, .003f, .056f), rubber);
            Text(module, "Top marking", new Vector3(0, .0755f, .065f), code + "\n" + voltage, new Vector2(.135f, .053f), .15f, Quaternion.Euler(90, 0, 0));
            if (bars == 0) Ring(art, "AUX circle key", new Vector3(0, .073f, -.096f), .012f, .008f, .003f, yellow, Quaternion.Euler(90, 0, 0));
            else for (int i = 0; i < bars; i++) Box(art, "Raised code key", new Vector3((i - (bars - 1) * .5f) * .025f, .075f, -.096f), new Vector3(.008f, .006f, .03f), yellow);
            for (int i = 0; i < 5; i++) foreach (float x in new[] { -.092f, .092f }) Box(art, "Cooling end rib", new Vector3(x, -.012f, -.075f + i * .034f), new Vector3(.009f, .087f, .007f), steel);
            foreach (float x in new[] { -.064f, .064f }) foreach (float z in new[] { -.083f, .083f }) Bolt(art, new Vector3(x, .073f, z), Quaternion.Euler(90, 0, 0));
            var box = module.GetComponent<BoxCollider>(); box.center = new Vector3(0, -.007f, 0); box.size = new Vector3(.18f, .14f, .25f);
            var handleCollider = module.GetComponents<CapsuleCollider>().FirstOrDefault(); if (handleCollider == null) handleCollider = module.gameObject.AddComponent<CapsuleCollider>();
            handleCollider.direction = 0; handleCollider.center = new Vector3(0, .145f, -.027f); handleCollider.radius = .014f; handleCollider.height = .14f;
            if (!grab.colliders.Contains(box)) grab.colliders.Add(box);
            if (!grab.colliders.Contains(handleCollider)) grab.colliders.Add(handleCollider);
            var snap = module.Find("Model grip pose"); snap.localPosition = Vector3.zero; snap.localRotation = Quaternion.identity; grab.attachTransform = snap; grab.useDynamicAttach = false;
            var grip = module.GetComponent<PowerModuleHandle>(); if (grip == null) grip = module.gameObject.AddComponent<PowerModuleHandle>();
            foreach (var t in module.Cast<Transform>().Where(t => t.name == "Left handle contact" || t.name == "Right handle contact" || t.name == "Top marking").ToArray())
                if (t.name != "Top marking" || t.GetComponent<TMP_Text>() == null) UnityEngine.Object.DestroyImmediate(t.gameObject);
            var left = module.Find("Left handle contact") ?? Group(module, "Left handle contact"); var right = module.Find("Right handle contact") ?? Group(module, "Right handle contact");
            // Approach from above: forearm and thumb stay outside the lid, with the palm
            // 31 mm above the handle axis. Mirror the wrist roll for the two gloves.
            left.localPosition = right.localPosition = new Vector3(0, .176f, -.027f);
            left.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, 90);
            right.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, -90);
            grip.leftContact = left; grip.rightContact = right;
            var general = module.GetComponent<XRGeneralGrabTransformer>() ?? module.gameObject.AddComponent<XRGeneralGrabTransformer>();
            grab.addDefaultGrabTransformers = false; grab.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { general, grip };
            Batch(art, code + " shell"); EditorUtility.SetDirty(grab);
        }
        static void Cart(TMP_Text label)
        {
            var cart = GameObject.Find("Worn service work cart"); cart.GetComponent<Renderer>().sharedMaterial = greenPaint;
            Box(fittings, "Diamond plate cart deck", new Vector3(0, .806f, .87f), new Vector3(.94f, .008f, .47f), deck);
            foreach (float x in new[] { -.29f, .29f })
            {
                Box(fittings, "Recessed module cradle", new Vector3(x, .806f, .83f), new Vector3(.236f, .008f, .284f), steel);
                Box(fittings, "Cradle isolator", new Vector3(x, .8104f, .83f), new Vector3(.192f, .0008f, .244f), rubber);
                foreach (float dx in new[] { -.115f, .115f }) Box(fittings, "Cradle keeper", new Vector3(x + dx, .828f, .83f), new Vector3(.014f, .023f, .284f), greenPaint);
                foreach (float dz in new[] { -.142f, .142f }) Box(fittings, "Cradle end stop", new Vector3(x, .828f, .83f + dz), new Vector3(.224f, .023f, .014f), greenPaint);
            }
            var go = GameObject.Find("Return modules button"); go.transform.localScale = Vector3.one; go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var obsoleteMount = go.transform.Find("Return text mount"); if (obsoleteMount != null) UnityEngine.Object.DestroyImmediate(obsoleteMount.gameObject);
            go.GetComponent<MeshFilter>().sharedMesh = TransmitterSetup.RingMesh(.029f, 0, .025f); go.GetComponent<Renderer>().sharedMaterial = yellow;
            var col = go.GetComponent<BoxCollider>(); col.center = Vector3.zero; col.size = new Vector3(.068f, .068f, .038f);
            Box(fittings, "Return recessed button mount", new Vector3(0, .820f, .73f), new Vector3(.18f, .018f, .103f), steel);
            Ring(fittings, "Return switch bezel", new Vector3(0, .833f, .73f), .039f, .030f, .012f, rubber, Quaternion.Euler(90, 0, 0));
            Box(fittings, "Return engraved plate", new Vector3(0, .832f, .634f), new Vector3(.17f, .008f, .06f), rubber);
            PlaceText(label, root, new Vector3(0, .837f, .634f), new Vector2(.16f, .049f), .22f, Quaternion.Euler(90, 0, 0)); label.text = "ВОЗВРАТ";
        }
        static void SideBlock()
        {
            foreach (float y in new[] { .983f, 1.252f }) Box(fittings, "Breaker mounting angle", new Vector3(.51f, y, 1.408f), new Vector3(.20f, .036f, .064f), steel);
            Box(fittings, "Side breaker enclosure", new Vector3(.638f, 1.117f, 1.415f), new Vector3(.24f, .34f, .16f), paint);
            Box(fittings, "Bolted breaker lid", new Vector3(.638f, 1.117f, 1.327f), new Vector3(.214f, .314f, .018f), steel);
            for (int row = 0; row < 3; row++) for (int i = 0; i < 4; i++)
                Box(fittings, "Guarded breaker", new Vector3(.574f + i * .043f, 1.02f + row * .08f, 1.309f), new Vector3(.027f, .044f, .026f), row == 0 && i == 3 ? yellow : rubber);
            foreach (float x in new[] { .55f, .724f }) foreach (float y in new[] { .98f, 1.254f }) Bolt(fittings, new Vector3(x, y, 1.312f));
            foreach (float x in new[] { .58f, .66f })
            {
                Ring(fittings, "Breaker cable gland", new Vector3(x, .938f, 1.425f), .024f, .012f, .026f, steel, Quaternion.Euler(90, 0, 0));
                Box(fittings, "Protected vertical conduit", new Vector3(x, .825f, 1.425f), new Vector3(.023f, .23f, .023f), rubber);
                Box(fittings, "Cable routing channel", new Vector3((x + .4f) / 2, .713f, 1.425f), new Vector3(x - .4f + .02f, .023f, .023f), rubber);
            }
            Box(fittings, "Breaker identity plate", new Vector3(.638f, 1.298f, 1.333f), new Vector3(.23f, .052f, .015f), rubber);
            Text(root, "Breaker service label", new Vector3(.638f, 1.298f, 1.323f), "АВАР. / ШИНА", new Vector2(.22f, .044f), .18f);
        }
        static void State(TMP_Text screen)
        {
            Box(fittings, "Diagnostic display housing", new Vector3(0, 1.538f, 1.341f), new Vector3(.84f, .214f, .10f), paint);
            var glass = Tint("Diagnostic smoked glass", AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Transmitter/Display dark glass.mat"), new Color(.009f, .012f, .010f));
            Box(fittings, "Display recessed glass", new Vector3(0, 1.538f, 1.283f), new Vector3(.75f, .169f, .014f), glass);
            PlaceText(screen, root, new Vector3(0, 1.538f, 1.274f), new Vector2(.73f, .153f), .50f, display: true);
            var go = Group(root, "Emergency task lamp state").gameObject; go.SetActive(false);
            var state = go.AddComponent<PowerEquipmentState>(); state.puzzle = puzzle; state.screen = screen;
            state.socket = new SerializedObject(puzzle).FindProperty("socket").objectReferenceValue as UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor;
            var lamp = Group(go.transform, "Power bay task light", new Vector3(-.35f, 1.33f, 1.11f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot; lamp.spotAngle = 80; lamp.innerSpotAngle = 40; lamp.range = .85f; lamp.color = new Color(1, .77f, .48f); lamp.shadows = LightShadows.None;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(.2f, -.35f, .19f)); state.taskLight = lamp;
            var lampRoot = Group(fittings, "Task lamp bracket", new Vector3(-.35f, 1.33f, 1.11f));
            lampRoot.rotation = lamp.transform.rotation; Ring(lampRoot, "Metal lamp shade", Vector3.zero, .034f, .024f, .07f, steel);
            var lens = Tint("Emergency task lamp lens", glass, new Color(.34f, .27f, .15f), new Color(.40f, .29f, .12f));
            Ring(lampRoot, "Task lamp lens", new Vector3(0, 0, .033f), .023f, 0, .006f, lens);
            Box(fittings, "Task lamp mount arm", new Vector3(-.35f, 1.34f, 1.202f), new Vector3(.024f, .022f, .15f), steel);
            go.SetActive(true); state.Preview(false);
        }
    }
}
