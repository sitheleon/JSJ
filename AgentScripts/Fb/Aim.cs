using UnityEngine; using Reservoir;
public static class Aim { public static string Go(float x, float y, float z) {
 var fp = Object.FindAnyObjectByType<FlashlightPickup>(); var d = new Vector3(x,y,z).normalized;
 fp.transform.rotation = Quaternion.FromToRotation(Vector3.up, d);
 foreach (var l in fp.GetComponentsInChildren<Light>()) if (l.type == LightType.Spot) l.transform.rotation = Quaternion.LookRotation(d);
 var cone = fp.transform.Find("FB_BeamCone"); if (cone) cone.rotation = Quaternion.LookRotation(d);
 bool hit = Physics.Raycast(fp.transform.position + d * .25f, d, out var h, 10f); return "hit " + (hit ? h.collider.name + " " + h.point + " dist " + h.distance : "none"); } }
