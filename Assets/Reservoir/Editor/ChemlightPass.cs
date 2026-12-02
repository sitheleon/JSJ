#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Reservoir.Editor
{
    /// <summary>
    /// The chemlight item from Assets/_Game/Assets/clight.gltf (military 6" green chemlight: ribbed cap, pull ring,
    /// embossed Korean markings). The authored geometry is kept as it is — every rib and letter — and only regrouped
    /// by material into one mesh (tube / cap / text submeshes) scaled to 20 cm. Because the full detail is ~780k
    /// vertices, two lighter LODs are cut from the same parts (LOD1 drops the cap ribs, LOD2 also the text) so the
    /// detail shows wherever it can be seen and costs nothing at a distance.
    ///   PF_Chemlight            pickup (bag item, quickbar key 3)
    ///   Resources/Chemlight_Thrown   the cracked, glowing, thrown stick (ThrownChemlight)
    /// </summary>
    public static class ChemlightPass
    {
        const string ModelPath = "Assets/_Game/Assets/clight.gltf";
        const string OutFolder = "Assets/_Game/Assets/Chemlight";
        const string PickupPath = "Assets/Reservoir/Prefabs/Recovery/PF_Chemlight.prefab";
        const string ThrownPath = "Assets/Reservoir/Resources/Chemlight_Thrown.prefab";
        const string SourcePickup = "Assets/Reservoir/Prefabs/Recovery/PF_Bacchus.prefab";
        const float Length = .2f;                  // ring to tube end
        const float PickupHeight = .55f;
        static readonly Color TubeColor = new Color(.84f, .88f, .82f, 1f);
        static readonly Color CapColor = new Color(.1925f, .55f, .2223f, 1f); // as authored
        static readonly Color TextColor = new Color(.03f, .03f, .03f, 1f);
        // near the water bottles / Bacchus the player already walks to: start room, the -6 level, the far end, the deep wing
        // one stick by every drink in the final level (they are lures now, and get used up)
        static readonly string[] Anchors =
        {
            "WaterBottle_2", "Bacchus_FormerVita_0", "WaterBottle_7", "WaterBottle_Wing_9", "Bacchus_Wing_10",
            "WaterBottle_0", "WaterBottle_4", "WaterBottle_Wing_11", "Bacchus_1", "Bacchus_5", "Bacchus_FormerVita_1", "Bacchus_FormerVita_2",
        };

        [MenuItem("Reservoir/STEP 22/Chemlight Item")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            var sb = new System.Text.StringBuilder();
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/_Game/Assets", "Chemlight");
            if (!AssetDatabase.IsValidFolder("Assets/Reservoir/Resources")) AssetDatabase.CreateFolder("Assets/Reservoir", "Resources");

            var lods = BuildMeshes(sb, out float radius);
            if (lods == null) return sb.ToString();
            var tube = WaterBottlePass.Mat("M_Chemlight_Tube", TubeColor, false, .62f, OutFolder);
            // dark albedo: the glow light sits 20 cm above and would wash a light tube out to white; the colour comes from emission
            var tubeLit = WaterBottlePass.Mat("M_Chemlight_TubeLit", new Color(.05f, .14f, .07f, 1f), false, .15f, OutFolder);
            tubeLit.EnableKeyword("_EMISSION"); tubeLit.SetColor("_EmissionColor", Color.black);
            tubeLit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(tubeLit);
            var cap = WaterBottlePass.Mat("M_Chemlight_Cap", CapColor, false, .4f, OutFolder);
            var text = WaterBottlePass.Mat("M_Chemlight_Text", TextColor, false, .25f, OutFolder);

            BuildPickup(lods, new[] { tube, cap, text }, sb);
            BuildThrown(lods, new[] { tubeLit, cap, text }, radius, sb);
            AssetDatabase.SaveAssets();
            sb.AppendLine(Place());
            return sb.ToString();
        }

        /// <summary>LOD0 full / LOD1 no ribs / LOD2 no ribs or text; submeshes tube, cap, text.</summary>
        static Mesh[] BuildMeshes(System.Text.StringBuilder sb, out float radius)
        {
            radius = .015f;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { sb.AppendLine("model not found " + ModelPath); return null; }
            var temp = (GameObject)Object.Instantiate(model);
            try
            {
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); temp.transform.localScale = Vector3.one;
                var parts = temp.GetComponentsInChildren<MeshRenderer>(true)
                    .Select(r => (r, f: r.GetComponent<MeshFilter>()))
                    .Where(p => p.f != null && p.f.sharedMesh != null).ToArray();
                var bounds = new Bounds(parts[0].r.bounds.center, Vector3.zero);
                foreach (var (_, f) in parts) foreach (var v in f.sharedMesh.vertices) bounds.Encapsulate(f.transform.TransformPoint(v));
                float s = Length / bounds.size.y;
                var normalize = Matrix4x4.Scale(Vector3.one * s) * Matrix4x4.Translate(-bounds.center);
                sb.AppendLine($"model {parts.Length} parts, bounds {bounds.size} → scale {s:F6}");

                string Group(MeshRenderer r) { var n = r.sharedMaterial != null ? r.sharedMaterial.name : ""; return n.StartsWith("Body") ? "tube" : n.StartsWith("Cap") ? "cap" : "text"; }
                bool Rib(MeshRenderer r) => r.name.StartsWith("CapDeco");
                var body = parts.Where(p => Group(p.r) == "tube").ToArray();
                radius = body.Max(p => p.f.sharedMesh.bounds.extents.x) * s;

                Mesh Lod(string name, bool ribs, bool letters)
                {
                    var groups = new[] { "tube", "cap", "text" }.Select(g => parts
                        .Where(p => Group(p.r) == g && (ribs || !Rib(p.r)) && (letters || g != "text"))
                        .Select(p => new CombineInstance { mesh = p.f.sharedMesh, transform = normalize * p.f.transform.localToWorldMatrix }).ToArray()).ToArray();
                    var merged = groups.Select(g => { var m = new Mesh { indexFormat = IndexFormat.UInt32 }; if (g.Length > 0) m.CombineMeshes(g, true, true); return m; }).ToArray();
                    var all = new Mesh { indexFormat = IndexFormat.UInt32 };
                    all.CombineMeshes(merged.Select(m => new CombineInstance { mesh = m, transform = Matrix4x4.identity }).ToArray(), false, false);
                    // positions + normals only: the model is untextured, so UVs / tangents would just be weight
                    var clean = new Mesh { name = name, indexFormat = all.vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    clean.SetVertices(all.vertices); clean.SetNormals(all.normals);
                    clean.subMeshCount = all.subMeshCount;
                    for (int i = 0; i < all.subMeshCount; i++) clean.SetTriangles(all.GetTriangles(i), i, false);
                    clean.RecalculateBounds();
                    foreach (var m in merged) Object.DestroyImmediate(m);
                    Object.DestroyImmediate(all);
                    sb.AppendLine($"{name}: {clean.vertexCount} verts, submeshes {clean.subMeshCount}, size {clean.bounds.size:F3}");
                    return WaterBottlePass.SaveMesh(clean, $"{OutFolder}/{name}.asset");
                }
                return new[] { Lod("Chemlight_LOD0", true, true), Lod("Chemlight_LOD1", false, true), Lod("Chemlight_LOD2", false, false) };
            }
            finally { Object.DestroyImmediate(temp); }
        }

        /// <summary>A child with a LODGroup over the three meshes.</summary>
        static GameObject Model(Transform parent, string name, Mesh[] lods, Material[] mats)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var lodGroup = root.AddComponent<LODGroup>();
            float[] heights = { .05f, .016f, .002f };   // full detail within ~3.5 m, ribs off past that, text off past ~11 m, visible to ~90 m (it glows)
            var levels = new LOD[lods.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                var go = new GameObject("LOD" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = lods[i];
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = lods[i].subMeshCount == 3 ? mats : mats.Take(lods[i].subMeshCount).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
                levels[i] = new LOD(heights[i], new Renderer[] { r });
            }
            lodGroup.SetLODs(levels);
            lodGroup.RecalculateBounds();
            return root;
        }

        static void BuildPickup(Mesh[] lods, Material[] mats, System.Text.StringBuilder sb)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath) == null) AssetDatabase.CopyAsset(SourcePickup, PickupPath);
            var root = PrefabUtility.LoadPrefabContents(PickupPath);
            try
            {
                foreach (var n in new[] { "BacchusModel", "Label" }) { var t = root.transform.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
                var model = Model(root.transform, "ChemlightModel", lods, mats);
                // leaning, so the ring, the ribbed cap and the markings all turn past the player as it spins
                model.transform.localPosition = new Vector3(0, PickupHeight, 0);
                model.transform.localRotation = Quaternion.Euler(0f, 0f, 58f);

                var so = new SerializedObject(root.GetComponent<RecoveryPickup>());
                so.FindProperty("itemType").intValue = (int)RecoveryItemType.Chemlight;
                so.FindProperty("recoveryAmount").floatValue = 1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                var glow = root.transform.Find("PickupGlow");
                if (glow != null)
                {
                    glow.localPosition = new Vector3(0, PickupHeight + .3f, 0);
                    // neutral key light: a green one tinted the white tube and the green cap the same colour and flattened them
                    var l = glow.GetComponent<Light>(); if (l != null) l.color = new Color(1f, .95f, .86f);
                }
                var box = root.GetComponent<BoxCollider>();
                if (box != null) { box.center = new Vector3(0, PickupHeight, 0); box.size = new Vector3(.45f, .8f, .45f); }
                PrefabUtility.SaveAsPrefabAsset(root, PickupPath);
                sb.AppendLine("PF_Chemlight saved");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void BuildThrown(Mesh[] lods, Material[] mats, float radius, System.Text.StringBuilder sb)
        {
            var root = new GameObject("Chemlight_Thrown");
            try
            {
                var model = Model(root.transform, "ChemlightModel", lods, mats);
                var rb = root.AddComponent<Rigidbody>();
                rb.mass = .06f; rb.linearDamping = .05f; rb.angularDamping = .3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var col = root.AddComponent<CapsuleCollider>();
                col.direction = 1; col.radius = radius; col.height = Length * .97f; col.center = Vector3.zero;
                string pmPath = OutFolder + "/PM_Chemlight.physicMaterial";
                var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(pmPath);
                if (pm == null) { pm = new PhysicsMaterial("PM_Chemlight"); AssetDatabase.CreateAsset(pm, pmPath); }
                pm.bounciness = .28f; pm.dynamicFriction = .55f; pm.staticFriction = .7f;
                pm.bounceCombine = PhysicsMaterialCombine.Maximum; EditorUtility.SetDirty(pm);
                col.sharedMaterial = pm;

                var lg = new GameObject("Glow");
                lg.transform.SetParent(root.transform, false);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = ThrownChemlight.Green; l.range = 7f; l.intensity = 0f;
                l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;

                var c = root.AddComponent<ThrownChemlight>();
                var so = new SerializedObject(c);
                so.FindProperty("glow").objectReferenceValue = l;
                var tubes = so.FindProperty("tubes");
                var rs = model.GetComponentsInChildren<MeshRenderer>();
                tubes.arraySize = rs.Length;
                for (int i = 0; i < rs.Length; i++) tubes.GetArrayElementAtIndex(i).objectReferenceValue = rs[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ThrownPath);
                sb.AppendLine($"Chemlight_Thrown saved (collider r {radius:F4})");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static bool IsWater(Collider c) => c != null && (c.name.StartsWith("Water_") || c.GetComponentInParent<WaterZone>() != null);

        /// <summary>A pickup by each <see cref="Anchors"/> drink in the final level, ~1.2–2.4 m from it on open floor. Re-runnable.</summary>
        public static string Place()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
            var parent = GameObject.Find("RecoveryPickups");
            var sb = new System.Text.StringBuilder();
            var existing = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int n = existing.Count(p => p.ItemType == RecoveryItemType.Chemlight);
            Physics.SyncTransforms();
            foreach (var anchorName in Anchors)
            {
                var anchor = existing.FirstOrDefault(p => p.name == anchorName);
                if (anchor == null) { sb.AppendLine("no anchor " + anchorName); continue; }
                var a = anchor.transform.position;
                if (existing.Any(p => p != null && p.ItemType == RecoveryItemType.Chemlight && Vector3.Distance(p.transform.position, a) < 2.5f)) { sb.AppendLine("already near " + anchorName); continue; }
                Vector3? spot = null;
                // rings at 1.2 / 1.7 / 2.4 / 3.2 / 4 m; dry floor only (many drinks stand in pools, whose surface colliders are skipped)
                float[] rings = { 1.2f, 1.7f, 2.4f, 3.2f, 4f };
                for (int i = 0; i < rings.Length * 8 && spot == null; i++)
                {
                    float ang = i * 45f + (i / 8 % 2 == 1 ? 22.5f : 0f);
                    var p = a + Quaternion.Euler(0, ang, 0) * Vector3.forward * rings[i / 8];
                    var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
                    if (hits.Length == 0 || IsWater(hits[0].collider)) continue;   // nothing, or standing water over the floor
                    var hit = hits[0];
                    if (Mathf.Abs(hit.point.y - a.y) > .15f) continue;
                    if (Physics.OverlapCapsule(hit.point + Vector3.up * .5f, hit.point + Vector3.up * 1.4f, .35f, ~0, QueryTriggerInteraction.Ignore).Any(c => !IsWater(c))) continue;
                    Vector3 from = a + Vector3.up * .6f, to = hit.point + Vector3.up * .6f;
                    if (Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore).Any(h => !IsWater(h.collider))) continue;
                    spot = new Vector3(hit.point.x, a.y, hit.point.z);
                }
                if (spot == null) { sb.AppendLine("no free spot near " + anchorName); continue; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
                if (parent != null) g.transform.SetParent(parent.transform, false);
                g.transform.position = spot.Value;
                g.name = "Chemlight_" + n++;
                var id = g.GetComponent<StableSaveId>(); if (id == null) id = g.AddComponent<StableSaveId>();
                id.Assign(System.Guid.NewGuid().ToString("N"));
                EditorUtility.SetDirty(id);
                sb.AppendLine($"placed {g.name} at {spot.Value:F2} (near {anchorName})");
            }

            var player = Object.FindAnyObjectByType<ReservoirFirstPersonController>(FindObjectsInactive.Include);
            if (player != null)
            {
                var thrower = player.GetComponent<ChemlightThrower>(); if (thrower == null) thrower = player.gameObject.AddComponent<ChemlightThrower>();
                var so = new SerializedObject(thrower);
                so.FindProperty("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ThrownChemlight>(ThrownPath);
                so.ApplyModifiedPropertiesWithoutUndo();
                sb.AppendLine("thrower on player");
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            int count = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(p => p.ItemType == RecoveryItemType.Chemlight);
            return sb + "chemlights in level " + count;
        }
    }
}
#endif
