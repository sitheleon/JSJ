using System.Linq; using System.Text; using UnityEngine; using UnityEditor;
var sb = new StringBuilder();
var guids = AssetDatabase.FindAssets("t:AudioClip", new[]{"Assets/_Game", "Assets/Reservoir"});
string[] want = {"sfx_flicker_buzz","sfx_lights_zap","sfx_pipe_impact","fb_gear_0","fb_gear_1","fb_gear_2","fb_gear_3","fb_gear_4","enemy_step_0","enemy_step_1","enemy_step_2","물 떨어지는 소리","amb_water_drops","amb_corridor_drops","amb_electrical_hum","building_pipe_pressure","괴물 등장 소리 후보 2(efx)","괴물 등장 소리 후보 1(비명 소리)","fb_sting_0","fb_sting_1","fb_sting_2","sfx_gate_grind","sfx_exit_alarm","enemy_attack_0","enemy_attack_1","sfx_valve_turn","fb_pipe_burst","sfx_pipe_groan","breath_loop","player_heart_loop","브금 없이 소리 살짝 깔아도 좋을듯한_","reload","sfx_casing_a","enemy_idle_0","enemy_idle_1","enemy_idle_2","amb_pipe_flow","amb_ventilation","amb_pump_hum"};
foreach (var g in guids) {
  var path = AssetDatabase.GUIDToAssetPath(g); var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
  if (c == null || !want.Contains(c.name)) continue;
  if (c.loadType != AudioClipLoadType.DecompressOnLoad) { sb.AppendLine($"{c.name}: loadType {c.loadType} skip"); continue; }
  var d = new float[c.samples * c.channels]; if (!c.GetData(d, 0)) { sb.AppendLine(c.name + ": no data"); continue; }
  int win = c.frequency / 100; int n = c.samples / win; var env = new float[n];
  for (int i = 0; i < n; i++) { float s = 0; for (int k = 0; k < win; k++) { float v = d[(i * win + k) * c.channels]; s += v * v; } env[i] = Mathf.Sqrt(s / win); }
  float peak = env.Max(); int onsets = 0; float last = -1;
  for (int i = 1; i < n; i++) if (env[i] > peak * .25f && env[i] > env[i-1] * 1.8f && (i - last) > 3) { onsets++; last = i; }
  sb.AppendLine($"{c.name}: {c.length:F2}s onsets {onsets} ({onsets / c.length:F1}/s) peak {peak:F2}  {path}");
}
return sb.ToString();
