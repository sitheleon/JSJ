using System.Collections;
using UnityEngine;
namespace Reservoir
{
    public sealed class EnemyDiscovery : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private EnemyAI[] enemies;
        [SerializeField] private StorySubtitles subtitles;
        private IEnumerator Start()
        {
            var interval = new WaitForSeconds(.2f);
            while (true)
            {
                foreach (var enemy in enemies)
                {
                    if (enemy == null || enemy.State == EnemyState.Dead) continue;
                    Vector3 point = enemy.transform.position + Vector3.up * 1.3f;
                    Vector3 view = playerCamera.WorldToViewportPoint(point);
                    if (view.z <= 0 || view.z > 15 || view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1) continue;
                    Vector3 origin = playerCamera.transform.position;
                    if (Physics.Raycast(origin, point - origin, out var hit, 15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<EnemyAI>() == enemy)
                    {
                        subtitles.PlayOnce("enemy", "저게... 사람이야?");
                        yield break;
                    }
                }
                yield return interval;
            }
        }
    }
}