using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace LastSignal.Game.Editor
{
    /// <summary>Rebuildable scene lettering and cabinet interior; keeps gameplay object identities.</summary>
    public static class StationLetteringCabinetPass
    {
        const string FontDir = "Assets/Game/Art/Fonts";
        const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        const string InteriorName = "Cabinet interior finish";
        const string Glyphs = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 №:/.,-+()!?";

        [MenuItem("Last Signal/Visuals/Apply Russian Lettering and Cabinet Interior")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            if (SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Open Prototype.unity first.");
            AssetDatabase.Refresh();
            var major = FontAsset("RussoOne-Regular", "Russo One Cyrillic SDF");
            var small = FontAsset("Play-Regular", "Play Cyrillic SDF");
            FitCabinetInterior();
            MountLabels();
            ConvertVisibleText(major, small);
            AddDoorMarking(small);
            var guidance = UnityEngine.Object.FindFirstObjectByType<PowerRestorationGuidance>(FindObjectsInactive.Include);
            guidance.message = Required("Power route display").GetComponent<TextMeshPro>();
            ValidateVisibleGlyphs();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        static TMP_FontAsset FontAsset(string sourceName, string assetName)
        {
            var path = $"{FontDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/{sourceName}.ttf");
            if (source == null) throw new InvalidOperationException("Font has not imported: " + sourceName);
            var asset = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, false);
            if (asset == null) throw new InvalidOperationException("Could not build TMP asset: " + assetName);
            asset.name = assetName;
            AssetDatabase.CreateAsset(asset, path);
            if (!asset.TryAddCharacters(Glyphs, out var missing))
                throw new InvalidOperationException(assetName + " lacks glyphs: " + missing);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            foreach (var atlas in asset.atlasTextures)
                if (atlas != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(atlas))) AssetDatabase.AddObjectToAsset(atlas, asset);
            if (asset.material != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(asset.material)))
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static GameObject Required(string name) => GameObject.Find(name) ?? throw new InvalidOperationException("Missing object: " + name);
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/Game/Art/Materials/{name}.mat");

        static GameObject Box(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material,
            Quaternion? localRotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static void FitCabinetInterior()
        {
            var cabinet = Required("Power spare cabinet").transform;
            var old = cabinet.Find(InteriorName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(InteriorName).transform;
            root.SetParent(cabinet, false);
            var worn = Mat("PBR Worn Service Panel");
            var dark = Mat("Dark Painted Metal");
            var steel = Mat("Exposed Brushed Steel");
            Box(root, "Interior back sheet", new Vector3(0f, 1.12f, .258f), new Vector3(.76f, 1.03f, .018f), worn);
            foreach (var x in new[] { -.385f, .385f })
            {
                Box(root, "Interior side sheet", new Vector3(x, 1.12f, -.015f), new Vector3(.018f, 1.03f, .52f), dark);
                Box(root, "Front jamb", new Vector3(x, 1.12f, -.302f), new Vector3(.035f, 1.07f, .032f), steel);
            }
            Box(root, "Interior bottom tray", new Vector3(0f, .62f, -.012f), new Vector3(.74f, .018f, .51f), worn);
            Box(root, "Interior top sheet", new Vector3(0f, 1.605f, -.012f), new Vector3(.74f, .018f, .51f), dark);
            Box(root, "Cabinet inspection strip", new Vector3(0f, 1.57f, -.24f), new Vector3(.44f, .015f, .014f), Mat("Work Cyan Emissive"));
            foreach (var y in new[] { .75f, 1.38f })
                Box(root, "Rear service rail", new Vector3(0f, y, .239f), new Vector3(.61f, .025f, .024f), steel);
            var hinge = cabinet.Find("Cabinet door hinge");
            foreach (var name in new[] { "Inner door lining", "Inner door stiffener", "Inner door crossbar", "Cabinet manual access plate" })
                foreach (var child in hinge.Cast<Transform>().Where(t => t.name == name).ToArray())
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            Box(hinge, "Inner door lining", new Vector3(.45f, 0f, -.033f), new Vector3(.82f, 1.04f, .016f), worn);
            foreach (var x in new[] { .11f, .79f })
                Box(hinge, "Inner door stiffener", new Vector3(x, 0f, -.048f), new Vector3(.025f, .91f, .022f), steel);
            foreach (var y in new[] { -.46f, .46f })
                Box(hinge, "Inner door crossbar", new Vector3(.45f, y, -.049f), new Vector3(.70f, .025f, .022f), steel);
            foreach (var x in new[] { -.24f, .24f })
                Box(root, "Spare sign bracket", new Vector3(x, 1.655f, -.315f), new Vector3(.04f, .10f, .04f), steel);
            // Keep the original simple collision enclosure while the new sheets supply visible interior faces.
            foreach (var side in cabinet.Cast<Transform>().Where(t => t.name == "Cabinet side"))
            {
                side.GetComponent<BoxCollider>().enabled = true;
                side.GetComponent<Renderer>().enabled = false;
            }
            var back = cabinet.Find("Cabinet back");
            back.GetComponent<BoxCollider>().enabled = true;
            back.GetComponent<Renderer>().enabled = false;
            var lamp = Required("Spare storage inspection light").GetComponent<Light>();
            lamp.transform.position = cabinet.TransformPoint(new Vector3(0f, 1.42f, -.09f));
            lamp.range = 1.35f;
            lamp.intensity = .65f;
            lamp.shadows = LightShadows.None;
        }

        static void MountLabels()
        {
            var puzzle = Required("Power Puzzle").transform;
            var button = Required("Return modules button").transform;
            var returnMount = button.Find("Return text mount");
            if (returnMount == null)
            {
                returnMount = new GameObject("Return text mount").transform;
                returnMount.SetParent(button, false);
            }
            returnMount.localPosition = Vector3.zero;
            returnMount.localRotation = Quaternion.identity;
            returnMount.localScale = new Vector3(1f / button.localScale.x, 1f / button.localScale.y, 1f / button.localScale.z);
            var returnText = Required("Return button marking").transform;
            returnText.SetParent(returnMount, true);
            returnText.position = button.position + Vector3.up * (button.GetComponent<BoxCollider>().bounds.extents.y + .003f);
            returnText.rotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var moduleName in new[] { "PWR module - correct", "AUX module - incorrect", "VENT module - incorrect" })
            {
                var module = Required(moduleName).transform;
                var plate = module.Find("Imported twin-cell casing/Code plate");
                if (plate == null) throw new InvalidOperationException("Module code plate missing: " + moduleName);
                plate.localPosition = new Vector3(0f, .105f, .04f);
                var marking = module.Find("Top marking") ?? plate.Find("Top marking");
                marking.SetParent(plate, false);
                marking.localPosition = new Vector3(0f, .009f, 0f);
                marking.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var cabinet = Required("Power spare cabinet").transform;
            Required("Spare title text").transform.SetParent(cabinet.Find("Spare title plate"), true);
            var route = Required("Power route display").transform;
            var bulkhead = Required("Power cabinet mounting bulkhead").transform;
            var screen = ResetPlate(bulkhead, "Power route screen", new Vector3(0f, 1.54f, 1.365f),
                Quaternion.identity, new Vector3(.95f, .20f, .016f), Mat("Black Plastic"));
            route.SetParent(screen, true);
            route.position = new Vector3(0f, 1.54f, 1.351f);
            route.rotation = Quaternion.identity;
            var socket = Required("Socket marking PWR").transform;
            var panel = Required("Art - Electrical Cabinet").transform;
            var socketPlate = ResetPlate(panel, "Socket code plate", new Vector3(0f, 1.29f, 1.269f),
                Quaternion.identity, new Vector3(.27f, .067f, .014f), Mat("Black Plastic"));
            socket.SetParent(socketPlate, true);
            socket.position = new Vector3(0f, 1.29f, 1.256f);
            socket.rotation = Quaternion.identity;
            var shelf = Required("Parts shelf").transform;
            var inventory = Required("Vent inventory").transform;
            var tag = ResetPlate(shelf, "VENT stock label plate", new Vector3(-2.405f, .85f, -.81f),
                Quaternion.Euler(0f, 270f, 0f), new Vector3(.39f, .085f, .014f), Mat("Black Plastic"));
            inventory.SetParent(tag, true);
            inventory.position = new Vector3(-2.396f, .85f, -.81f);
            inventory.rotation = Quaternion.Euler(0f, 270f, 0f);
        }

        static Transform ResetPlate(Transform parent, string name, Vector3 worldPosition, Quaternion worldRotation,
            Vector3 size, Material material)
        {
            var plate = parent.Find(name);
            if (plate == null) plate = Box(parent, name, Vector3.zero, size, material).transform;
            else
            {
                plate.GetComponent<MeshFilter>().sharedMesh = LastSignal.Editor.ServiceBayAtmospherePass.PanelMesh(size);
                plate.GetComponent<Renderer>().sharedMaterial = material;
            }
            plate.SetPositionAndRotation(worldPosition, worldRotation);
            return plate;
        }

        static void ConvertVisibleText(TMP_FontAsset major, TMP_FontAsset small)
        {
            foreach (var legacy in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!legacy.gameObject.activeInHierarchy || !legacy.GetComponent<Renderer>().enabled) continue;
                var go = legacy.gameObject;
                var value = Russian(legacy);
                var isMajor = go.name == "Stencil" || go.name == "Spare title text";
                var font = isMajor ? major : small;
                var (width, height) = Extent(go);
                foreach (var stencil in go.GetComponents<WorldStencilText>()) UnityEngine.Object.DestroyImmediate(stencil);
                UnityEngine.Object.DestroyImmediate(legacy);
                var tmp = go.GetComponent<TextMeshPro>() ?? go.AddComponent<TextMeshPro>();
                Configure(tmp, value, font, width, height, isMajor);
            }
            foreach (var tmp in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!tmp.gameObject.activeInHierarchy || !tmp.GetComponent<Renderer>().enabled) continue;
                var isMajor = tmp.name == "Stencil" || tmp.name == "Spare title text";
                var (width, height) = Extent(tmp.gameObject);
                Configure(tmp, Russian(tmp), isMajor ? major : small, width, height, isMajor);
            }
        }

        static void AddDoorMarking(TMP_FontAsset small)
        {
            var hinge = Required("Cabinet door hinge").transform;
            var plate = Box(hinge, "Cabinet manual access plate", new Vector3(.45f, .30f, -.068f),
                new Vector3(.58f, .09f, .012f), Mat("Black Plastic")).transform;
            var marking = new GameObject("Cabinet door access marking");
            marking.transform.SetParent(plate, false);
            marking.transform.localPosition = new Vector3(0f, 0f, -.009f);
            var tmp = marking.AddComponent<TextMeshPro>();
            Configure(tmp, "РУЧНОЙ ДОСТУП", small, .53f, .055f, false);
        }

        static string Russian(Component label)
        {
            var name = label.name;
            if (name == "Stencil" && label.transform.parent.name.StartsWith("Mounted sign -"))
            {
                var sign = label.transform.parent.name;
                if (sign.Contains("01")) return "01  ПИТАНИЕ";
                if (sign.Contains("02")) return "02  ПЕРЕДАТЧИК";
                if (sign.Contains("03")) return "03  АНТЕННА";
                if (sign.Contains("UPPER")) return "ВЕРХНИЙ ЯРУС";
                return "СЕРВИСНЫЙ ДОСТУП";
            }
            if (name == "Top marking")
            {
                var module = label.transform.parent;
                while (module != null && !module.name.Contains("module -")) module = module.parent;
                if (module == null) throw new InvalidOperationException("Detached module marking");
                if (module.name.StartsWith("PWR")) return "PWR-II\nШИНА 24 В";
                if (module.name.StartsWith("AUX")) return "AUX-0\nРЕЗЕРВ 12 В";
                return "VENT-III\nВЕНТ. 48 В";
            }
            switch (name)
            {
                case "Return button marking": return "ВОЗВРАТ";
                case "Spare title text": return "ЗАПАСНЫЕ МОДУЛИ";
                case "Socket marking PWR": return "PWR-II";
                case "Power route display": return "СБОЙ / ВХОД PWR-II\nНАЙТИ ЗАПАСНОЙ МОДУЛЬ";
                case "Vent inventory": return "МОДУЛЬ VENT-III / 48 В";
                default: throw new InvalidOperationException("Unclassified visible label: " + name);
            }
        }

        static (float width, float height) Extent(GameObject go)
        {
            switch (go.name)
            {
                case "Stencil":
                    var sign = go.transform.parent.Find("Sign backing").GetComponent<MeshFilter>();
                    return (sign.sharedMesh.bounds.size.x - .055f, .145f);
                case "Spare title text": return (.54f, .082f);
                case "Top marking": return (.175f, .055f);
                case "Return button marking": return (.22f, .045f);
                case "Socket marking PWR": return (.24f, .045f);
                case "Power route display": return (.88f, .14f);
                case "Vent inventory": return (.35f, .057f);
                default: return (.3f, .05f);
            }
        }

        static void Configure(TextMeshPro tmp, string value, TMP_FontAsset font, float width, float height, bool major)
        {
            tmp.font = font;
            tmp.text = value;
            tmp.fontSize = 1f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = false;
            tmp.color = major ? new Color(.82f, .88f, .89f) : new Color(.82f, .91f, .91f);
            if (tmp.name == "Return button marking") tmp.color = new Color(.96f, .93f, .84f);
            tmp.rectTransform.sizeDelta = new Vector2(20f, 5f);
            tmp.transform.localScale = Vector3.one;
            tmp.ForceMeshUpdate();
            var values = tmp.GetPreferredValues(value);
            var scale = Mathf.Min(width / Mathf.Max(values.x, .01f), height / Mathf.Max(values.y, .01f));
            tmp.transform.localScale = Vector3.one * scale;
            tmp.ForceMeshUpdate();
            EditorUtility.SetDirty(tmp);
        }

        static void ValidateVisibleGlyphs()
        {
            foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!text.gameObject.activeInHierarchy || !text.GetComponent<Renderer>().enabled) continue;
                foreach (var character in text.text)
                    if (character != '\n' && !text.font.HasCharacter(character))
                        throw new InvalidOperationException($"Missing glyph {character} in {text.name}");
            }
        }
    }
}
