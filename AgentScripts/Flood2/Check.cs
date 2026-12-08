using UnityEngine; using UnityEngine.SceneManagement; using Reservoir;
var s = SceneManager.GetActiveScene(); var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
var tmp = new GameObject("tmp").AddComponent<ExitSequence>(); float def = tmp.floodAt; Object.DestroyImmediate(tmp.gameObject);
return $"scene {s.path} dirty {s.isDirty} play {UnityEditor.EditorApplication.isPlaying} seqFloodAt {(seq != null ? seq.floodAt : -1f)} default {def}";
