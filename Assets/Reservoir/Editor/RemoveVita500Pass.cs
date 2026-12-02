#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    /// <summary>
    /// Removes every Vita500 pickup from the final level. The item type stays in code so older saves holding
    /// a Vita500 in the inventory still load; the prototype scenes (and their tests) are left as they were.
    /// </summary>
    public static class RemoveVita500Pass
    {
        [MenuItem("Reservoir/STEP 17/Remove Vita500 From Final Level")]
        static void Menu() => Debug.Log(Apply());

        public static string Apply()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var vitas = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.ItemType == RecoveryItemType.Vita500).ToArray();
            var sb = new System.Text.StringBuilder("removed " + vitas.Length + ":");
            foreach (var p in vitas)
            {
                sb.Append(" " + p.name + p.transform.position);
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(p.gameObject) ?? p.gameObject;
                Object.DestroyImmediate(root);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            int left = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(p => p.ItemType == RecoveryItemType.Vita500);
            return sb + "\nremaining " + left;
        }

        /// <summary>Former Vita500 spots in the final level, now Bacchus.</summary>
        static readonly Vector3[] FormerVita = { new Vector3(8f, 0f, 39f), new Vector3(-1.5f, 0f, 73f), new Vector3(26.5f, 0f, 53.5f) };

        public static string PlaceBacchus()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath) EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Reservoir/Prefabs/Recovery/PF_Bacchus.prefab");
            var parent = GameObject.Find("RecoveryPickups");
            var existing = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var sb = new System.Text.StringBuilder();
            int n = 0;
            foreach (var pos in FormerVita)
            {
                if (existing.Any(p => p.ItemType == RecoveryItemType.Bacchus && Vector3.Distance(p.transform.position, pos) < .5f)) { sb.AppendLine("already at " + pos); continue; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(asset, SceneManager.GetActiveScene());
                if (parent != null) g.transform.SetParent(parent.transform, false);
                g.transform.position = pos;
                g.name = "Bacchus_FormerVita_" + n++;
                var id = g.GetComponent<StableSaveId>() ?? g.AddComponent<StableSaveId>();
                id.Assign(System.Guid.NewGuid().ToString("N"));
                EditorUtility.SetDirty(id);
                sb.AppendLine("placed " + g.name + " at " + pos);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            int count = Object.FindObjectsByType<RecoveryPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(p => p.ItemType == RecoveryItemType.Bacchus);
            return sb + "bacchus total " + count;
        }
    }
}
#endif
