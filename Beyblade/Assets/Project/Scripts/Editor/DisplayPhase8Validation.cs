using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// Explicit local QA requests only. Runs in the existing graphical Editor so
// raycasts and GameView screenshots can use real rendered frames. No player code.
[InitializeOnLoad]
internal static class DisplayPhase8Validation
{
    const string Root = "docs/display/reports";
    const string Request = Root + "/EditorPhase8.request";
    const string Active = "BCS.DisplayPhase8.Active";
    static double nextPoll;
    static DisplayPhase8Validation()
    {
        EditorApplication.update += Poll;
        TestRunnerApi.RegisterTestCallback(new Recorder());
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode ||
            BuildPipeline.isBuildingPlayer || !string.IsNullOrEmpty(SessionState.GetString(Active, "")) || !File.Exists(Request)) return;
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) return; // never discard unsaved user work
        var parts = File.ReadAllText(Request).Trim().Split(' ');
        if (parts.Length != 2 || !Regex.IsMatch(parts[1], @"^Phase8-[A-Za-z0-9-]+$")) return;
        var command = parts[0];
        if (command != "focused" && command != "edit" && command != "play" && command != "virtual" && command != "build") return;
        var output = Path.Combine(Root, parts[1]);
        if (Directory.Exists(output)) return; // preserve previous evidence
        Directory.CreateDirectory(output);
        File.Move(Request, Path.Combine(output, "Request.txt"));
        SessionState.SetString(Active, output);
        try
        {
            if (command == "build")
            {
                var destination = Path.Combine("Builds", "WindowsDisplay" + parts[1], "BeybladeCombatSimulator.exe");
                if (Directory.Exists(Path.GetDirectoryName(destination))) throw new InvalidOperationException("Build destination already exists");
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) throw new InvalidOperationException("No enabled build scenes");
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                var report = BuildPipeline.BuildPlayer(scenes, destination, BuildTarget.StandaloneWindows64, BuildOptions.None);
                var s = report.summary;
                File.WriteAllText(Path.Combine(output, "BuildSummary.txt"),
                    $"result={s.result}\nguid={s.guid}\npath={s.outputPath}\nbytes={s.totalSize}\nerrors={s.totalErrors}\nwarnings={s.totalWarnings}\ndurationMs={s.totalTime.TotalMilliseconds:F0}\n");
                Complete(output, s.result == BuildResult.Succeeded && s.totalErrors == 0 ? "PASS" : "FAIL");
                return;
            }
            var filter = new Filter { testMode = command == "edit" ? TestMode.EditMode : TestMode.PlayMode };
            if (command == "focused") filter.groupNames = new[] { "^BeybladeCombat\\.Tests\\.(IndexedLiveHudLayoutTests|IndexedLivePlayfieldTests|MatchCinematicBannerTests)\\." };
            if (command == "virtual") filter.testNames = new[] { "BeybladeCombat.Tests.DisplayVirtualLayoutTests.Layout2560x1440", "BeybladeCombat.Tests.DisplayVirtualLayoutTests.Layout3440x1440", "BeybladeCombat.Tests.DisplayVirtualLayoutTests.Layout3840x2160" };
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            File.WriteAllText(Path.Combine(output, "RunId.txt"), api.Execute(new ExecutionSettings(filter)));
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(output, "Error.txt"), e.ToString());
            Complete(output, "FAIL");
        }
    }

    static void Complete(string output, string status)
    {
        File.WriteAllText(Path.Combine(output, "Status.txt"), status);
        SessionState.EraseString(Active);
    }

    sealed class Recorder : ICallbacks
    {
        public void RunStarted(ITestAdaptor tests) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            var output = SessionState.GetString(Active, "");
            if (string.IsNullOrEmpty(output)) return;
            TestRunnerApi.SaveResultToFile(result, Path.GetFullPath(Path.Combine(output, "Results.xml")));
            Complete(output, result.FailCount == 0 && result.PassCount > 0 ? "PASS" : "FAIL");
        }
    }
}
