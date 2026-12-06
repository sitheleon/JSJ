using System.Linq; using System.Reflection; using UnityEditor; using UnityEngine; using TMPro; using Reservoir; using UnityEditor.SceneManagement;
var seq = Object.FindAnyObjectByType<ExitSequence>(FindObjectsInactive.Include);
if (seq == null || seq.countdownText == null) return "no seq/countdown in " + EditorSceneManager.GetActiveScene().path;
var t = seq.countdownText; var before = t.font?.name;
var bt = typeof(ExitSequence).Assembly.GetType("Reservoir.Editor.BodycamHudBuilder") ?? System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Reservoir.Editor.BodycamHudBuilder")).FirstOrDefault(x => x != null);
bt.GetMethod("Style", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { t, true });
t.fontStyle = FontStyles.Bold; t.characterSpacing = 2f;
EditorUtility.SetDirty(t); EditorSceneManager.MarkSceneDirty(t.gameObject.scene); EditorSceneManager.SaveScene(t.gameObject.scene);
return $"{t.gameObject.scene.path}: {before} -> {t.font.name} / {t.fontSharedMaterial.name}";
