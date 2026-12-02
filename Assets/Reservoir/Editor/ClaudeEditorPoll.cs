#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Reservoir.Editor
{
    /// <summary>
    /// Dev-only: lets the open editor run ClaudeEditorBridge commands. Write a comma separated command list to
    /// Logs/ClaudeBridge/cmd.txt; the result lands in Logs/ClaudeBridge/out.txt. Safe to delete this file.
    /// </summary>
    [InitializeOnLoad]
    static class ClaudeEditorPoll
    {
        static readonly string Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge"));
        static double next;

        static ClaudeEditorPoll()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string cmdPath = Path.Combine(Dir, "cmd.txt");
            if (!File.Exists(cmdPath)) return;
            string cmds;
            try { cmds = File.ReadAllText(cmdPath).Trim(); File.Delete(cmdPath); }
            catch (IOException) { return; }
            string result;
            try { result = ClaudeEditorBridge.RunAll(cmds); }
            catch (Exception e) { result = "ERROR " + e; }
            File.WriteAllText(Path.Combine(Dir, "out.txt"), result + "DONE");
        }
    }
}
#endif
