using UnityEngine; using Reservoir;
public static class Ui {
 public static string Sub() { var s = Object.FindAnyObjectByType<StorySubtitles>(); s.PlayOnce("test_" + Time.frameCount, "물속에서는 느려지고 목이 더 빨리 마른다... 이 자막 위치 확인."); Object.FindAnyObjectByType<CombatHUD>().ShowItemMessage("사건일지 갱신: 사건 1 — 지하 1층, 물 소리  —  [J] 사건일지", true); return "ok"; }
 public static string Log(bool open) { var s = Object.FindAnyObjectByType<StorySubtitles>(); s.MarkSpoken("incident1_0"); s.MarkSpoken("incident2_0"); s.MarkSpoken("enemy"); var l = IncidentLog.Current; if (l == null) return "no log"; l.SetOpen(open); return "open " + l.IsOpen; }
}
