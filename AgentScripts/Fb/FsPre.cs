var sh = UnityEngine.Shader.Find("Reservoir/Water");
var msgs = UnityEditor.ShaderUtil.GetShaderMessages(sh);
var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
return $"shader err {UnityEditor.ShaderUtil.ShaderHasError(sh)} msgs {msgs.Length} {string.Join(" | ", System.Linq.Enumerable.Select(msgs, m => m.message + "@" + m.line))}\nscene {s.path} dirty {s.isDirty} playing {UnityEditor.EditorApplication.isPlaying}";
