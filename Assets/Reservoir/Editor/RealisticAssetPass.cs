#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// STEP 09 — realistic look using CC0 assets from Poly Haven (polyhaven.com, CC0 1.0).
    /// Assets live in Assets/_Game/Realistic (Textures/&lt;id&gt;, Models/&lt;id&gt;).
    ///  · PBR textures replace the ArtPass environment materials in place
    ///  · stretched primitive cubes/cylinders get world-scaled UVs
    ///  · Final scene: real pistol view model, fluorescent fixtures, crates and props
    /// Safe to re-run: materials are rewritten, props/pistol are skipped if already present.
    /// </summary>
    public static partial class RealisticAssetPass
    {
        const string Root = "Assets/_Game/Realistic";
        const string MatDir = Root + "/Materials";
        const string MeshDir = Root + "/Meshes";
        const string PropsRoot = "RealisticProps";
        const float Tile = 2.5f; // metres per texture repeat

        static readonly (string material, string texture, float smoothScale, Color tint)[] Environment =
        {
            ("M_Concrete_Damp", "concrete_wall_008", .9f, new Color(.78f, .8f, .78f)),
            ("M_Concrete_Dirty", "dirty_concrete", .85f, new Color(.7f, .72f, .68f)),
            ("M_Floor_Wet", "concrete_floor_worn_001", 1.6f, new Color(.62f, .66f, .64f)),
            ("M_Metal_Rusted", "rusty_metal_02", 1f, Color.white),
            ("M_Metal_Painted", "green_metal_rust", 1f, new Color(.85f, .9f, .88f)),
            ("M_Pipe_Old", "rust_coarse_01", 1f, new Color(.9f, .85f, .8f)),
        };

        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();

        [MenuItem("Reservoir/STEP 09/Apply Realistic CC0 Assets")]
        public static void Menu()
        {
            string result = Apply();
            Debug.Log("[STEP09] " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 09", result, "OK");
        }

        public static string Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            if (!AssetDatabase.IsValidFolder(Root)) throw new InvalidOperationException(Root + " missing.");
            Folder(MatDir);
            Folder(MeshDir);
            meshCache.Clear();
            models.Clear();

            ConfigureTextures();
            var envMaterials = UpgradeEnvironmentMaterials();
            ImportModels();

            var log = new List<string>();
            foreach (var path in new[] { FrontendBuilder.FinalPath, FrontendBuilder.MenuPath })
            {
                if (!File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int uv = FixPrimitiveUVs(envMaterials);
                string extra = "";
                if (path == FrontendBuilder.FinalPath)
                    extra = $", pistol={ReplacePistol()}, fixtures={ReplaceFixtures()}, props={PlaceProps()}";
                var scene = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.Add($"{Path.GetFileNameWithoutExtension(path)}: uv-fixed={uv}{extra}");
            }
            AssetDatabase.SaveAssets();
            return $"{envMaterials.Count} environment materials → PBR, {models.Count} CC0 models imported. " + string.Join("; ", log);
        }

        // ------------------------------------------------------------------ textures & materials

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                string file = Path.GetFileName(path);
                bool normal = file.Contains("_nor_gl_"), mask = file.Contains("_mask_");
                var wantType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool wantSrgb = !normal && !mask;
                if (importer.textureType == wantType && importer.sRGBTexture == wantSrgb && importer.maxTextureSize == 2048 &&
                    importer.mipmapEnabled && importer.anisoLevel == 4) continue;
                importer.textureType = wantType;
                importer.sRGBTexture = wantSrgb;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 2048;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }

        static (Texture2D diff, Texture2D normal, Texture2D mask) TextureSet(string folder, string prefix)
        {
            Texture2D Find(string kind) => AssetDatabase.FindAssets(prefix + kind, new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(prefix + kind))
                .Select(AssetDatabase.LoadAssetAtPath<Texture2D>).FirstOrDefault(t => t != null);
            return (Find("_diff_"), Find("_nor_gl_"), Find("_mask_"));
        }

        static void ApplyPbr(Material m, (Texture2D diff, Texture2D normal, Texture2D mask) set, Color tint, float smoothScale, Vector2 tiling)
        {
            if (m.shader == null || m.shader.name != "Universal Render Pipeline/Lit")
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", tint);
            if (set.diff != null) { m.SetTexture("_BaseMap", set.diff); m.SetTexture("_MainTex", set.diff); }
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureScale("_MainTex", tiling);
            if (set.normal != null)
            {
                m.SetTexture("_BumpMap", set.normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (set.mask != null)
            {
                m.SetTexture("_MetallicGlossMap", set.mask);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", Mathf.Clamp(smoothScale * .5f, 0f, 1f));
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", set.mask);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            EditorUtility.SetDirty(m);
        }

        static HashSet<Material> UpgradeEnvironmentMaterials()
        {
            var result = new HashSet<Material>();
            foreach (var (name, texture, smooth, tint) in Environment)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(ArtPassBuilder.Art + "/Materials/" + name + ".mat");
                if (m == null) continue;
                var set = TextureSet(Root + "/Textures/" + texture, texture);
                if (set.diff == null) throw new InvalidOperationException("Texture set missing: " + texture);
                ApplyPbr(m, set, tint, smooth, Vector2.one);
                result.Add(m);
            }
            return result;
        }

        // ------------------------------------------------------------------ models

        static void ImportModels()
        {
            foreach (var dir in AssetDatabase.GetSubFolders(Root + "/Models"))
            {
                string id = Path.GetFileName(dir);
                string fbx = AssetDatabase.FindAssets("t:Model", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                if (fbx == null) continue;
                var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
                bool changed = false;
                if (!importer.bakeAxisConversion) { importer.bakeAxisConversion = true; changed = true; }
                if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
                if (importer.importCameras || importer.importLights) { importer.importCameras = false; importer.importLights = false; changed = true; }
                bool readable = id == "service_pistol" || id == "mounted_fluorescent_lights";
                if (importer.isReadable != readable) { importer.isReadable = readable; changed = true; }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                { importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
                if (changed) importer.SaveAndReimport();

                // One URP material per texture set, remapped onto the FBX's embedded materials by name.
                var prefixes = AssetDatabase.FindAssets("_diff_", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath)
                    .Select(p => Path.GetFileNameWithoutExtension(p)).Where(n => n.Contains("_diff_"))
                    .Select(n => n.Substring(0, n.IndexOf("_diff_", StringComparison.Ordinal))).Distinct().ToList();
                var mats = new Dictionary<string, Material>();
                foreach (var prefix in prefixes)
                {
                    string matPath = $"{MatDir}/M_{prefix}.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (m == null)
                    {
                        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        AssetDatabase.CreateAsset(m, matPath);
                    }
                    ApplyPbr(m, TextureSet(dir, prefix), Color.white, 2f, Vector2.one);
                    if (id == "mounted_fluorescent_lights")
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
                        m.SetColor("_EmissionColor", new Color(.75f, .85f, .9f) * .9f);
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    mats[prefix] = m;
                }
                if (mats.Count > 0)
                {
                    bool remapped = false;
                    foreach (var embedded in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>())
                    {
                        var target = BestMatch(embedded.name, mats);
                        var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                        if (importer.GetExternalObjectMap().TryGetValue(key, out var existing) && existing == target) continue;
                        importer.AddRemap(key, target);
                        remapped = true;
                    }
                    if (remapped) importer.SaveAndReimport();
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (model != null) models[id] = model;
            }
        }

        static Material BestMatch(string name, Dictionary<string, Material> mats)
        {
            string n = name.ToLowerInvariant();
            var exact = mats.Keys.FirstOrDefault(k => k.ToLowerInvariant() == n);
            if (exact != null) return mats[exact];
            var contains = mats.Keys.Where(k => n.Contains(k.ToLowerInvariant()) || k.ToLowerInvariant().Contains(n))
                .OrderByDescending(k => k.Length).FirstOrDefault();
            if (contains != null) return mats[contains];
            // Compare by the suffix after the shared model id (e.g. "_body", "_glass").
            var bySuffix = mats.Keys.FirstOrDefault(k => { var s = k.Split('_').Last().ToLowerInvariant(); return s.Length > 2 && n.Contains(s); });
            return mats[bySuffix ?? mats.Keys.OrderBy(k => k.Length).First()];
        }

        // ------------------------------------------------------------------ UVs

        static int FixPrimitiveUVs(HashSet<Material> env)
        {
            int count = 0;
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var mesh = filter.sharedMesh;
                if (renderer == null || mesh == null || !env.Contains(renderer.sharedMaterial)) continue;
                Vector3 s = filter.transform.lossyScale;
                s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                Mesh replacement = mesh.name == "Cube" ? BoxMesh(s) : mesh.name == "Cylinder" ? CylinderMesh(s) : null;
                if (replacement == null) continue;
                filter.sharedMesh = replacement;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                count++;
            }
            return count;
        }

        static string Key(string kind, Vector3 s) => $"{kind}_{s.x:0.00}x{s.y:0.00}x{s.z:0.00}".Replace('.', 'p');

        static Mesh Cached(string key, Func<Mesh> build)
        {
            if (meshCache.TryGetValue(key, out var mesh)) return mesh;
            string path = $"{MeshDir}/{key}.asset";
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = build();
                mesh.name = key;
                AssetDatabase.CreateAsset(mesh, path);
            }
            meshCache[key] = mesh;
            return mesh;
        }

        static Mesh BoxMesh(Vector3 s) => Cached(Key("BoxUV", s), () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<Vector4>(); var tri = new List<int>();
            void Face(Vector3 normal, Vector3 u, Vector3 w, float uSize, float vSize)
            {
                int b = v.Count;
                Vector3 c = normal * .5f;
                Vector3[] corners = { c - u * .5f - w * .5f, c + u * .5f - w * .5f, c + u * .5f + w * .5f, c - u * .5f + w * .5f };
                Vector2[] uvs = { new Vector2(0, 0), new Vector2(uSize, 0), new Vector2(uSize, vSize), new Vector2(0, vSize) };
                for (int i = 0; i < 4; i++) { v.Add(corners[i]); n.Add(normal); uv.Add(uvs[i]); t.Add(new Vector4(u.x, u.y, u.z, 1)); }
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            Face(Vector3.right, Vector3.back, Vector3.up, s.z / Tile, s.y / Tile);
            Face(Vector3.left, Vector3.forward, Vector3.up, s.z / Tile, s.y / Tile);
            Face(Vector3.up, Vector3.right, Vector3.back, s.x / Tile, s.z / Tile);
            Face(Vector3.down, Vector3.right, Vector3.forward, s.x / Tile, s.z / Tile);
            Face(Vector3.forward, Vector3.right, Vector3.up, s.x / Tile, s.y / Tile);
            Face(Vector3.back, Vector3.left, Vector3.up, s.x / Tile, s.y / Tile);
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTangents(t); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        });

        static Mesh CylinderMesh(Vector3 s) => Cached(Key("CylUV", s), () =>
        {
            var source = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var mesh = Object.Instantiate(source);
            float around = Mathf.PI * Mathf.Max(s.x, s.z) / Tile, along = 2f * s.y / Tile;
            var uv = mesh.uv;
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].x * Mathf.Max(around, .25f), uv[i].y * Mathf.Max(along, .25f));
            mesh.uv = uv;
            mesh.RecalculateTangents();
            return mesh;
        });

        // ------------------------------------------------------------------ fitting helpers

        static Bounds LocalBounds(Transform root, IEnumerable<Renderer> renderers)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static GameObject Spawn(string id, Transform parent)
        {
            if (!models.TryGetValue(id, out var asset)) return null;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
            g.transform.SetParent(parent, false);
            return g;
        }

        // ------------------------------------------------------------------ pistol

        static string ReplacePistol()
        {
            var weapon = Object.FindAnyObjectByType<PlayerWeapon>();
            if (weapon == null) return "no weapon";
            var so = new SerializedObject(weapon);
            var viewModel = so.FindProperty("viewModel").objectReferenceValue as Transform;
            var flash = so.FindProperty("muzzleFlash").objectReferenceValue as GameObject;
            if (viewModel == null) return "no view model";
            var pivot = viewModel.Find("ArtReloadPivot") ?? viewModel;
            var existing = pivot.Find("CC0_ServicePistol");

            // Old parts live under the whole view model: the prefab's own parts (Slide, Frame, Grip…)
            // could not be moved under ArtReloadPivot, so search from viewModel, not the pivot.
            var old = viewModel.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => flash == null || !r.transform.IsChildOf(flash.transform))
                .Where(r => existing == null || !r.transform.IsChildOf(existing))
                .ToList();
            if (old.Count == 0) return "no old meshes";
            var target = LocalBounds(pivot, old);
            int layer = old[0].gameObject.layer;

            GameObject pistol;
            if (existing != null)
            {
                pistol = existing.gameObject;
                pistol.transform.localPosition = Vector3.zero;
                pistol.transform.localScale = Vector3.one;
            }
            else
            {
                pistol = Spawn("service_pistol", pivot);
                if (pistol == null) return "model missing";
                pistol.name = "CC0_ServicePistol";
            }
            string trimmed = TrimPistolParts(pistol);
            OrientPistol(pistol.transform);

            var b = LocalBounds(pivot, pistol.GetComponentsInChildren<MeshRenderer>(false));
            float scale = target.size.z / Mathf.Max(b.size.z, .001f);
            pistol.transform.localScale *= scale;
            b = LocalBounds(pivot, pistol.GetComponentsInChildren<MeshRenderer>(false));
            // Align the muzzle end and the top of the slide with the old model.
            pistol.transform.localPosition += new Vector3(target.center.x - b.center.x, target.max.y - b.max.y, target.max.z - b.max.z);

            foreach (var t in pistol.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var r in pistol.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var r in old) { r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
            return (existing != null ? "refitted" : "replaced") + $" (hid {old.Count} old parts; {trimmed})";
        }

        /// <summary>
        /// The Poly Haven FBX holds two variants of each part (_a/_b) plus a spare magazine and a
        /// loose bullet laid out beside the gun. Keep one assembled gun (_a set) and deactivate the rest.
        /// </summary>
        static string TrimPistolParts(GameObject pistol)
        {
            var renderers = pistol.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in renderers) r.gameObject.SetActive(true);
            var body = renderers.FirstOrDefault(r => r.name.EndsWith("pistol_a"));
            if (body == null) return "no _a body, kept all parts";
            var bodyBounds = body.bounds;
            bodyBounds.Expand(.01f * Mathf.Max(bodyBounds.size.x, bodyBounds.size.y, bodyBounds.size.z));

            var hidden = new List<string>();
            foreach (var r in renderers)
            {
                string n = r.name;
                bool keep = n.EndsWith("_a");
                if (n.Contains("magazine_loaded")) keep = bodyBounds.Intersects(r.bounds);
                if (n.Contains("bullet") || n.Contains("magazine_empty") || n.EndsWith("_b")) keep = false;
                // Anything not touching the gun body is a display piece.
                if (keep && r != body && !bodyBounds.Intersects(r.bounds)) keep = false;
                if (keep) continue;
                r.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(r.gameObject);
                hidden.Add(n.Replace("service_pistol_", ""));
            }
            return "hid model extras: " + string.Join(", ", hidden);
        }

        [MenuItem("Reservoir/STEP 09/Fix Pistol (hide old gun, refit new)")]
        public static void FixPistolMenu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save the open scene(s) first.");
            EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            models.Clear();
            foreach (var dir in AssetDatabase.GetSubFolders(Root + "/Models"))
            {
                var fbx = AssetDatabase.FindAssets("t:Model", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                if (fbx != null) models[Path.GetFileName(dir)] = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            }
            string result = ReplacePistol();
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[STEP09] Pistol: " + result);
            EditorUtility.DisplayDialog("Reservoir STEP 09", "Pistol: " + result, "OK");
        }

        /// <summary>Rotates the model so the barrel points +Z, the grip points -Y, and it stands upright.</summary>
        static void OrientPistol(Transform pistol)
        {
            var points = new List<Vector3>();
            foreach (var mf in pistol.GetComponentsInChildren<MeshFilter>(false))
                if (mf.sharedMesh != null)
                    points.AddRange(mf.sharedMesh.vertices.Select(v => pistol.InverseTransformPoint(mf.transform.TransformPoint(v))));
            if (points.Count == 0) return;
            var min = points.Aggregate(Vector3.Min); var max = points.Aggregate(Vector3.Max);
            var size = max - min; var center = (min + max) * .5f;
            int[] order = Enumerable.Range(0, 3).OrderByDescending(i => size[i]).ToArray();
            int lengthAxis = order[0], heightAxis = order[1];
            Vector3 Axis(int i) { var a = Vector3.zero; a[i] = 1; return a; }

            // Grip side along the height axis: the half whose extent along the barrel is shorter.
            float Extent(IEnumerable<Vector3> ps) { var l = ps.Select(p => p[lengthAxis]).ToList(); return l.Count == 0 ? 0 : l.Max() - l.Min(); }
            var upper = points.Where(p => p[heightAxis] > center[heightAxis]).ToList();
            var lower = points.Where(p => p[heightAxis] <= center[heightAxis]).ToList();
            bool gripIsLower = Extent(lower) <= Extent(upper);
            Vector3 up = Axis(heightAxis) * (gripIsLower ? 1 : -1);
            var grip = gripIsLower ? lower : upper;
            // Muzzle is opposite the grip along the barrel axis.
            float gripMean = grip.Average(p => p[lengthAxis]);
            Vector3 forward = Axis(lengthAxis) * (gripMean < center[lengthAxis] ? 1 : -1);
            pistol.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
        }

        // ------------------------------------------------------------------ fixtures

        static int ReplaceFixtures()
        {
            if (!models.ContainsKey("mounted_fluorescent_lights")) return 0;
            int count = 0;
            foreach (var strip in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r => r.name == "LightStrip").ToList())
            {
                var parent = strip.transform.parent;
                if (parent != null && parent.Cast<Transform>().Any(t => t.name == "CC0_Fluorescent" && (t.position - strip.transform.position).sqrMagnitude < .25f)) continue;
                var housing = parent == null ? null : parent.Cast<Transform>()
                    .Where(t => t.name == "LightHousing" && (t.position - strip.transform.position).sqrMagnitude < .09f)
                    .Select(t => t.GetComponent<MeshRenderer>()).FirstOrDefault(r => r != null);
                var lamp = Spawn("mounted_fluorescent_lights", parent);
                if (lamp == null) break;
                lamp.name = "CC0_Fluorescent";
                lamp.transform.position = strip.transform.position;
                lamp.transform.rotation = strip.transform.rotation;
                var b = LocalBounds(lamp.transform, lamp.GetComponentsInChildren<MeshRenderer>(true));
                if (b.size.z > b.size.x) lamp.transform.rotation *= Quaternion.Euler(0, 90, 0);
                float length = Mathf.Max(b.size.x, b.size.z);
                lamp.transform.localScale *= 1.25f / Mathf.Max(length, .01f);
                float top = (housing != null ? housing.bounds.max.y : strip.bounds.max.y);
                var wb = lamp.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                lamp.transform.position += Vector3.up * (top - wb.max.y);
                foreach (var r in lamp.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                strip.enabled = false;
                if (housing != null) housing.enabled = false;
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ props

        static int PlaceProps()
        {
            if (GameObject.Find(PropsRoot) != null) return 0;
            var root = new GameObject(PropsRoot).transform;
            int count = 0;

            // Visual crates over the STEP 08 cover cubes (colliders/NavMesh stay as they are).
            string[] crateModels = { "wooden_crate_01", "old_military_crate", "plastic_crate_01" };
            int crateIndex = 0;
            foreach (var cube in Object.FindObjectsByType<MeshRenderer>().Where(r => r.name == "Crate").ToList())
            {
                var crate = Spawn(crateModels[crateIndex++ % crateModels.Length], cube.transform.parent);
                if (crate == null) continue;
                crate.name = "CC0_Crate";
                FitInto(crate.transform, cube.bounds);
                cube.enabled = false;
                count++;
            }

            // (model, position, yaw, solid)
            var dressing = new (string id, Vector3 pos, float yaw, bool solid)[]
            {
                // 01 basement
                ("cardboard_box_01", new Vector3(3.2f, 0, 1.2f), 12, true),
                ("cardboard_box_01", new Vector3(3.3f, 0, 2.3f), -20, true),
                ("metal_jerrycan", new Vector3(-3.4f, 0, 4.2f), 80, true),
                ("plastic_crate_01", new Vector3(3.2f, 0, 15.6f), 5, true),
                ("can_rusted", new Vector3(-3.1f, 0, 14.2f), 40, false),
                ("power_box_01", new Vector3(-3.85f, 1.4f, 11f), 90, false),
                // 02 reservoir (east edge)
                ("barrel_03", new Vector3(9f, 0, 20.4f), 0, true),
                ("barrel_03", new Vector3(8.9f, 0, 40.6f), 30, true),
                // 03 control room
                ("metal_tool_chest", new Vector3(-6.2f, 0, 56.8f), 90, true),
                ("utility_box_01", new Vector3(6.85f, 1.3f, 56f), -90, false),
                ("korean_fire_extinguisher_01", new Vector3(6.5f, 0, 43.2f), -90, true),
                ("metal_trash_can", new Vector3(-6.2f, 0, 43.4f), 0, true),
                // 05 filtration hall
                ("barrel_03", new Vector3(-27.6f, 0, 54.6f), 0, true),
                ("barrel_03", new Vector3(-26.6f, 0, 54.7f), 45, true),
                ("old_military_crate", new Vector3(-20f, 0, 54.7f), 0, true),
                ("power_box_01", new Vector3(-16f, 1.4f, 55.3f), 180, false),
                // 06 flooded gallery
                ("metal_jerrycan", new Vector3(12f, 0, 43.4f), 10, true),
                ("barrel_03", new Vector3(27.6f, 0, 54.6f), 0, true),
                ("barrel_03", new Vector3(20f, 0, 54.7f), 70, true),
                ("power_box_01", new Vector3(16f, 1.4f, 42.7f), 0, false),
                // 04 pipe corridor
                ("can_rusted", new Vector3(2.05f, 0, 62f), 0, false),
                ("korean_fire_extinguisher_01", new Vector3(-2.1f, 0, 66f), 90, false),
            };
            foreach (var (id, pos, yaw, solid) in dressing)
            {
                var g = Spawn(id, root);
                if (g == null) continue;
                g.name = "CC0_" + id;
                g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
                var rs = g.GetComponentsInChildren<MeshRenderer>(true);
                if (rs.Length == 0) continue;
                var wb = rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                if (pos.y <= .01f) g.transform.position += Vector3.up * (pos.y - wb.min.y); // sit on the floor
                if (solid)
                {
                    var lb = LocalBounds(g.transform, rs);
                    var box = g.AddComponent<BoxCollider>();
                    box.center = lb.center;
                    box.size = lb.size;
                    var obstacle = g.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.center = lb.center;
                    obstacle.size = lb.size;
                    obstacle.carving = true;
                    obstacle.carveOnlyStationary = true;
                }
                count++;
            }
            return count;
        }

        static void FitInto(Transform model, Bounds target)
        {
            var rs = model.GetComponentsInChildren<MeshRenderer>(true);
            var lb = LocalBounds(model, rs);
            model.localScale = Vector3.Scale(model.localScale, new Vector3(
                target.size.x / Mathf.Max(lb.size.x, .01f), target.size.y / Mathf.Max(lb.size.y, .01f), target.size.z / Mathf.Max(lb.size.z, .01f)));
            var wb = rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            model.position += target.center - wb.center;
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            Folder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
#endif
