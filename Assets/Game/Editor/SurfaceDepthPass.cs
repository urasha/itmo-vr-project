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
    /// <summary>Replaces authored flat surfaces inside their existing envelopes, retaining gameplay identities.</summary>
    public static class SurfaceDepthPass
    {
        public const string MeshFolder = "Assets/Game/Art/Meshes/SurfaceDepth";
        const string RootName = "Station surface depth";
        static Transform root;
        static Material paint, frame, cover, dark;
        static readonly List<string> audit = new();

        [MenuItem("Last Signal/Models/Surface Depth - Wall and Power Panel Pilot")]
        public static void ApplyPilot() => Build(false);
        [MenuItem("Last Signal/Models/Finish Selected Surface Depth")]
        public static void Apply() => Build(true);

        static void Build(bool extend)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Game/Scenes/Prototype.unity")
                throw new InvalidOperationException("Open Prototype in Edit Mode first.");
            Directory.CreateDirectory(MeshFolder); Directory.CreateDirectory("Artifacts/SurfaceDepth");
            AssetDatabase.Refresh(); audit.Clear();
            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            root = new GameObject(RootName).transform;
            paint = SurfaceMaterial("Depth painted cassette", "PBR Blue Painted Metal", .35f);
            frame = SurfaceMaterial("Depth exposed frame", "Exposed Brushed Steel", .22f);
            frame.SetColor("_BaseColor", new Color(.43f, .47f, .50f)); frame.SetFloat("_Smoothness", .42f);
            cover = SurfaceMaterial("Depth equipment cover", "Light Work Panel", .35f);
            dark = SurfaceMaterial("Depth dark cavity", "Black Plastic", .15f);
            dark.SetColor("_BaseColor", new Color(.016f, .020f, .024f));
            dark.SetFloat("_Metallic", 0); dark.SetFloat("_Smoothness", .16f); EditorUtility.SetDirty(dark);

            var hull = GameObject.Find("Pressure hull and modular cladding").transform;
            var markers = hull.GetComponentsInChildren<MeshRenderer>().Where(r =>
                (r.name == "End wall cassette" && r.transform.position.z > 2 &&
                 (extend ? r.transform.position.x > .20f && r.transform.position.x < 3.30f && r.transform.position.y < 2.1f
                         : Mathf.Abs(r.transform.position.x - 1.75f) < .01f && Mathf.Abs(r.transform.position.y - 2.01f) < .01f)) ||
                (extend && r.name == "Side wall cassette" && r.transform.position.x < -3 &&
                 r.transform.position.z > -.7f && r.transform.position.z < .7f && Mathf.Abs(r.transform.position.y - 2.01f) < .01f)).ToList();
            Filter(hull, markers, "Expansion ");
            foreach (var marker in markers)
            {
                marker.enabled = false;
                bool west = marker.name == "Side wall cassette";
                Wall(marker.transform.position, west ? Quaternion.Euler(0, -90, 0) : Quaternion.identity,
                    west ? 1.22f : 1.47f, 1.29f, extend && west && marker.transform.position.z > 0);
            }
            ElectricalPanel(); Batch(); Lighting();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets(); File.WriteAllLines("Artifacts/SurfaceDepth/apply.txt", audit);
            Debug.Log("[Last Signal] Surface depth saved: " + string.Join("; ", audit));
        }

        static Material SurfaceMaterial(string name, string sourceName, float normal)
        {
            string path = "Assets/Game/Art/Materials/" + name + ".mat";
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Materials/" + sourceName + ".mat")
                ?? throw new InvalidOperationException("Missing " + sourceName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(source); AssetDatabase.CreateAsset(material, path); }
            else material.CopyPropertiesFromMaterial(source);
            material.name = name; material.SetFloat("_BumpScale", normal); EditorUtility.SetDirty(material); return material;
        }

        static void Box(string name, Vector3 origin, Quaternion rotation, Vector3 p, Vector3 size, Material material, Quaternion? localRotation = null)
        {
            var template = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Game/Art/Meshes/Beveled Unit Box.asset")
                ?? throw new InvalidOperationException("Missing bevel template");
            var mesh = UnityEngine.Object.Instantiate(template);
            float bevel = Mathf.Min(.009f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .22f);
            var shaped = mesh.vertices;
            for (int i = 0; i < shaped.Length; i++) for (int axis = 0; axis < 3; axis++)
                shaped[i][axis] = Mathf.Sign(shaped[i][axis]) * (size[axis] / 2 - (Mathf.Abs(shaped[i][axis]) > .49f ? 0 : bevel));
            mesh.vertices = shaped; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var q = localRotation ?? Quaternion.identity;
            // Meter-based projection keeps the texture phase continuous across split covers and their rims.
            var vertices = mesh.vertices; var normals = mesh.normals; var uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++)
            {
                var v = q * vertices[i] + p; var n = q * normals[i];
                var a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                uv[i] = (a.y >= a.x && a.y >= a.z ? new Vector2(v.x, v.z) : a.x >= a.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) * 2;
            }
            mesh.uv = uv; mesh.RecalculateTangents();
            var go = new GameObject(name); go.transform.SetParent(root, false); go.isStatic = true;
            go.transform.SetPositionAndRotation(origin + rotation * p, rotation * q);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // A continuous extruded annulus leaves an actual hole, with bevels only on exposed edges.
        static void CutPlate(string name, Vector3 origin, Quaternion rotation, Vector2 size, Vector2 holeCenter,
            Vector2 holeSize, float z, float thickness, Material material)
        {
            float front = z - thickness / 2, back = z + thickness / 2, bevel = Mathf.Min(.003f, thickness * .18f);
            var outerFace = Loop(Vector2.zero, size - Vector2.one * bevel * 2, front);
            var holeFace = Loop(holeCenter, holeSize + Vector2.one * bevel * 2, front);
            var outerEdge = Loop(Vector2.zero, size, front + bevel);
            var holeEdge = Loop(holeCenter, holeSize, front + bevel);
            var outerBack = Loop(Vector2.zero, size, back);
            var holeBack = Loop(holeCenter, holeSize, back);
            var vertices = new List<Vector3>(); var triangles = new List<int>(); var uv = new List<Vector2>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 expected)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), expected) < 0) (b, d) = (d, b);
                int start = vertices.Count; vertices.AddRange(new[] { a, b, c, d });
                var n = Vector3.Cross(b - a, c - a).normalized;
                var abs = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                foreach (var v in new[] { a, b, c, d }) uv.Add((abs.y >= abs.x && abs.y >= abs.z ? new Vector2(v.x, v.z) : abs.x >= abs.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) * 2);
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var outward = (outerEdge[i] + outerEdge[j]) / 2; outward.z = 0;
                var inward = new Vector3(holeCenter.x, holeCenter.y, 0) - (holeEdge[i] + holeEdge[j]) / 2; inward.z = 0;
                Quad(outerFace[i], outerFace[j], holeFace[j], holeFace[i], Vector3.back);
                Quad(outerEdge[i], outerEdge[j], outerFace[j], outerFace[i], outward.normalized + Vector3.back);
                Quad(holeFace[i], holeFace[j], holeEdge[j], holeEdge[i], inward.normalized + Vector3.back);
                Quad(outerEdge[i], outerEdge[j], outerBack[j], outerBack[i], outward);
                Quad(holeEdge[i], holeEdge[j], holeBack[j], holeBack[i], inward);
                Quad(outerBack[i], outerBack[j], holeBack[j], holeBack[i], Vector3.forward);
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(root, false); go.isStatic = true;
            go.transform.SetPositionAndRotation(origin, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Vector3[] Loop(Vector2 center, Vector2 size, float z) => new[] {
            new Vector3(center.x-size.x/2,center.y-size.y/2,z), new Vector3(center.x-size.x/2,center.y+size.y/2,z),
            new Vector3(center.x+size.x/2,center.y+size.y/2,z), new Vector3(center.x+size.x/2,center.y-size.y/2,z) };

        static void Rim(string name, Vector3 origin, Quaternion rotation, Vector2 size, float width, float z, float depth, Material material)
        {
            foreach (float x in new[] { -1f, 1f })
                Box(name, origin, rotation, new Vector3(x * (size.x - width) / 2, 0, z), new Vector3(width, size.y, depth), material);
            foreach (float y in new[] { -1f, 1f })
                Box(name, origin, rotation, new Vector3(0, y * (size.y - width) / 2, z), new Vector3(size.x - width * 2, width, depth), material);
        }

        static void Wall(Vector3 p, Quaternion q, float width, float height, bool vent)
        {
            Box("Wall joint backing", p, q, new Vector3(0, 0, .0225f), new Vector3(width, height, .005f), dark);
            Rim("Wall bearing frame", p, q, new Vector2(width, height), .052f, -.030f, .10f, frame);
            var sheet = new Vector2(width - .128f, height - .128f);
            if (vent)
            {
                CutPlate("Vent cassette with opening", p, q, sheet, new Vector2(0, -.08f), new Vector2(.70f, .34f), .0075f, .025f, paint);
                Vent(p + q * new Vector3(0, -.08f, 0), q, .70f, .34f, -.052f, .020f, 8);
            }
            else Box("Recessed wall cassette", p, q, new Vector3(0, 0, .0075f), new Vector3(sheet.x, sheet.y, .025f), paint);
            foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f })
                Box("Frame captive fastener", p, q, new Vector3(x * (width / 2 - .026f), y * (height / 2 - .09f), -.082f), new Vector3(.018f, .018f, .006f), cover);
            audit.Add("Cassette " + p + ": face 75 mm behind frame; 12 mm reveal; 25 mm panel; " + (vent ? "vent cavity 72 mm" : "solid cassette"));
        }

        static void Vent(Vector3 p, Quaternion q, float width, float height, float front, float back, int count)
        {
            Rim("Vent thick flange", p, q, new Vector2(width + .024f, height + .024f), .012f, front, .012f, frame);
            Rim("Vent cavity side walls", p, q, new Vector2(width, height), .006f, (front + back) / 2, back - front, dark);
            Box("Vent dark recessed back", p, q, new Vector3(0, 0, back), new Vector3(width, height, .006f), dark);
            float spacing = (height - .016f) / count;
            for (int i = 0; i < count; i++)
                Box("Tilted vent louver", p, q, new Vector3(0, -height / 2 + .008f + spacing * (i + .5f), front + .012f),
                    new Vector3(width - .018f, .004f, spacing * .78f), frame, Quaternion.Euler(-35, 0, 0));
        }

        static void ElectricalPanel()
        {
            if (GameObject.Find(PowerAssemblySetup.RootName) != null) return;
            var art = GameObject.Find("Art - Electrical Cabinet").transform;
            var names = new HashSet<string> { "Cabinet rear shell", "Electrical side face", "Left bank cooling slit", "Socket clamp", "Socket bezel" };
            var replaced = art.GetComponentsInChildren<MeshRenderer>().Where(r => names.Contains(r.name)).ToList();
            Filter(art, replaced, "Batched "); foreach (var marker in replaced) marker.enabled = false;
            CutPlate("Power cabinet open rear casing", new Vector3(0, 1.075f, 1.362f), Quaternion.identity,
                new Vector2(.98f, .67f), Vector2.zero, new Vector2(.83f, .51f), 0, .12f, paint);
            Box("Power cabinet inner back", Vector3.zero, Quaternion.identity, new Vector3(0, 1.075f, 1.385f), new Vector3(.83f, .51f, .014f), dark);
            var left = new Vector3(-.306f, 1.07f, 1.287f);
            CutPlate("Left cover with cooling opening", left, Quaternion.identity, new Vector2(.218f, .50f),
                new Vector2(.001f, -.07f), new Vector2(.13f, .108f), -.007f, .021f, cover);
            Vent(new Vector3(-.305f, 1f, 0), Quaternion.identity, .13f, .108f, 1.260f, 1.337f, 4);
            Box("Right solid equipment cover", Vector3.zero, Quaternion.identity, new Vector3(.306f, 1.07f, 1.28f), new Vector3(.218f, .50f, .021f), cover);
            foreach (float x in new[] { -.306f, .306f })
                Rim("Equipment cover raised lip", new Vector3(x, 1.07f, 1.287f), Quaternion.identity, new Vector2(.218f, .50f), .008f, -.0175f, .013f, frame);
            // Preserve the original socket mouth and insertion guides. Only the stone-like decorative frame is replaced.
            foreach (var marker in replaced.Where(r => r.name == "Socket clamp" || r.name == "Socket bezel"))
                Box("Socket machined mouth rim", Vector3.zero, Quaternion.identity, marker.bounds.center, marker.bounds.size, frame);
            audit.Add("Power panel: genuine 77 mm ventilation well, cut rear shell, 21 mm covers and beveled socket rim; original socket/guide colliders retained");
        }

        static void Lighting()
        {
            var work = GameObject.Find("White blue repair lighting").GetComponent<Light>();
            // Same existing fixture and light count. The slightly wider pool reaches the adjacent frame edges.
            work.range = 3.8f; work.intensity = 1.05f;
            foreach (var controller in UnityEngine.Object.FindObjectsByType<ServiceBayLighting>(FindObjectsSortMode.None))
            {
                var so = new SerializedObject(controller);
                if (so.FindProperty("workLight").objectReferenceValue != work) continue;
                so.FindProperty("emergencyWorkIntensity").floatValue = 1.05f; so.ApplyModifiedPropertiesWithoutUndo();
            }
            FlashlightSetup.ApplyLighting();
            audit.Add("Existing repair point light: range 3.8 m; flashlight power sequence, when present, owns emergency/startup intensities; no extra depth-pass lights");
        }

        static Mesh Save(string name, Mesh mesh)
        {
            mesh.name = name; string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            // Mesh setters also invalidate the Editor's render buffers when a rebuild changes topology.
            existing.Clear(); existing.indexFormat = mesh.indexFormat; existing.vertices = mesh.vertices;
            existing.normals = mesh.normals; existing.tangents = mesh.tangents; existing.colors32 = mesh.colors32;
            for (int channel = 0; channel < 8; channel++)
            {
                var uv = new List<Vector4>(); mesh.GetUVs(channel, uv); if (uv.Count > 0) existing.SetUVs(channel, uv);
            }
            existing.triangles = mesh.triangles; existing.bounds = mesh.bounds;
            UnityEngine.Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); return existing;
        }

        static void Filter(Transform parent, List<MeshRenderer> markers, string prefix)
        {
            foreach (var batch in parent.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.name.StartsWith(prefix)))
            {
                var source = batch.GetComponent<MeshFilter>().sharedMesh;
                var relevant = markers.Where(r => r.sharedMaterial == batch.sharedMaterial).ToArray();
                if (relevant.Length == 0 && !AssetDatabase.GetAssetPath(source).StartsWith(MeshFolder + "/")) continue;
                string key = parent.name + " " + batch.name;
                var baseline = AssetDatabase.LoadAssetAtPath<Mesh>(MeshFolder + "/Input " + key + ".asset");
                if (!AssetDatabase.GetAssetPath(source).StartsWith(MeshFolder + "/")) baseline = Save("Input " + key, UnityEngine.Object.Instantiate(source));
                if (baseline == null) throw new InvalidOperationException("Missing input for " + key);
                var remove = new HashSet<string>();
                foreach (var marker in relevant)
                {
                    var m = marker.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var t = m.triangles;
                    for (int i = 0; i < t.Length; i += 3) remove.Add(StructuralFinishPass.TriangleKey(marker.transform.TransformPoint(v[t[i]]), marker.transform.TransformPoint(v[t[i + 1]]), marker.transform.TransformPoint(v[t[i + 2]])));
                }
                if (remove.Count == 0 && !AssetDatabase.GetAssetPath(source).StartsWith(MeshFolder + "/")) continue;
                var vertices = baseline.vertices; var triangles = baseline.triangles; var keep = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                    if (!remove.Contains(StructuralFinishPass.TriangleKey(batch.transform.TransformPoint(vertices[triangles[i]]), batch.transform.TransformPoint(vertices[triangles[i + 1]]), batch.transform.TransformPoint(vertices[triangles[i + 2]]))))
                        keep.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
                batch.GetComponent<MeshFilter>().sharedMesh = Save("Filtered " + key, StructuralFinishPass.Compact(baseline, keep));
                audit.Add(key + ": removed " + (triangles.Length - keep.Count) / 3 + " authored triangles");
            }
        }

        static void Batch()
        {
            var sources = root.GetComponentsInChildren<MeshRenderer>();
            foreach (var group in sources.GroupBy(r => r.sharedMaterial))
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt16 };
                mesh.CombineMeshes(group.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = r.transform.localToWorldMatrix }).ToArray(), true, true);
                string name = "Surface " + group.Key.name;
                var go = new GameObject(name); go.transform.SetParent(root, false); go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = Save(name, mesh); go.AddComponent<MeshRenderer>().sharedMaterial = group.Key;
            }
            foreach (var source in sources)
            {
                UnityEngine.Object.DestroyImmediate(source.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(source.gameObject);
            }
            audit.Add(root.childCount + " material batches, " + root.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3) + " triangles, 16-bit indices, zero decorative colliders");
        }

        public static void CaptureReview(string prefix)
        {
            var capture = typeof(StructuralFinishPass).GetMethod("Capture", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            foreach (var shot in new[] {
                ("WallFront", new Vector3(1.75f,1.65f,.45f), new Vector3(1.75f,1.65f,2.44f)),
                ("WallAngle", new Vector3(3.2f,1.65f,.9f), new Vector3(1.75f,1.6f,2.44f)),
                ("WallClose", new Vector3(1.4f,1.65f,1.95f), new Vector3(1.75f,1.35f,2.44f)),
                ("PanelFront", new Vector3(0,1.55f,.12f), new Vector3(0,1.1f,1.28f)),
                ("PanelAngle", new Vector3(-.72f,1.55f,.62f), new Vector3(0,1.1f,1.28f)),
                ("PanelClose", new Vector3(-.35f,1.4f,.96f), new Vector3(-.27f,1.1f,1.28f)),
                ("WallVent", new Vector3(-2.3f,1.65f,1.2f), new Vector3(-3.4f,1.93f,.625f)) })
            {
                string name = "Depth" + prefix + shot.Item1;
                capture.Invoke(null, new object[] { name, shot.Item2, shot.Item3 });
                File.Copy("Artifacts/StructuralFinish/" + name + ".png", "Artifacts/SurfaceDepth/" + prefix + shot.Item1 + ".png", true);
            }
        }
    }
}
