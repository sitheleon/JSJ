using UnityEngine; using Reservoir;
var gsm = GameStateManager.Instance; if (gsm != null && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing);
var st = Object.FindAnyObjectByType<StorySubtitles>();
foreach (var e in IncidentLog.Entries) if (e.unlock != null) st.MarkSpoken(e.unlock);
var log = IncidentLog.Current; if (log == null) return "no log";
log.SetOpen(false); log.SetOpen(true);
var body = typeof(IncidentLog).GetField("body", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(log) as TMPro.TMP_Text;
body.ForceMeshUpdate();
return $"open={log.IsOpen} unlocked={log.UnlockedCount} font={body.fontSize:F1} overflow={body.isTextOverflowing} pages={body.textInfo.pageCount} prefH={body.preferredHeight:F0}/{body.rectTransform.rect.height:F0}";
