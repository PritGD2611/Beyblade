#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    /// <summary>Runs the project's native suites from the existing Editor and saves actual NUnit XML.
    /// A one-shot marker can request a run; there is no automatic run unless explicitly requested.</summary>
    [InitializeOnLoad]
    internal static class VfxNativeValidation
    {
        const string StateKey = "BCS.VfxNativeValidation.Stage";
        const string OutputKey = "BCS.VfxNativeValidation.Output";
        static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/vfx"));
        static readonly string Request = Path.Combine(Root, ".run-native-validation");
        static readonly string BuildRequest = Path.Combine(Root, ".build-vfx-candidate");
        static readonly string RefreshTestsRequest = Path.Combine(Root, ".refresh-vfx-tests");
        static TestRunnerApi _api;
        static double _nextPoll;

        static VfxNativeValidation()
        {
            // Register again after the domain reload used by PlayMode tests.
            _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _api.RegisterCallbacks(new Callbacks());
            EditorApplication.update += CheckRequest;
        }

        [MenuItem("Beyblade/VFX/Run Native Regression Suites")]
        static void RequestRun()
        {
            if (SessionState.GetString(StateKey, "") != "") return;
            Directory.CreateDirectory(Root);
            File.WriteAllText(Request, "Run native VFX validation");
        }

        static void CheckRequest()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + .5;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string stage = SessionState.GetString(StateKey, "");
            if (stage == "" && File.Exists(RefreshTestsRequest))
            {
                File.Delete(RefreshTestsRequest);
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/Project/Tests/PlayMode", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
                UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                Debug.Log("VFX validation: explicit PlayMode test import requested.");
                return;
            }
            if (stage == "" && !File.Exists(Request) && !File.Exists(BuildRequest)) return;
            // Do not enter PlayMode or build over the user's unsaved scene edits.
            for(int i=0;i<EditorSceneManager.sceneCount;i++)
                if(EditorSceneManager.GetSceneAt(i).isDirty) return;
            if (stage == "play-pending")
            {
                SessionState.SetString(StateKey, "play");
                StartSuite(TestMode.PlayMode, new[] { "BeybladeCombat.PlayModeTests" });
                return;
            }
            if (stage != "") return;
            if (!File.Exists(Request)) { BuildCandidate(); return; }
            File.Delete(Request);
            string output = Path.Combine(Root, "QA", "Native-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(output);
            SessionState.SetString(OutputKey, output);
            SessionState.SetString(StateKey, "edit");
            File.WriteAllText(Path.Combine(output,"status.txt"), "START EditMode\n");
            StartSuite(TestMode.EditMode, new[] { "BeybladeCombat.EditModeTests", "BeybladeCombat.Networking.EditModeTests" });
        }

        [MenuItem("Beyblade/VFX/Build Phase 1 Windows Candidate")]
        static void RequestBuild() => File.WriteAllText(BuildRequest, "WindowsVfxPhase1");

        static void BuildCandidate()
        {
            if (!File.Exists(BuildRequest)) return;
            string name = File.ReadAllText(BuildRequest).Trim();
            File.Delete(BuildRequest);
            string output = Path.Combine(Root,"QA","Build-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(output);
            string status = Path.Combine(output,"status.txt");
            try
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^WindowsVfx[A-Za-z0-9_-]{1,64}$"))
                    throw new InvalidOperationException("Invalid VFX candidate name");
                string destination = Path.Combine("Builds",name,"BeybladeCombatSimulator.exe");
                if (Directory.Exists(Path.GetDirectoryName(destination)))
                    throw new InvalidOperationException("Candidate directory already exists; refusing overwrite");
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                var scenes = EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
                File.WriteAllText(status,"START "+destination+"\n");
                var summary = BuildPipeline.BuildPlayer(scenes,destination,BuildTarget.StandaloneWindows64,BuildOptions.None).summary;
                File.AppendAllText(status,$"BUILD {summary.result} guid={summary.guid} path={summary.outputPath} bytes={summary.totalSize} errors={summary.totalErrors} warnings={summary.totalWarnings} duration={summary.totalTime}\n");
            }
            catch(Exception ex) { File.AppendAllText(status,"ERROR "+ex+"\n"); Debug.LogException(ex); }
        }

        static void StartSuite(TestMode mode, string[] assemblies)
        {
            try
            {
                _api.Execute(new ExecutionSettings(new Filter { testMode = mode, assemblyNames = assemblies }));
            }
            catch (Exception ex)
            {
                var output = SessionState.GetString(OutputKey, "");
                if (!string.IsNullOrEmpty(output)) File.AppendAllText(Path.Combine(output,"status.txt"), "ERROR " + ex + "\n");
                SessionState.EraseString(StateKey);
                SessionState.EraseString(OutputKey);
                Debug.LogException(ex);
            }
        }

        sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                string stage = SessionState.GetString(StateKey, "");
                string output = SessionState.GetString(OutputKey, "");
                if ((stage != "edit" && stage != "play") || string.IsNullOrEmpty(output)) return;
                string name = stage == "edit" ? "EditMode" : "PlayMode";
                TestRunnerApi.SaveResultToFile(result, Path.Combine(output, name + ".xml"));
                File.AppendAllText(Path.Combine(output,"status.txt"),
                    $"{name} {result.ResultState} pass={result.PassCount} fail={result.FailCount} skip={result.SkipCount} inconclusive={result.InconclusiveCount} duration={result.Duration:F3}s\n");
                if (stage == "edit") SessionState.SetString(StateKey, "play-pending");
                else
                {
                    File.AppendAllText(Path.Combine(output,"status.txt"),"FINISHED\n");
                    SessionState.EraseString(StateKey);
                    SessionState.EraseString(OutputKey);
                }
            }
        }
    }
}
#endif
