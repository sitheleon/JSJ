using UnityEngine; using Reservoir; using System.Threading.Tasks;
var g = GameStateManager.Instance; var p = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var hp = p.GetComponent<PlayerHealth>(); var mm = Object.FindAnyObjectByType<MissionManager>();
if (mm.Player == null) typeof(MissionManager).GetField("player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(mm, hp);
Object.FindAnyObjectByType<MainPumpController>()?.RestoreSavedState(false); mm.RestoreSavedStage(MissionStage.Escape);
var seq = Object.FindAnyObjectByType<ExitSequence>(); var pad = Object.FindAnyObjectByType<ExitKeypad>(FindObjectsInactive.Include);
var cc = p.GetComponent<CharacterController>(); cc.enabled = false; p.transform.position = new Vector3(27.9f, -13.5f, 114f); cc.enabled = true;
await Task.Yield(); pad.Submit("7392"); var sb = new System.Text.StringBuilder(); bool src = false;
while (seq.Elapsed < 20f) { if (g.State == ReservoirGameState.Paused) g.SetState(ReservoirGameState.Playing); hp.Invulnerable = true; Time.timeScale = 1f;
 if (!src && seq.floodSources.Length > 0 && seq.floodSources[0] != null && seq.floodSources[0].isPlaying) { src = true; sb.Append($"outlets gushing at {seq.Elapsed:F1}s; "); }
 if (seq.Flooded) { sb.Append($"hall flooded (speed-up) at {seq.Elapsed:F1}s"); break; } await Task.Yield(); }
return sb.ToString();
