using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
// Copies the level scene, deletes the paths listed in remove.txt, builds a player with only that copy.
const string orig = "Assets/_Game/Scenes/Level_Reservoir_Final.unity";
const string tmp = "Assets/_CrashBisect.unity";
var spec = File.ReadAllLines("AgentScripts/CrashRepro/remove.txt").Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
var leftover = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(tmp);
if (leftover.IsValid()) EditorSceneManager.CloseScene(leftover, true);
AssetDatabase.DeleteAsset(tmp);
AssetDatabase.CopyAsset(orig, tmp);
var s = EditorSceneManager.OpenScene(tmp, OpenSceneMode.Additive);
var roots = s.GetRootGameObjects();
var log = new System.Text.StringBuilder();
foreach (var p in spec)
{
    var parts = p.Split('/');
    var targets = roots.Where(r => r != null && r.name == parts[0]).Select(r => r.transform).ToList();
    for (int i = 1; i < parts.Length; i++)
        targets = targets.SelectMany(t => t.Cast<Transform>().Where(c => c.name == parts[i])).ToList();
    if (p == "STRIPMISSING")
    {
        int n = 0;
        foreach (var r in roots.Where(x => x != null)) foreach (var t in r.GetComponentsInChildren<Transform>(true))
            n += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        log.Append(p + "=" + n + " ");
        continue;
    }
    // "TYPE:Name" removes all components whose type name matches, scene-wide
    if (p.StartsWith("TYPE:"))
    {
        var tn = p.Substring(5); int n = 0;
        foreach (var r in roots.Where(x => x != null)) foreach (var c in r.GetComponentsInChildren<Component>(true))
            if (c != null && c.GetType().Name == tn) { Object.DestroyImmediate(c); n++; }
        log.Append(p + "=" + n + " ");
        continue;
    }
    foreach (var t in targets) Object.DestroyImmediate(t.gameObject);
    log.Append(p + "=" + targets.Count + " ");
}
EditorSceneManager.SaveScene(s);
EditorSceneManager.CloseScene(s, true);
var r2 = BuildPipeline.BuildPlayer(new BuildPlayerOptions
{
    scenes = new[] { tmp },
    locationPathName = "C:/Users/pxvne/AppData/Local/Temp/claude/cde66bcefd177a44/45fe84c1-01fd-4e8b-be68-d8055db1a48e/scratchpad/LevelOnly/Reservoir.exe",
    target = BuildTarget.StandaloneWindows64,
    options = BuildOptions.None
});
AssetDatabase.DeleteAsset(tmp);
return r2.summary.result + " removed: " + log;
