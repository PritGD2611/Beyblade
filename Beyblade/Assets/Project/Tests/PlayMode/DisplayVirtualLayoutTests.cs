#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // Explicit GUI-only fixture for sizes the Windows desktop clamps. It uses
    // the actual rendered GameView dimensions and the same layout audit as
    // standalone, without treating Editor evidence as native fullscreen proof.
    public sealed class DisplayVirtualLayoutTests
    {
        const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        const string ScenePath = "Assets/Project/Scenes/CombatSimulator.unity";
        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null)
            ?? throw new InvalidOperationException("Missing " + name);

        object view, group;
        PropertyInfo selectedSize;
        int previousIndex, customTotalIndex = -1;
        object customSize;
        Scene original, loaded;
        GameObject driver;
        Type qa;
        bool configured, previousRunInBackground, capturedRunInBackground;
        InputSettings originalInputSettings, virtualInputSettings;

        // Explicit tests are excluded from the ordinary native regression suite.
        // Select individual cases in the graphical Unity Test Runner.
        [UnityTest, Explicit("Requires graphical Editor GameView; native display state is not tested")]
        public IEnumerator Layout2560x1440() => Audit(2560, 1440);

        [UnityTest, Explicit("Requires graphical Editor GameView; native display state is not tested")]
        public IEnumerator Layout3440x1440() => Audit(3440, 1440);

        [UnityTest, Explicit("Requires graphical Editor GameView; native display state is not tested")]
        public IEnumerator Layout3840x2160() => Audit(3840, 2160);

        void SetGameViewSize(int width, int height)
        {
            var sizesType = Resolve("UnityEditor.GameViewSizes");
            var sizeType = Resolve("UnityEditor.GameViewSize");
            var groupType = Resolve("UnityEditor.GameViewSizeGroupType");
            var sizeKind = Resolve("UnityEditor.GameViewSizeType");
            var gameView = Resolve("UnityEditor.GameView");
            var editorWindow = Resolve("UnityEditor.EditorWindow");
            var getWindow = editorWindow.GetMethod("GetWindow", new[] { typeof(Type) });
            Assert.That(getWindow, Is.Not.Null, "Unity Editor GameView window API");
            view = getWindow.Invoke(null, new object[] { gameView });
            selectedSize = gameView.GetProperty("selectedSizeIndex", Instance);
            Assert.That(selectedSize, Is.Not.Null, "Unity GameView selectedSizeIndex");
            previousIndex = (int)selectedSize.GetValue(view);
            var sizes = sizesType.GetProperty("instance", Static).GetValue(null);
            var currentGroup = sizesType.GetProperty("currentGroupType", Instance);
            object platformGroup = currentGroup != null ? currentGroup.GetValue(sizes) :
                Enum.Parse(groupType, "Standalone");
            group = sizesType.GetMethod("GetGroup", Instance).Invoke(sizes, new[] { platformGroup });
            var fixedKind = Enum.Parse(sizeKind, "FixedResolution");
            customSize = Activator.CreateInstance(sizeType, Instance, null,
                new[] { fixedKind, (object)width, height, "BCS QA " + width + "x" + height + " " + Guid.NewGuid().ToString("N") }, null);
            int builtin = (int)group.GetType().GetMethod("GetBuiltinCount", Instance).Invoke(group, null);
            int customIndex = (int)group.GetType().GetMethod("GetCustomCount", Instance).Invoke(group, null);
            group.GetType().GetMethod("AddCustomSize", Instance).Invoke(group, new[] { customSize });
            customTotalIndex = builtin + customIndex;
            selectedSize.SetValue(view, customTotalIndex);
            editorWindow.GetMethod("Focus", Type.EmptyTypes).Invoke(view, null);
        }

        void ConfigureInputRouting()
        {
            // InputDevice.canRunInBackground is overridden by Editor GameView
            // focus routing, even for a layout explicitly marked enabled.
            // Match the real player's routing as InputTestFixture does, but
            // retain the graphical Editor's actual input runtime and devices.
            // Clone instead of mutating the project's InputSettings asset.
            originalInputSettings = InputSystem.settings;
            virtualInputSettings = Object.Instantiate(originalInputSettings);
            virtualInputSettings.hideFlags = HideFlags.HideAndDontSave;
            virtualInputSettings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            virtualInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.ResetAndDisableNonBackgroundDevices;
            InputSystem.settings = virtualInputSettings;
            Application.runInBackground = true;
            Assert.That(InputSystem.settings, Is.SameAs(virtualInputSettings));
        }

        IEnumerator Audit(int width, int height)
        {
            // NUnit may reuse a fixture instance across explicit cases.
            view = group = customSize = null;
            selectedSize = null;
            customTotalIndex = -1;
            original = loaded = default;
            driver = null;
            qa = null;
            configured = capturedRunInBackground = false;
            originalInputSettings = virtualInputSettings = null;
            Assert.That(Application.isEditor && !Application.isBatchMode, Is.True,
                "Virtual screenshot capture requires the graphical Editor; batch mode is not evidence.");
            previousRunInBackground = Application.runInBackground;
            capturedRunInBackground = true;
            qa = Resolve("BeybladeCombat.OfflineRegression");
            var gameType = Resolve("BeybladeCombat.CombatGame");
            Assert.That(Object.FindObjectsByType(gameType, FindObjectsSortMode.None), Is.Empty,
                "Fixture requires the test runner's empty scene, avoiding an existing game/profile.");
            original = SceneManager.GetActiveScene();
            SetGameViewSize(width, height);
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((Screen.width != width || Screen.height != height) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(Screen.width, Is.EqualTo(width), "Actual virtual GameView width");
            Assert.That(Screen.height, Is.EqualTo(height), "Actual virtual GameView height");
            ConfigureInputRouting();
            qa.GetMethod("ConfigureEditorLayout").Invoke(null, new object[] { width, height });
            configured = true;
            var load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Additive);
            Assert.That(load, Is.Not.Null);
            yield return load;
            loaded = SceneManager.GetSceneByPath(ScenePath);
            Assert.That(loaded.isLoaded, Is.True);
            Assert.That(SceneManager.SetActiveScene(loaded), Is.True);
            driver = new GameObject("Explicit Editor layout regression");
            var audit = driver.AddComponent(qa);
            deadline = Time.realtimeSinceStartup + 300f;
            var finished = qa.GetProperty("EditorLayoutFinished");
            while (!(bool)finished.GetValue(audit) && Time.realtimeSinceStartup < deadline)
                yield return null;
            string root = (string)qa.GetProperty("RootPath").GetValue(null);
            Assert.That((bool)finished.GetValue(audit), Is.True, "Virtual layout watchdog: " + root);
            Assert.That((bool)qa.GetProperty("EditorLayoutSucceeded").GetValue(audit), Is.True,
                "Virtual layout audit findings or incomplete routes: " + root);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            try
            {
                if (driver) Object.Destroy(driver);
                yield return null;
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
                if (loaded.IsValid() && loaded.isLoaded)
                {
                    var unload = SceneManager.UnloadSceneAsync(loaded);
                    if (unload != null) yield return unload;
                }
            }
            finally
            {
                try
                {
                    try
                    {
                        if (configured) qa.GetMethod("ClearEditorLayout").Invoke(null, null);
                    }
                    finally
                    {
                        if (originalInputSettings)
                        {
                            InputSystem.settings = originalInputSettings;
                            Assert.That(InputSystem.settings, Is.SameAs(originalInputSettings));
                        }
                    }
                }
                finally
                {
                    if (virtualInputSettings) Object.Destroy(virtualInputSettings);
                    if (capturedRunInBackground) Application.runInBackground = previousRunInBackground;
                    // Unity 6000.3's RemoveCustomSize accepts the combined
                    // built-in + custom index, not the custom-list index.
                    if (view != null && selectedSize != null)
                        selectedSize.SetValue(view, previousIndex);
                    if (group != null && customTotalIndex >= 0)
                    {
                        var type = group.GetType();
                        int count = (int)type.GetMethod("GetTotalCount", Instance).Invoke(group, null);
                        Assert.That(customTotalIndex, Is.LessThan(count), "Fixture-owned GameView size still exists");
                        var owned = type.GetMethod("GetGameViewSize", Instance).Invoke(group, new object[] { customTotalIndex });
                        Assert.That(owned, Is.SameAs(customSize), "Remove only the fixture-owned GameView size");
                        type.GetMethod("RemoveCustomSize", Instance).Invoke(group, new object[] { customTotalIndex });
                        Assert.That((int)type.GetMethod("GetTotalCount", Instance).Invoke(group, null), Is.EqualTo(count - 1));
                    }
                }
            }
        }
    }
}
#endif
