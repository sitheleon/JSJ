using System.Linq; using System.Text; using UnityEngine; using Reservoir;
var sb = new StringBuilder();
var b2 = GameObject.Find("STEP21_FloorLayout/B2").transform;
string Path(Transform t){ var s=t.name; var p=t.parent; int k=0; while(p!=null&&k<3){s=p.name+"/"+s;p=p.parent;k++;} return s; }
// "top-level items": transforms in band whose parent is NOT in band (or is a container at origin)
bool Band(Vector3 p)=> p.y>-7f && p.y<-1.9f;
var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t=>!t.IsChildOf(b2) && Band(t.position) && (t.parent==null || !Band(t.parent.position)) && t.GetComponentInParent<EnemyAI>(true)==null).ToList();
foreach (var g in all.GroupBy(t=> t.parent==null?"<root>":Path(t.parent)).OrderBy(g=>g.Key)) {
  sb.AppendLine($"[{g.Key}] {g.Count()}: " + string.Join(", ", g.Take(40).Select(t=>t.name+(t.gameObject.activeInHierarchy?"":"(off)")+t.position.ToString("F0"))));
}
return sb.ToString();
