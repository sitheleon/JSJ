using UnityEngine; using Reservoir; using System.Linq; using System.Reflection; using System.Collections.Generic;
public static class FsDbg { public static string Go() {
 var seq = Object.FindAnyObjectByType<ExitSequence>();
 var rel = (List<EnemyAI>)typeof(ExitSequence).GetField("released", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(seq);
 var sb = new System.Text.StringBuilder($"released {rel.Count}\n");
 for (int i = 0; i < seq.waves.Length; i++) foreach (var g in seq.waves[i].enemies) { var ai = g.GetComponent<EnemyAI>(); sb.AppendLine($"w{i} {g.name} act {g.activeInHierarchy} en {ai.enabled} st {ai.State} inRel {rel.Contains(ai)} hp {g.GetComponent<EnemyHealth>().CurrentHealth}"); }
 return sb.ToString(); } }
