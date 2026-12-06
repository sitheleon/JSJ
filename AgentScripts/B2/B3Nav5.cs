using System.Linq; using System.Text; using UnityEngine;
var sb = new StringBuilder();
foreach (float z in new[]{115.8f,116.5f,116.8f,117.2f,117.8f}) { var hits = Physics.RaycastAll(new Vector3(27.9f, -7.8f, z), Vector3.down, 7f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance); sb.Append($"z{z}: " + string.Join(" | ", hits.Select(h => $"{h.collider.transform.parent?.name}/{h.collider.name}@{h.point.y:F2}")) + "\n"); }
return sb.ToString();
