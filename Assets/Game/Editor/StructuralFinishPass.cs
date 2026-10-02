using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LastSignal.Game.Editor
{
    /// <summary>Owns the remaining structural replacements. Original gameplay objects retain their identities.</summary>
    public static class StructuralFinishPass
    {
        const string RootName = "Station structural finish";
        const string Folder = "Assets/Game/Art/Meshes/Structure";
        static Transform root;
        static Material paint, steel, rubber, deck;
        static readonly List<string> audit = new();

        [MenuItem("Last Signal/Models/Finish Structure and Workbench")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode first.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); audit.Clear();
            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            root = new GameObject(RootName).transform;
            paint = Mat("PBR Blue Painted Metal"); steel = Mat("PBR Worn Service Panel");
            rubber = Mat("PBR Dark Rubber"); deck = Mat("PBR Diamond Steel");
            var hull = GameObject.Find("Pressure hull and modular cladding").transform;
            // Subtract the exact authored triangles, rather than clipping unrelated geometry by bounding boxes.
            var replacedNames = new HashSet<string> { "Hull stiffener", "Deck structural leg", "Overhead transverse rib",
                "Upper cable trunk", "Cable trunk clamp", "Sealed pressure door", "Door seam", "Console warning inlay" };
            var replaced = hull.GetComponentsInChildren<MeshRenderer>().Where(r => replacedNames.Contains(r.name)).ToList();
            var south = hull.Find("South pressure wall").GetComponent<MeshRenderer>();
            replaced.Add(south);
            var cutPanels = hull.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "End wall cassette"
                && r.transform.position.z < -7 && r.bounds.min.x < -.10f && r.bounds.max.x > -1.90f && r.bounds.min.y < 2.52f).ToArray();
            replaced.AddRange(cutPanels);
            RemoveExactTriangles(hull, replaced);
            foreach (var marker in replaced) marker.enabled = false;
            foreach (var leg in replaced.Where(r => r.name == "Deck structural leg")) Column(leg.transform.position, 2.38f, .18f, .18f, true);
            foreach (var upright in replaced.Where(r => r.name == "Hull stiffener")) Column(upright.transform.position, 5.25f, .14f, .12f, false);
            foreach (var beam in replaced.Where(r => r.name == "Overhead transverse rib")) CeilingBeam(beam.transform.position);
            foreach (var trunk in replaced.Where(r => r.name == "Upper cable trunk")) CableTrunk(trunk.transform.position);
            PressureDoor(south, cutPanels);
            Workbench(); Plumbing(); Batch();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Artifacts/StructuralFinish");
            File.WriteAllLines("Artifacts/StructuralFinish/apply.txt", audit);
            Debug.Log("[Last Signal] Structural finish saved. " + string.Join("; ", audit));
            if (GameObject.Find("Station surface depth") != null) SurfaceDepthPass.Apply();
            if (GameObject.Find(PowerAssemblySetup.RootName) != null) PowerAssemblySetup.Apply();
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + name + ".mat")
            ?? throw new InvalidOperationException("Missing " + name);
        static GameObject Part(string name, Vector3 p, Mesh mesh, Material material, Quaternion? rotation = null)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.position = p;
            go.isStatic = true;
            go.transform.rotation = rotation ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
        static GameObject Box(string name, Vector3 p, Vector3 size, Material material, Quaternion? rotation = null)
            => Part(name, p, LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size), material, rotation);

        static void Column(Vector3 p, float height, float width, float depth, bool platform)
        {
            // I section fits inside the retained collision envelope; flanges meet real base and head plates.
            float flange = .018f;
            foreach (float z in new[] { -depth / 2 + flange / 2, depth / 2 - flange / 2 })
                Box("Column flange", p + new Vector3(0, 0, z), new Vector3(width, height - .06f, flange), paint);
            Box("Column web", p, new Vector3(.018f, height - .06f, depth - flange * 2), steel);
            float bottom = p.y - height / 2, top = p.y + height / 2;
            Box("Anchored base plate", new Vector3(p.x, bottom + .021f, p.z), new Vector3(width + .12f, .042f, depth + .12f), steel);
            Box("Column head plate", new Vector3(p.x, top - .023f, p.z), new Vector3(width + .08f, .046f, depth + .08f), steel);
            foreach (float x in new[] { -.5f, .5f }) foreach (float z in new[] { -.5f, .5f })
                Bolt(new Vector3(p.x + x * (width + .065f), bottom + .049f, p.z + z * (depth + .065f)), Vector3.up, .014f);
            foreach (float y in new[] { bottom + .13f, top - .13f })
            {
                Box("Column joint stiffener", new Vector3(p.x, y, p.z), new Vector3(width - .01f, .018f, depth - flange * 2), steel);
                foreach (float x in new[] { -.035f, .035f }) Bolt(new Vector3(p.x + x, y, p.z + depth / 2 + .006f), Vector3.forward, .011f);
            }
            if (!platform) return;
            // Bearing beams terminate at the two post lines, immediately under the existing deck.
            if (p.z < -6)
            {
                Box("Deck bearing web", new Vector3(p.x, 2.22f, -5.815f), new Vector3(.018f, .18f, 2.71f), paint);
                foreach (float y in new[] { 2.13f, 2.30f }) Box("Deck bearing flange", new Vector3(p.x, y, -5.815f), new Vector3(.18f, .018f, 2.71f), steel);
            }
        }

        static void CeilingBeam(Vector3 p)
        {
            Box("Ceiling girder web", p, new Vector3(8.9f, .15f, .018f), paint);
            foreach (float y in new[] { -.081f, .081f }) Box("Ceiling girder flange", p + Vector3.up * y, new Vector3(8.9f, .018f, .14f), steel);
            foreach (float x in new[] { -3.40f, 5.40f })
            {
                Box("Girder end seat", new Vector3(x, p.y - .095f, p.z), new Vector3(.19f, .045f, .26f), paint);
                Box("Girder end connection", new Vector3(x, p.y, p.z), new Vector3(.018f, .22f, .26f), steel);
                foreach (float z in new[] { -.095f, .095f }) Bolt(new Vector3(x + (x < 0 ? .018f : -.018f), p.y, p.z + z), x < 0 ? Vector3.right : Vector3.left, .012f);
            }
        }

        static void CableTrunk(Vector3 p)
        {
            float side = Mathf.Sign(p.x - 1);
            for (int i = 0; i < 8; i++)
            {
                float z = -6.74f + i * 1.205f;
                Box("Cable trunk rear channel", new Vector3(p.x + side * .074f, p.y, z), new Vector3(.025f, .20f, 1.20f), paint);
                foreach (float y in new[] { -.09f, .09f }) Box("Cable trunk folded edge", new Vector3(p.x, p.y + y, z), new Vector3(.16f, .02f, 1.20f), steel);
                Box("Removable cable trunk lid", new Vector3(p.x - side * .085f, p.y, z), new Vector3(.016f, .165f, 1.195f), paint);
                Box("Cable trunk joint collar", new Vector3(p.x, p.y, z - .59f), new Vector3(.195f, .216f, .026f), steel);
                Box("Cable trunk wall bracket", new Vector3(p.x + side * .135f, p.y - .11f, z), new Vector3(.13f, .025f, .08f), steel);
                Bolt(new Vector3(p.x - side * .1f, p.y, z), -Vector3.right * side, .011f);
            }
        }

        static void PressureDoor(MeshRenderer wall, MeshRenderer[] panels)
        {
            // Existing backing collider stays continuous: this is a sealed access, not a new playable room.
            var chunks = new List<CombineInstance>();
            AddBox(chunks, new Vector3(-3.10f, 2.60f, -7.9f), new Vector3(2.40f, 6, .8f));
            AddBox(chunks, new Vector3(3.10f, 2.60f, -7.9f), new Vector3(6.40f, 6, .8f));
            AddBox(chunks, new Vector3(-1, 4.06f, -7.9f), new Vector3(1.80f, 3.08f, .8f));
            AddBox(chunks, new Vector3(-1, -.20f, -7.9f), new Vector3(1.80f, .40f, .8f));
            Part("Pressure wall with access opening", Vector3.zero, Combined(chunks, "Sealed access wall"), paint);
            foreach (var panel in panels)
            {
                var b = panel.bounds;
                float x0 = b.min.x, x1 = b.max.x, y0 = b.min.y, y1 = b.max.y;
                if (x0 < -1.90f) Box("Cut door surround cassette", new Vector3((x0 - 1.90f) / 2, b.center.y, b.center.z), new Vector3(-1.90f - x0, b.size.y, b.size.z), paint);
                if (x1 > -.10f) Box("Cut door surround cassette", new Vector3((x1 - .10f) / 2, b.center.y, b.center.z), new Vector3(x1 + .10f, b.size.y, b.size.z), paint);
                if (y1 > 2.52f)
                {
                    float left = Mathf.Max(x0, -1.9f), right = Mathf.Min(x1, -.1f);
                    Box("Cut door header cassette", new Vector3((left + right) / 2, (y1 + 2.52f) / 2, b.center.z), new Vector3(right - left, y1 - 2.52f, b.size.z), paint);
                }
            }
            Box("Door recessed dark pocket", new Vector3(-1, 1.26f, -7.65f), new Vector3(1.80f, 2.52f, .04f), rubber);
            foreach (float x in new[] { -1.85f, -.15f })
            {
                Box("Door welded jamb", new Vector3(x, 1.26f, -7.47f), new Vector3(.10f, 2.52f, .22f), steel);
                foreach (float y in new[] { .22f, .90f, 1.58f, 2.30f }) Bolt(new Vector3(x, y, -7.35f), Vector3.forward, .014f);
            }
            Box("Door header", new Vector3(-1, 2.48f, -7.47f), new Vector3(1.80f, .10f, .22f), steel);
            Box("Door threshold", new Vector3(-1, .025f, -7.47f), new Vector3(1.80f, .05f, .22f), deck);
            foreach (float x in new[] { -1.39f, -.61f })
            {
                Box("Sealed door solid leaf", new Vector3(x, 1.255f, -7.50f), new Vector3(.765f, 2.40f, .105f), paint);
                Box("Door stiffening inset", new Vector3(x, 1.24f, -7.436f), new Vector3(.64f, 1.72f, .026f), steel);
                foreach (float y in new[] { .45f, 1.88f }) Box("Door lock bar", new Vector3(x, y, -7.412f), new Vector3(.65f, .045f, .03f), paint);
                Box("Door handle socket", new Vector3(x, 1.04f, -7.414f), new Vector3(.07f, .22f, .026f), rubber);
                Box("Fixed access grip", new Vector3(x, 1.04f, -7.385f), new Vector3(.018f, .16f, .04f), steel);
            }
            // Move the existing Russian sign together with its actual backing.
            var sign = GameObject.Find("Mounted sign - SERVICE ACCESS");
            if (sign != null) sign.transform.position = new Vector3(-1, 2.08f, -7.376f);
            audit.Add("Closed service door: 1.8 x 2.52 m opening, 105 mm leaves, continuous retained collision backing");
        }

        static void Workbench()
        {
            if (GameObject.Find(PowerAssemblySetup.RootName) != null) return;
            var console = GameObject.Find("Repair Console Art");
            // These batches contain the old full-size console, including the supposedly disabled fascia.
            // All of this group is decorative; the table, socket and return button are elsewhere.
            foreach (var renderer in console.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = false;
            var cart = GameObject.Find("Worn service work cart");
            var mesh = cart.GetComponent<MeshFilter>().sharedMesh;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(cart);
            if (source == null) throw new InvalidOperationException("Cart source prefab missing.");
            cart.transform.localScale = source.transform.localScale * .83f;
            // FBX bounds include the raised tray rim, which sits 65 mm above the working sheet.
            // Fit to an actual downward mesh hit at the dock, never to the overall model bounds.
            var probe = cart.AddComponent<MeshCollider>(); probe.sharedMesh = mesh;
            try
            {
                Physics.SyncTransforms();
                if (!probe.Raycast(new Ray(new Vector3(.29f, 1.5f, .83f), Vector3.down), out var hit, 2))
                    throw new InvalidOperationException("Cannot locate the cart working sheet.");
                var scale = cart.transform.localScale;
                // Imported FBX is rotated: local Z, rather than local Y, is its vertical axis.
                var localUp = cart.transform.InverseTransformDirection(Vector3.up);
                int axis = Mathf.Abs(localUp.x) > Mathf.Abs(localUp.y) ? 0 : 1;
                if (Mathf.Abs(localUp.z) > Mathf.Abs(localUp[axis])) axis = 2;
                scale[axis] *= (.810f - cart.transform.position.y) / (hit.point.y - cart.transform.position.y);
                cart.transform.localScale = scale;
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            var table = GameObject.Find("Tabletop").GetComponent<BoxCollider>();
            // Match the existing thin work surface to the actual cart top, without replacing its collider.
            table.size = new Vector3(.78f, 1, .89f);
            var button = GameObject.Find("Return modules button").transform;
            var label = GameObject.Find("Return button marking").transform;
            var shift = new Vector3(0, 0, .73f - button.position.z);
            button.position += shift;
            if (!label.IsChildOf(button)) label.position += shift;
            Box("Workbench seated rubber mat", new Vector3(0, .811f, .88f), new Vector3(.91f, .002f, .41f), rubber);
            foreach (float x in new[] { -.29f, .29f })
            {
                Box("Charging dock base", new Vector3(x, .817f, .83f), new Vector3(.25f, .01f, .31f), steel);
                Box("Charging dock isolation pad", new Vector3(x, .823f, .83f), new Vector3(.215f, .002f, .27f), rubber);
                Box("Charging dock rear lip", new Vector3(x, .832f, .98f), new Vector3(.25f, .03f, .013f), paint);
            }
            // Serial labels remain on their original objects; remove their now-unused legacy hidden text.
            // Route the console cable into a seated connector instead of letting it hang behind the cart.
            Pipe("Console insulated supply", new[] { new Vector3(.42f, .82f, 1.14f), new Vector3(.42f, .84f, 1.18f),
                new Vector3(.42f, .93f, 1.31f) }, .012f, rubber);
            Box("Console cable gland", new Vector3(.42f, .82f, 1.14f), new Vector3(.065f, .055f, .055f), steel);
            Box("Panel cable gland", new Vector3(.42f, .93f, 1.31f), new Vector3(.04f, .045f, .06f), steel);
            audit.Add("Removed all legacy console batches; cart top and retained tabletop collider at 0.810 m; dock bases seated");
        }

        static void Plumbing()
        {
            // Rigid coolant supply follows the west pressure hull, outside all hand and walking workspaces.
            var path = new List<Vector3> { new(-3.27f, .14f, 1.76f), new(-3.27f, 3.43f, 1.76f) };
            for (int i = 1; i <= 8; i++)
            {
                float angle = i * Mathf.PI / 16;
                path.Add(new Vector3(-3.27f, 3.43f + .19f * Mathf.Sin(angle), 1.57f + .19f * Mathf.Cos(angle)));
            }
            path.Add(new Vector3(-3.27f, 3.62f, -6.90f));
            Pipe("West coolant supply with swept elbow", path.ToArray(), .045f, steel);
            foreach (float z in new[] { .95f, -1.10f, -3.15f, -5.20f, -6.75f })
            {
                Pipe("Coolant coupling", new[] { new Vector3(-3.27f, 3.62f, z - .047f), new Vector3(-3.27f, 3.62f, z + .047f) }, .060f, paint);
                Box("Pipe wall support", new Vector3(-3.355f, 3.56f, z), new Vector3(.19f, .038f, .10f), steel);
                Box("Pipe clamp strap", new Vector3(-3.27f, 3.62f, z), new Vector3(.122f, .13f, .020f), paint);
                Bolt(new Vector3(-3.198f, 3.56f, z), Vector3.right, .012f);
            }
            foreach (float y in new[] { .35f, 1.55f, 2.85f })
            {
                Pipe("Vertical coolant coupling", new[] { new Vector3(-3.27f, y - .04f, 1.76f), new Vector3(-3.27f, y + .04f, 1.76f) }, .060f, paint);
                Box("Riser wall bracket", new Vector3(-3.355f, y, 1.76f), new Vector3(.19f, .035f, .12f), steel);
            }
            Box("Coolant floor penetration", new Vector3(-3.27f, .08f, 1.76f), new Vector3(.18f, .16f, .18f), paint);
            Box("Coolant rear termination", new Vector3(-3.27f, 3.62f, -7.14f), new Vector3(.18f, .18f, .49f), paint);
        }

        static void Bolt(Vector3 p, Vector3 normal, float radius)
            => Part("Captive hex bolt", p, Cylinder(radius, .009f, 6), steel, Quaternion.FromToRotation(Vector3.up, normal));

        static Mesh Cylinder(float radius, float height, int sides)
            => TubeMesh(new[] { Vector3.down * height / 2, Vector3.up * height / 2 }, radius, sides);

        static void Pipe(string name, Vector3[] points, float radius, Material mat)
        {
            var mesh = TubeMesh(points, radius, 12);
            Part(name, Vector3.zero, mesh, mat);
        }

        static Mesh TubeMesh(Vector3[] points, float radius, int sides)
        {
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>();
            float distance = 0;
            for (int i = 0; i < points.Length; i++)
            {
                if (i > 0) distance += Vector3.Distance(points[i - 1], points[i]);
                var tangent = (i == 0 ? points[1] - points[0] : i == points.Length - 1 ? points[i] - points[i - 1] : points[i + 1] - points[i - 1]).normalized;
                var u = Vector3.Cross(tangent, Mathf.Abs(tangent.x) < .9f ? Vector3.right : Vector3.forward).normalized;
                var v = Vector3.Cross(tangent, u);
                for (int j = 0; j <= sides; j++)
                {
                    float angle = j * Mathf.PI * 2 / sides;
                    vertices.Add(points[i] + radius * (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)));
                    uv.Add(new Vector2(j / (float)sides * 2 * Mathf.PI * radius, distance) * 2);
                }
            }
            for (int i = 0; i < points.Length - 1; i++) for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + sides + 1;
                indices.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            // Caps use separate vertices so their normals never soften the tube ends.
            for (int end = 0; end < 2; end++)
            {
                int ring = end == 0 ? 0 : (points.Length - 1) * (sides + 1);
                var center = points[end == 0 ? 0 : points.Length - 1];
                var tangent = (end == 0 ? points[1] - points[0] : points[^1] - points[^2]).normalized;
                var capU = Vector3.Cross(tangent, Mathf.Abs(tangent.x) < .9f ? Vector3.right : Vector3.forward).normalized;
                var capV = Vector3.Cross(tangent, capU);
                for (int j = 0; j < sides; j++)
                {
                    int start = vertices.Count;
                    vertices.Add(center);
                    vertices.Add(vertices[ring + (end == 0 ? j + 1 : j)]);
                    vertices.Add(vertices[ring + (end == 0 ? j : j + 1)]);
                    for (int k = 0; k < 3; k++)
                    {
                        var radial = vertices[start + k] - center;
                        uv.Add(new Vector2(Vector3.Dot(radial, capU), Vector3.Dot(radial, capV)) * 2);
                    }
                    indices.AddRange(new[] { start, start + 1, start + 2 });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); return mesh;
        }

        static void AddBox(List<CombineInstance> list, Vector3 center, Vector3 size)
            => list.Add(new CombineInstance { mesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size), transform = Matrix4x4.Translate(center) });
        static Mesh Combined(List<CombineInstance> parts, string name)
        {
            var mesh = new Mesh { name = name, indexFormat = parts.Sum(p => p.mesh.vertexCount) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.CombineMeshes(parts.ToArray(), true, true); return mesh;
        }
        static Mesh Save(string name, Mesh mesh)
        {
            mesh.name = name; string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }
        static string PointKey(Vector3 p) => Mathf.RoundToInt(p.x * 10000) + "," + Mathf.RoundToInt(p.y * 10000) + "," + Mathf.RoundToInt(p.z * 10000);
        internal static string TriangleKey(Vector3 a, Vector3 b, Vector3 c)
        {
            var keys = new[] { PointKey(a), PointKey(b), PointKey(c) }; Array.Sort(keys, StringComparer.Ordinal); return string.Join("/", keys);
        }
        static void RemoveExactTriangles(Transform hull, List<MeshRenderer> markers)
        {
            foreach (var batch in hull.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.name.StartsWith("Expansion ")))
            {
                var source = batch.GetComponent<MeshFilter>().sharedMesh;
                var inputPath = AssetDatabase.GetAssetPath(source);
                // If a prior invocation already filtered this batch, start from its saved immutable input.
                var baseline = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Input " + batch.name + ".asset");
                if (!inputPath.StartsWith(Folder + "/") && !inputPath.StartsWith(SurfaceDepthPass.MeshFolder + "/"))
                    baseline = Save("Input " + batch.name, UnityEngine.Object.Instantiate(source));
                if (baseline == null) throw new InvalidOperationException("Missing baseline for " + batch.name);
                var removedKeys = new HashSet<string>();
                foreach (var marker in markers.Where(r => r.sharedMaterial == batch.sharedMaterial))
                {
                    var mesh = marker.GetComponent<MeshFilter>().sharedMesh; var verts = mesh.vertices; var tris = mesh.triangles;
                    for (int i = 0; i < tris.Length; i += 3) removedKeys.Add(TriangleKey(marker.transform.TransformPoint(verts[tris[i]]), marker.transform.TransformPoint(verts[tris[i + 1]]), marker.transform.TransformPoint(verts[tris[i + 2]])));
                }
                var v = baseline.vertices; var t = baseline.triangles; var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                    if (!removedKeys.Contains(TriangleKey(batch.transform.TransformPoint(v[t[i]]), batch.transform.TransformPoint(v[t[i + 1]]), batch.transform.TransformPoint(v[t[i + 2]]))))
                        keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                var result = Compact(baseline, keep);
                batch.GetComponent<MeshFilter>().sharedMesh = Save("Filtered " + batch.name, result);
                audit.Add(batch.name + ": removed " + (t.Length - keep.Count) / 3 + " exact triangles");
            }
        }

        internal static Mesh Compact(Mesh source, List<int> triangles)
        {
            var used = triangles.Distinct().OrderBy(i => i).ToArray();
            var map = used.Select((old, index) => (old, index)).ToDictionary(p => p.old, p => p.index);
            var mesh = new Mesh { indexFormat = used.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var vertices = source.vertices; mesh.vertices = used.Select(i => vertices[i]).ToArray();
            var normals = source.normals; if (normals.Length == vertices.Length) mesh.normals = used.Select(i => normals[i]).ToArray();
            var tangents = source.tangents; if (tangents.Length == vertices.Length) mesh.tangents = used.Select(i => tangents[i]).ToArray();
            var colors = source.colors32; if (colors.Length == vertices.Length) mesh.colors32 = used.Select(i => colors[i]).ToArray();
            for (int channel = 0; channel < 8; channel++)
            {
                var uvs = new List<Vector4>(); source.GetUVs(channel, uvs);
                if (uvs.Count == vertices.Length) mesh.SetUVs(channel, used.Select(i => uvs[i]).ToList());
            }
            mesh.SetTriangles(triangles.Select(i => map[i]).ToArray(), 0); mesh.RecalculateBounds(); return mesh;
        }

        static void Batch()
        {
            var sources = root.GetComponentsInChildren<MeshRenderer>();
            foreach (var group in sources.GroupBy(r => r.sharedMaterial))
            {
                var list = group.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = r.transform.localToWorldMatrix }).ToList();
                var name = "Structure " + group.Key.name;
                Part(name, Vector3.zero, Save(name, Combined(list, name)), group.Key);
            }
            var transient = sources.Select(r => r.GetComponent<MeshFilter>().sharedMesh).Distinct().Where(m => !AssetDatabase.Contains(m)).ToArray();
            foreach (var source in sources) UnityEngine.Object.DestroyImmediate(source.gameObject);
            foreach (var mesh in transient) UnityEngine.Object.DestroyImmediate(mesh);
            audit.Add("Static detail: " + root.childCount + " material batches, " + root.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3) + " triangles; no new lights/audio/colliders");
        }

        public static void CaptureReview(string prefix)
        {
            Directory.CreateDirectory("Artifacts/StructuralFinish");
            Capture(prefix + "Workbench", new Vector3(.45f, 1.55f, -.38f), new Vector3(0, .72f, .9f));
            Capture(prefix + "UnderWorkbench", new Vector3(1.35f, 1.25f, -.35f), new Vector3(0, .50f, .9f));
            Capture(prefix + "Door", new Vector3(-1, 1.65f, -5.4f), new Vector3(-1, 1.35f, -7.4f));
            Capture(prefix + "Columns", new Vector3(2.20f, 1.65f, -2.40f), new Vector3(.68f, 1.5f, -4.55f));
            Capture(prefix + "Pipes", new Vector3(-1.60f, 1.65f, .60f), new Vector3(-3.27f, 2.7f, 1.30f));
            Capture(prefix + "Overhead", new Vector3(2.2f, 4.10f, -6.2f), new Vector3(-2.4f, 5f, -3.4f));
        }
        static void Capture(string name, Vector3 position, Vector3 target)
        {
            var go = new GameObject("Structure review camera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().allowXRRendering = false;
            cam.fieldOfView = 65;
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            var rt = new RenderTexture(1440, 1080, 24); var frame = new Texture2D(1440, 1080, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); frame.Apply();
                File.WriteAllBytes("Artifacts/StructuralFinish/" + name + ".png", frame.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(frame); UnityEngine.Object.DestroyImmediate(rt); }
        }
    }
}
