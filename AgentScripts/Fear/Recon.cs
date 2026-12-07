using System.Linq; using System.Text; using UnityEngine; using UnityEngine.Rendering; using Reservoir;
var sb = new StringBuilder();
sb.AppendLine("scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " play " + Application.isPlaying);
string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
void Dump(Transform t, int d, int max) { sb.AppendLine(new string(' ', d*2) + t.name + " [" + string.Join(",", t.GetComponents<Component>().Where(c=>c && !(c is Transform)).Select(c=>c.GetType().Name)) + "]" + (t.gameObject.activeSelf?"":" (off)")); if (d < max) foreach (Transform c in t) Dump(c, d+1, max); }
var p = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
if (p) { sb.AppendLine("PLAYER " + Path(p.transform)); Dump(p.transform, 0, 3); }
var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(x=>x.name).FirstOrDefault();
if (e) { sb.AppendLine("ENEMY " + Path(e.transform)); Dump(e.transform, 0, 2); var v = e.GetComponent<EnemyVoice>(); if (v) sb.AppendLine("voice idle " + string.Join(",", v.idle.Select(c=>c?c.name:"null")) + " alert " + string.Join(",", v.alert.Select(c=>c?c.name:"null")) + " steps " + string.Join(",", v.steps.Select(c=>c?c.name:"null"))); }
foreach (var vol in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine("VOL " + Path(vol.transform) + " global " + vol.isGlobal + " w " + vol.weight + " prof " + (vol.sharedProfile? vol.sharedProfile.name + ": " + string.Join(",", vol.sharedProfile.components.Select(c=>c.GetType().Name)) : "-"));
foreach (var j in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include, FindObjectsSortMode.None)) sb.AppendLine("JUMP " + j.name + " sting " + (j.sting?j.sting.name:"-") + " late " + (j.late?j.late.name:"-") + " phantom " + (j.phantom?Path(j.phantom.transform):"-"));
var ad = Object.FindAnyObjectByType<AmbushDirector>(FindObjectsInactive.Include); if (ad) sb.AppendLine("AMBUSH stings " + string.Join(",", ad.stings.Select(c=>c?c.name:"-")) + " screams " + string.Join(",", ad.screams.Select(c=>c?c.name:"-")));
var bd = Object.FindAnyObjectByType<BasementDread>(FindObjectsInactive.Include); if (bd) sb.AppendLine("DREAD " + Path(bd.transform) + " beats " + bd.beats.Length + " clips " + string.Join(",", bd.beats.Select(b=>b.clip?b.clip.name:"-")));
sb.AppendLine("enemies " + Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
sb.AppendLine("ambient " + RenderSettings.ambientMode + " " + RenderSettings.ambientLight + " int " + RenderSettings.ambientIntensity + " fog " + RenderSettings.fog + " " + RenderSettings.fogColor + " d " + RenderSettings.fogDensity);
return sb.ToString();
