using UnityEngine; using Reservoir;
var player = Object.FindAnyObjectByType<PlayerInteractor>(); var fpc = player.GetComponent<ReservoirFirstPersonController>();
var cam = fpc.PlayerCamera; var ray = cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
var hits = Physics.RaycastAll(ray, 3f, ~0, QueryTriggerInteraction.Ignore);
System.Array.Sort(hits, (a,b)=>a.distance.CompareTo(b.distance));
var s = $"cam {cam.transform.position:F2} fwd {cam.transform.forward:F2} captured {fpc.InputCaptured} state {GameStateManager.Instance?.State} | ";
foreach (var h in hits) s += $"{h.collider.name}@{h.distance:F2} ";
return s;
