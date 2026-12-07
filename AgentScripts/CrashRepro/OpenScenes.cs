using UnityEngine.SceneManagement;
var sb = new System.Text.StringBuilder();
for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); sb.AppendLine(s.path + " loaded=" + s.isLoaded + " dirty=" + s.isDirty); }
return sb.ToString();
