using UnityEngine.SceneManagement;
var s = SceneManager.GetActiveScene(); return s.path + " dirty=" + s.isDirty + " scenes=" + SceneManager.sceneCount;
