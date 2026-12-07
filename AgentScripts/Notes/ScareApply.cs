using System.Linq; using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Reservoir;
var scream = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Sound/괴물 등장 소리 후보 1(비명 소리).mp3");
var sb = new System.Text.StringBuilder("scream " + (scream != null) + "\n");
foreach (var j in Object.FindObjectsByType<JumpScare>(FindObjectsInactive.Include)) if (j.phantom != null) { j.scream = scream; j.rush = true; EditorUtility.SetDirty(j); sb.AppendLine("rush " + j.id + " sting " + (j.sting ? j.sting.name : "-")); }
foreach (var s in Object.FindObjectsByType<ScareEvent>(FindObjectsInactive.Include)) if (s.kind == ScareEvent.Kind.Charge) { s.figureParam = 15f; EditorUtility.SetDirty(s); sb.AppendLine("charge " + s.id + " 15 m/s"); }
var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
return sb.ToString();
