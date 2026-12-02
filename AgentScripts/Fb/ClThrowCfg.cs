using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using Reservoir;
var t = Object.FindAnyObjectByType<ChemlightThrower>(FindObjectsInactive.Include);
var so = new SerializedObject(t); so.FindProperty("throwSpeed").floatValue = 9f; so.FindProperty("upward").floatValue = 2.5f; so.ApplyModifiedPropertiesWithoutUndo();
EditorSceneManager.MarkSceneDirty(t.gameObject.scene); EditorSceneManager.SaveScene(t.gameObject.scene);
return "set on " + t.name + " prefab " + new SerializedObject(t).FindProperty("prefab").objectReferenceValue;
