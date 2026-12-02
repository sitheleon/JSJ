using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RaiseReloadVolume
{
    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Apply reload volume in Edit Mode.");
        var players = UnityEngine.Object.FindObjectsByType<Reservoir.PistolViewModel>(FindObjectsInactive.Include)
            .Where(p => p.gameObject.scene.path == "Assets/_Game/Scenes/Level_Reservoir_Final.unity").ToArray();
        if (players.Length != 1 || players[0].eventSource == null || players[0].eventClips == null ||
            !players[0].eventClips.Any(c => c != null && c.name.StartsWith("reload_")))
            throw new InvalidOperationException("Expected one configured pistol reload audio driver.");
        var driver = players[0];
        var scene = driver.gameObject.scene;
        var directory = Path.GetFullPath("Backups/ReloadVolume/" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(directory);
        var backup = Path.Combine(directory, "Level_Reservoir_Final.before.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
            throw new IOException("Could not back up the current scene, including unsaved edits.");
        var oldVolume = driver.eventVolume;
        var sourceVolume = driver.eventSource.volume;
        File.WriteAllText(Path.Combine(directory, "restore.txt"),
            "Scene: " + scene.path + Environment.NewLine +
            "Driver: " + driver.name + Environment.NewLine +
            "Previous eventVolume: " + oldVolume.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + Environment.NewLine +
            "To reverse only this adjustment, set PistolViewModel.eventVolume back to the previous value. " +
            "The .unity copy preserves the complete editor state before this adjustment.");
        Undo.RecordObject(driver, "Increase reload sound volume");
        driver.eventVolume = 1f;
        if (PrefabUtility.IsPartOfPrefabInstance(driver))
            PrefabUtility.RecordPrefabInstancePropertyModifications(driver);
        EditorUtility.SetDirty(driver);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save reload volume.");
        var serialized = new SerializedObject(driver);
        serialized.Update();
        var actual = serialized.FindProperty("eventVolume").floatValue;
        if (!Mathf.Approximately(actual, 1f) || !Mathf.Approximately(driver.eventSource.volume, sourceVolume))
            throw new InvalidOperationException("Reload volume verification failed.");
        return "Reload eventVolume " + oldVolume + " -> " + actual +
            "; gain=" + ((actual / oldVolume - 1f) * 100f).ToString("F1") +
            "%; clips=" + driver.eventClips.Length + "; saved=" + scene.path + "; backup=" + backup;
    }
}
