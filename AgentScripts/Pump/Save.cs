var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool ok = UnityEditor.SceneManagement.EditorSceneManager.SaveScene(s); UnityEditor.AssetDatabase.SaveAssets();
return s.path + " saved " + ok;
