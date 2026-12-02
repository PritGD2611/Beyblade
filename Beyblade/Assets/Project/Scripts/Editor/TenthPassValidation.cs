using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// Explicit local QA commands only. No player code or automatic production changes.
[InitializeOnLoad]
internal static class TenthPassValidation
{
    const string Root = "Documentation/QA/Evidence/Windows10Career";
    const string Request = "Temp/Windows10CareerQA.request";
    const string Stage = "Windows10CareerQA.stage";
    static double nextPoll;
    static TenthPassValidation() { EditorApplication.update += Poll; TestRunnerApi.RegisterTestCallback(new Recorder()); }
    static void Log(string message)
    {
        Directory.CreateDirectory(Root);
        File.AppendAllText(Path.Combine(Root,"EditorValidation.log"), DateTime.UtcNow.ToString("O")+" "+message+Environment.NewLine);
    }
    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
        if (SessionState.GetString(Stage, "") == "PlayMode" && File.Exists(Path.Combine(Root,"PlayMode.xml")))
        {
            // A completed native XML was independently archived after the play-domain reload.
            SessionState.EraseString(Stage);
            Log("Recovered completed PlayMode result from archived native XML");
        }
        if (SessionState.GetString(Stage, "") != "") return;
        // Never enter play mode or build with unsaved scene changes.
        for (int i=0;i<EditorSceneManager.sceneCount;i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) { Log("Blocked: unsaved scene; request retained"); nextPoll += 60; return; }
        var command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        try {
            if (command == "edit") Run(TestMode.EditMode);
            else if (command == "play") Run(TestMode.PlayMode);
            else if (command == "play-isolation") Run(TestMode.PlayMode, true);
            else if (command == "play-career-refined") Run(TestMode.PlayMode, false, "PlayModeCareerRefined");
            else if (command == "edit-career-outcome") Run(TestMode.EditMode, false, "EditModeCareerOutcome");
            else if (command == "play-career-outcome") Run(TestMode.PlayMode, false, "PlayModeCareerOutcome");
            else if (command == "build") Build();
            else if (command == "build-career-outcome") Build("Builds/Windows10CareerOutcomeCandidate/BeybladeCombatSimulator.exe");
            else if (command == "build-career-outcome2") Build("Builds/Windows10CareerOutcomeCandidate2/BeybladeCombatSimulator.exe");
            else Log("Unknown validation command: "+command);
        } catch (Exception e) { SessionState.EraseString(Stage); Log(e.ToString()); Debug.LogException(e); }
    }
    static void Run(TestMode mode, bool isolation = false, string stageOverride = null)
    {
        var filter = new Filter { testMode = mode, groupNames = mode == TestMode.EditMode
            ? new[]{"^BeybladeCombat\\.Tests\\.(CareerPresentationProgressionTests|CareerResultPresentationTests|EconomyContractTests|TournamentContractTests|EncounterPersistenceTests|PrestigeCatalogTests)\\."}
            : isolation ? new[]{"^BeybladeCombat\\.Tests\\.TenthPassInputIsolationTests\\."} : new[]{"^BeybladeCombat\\.Tests\\.TenthPassCareerHudTests\\."} };
        SessionState.SetString(Stage, stageOverride ?? (isolation ? "PlayModeIsolation" : mode.ToString()));
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        Log("Starting "+mode);
        var id = api.Execute(new ExecutionSettings(filter));
        Log("Run ID "+mode+": "+id);
    }
    sealed class Recorder : ICallbacks
    {
        public void RunStarted(ITestAdaptor tests) { Log("Run started"); }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result)
        {
            var mode=SessionState.GetString(Stage, "Unknown");
            if (mode == "Unknown") return;
            TestRunnerApi.SaveResultToFile(result,Path.GetFullPath(Path.Combine(Root,mode+".xml")));
            Log(mode+" finished: "+result.ResultState+" passed="+result.PassCount+" failed="+result.FailCount+" skipped="+result.SkipCount);
            SessionState.EraseString(Stage);
        }
    }
    public static void BuildFromCommandLine() => Build();
    static void Build(string destination="Builds/Windows10Career/BeybladeCombatSimulator.exe")
    {
        if (File.Exists(destination)) throw new InvalidOperationException("Candidate exists; archive it before rebuilding.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
        if(scenes.Length==0) throw new InvalidOperationException("No enabled build scenes");
        var report=BuildPipeline.BuildPlayer(scenes,destination,BuildTarget.StandaloneWindows64,BuildOptions.None);
        var s=report.summary;
        Log("Build "+s.result+" guid="+s.guid+" path="+s.outputPath+" bytes="+s.totalSize+" errors="+s.totalErrors+" warnings="+s.totalWarnings+" duration="+s.totalTime);
        if (s.result != BuildResult.Succeeded || s.totalErrors != 0) throw new InvalidOperationException("Windows candidate build failed: " + s.result);
    }
}
