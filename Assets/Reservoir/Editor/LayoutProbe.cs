#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    /// <summary>Dev-only: dumps the final level hierarchy for the STEP 21 floor layout. Safe to delete.</summary>
    static class LayoutProbe
    {
        public static string Dump()
        {
            if (SceneManager.GetActiveScene().path != FrontendBuilder.FinalPath)
                EditorSceneManager.OpenScene(FrontendBuilder.FinalPath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                Walk(sb, root.transform, 0);
            sb.AppendLine("== components");
            void List<T>() where T : Component
            {
                foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Include))
                    sb.AppendLine(typeof(T).Name + " " + Path(c.transform) + " " + c.transform.position.ToString("F1") + (c.gameObject.activeInHierarchy ? "" : " (inactive)"));
            }
            List<ValveController>(); List<MainPumpController>(); List<EscapeDoor>(); List<EscapeTrigger>(); List<MissionZoneTrigger>();
            List<EnemyAI>(); List<EnemyWave>(); List<EnemyPack>(); List<RecoveryPickup>(); List<HorrorEventTrigger>(); List<WaterZone>();
            List<PlayerHealth>(); List<ReflectionProbe>(); List<Unity.AI.Navigation.NavMeshSurface>();
            return sb.ToString();
        }
        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
        static void Walk(StringBuilder sb, Transform t, int depth)
        {
            int total = t.GetComponentsInChildren<Transform>(true).Length;
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(" [").Append(total).Append("] ")
              .Append(t.position.ToString("F1")).Append(t.gameObject.activeSelf ? "" : " (off)")
              .Append(" {").Append(string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name))).AppendLine("}");
            if (depth < 2) foreach (Transform c in t) Walk(sb, c, depth + 1);
        }
    }
}
#endif
