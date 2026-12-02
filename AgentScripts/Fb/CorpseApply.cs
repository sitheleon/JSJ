using System.Linq; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Reservoir;
var pose = Object.FindAnyObjectByType<CorpsePose>(FindObjectsInactive.Include); var body = pose.gameObject;
var tmpl = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).OrderBy(e => e.name).First().GetComponent<EnemyRagdoll>();
var t = System.Type.GetType("Reservoir.Editor.CorpseBake, Assembly-CSharp-Editor");
var r = (string)t.GetMethod("Bake").Invoke(null, new object[]{ body, tmpl, body.transform.TransformDirection(new Vector3(.3f,0,-1f))*14f });
t.GetMethod("MarkBaked").Invoke(null, new object[]{ pose, tmpl });
r += $"\n head {(pose.head? pose.head.name:"null")} {pose.head?.position:F2}";
foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>()) r += $"\n smr {s.name} {s.bounds.center:F2} {s.bounds.size:F2}";
EditorSceneManager.MarkSceneDirty(body.scene); EditorSceneManager.SaveOpenScenes(); return r;
