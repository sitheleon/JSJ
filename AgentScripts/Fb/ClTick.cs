using UnityEngine; using Reservoir;
GameStateManager.Instance.SetState(ReservoirGameState.Playing); Time.timeScale = 1;
var th = Object.FindAnyObjectByType<ChemlightThrower>(); var s = th.Last;
return $"t {Time.time:F1} holding {th.Holding} bright {(s ? s.Brightness : -1):F2} lod0 {(s ? s.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0].isVisible : false)}";
