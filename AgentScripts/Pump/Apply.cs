var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
if (s.isDirty) return "scene dirty before apply — not touching";
var r = Reservoir.Editor.PumpRealPass.Apply();
return r;
