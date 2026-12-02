#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Reservoir.Editor
{
    /// <summary>Dev-only: runs the PlayMode tests in the open editor; summary → Logs/ClaudeBridge/tests.txt.</summary>
    static class BridgeTestRun
    {
        sealed class Callbacks : ICallbacks
        {
            readonly StringBuilder sb = new StringBuilder(); int pass, fail, skip;
            public void RunStarted(ITestAdaptor tests) { sb.Clear(); pass = fail = skip = 0; }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor r)
            {
                if (r.HasChildren) return;
                if (r.TestStatus == TestStatus.Passed) pass++;
                else if (r.TestStatus == TestStatus.Skipped) skip++;
                else { fail++; sb.AppendLine("FAIL " + r.FullName + " :: " + (r.Message ?? "").Replace("\n", " ").Trim()); }
            }
            public void RunFinished(ITestResultAdaptor result)
            {
                var text = $"passed {pass}, failed {fail}, skipped {skip}\n" + sb + "DONE";
                File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "tests.txt")), text);
            }
        }

        static TestRunnerApi api; static Callbacks callbacks;

        public static string Run(string filter)
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ClaudeBridge", "tests.txt"));
            if (File.Exists(path)) File.Delete(path);
            if (api == null) { api = ScriptableObject.CreateInstance<TestRunnerApi>(); callbacks = new Callbacks(); api.RegisterCallbacks(callbacks); }
            var f = new Filter { testMode = TestMode.PlayMode };
            if (!string.IsNullOrEmpty(filter)) f.groupNames = new[] { filter };
            api.Execute(new ExecutionSettings(f));
            return "PlayMode tests started" + (string.IsNullOrEmpty(filter) ? "" : " (filter " + filter + ")") + " → tests.txt";
        }
    }
}
#endif
