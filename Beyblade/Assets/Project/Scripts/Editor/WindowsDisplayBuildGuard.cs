using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Rejects Windows builds whose display defaults would regress the supported window modes.</summary>
internal sealed class WindowsDisplayBuildGuard : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var target = report.summary.platform;
        if (target != BuildTarget.StandaloneWindows && target != BuildTarget.StandaloneWindows64)
            return;

        var errors = new List<string>();
        Require(errors, PlayerSettings.fullScreenMode == FullScreenMode.FullScreenWindow,
            "fullscreenMode", "FullScreenWindow", PlayerSettings.fullScreenMode);
        Require(errors, PlayerSettings.resizableWindow, "resizableWindow", true, PlayerSettings.resizableWindow);
        Require(errors, PlayerSettings.allowFullscreenSwitch, "allowFullscreenSwitch", true, PlayerSettings.allowFullscreenSwitch);
        Require(errors, PlayerSettings.defaultScreenWidth == 1280, "defaultScreenWidth", 1280, PlayerSettings.defaultScreenWidth);
        Require(errors, PlayerSettings.defaultScreenHeight == 720, "defaultScreenHeight", 720, PlayerSettings.defaultScreenHeight);
        Require(errors, PlayerSettings.runInBackground, "runInBackground", true, PlayerSettings.runInBackground);
        Require(errors, PlayerSettings.usePlayerLog, "usePlayerLog", true, PlayerSettings.usePlayerLog);
        Require(errors, !PlayerSettings.forceSingleInstance, "forceSingleInstance", false, PlayerSettings.forceSingleInstance);
        Require(errors, PlayerSettings.useFlipModelSwapchain, "useFlipModelSwapchain", true, PlayerSettings.useFlipModelSwapchain);
        Require(errors, PlayerSettings.visibleInBackground, "visibleInBackground", true, PlayerSettings.visibleInBackground);

        // Unity 6000.3 exposes the other defaults in PlayerSettings, but does not
        // document a public native-resolution property. Check the serialized field.
        var path = Path.Combine(Application.dataPath, "..", "ProjectSettings", "ProjectSettings.asset");
        if (!File.Exists(path))
            errors.Add("Cannot inspect ProjectSettings.asset for defaultIsNativeResolution.");
        else
        {
            var native = Regex.Matches(File.ReadAllText(path), @"(?m)^  defaultIsNativeResolution:[ \t]*([01])[ \t]*\r?$");
            if (native.Count != 1 || native[0].Groups[1].Value != "1")
                errors.Add("defaultIsNativeResolution must be exactly one serialized field with value 1.");
        }

        if (errors.Count != 0)
            throw new BuildFailedException("Windows display settings regression:\n - " +
                string.Join("\n - ", errors));
    }

    private static void Require(List<string> errors, bool valid, string field, object expected, object actual)
    {
        if (!valid)
            errors.Add($"{field}: expected {expected}, found {actual}.");
    }
}
