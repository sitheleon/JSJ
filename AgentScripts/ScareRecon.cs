using System.Linq; using System.Text; using UnityEngine; using UnityEditor; using Reservoir;
var sb = new StringBuilder();
var t = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e => e.GetComponent<EnemyAnimatorDriver>() != null && !e.name.StartsWith("FB_") && !e.name.StartsWith("ExitCage")).OrderBy(e => e.name).First();
var an = t.GetComponent<EnemyAnimatorDriver>().animator;
sb.AppendLine("template " + t.name + " animator " + (an ? an.name + " ctrl " + (an.runtimeAnimatorController ? an.runtimeAnimatorController.name : "null") : "none"));
if (an && an.runtimeAnimatorController) foreach (var c in an.runtimeAnimatorController.animationClips) sb.AppendLine(" clip " + c.name + " " + c.length.ToString("F2"));
var ctrl = an ? an.runtimeAnimatorController as UnityEditor.Animations.AnimatorController : null;
if (ctrl) foreach (var l in ctrl.layers) foreach (var s in l.stateMachine.states) sb.AppendLine(" state " + s.state.name + " motion " + (s.state.motion ? s.state.motion.name : "-"));
foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Where(e=>!e.name.StartsWith("FB_Phantom")))
  sb.Append($"E {e.name} {e.transform.position:F0}|");
sb.AppendLine();
foreach (var z in Object.FindObjectsByType<StoryZone>(FindObjectsInactive.Include)) sb.Append($"SZ {z.name} {z.transform.position:F0}|");
sb.AppendLine();
foreach (var z in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include)) sb.Append($"JS {z.name} {z.transform.position:F0}|");
foreach (var z in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include)) sb.Append($"HE {z.name} {z.kind} {z.transform.position:F0}|");
foreach (var z in Object.FindObjectsByType<AmbushDirector>(FindObjectsInactive.Include)) sb.Append($"AD {z.name} {z.transform.position:F0}|");
return sb.ToString();
