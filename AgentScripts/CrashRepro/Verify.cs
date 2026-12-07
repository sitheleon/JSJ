using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
var ms = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Reservoir/Runtime/ArtPass/WaterWader.cs");
var sc = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_Reservoir_Final.unity", OpenSceneMode.Single);
var all = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Component>(true)).ToList();
var wfx = sc.GetRootGameObjects().First(r => r.name == "STEP21_Gameplay").transform.Find("WaterFx");
return "monoscript WaterWader class=" + (ms ? ms.GetClass()?.FullName : "null")
 + " | Wader=" + all.Count(c => c is Reservoir.WaterWader) + " Ripples=" + all.Count(c => c is Reservoir.WaterRipples)
 + " Drips=" + all.Count(c => c is Reservoir.WaterDrips) + " ShotFx=" + all.Count(c => c is Reservoir.WaterShotFx)
 + " Surface=" + all.Count(c => c is Reservoir.WaterSurface) + " null=" + all.Count(c => c == null)
 + " | WaterFx comps: " + string.Join(",", wfx.GetComponents<Component>().Select(c => c == null ? "NULL" : c.GetType().Name))
 + " dirty=" + sc.isDirty;
