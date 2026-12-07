#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Reservoir.Editor
{
    // macOS player settings + build. Mono backend: IL2CPP for macOS can only be built on a Mac.
    public static class MacBuild
    {
        public const string BundleId = "com.DefaultCompany.Reservoir";
        public const string OutputPath = "Builds/macOS/Reservoir.app";

        [MenuItem("Reservoir/Build/Apply macOS Settings")]
        public static void ApplySettings()
        {
            var standalone = NamedBuildTarget.Standalone;
            // Template id is shared by every URP-template project; on macOS it names the save folder
            // (~/Library/Application Support/<bundle id>) and the app's Info.plist identity.
            PlayerSettings.SetApplicationIdentifier(standalone, BundleId);
            PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX, true); // Metal
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.macOS.buildNumber = PlayerSettings.bundleVersion;
            // Universal binary: runs natively on Apple silicon and Intel Macs.
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64ARM64");
            AssetDatabase.SaveAssets();
            Debug.Log(Describe());
        }

        public static string Describe()
        {
            var apis = string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneOSX));
            return "MAC SETTINGS id=" + PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)
                + " backend=" + PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)
                + " gfx=" + apis
                + " arch=" + EditorUserBuildSettings.GetPlatformSettings("OSXUniversal", "Architecture")
                + " minOS=" + PlayerSettings.macOS.targetOSVersion
                + " fullscreen=" + PlayerSettings.fullScreenMode;
        }

        [MenuItem("Reservoir/Build/Build macOS")]
        public static void BuildRelease()
        {
            ApplySettings();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length < 2 || !scenes[0].EndsWith("MainMenu.unity") || !scenes[1].EndsWith("Level_Reservoir_Final.unity"))
                throw new System.InvalidOperationException("Unexpected scene order.");
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            });
            Debug.Log("MAC BUILD " + report.summary.result + " errors=" + report.summary.totalErrors
                + " warnings=" + report.summary.totalWarnings + " size=" + report.summary.totalSize / (1024 * 1024) + "MB");
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors > 0)
                throw new System.Exception("macOS build failed.");
        }
    }
}
#endif
