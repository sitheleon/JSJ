using System.Linq; using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var lis = Object.FindAnyObjectByType<AudioListener>(); var lp = lis ? lis.transform.position : Vector3.zero;
var s = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying && !a.loop)
  .Select(a => $"{a.name}[{(a.clip ? a.clip.name : "oneshot")}] v{a.volume:F2} d{Vector3.Distance(a.transform.position, lp):F1}");
return $"t={Time.timeSinceLevelLoad:F2} ts={Time.timeScale} | " + string.Join(" ; ", s);
