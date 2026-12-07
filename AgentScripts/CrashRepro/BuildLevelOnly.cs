using UnityEditor;
using UnityEditor.Build.Reporting;
var opts = new BuildPlayerOptions
{
    scenes = new[] { "Assets/_Game/Scenes/Level_Reservoir_Final.unity" },
    locationPathName = "C:/Users/pxvne/AppData/Local/Temp/claude/cde66bcefd177a44/45fe84c1-01fd-4e8b-be68-d8055db1a48e/scratchpad/LevelOnly/Reservoir.exe",
    target = BuildTarget.StandaloneWindows64,
    options = BuildOptions.None
};
var r = BuildPipeline.BuildPlayer(opts);
return r.summary.result + " " + r.summary.totalTime + " errors=" + r.summary.totalErrors;
