using System.Linq; using UnityEngine;
var lis = Object.FindAnyObjectByType<AudioListener>(); var lp = lis ? lis.transform.position : Vector3.zero;
return string.Join("\n", Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying && a.loop)
  .Select(a => new { a, d = Vector3.Distance(a.transform.position, lp) }).Where(x => x.a.spatialBlend < .5f || x.d < x.a.maxDistance).OrderBy(x => x.d)
  .Select(x => $"{x.a.name}[{(x.a.clip ? x.a.clip.name : "-")}] v{x.a.volume:F2} d{x.d:F1} max{x.a.maxDistance:F0} blend{x.a.spatialBlend:F1} t{x.a.time:F2}"));
