using UnityEngine; using Reservoir; using System.Threading.Tasks;
var s = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include);
var es = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
s.PlayOnce("probe_line", "테스트 대사"); await Task.Yield(); await Task.Yield();
var panel = (GameObject)typeof(StorySubtitles).GetField("panel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s);
return $"show {s.showLines} spoken {s.HasSpoken("probe_line")} panelActive {(panel != null && panel.activeSelf)} text '{s.CurrentLine}' | exit floodAt {es.floodAt} ft {es.floodTime} sp {es.speedMul} dirty {UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty}";
