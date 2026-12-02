using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Reservoir;
var sb = new StringBuilder();
var sc = EditorSceneManager.GetActiveScene(); sb.AppendLine("scene " + sc.path + " dirty " + sc.isDirty);
sb.AppendLine($"ambient {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} eq {RenderSettings.ambientEquatorColor} fog {RenderSettings.fog} {RenderSettings.fogDensity} {RenderSettings.fogColor}");
foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include)) {
  string e = ""; if (v.sharedProfile != null && v.sharedProfile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca)) e = "exp " + (ca.postExposure.overrideState ? ca.postExposure.value.ToString() : "-");
  sb.AppendLine($"vol {v.name} active {v.gameObject.activeInHierarchy} global {v.isGlobal} prio {v.priority} w {v.weight} {e} profile {(v.sharedProfile? v.sharedProfile.name:"")}"); }
var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
sb.AppendLine("lights active " + lights.Length + " sum int " + lights.Sum(l=>l.intensity));
foreach (var g in lights.GroupBy(l => l.transform.position.y < -10 ? "B3" : l.transform.position.y < -3 ? "B2" : "B1")) sb.AppendLine($" {g.Key}: {g.Count()} avg {g.Average(l=>l.intensity):0.00}");
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(e=>e.name)) sb.AppendLine($"enemy {e.name} act {e.gameObject.activeSelf} pos {e.transform.position:F1} parent {e.transform.parent?.name}");
foreach (var z in Object.FindObjectsByType<ZoneEnemyWave>(FindObjectsInactive.Include)) sb.AppendLine($"zone {z.name} {z.transform.position:F1} n {z.enemies.Length}");
foreach (var w in Object.FindObjectsByType<EnemyWave>(FindObjectsInactive.Include)) sb.AppendLine($"wave {w.name} {w.requiredStage} n {w.enemies.Length}");
foreach (var s in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include)) { var r=s.GetComponent<Renderer>(); sb.AppendLine($"water {s.name} act {s.gameObject.activeInHierarchy} b {r.bounds.center:F2} {r.bounds.size:F1} mat {r.sharedMaterial?.name}"); }
foreach (var z in Object.FindObjectsByType<WaterZone>(FindObjectsInactive.Include)) sb.AppendLine($"wzone {z.name} {z.transform.position:F1} {z.GetComponent<BoxCollider>().size:F1}");
var fp = Object.FindAnyObjectByType<FlashlightPickup>(FindObjectsInactive.Include); if (fp) sb.AppendLine("flashlight pickup " + fp.transform.position.ToString("F2") + " act " + fp.gameObject.activeInHierarchy);
var pf = Object.FindAnyObjectByType<PlayerFlashlight>(FindObjectsInactive.Include); sb.AppendLine($"torch owned {pf.owned} int {pf.intensity} range {pf.range}");
var c = Object.FindAnyObjectByType<ReservoirFirstPersonController>(); var so = new SerializedObject(c); sb.AppendLine($"walk {so.FindProperty("walkSpeed").floatValue} sprint {so.FindProperty("sprintSpeed").floatValue}");
var h = Object.FindAnyObjectByType<PlayerHydration>(); var sh = new SerializedObject(h); sb.AppendLine($"hyd drain {sh.FindProperty("normalDrainPerSecond").floatValue} flood {sh.FindProperty("floodedDrainPerSecond").floatValue}");
var ai = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).First(); var sa = new SerializedObject(ai); sb.AppendLine($"enemy land {sa.FindProperty("landSpeed").floatValue} water {sa.FindProperty("waterSpeed").floatValue} detect {sa.FindProperty("detectionRange").floatValue}");
var subs = Object.FindAnyObjectByType<StorySubtitles>(FindObjectsInactive.Include); var ss=new SerializedObject(subs); var panel=(GameObject)ss.FindProperty("panel").objectReferenceValue; var rt=panel.GetComponent<RectTransform>(); sb.AppendLine($"subtitle panel {panel.name} anchorMin {rt.anchorMin} anchorMax {rt.anchorMax} pos {rt.anchoredPosition} size {rt.sizeDelta} canvas {panel.GetComponentInParent<Canvas>().name}");
var clues = GameObject.Find("ExitClues"); if (clues) foreach (Transform t in clues.transform) sb.AppendLine("clue " + t.name + " " + t.position.ToString("F1"));
foreach (var hz in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include)) sb.AppendLine($"horror {hz.name} {hz.kind} {hz.transform.position:F1}");
var bd = Object.FindAnyObjectByType<BasementDread>(FindObjectsInactive.Include); if (bd) foreach (var b in bd.beats) sb.AppendLine($"dread {b.label} {b.listenerPoint:F1} clip {b.clip?.name}");
foreach (var zz in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include)) sb.AppendLine($"story {zz.id} {zz.transform.position:F1} hint {zz.hint}");
return sb.ToString();
