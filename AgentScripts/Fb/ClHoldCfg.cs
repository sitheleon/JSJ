using UnityEngine; using UnityEditor; using UnityEditor.SceneManagement; using Reservoir;
var th = Object.FindAnyObjectByType<ChemlightThrower>(FindObjectsInactive.Include);
var so = new SerializedObject(th); so.FindProperty("holdOffset").vector3Value = new Vector3(-.15f, -.02f, .32f); so.ApplyModifiedProperties();
EditorSceneManager.MarkSceneDirty(th.gameObject.scene); EditorSceneManager.SaveScene(th.gameObject.scene); return "ok " + th.name;
