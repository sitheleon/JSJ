// Play-mode probe: throws the real Resources chemlight next to an idle resident on the open level and reports whether it is lured.
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using Reservoir;

var sb = new StringBuilder();
var gsm = GameStateManager.Instance;
void Play() { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); }
await Wait.Until(() => { Play(); return gsm == null || gsm.IsReady; });
for (int i = 0; i < 20; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }

var player = Object.FindAnyObjectByType<PlayerHealth>().transform;
// residents are dormant until their zone wakes them: wake one that is far from the player
var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(a => a.State == EnemyState.Idle && Vector3.Distance(a.transform.position, player.position) > 25f)
    .OrderBy(a => Vector3.Distance(a.transform.position, player.position)).FirstOrDefault();
if (e == null) return sb.Append("no idle enemy").ToString();
for (var t = e.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
for (int i = 0; i < 10; i++) { Play(); await System.Threading.Tasks.Task.Yield(); }
sb.AppendLine($"woke {e.name}: active {e.isActiveAndEnabled}, onNavMesh {e.Agent.isOnNavMesh}, state {e.State}");
Vector3 home = e.transform.position;
sb.AppendLine($"target {e.name} at {home}, player dist {Vector3.Distance(home, player.position):0.0}");

// a stick dropped from 1.5 m, 5 m to the side of it, landing through the real physics
NavMesh.SamplePosition(home + e.transform.right * 5f, out NavMeshHit spot, 4f, NavMesh.AllAreas);
var prefab = Resources.Load<ThrownChemlight>(ChemlightThrower.ResourcePath);
sb.AppendLine($"prefab {(prefab != null ? "ok" : "MISSING")}");
var stick = prefab != null ? Object.Instantiate(prefab, spot.position + Vector3.up * 1.5f, Quaternion.identity) : ThrownChemlight.CreateFallback(spot.position + Vector3.up * 1.5f, Quaternion.identity);
stick.Launch(new Vector3(.5f, 0f, 0f), Vector3.zero, null);
float t0 = Time.time;
await Wait.Until(() => { Play(); return stick.Luring || Time.time - t0 > 6f; });
sb.AppendLine($"luring after {Time.time - t0:0.00}s game time: {stick.Luring}, stick at {stick.transform.position}");
await Wait.Until(() => { Play(); return e.State == EnemyState.Lured || Time.time - t0 > 8f; });
sb.AppendLine($"enemy state {e.State}, stick.Lured {stick.Lured}");
float d0 = Vector3.Distance(e.transform.position, stick.transform.position);
float t1 = Time.time;
await Wait.Until(() => { Play(); return Time.time - t1 > 5f; });
sb.AppendLine($"dist to stick {d0:0.0} -> {Vector3.Distance(e.transform.position, stick.transform.position):0.0} after 5s, state {e.State}");
stick.Expire();
t1 = Time.time;
await Wait.Until(() => { Play(); return Time.time - t1 > .5f; });
sb.AppendLine($"after expire: {e.State}");
return sb.ToString();
