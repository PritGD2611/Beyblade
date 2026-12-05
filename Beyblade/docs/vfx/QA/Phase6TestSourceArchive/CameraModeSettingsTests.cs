using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    // Native integration test: real coordinator dispatch and keyboard focus.
    public sealed class CameraModeSettingsTests
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const string Toggle = "Toggle camera mode";
        static readonly string[] Actions =
        {
            "Volume +", "Volume -", "Music +", "Music -", "SFX +", "SFX -",
            "Change difficulty", "Cycle graphics quality", "Cycle display mode", "Cycle resolution",
            "Toggle camera shake", Toggle, "Accessibility", "Keyboard controls", "Main menu"
        };

        GameObject _root, _freshArenaRoot;
        Component _game, _arena, _hud;
        ScriptableObject _rules;
        object _profile, _events;
        Type _buttonType, _textType, _baseEventType;
        string _directory, _path;
        byte[] _original, _backup;
        DateTime _originalWrite, _backupWrite;
        string _settings;

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static object Property(object target, string name) =>
            target.GetType().GetProperty(name, Members).GetValue(target);
        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Members)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v))
                .Invoke(target, args);
        static void Inject(object target, string name, object value) =>
            target.GetType().GetField(name, Members).SetValue(target, value);

        Component Add(string type) => _root.AddComponent(Resolve("BeybladeCombat." + type));
        bool Dynamic => (bool)Property(_arena, "DynamicCamera");
        GameObject Selected => (GameObject)Property(_events, "currentSelectedGameObject");
        Component[] Buttons() => _root.GetComponentsInChildren(_buttonType, false);
        Component Button(string action) => Buttons().Single(b =>
            b.GetComponentsInChildren(_textType, false).Any(t => (string)Property(t, "text") == action));

        [UnitySetUp]
        public IEnumerator Setup()
        {
            _directory = Path.Combine(Application.temporaryCachePath, "CameraModeSettings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "profile.json");
            _rules = ScriptableObject.CreateInstance(Resolve("BeybladeCombat.RewardRules"));
            _profile = Activator.CreateInstance(Resolve("BeybladeCombat.ProfileService"), _path, _rules);
            // Two actual commits establish both primary and backup files, so an accidental
            // UpdateSettings call cannot pass merely because the saved values stayed equal.
            var settings = Property(_profile, "Settings");
            settings.GetType().GetField("MusicVolume").SetValue(settings, .31f);
            settings.GetType().GetField("CameraShake").SetValue(settings, false);
            Assert.That(Call(_profile, "UpdateSettings", settings), Is.True);
            Assert.That(Call(_profile, "TrySave"), Is.True);
            _original = File.ReadAllBytes(_path);
            _backup = File.ReadAllBytes(_path + ".bak");
            _originalWrite = File.GetLastWriteTimeUtc(_path);
            _backupWrite = File.GetLastWriteTimeUtc(_path + ".bak");
            _settings = JsonUtility.ToJson(Property(_profile, "Settings"));

            _root = new GameObject("Isolated camera settings coordinator");
            _game = Add("CombatGame");
            // Start would open the user's default profile and initialize networking.
            // Disable its automatic lifecycle before the first frame; all settings
            // actions below still run the production coordinator and HUD.
            ((Behaviour)_game).enabled = false;
            _arena = Add("ArenaPresentation");
            _hud = Add("GameHud");
            var preview = Add("ModelPreview");
            var audio = Add("BattleAudio");
            Call(audio, "Initialize");
            foreach (var voice in _root.GetComponents<AudioSource>()) voice.mute = true;

            Inject(_game, "_profile", _profile);
            Inject(_game, "_arena", _arena);
            Inject(_game, "_hud", _hud);
            Inject(_game, "_preview", preview);
            Inject(_game, "_audio", audio);
            Inject(_game, "_input", Activator.CreateInstance(Resolve("BeybladeCombat.CombatInput"),
                "Beyblade.CameraModeTest." + Guid.NewGuid().ToString("N")));
            Inject(_game, "_difficulty", Property(_profile, "Settings").GetType()
                .GetField("Difficulty").GetValue(Property(_profile, "Settings")));
            var dispatch = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), _game,
                _game.GetType().GetMethod("HandleAction", Members));
            Call(_hud, "Initialize", dispatch);
            _buttonType = Resolve("UnityEngine.UI.Button");
            _textType = Resolve("UnityEngine.UI.Text");
            _baseEventType = Resolve("UnityEngine.EventSystems.BaseEventData");
            _events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(_events, Is.Not.Null);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_root) Object.Destroy(_root);
            if (_freshArenaRoot) Object.Destroy(_freshArenaRoot);
            if (_rules) Object.Destroy(_rules);
            yield return null;
            if (_directory != null && Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        void AssertDashboard(string mode)
        {
            var dashboard = _root.GetComponentsInChildren<RectTransform>(false)
                .Single(t => t.name == "Settings dashboard");
            var graphics = dashboard.GetComponentsInChildren<RectTransform>(false)
                .Single(t => t.name == "Settings card 1");
            var summaries = graphics.GetComponentsInChildren(_textType, false)
                .Select(t => (string)Property(t, "text"));
            Assert.That(summaries.Any(t => t.Contains("Camera: " + mode + " (session only)")), Is.True,
                "The visible graphics card must show the actual session mode");
            Assert.That(Button(Toggle).transform.IsChildOf(graphics), Is.True);
            Assert.That(Buttons().Length, Is.EqualTo(Actions.Length));

            // Check the entire explicit directional chain, including all pre-existing actions.
            for (int i = 0; i < Actions.Length; i++)
            {
                var button = Button(Actions[i]);
                Assert.That(Call(button, "IsInteractable"), Is.True, Actions[i]);
                Assert.That(((RectTransform)button.transform).rect.height, Is.GreaterThan(30f), Actions[i]);
                var nav = Property(button, "navigation");
                Assert.That(Property(nav, "mode").ToString(), Is.EqualTo("Explicit"), Actions[i]);
                Assert.That(Property(nav, "selectOnUp"), Is.EqualTo(i > 0 ? Button(Actions[i - 1]) : null), Actions[i]);
                Assert.That(Property(nav, "selectOnDown"),
                    Is.EqualTo(i + 1 < Actions.Length ? Button(Actions[i + 1]) : null), Actions[i]);
            }
        }

        void MoveDown(Component button)
        {
            var type = Resolve("UnityEngine.EventSystems.AxisEventData");
            object move = Activator.CreateInstance(type, _events);
            var direction = type.GetProperty("moveDir");
            direction.SetValue(move, Enum.Parse(direction.PropertyType, "Down"));
            Call(button, "OnMove", move);
        }

        void Submit(Component button) =>
            Call(button, "OnSubmit", Activator.CreateInstance(_baseEventType, _events));

        void AssertProfileUntouched()
        {
            Assert.That(JsonUtility.ToJson(Property(_profile, "Settings")), Is.EqualTo(_settings));
            CollectionAssert.AreEqual(_original, File.ReadAllBytes(_path), "Primary save bytes");
            CollectionAssert.AreEqual(_backup, File.ReadAllBytes(_path + ".bak"), "Backup save bytes");
            Assert.That(File.GetLastWriteTimeUtc(_path), Is.EqualTo(_originalWrite), "No primary rewrite");
            Assert.That(File.GetLastWriteTimeUtc(_path + ".bak"), Is.EqualTo(_backupWrite), "No backup rewrite");
            var reloaded = Activator.CreateInstance(Resolve("BeybladeCombat.ProfileService"), _path, _rules);
            Assert.That(JsonUtility.ToJson(Property(reloaded, "Settings")), Is.EqualTo(_settings),
                "A new profile instance reads the original settings");
        }

        [UnityTest]
        public IEnumerator CameraModeToggleUsesRealDispatchAndRetainsFocusWithoutSaving()
        {
            Assert.That(Dynamic, Is.True, "Default camera mode for a new session");
            Call(_game, "Settings");
            AssertDashboard("Dynamic");
            Assert.That(Selected, Is.EqualTo(Button(Actions[0]).gameObject));

            // Navigate by real Selectable.OnMove calls from the first settings action.
            int index = Array.IndexOf(Actions, Toggle);
            for (int i = 0; i < index; i++)
            {
                Assert.That(Selected, Is.EqualTo(Button(Actions[i]).gameObject));
                MoveDown(Button(Actions[i]));
            }
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject));
            Submit(Button(Toggle));
            Assert.That(Dynamic, Is.False);
            AssertDashboard("Classic top-down");
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus restored on rebuilt button");
            AssertProfileUntouched();
            yield return null;
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus survives the next UI frame");

            // Reopening settings uses the same arena's current preference.
            Call(_game, "Settings");
            AssertDashboard("Classic top-down");
            Assert.That(Dynamic, Is.False);
            Assert.That(Selected, Is.EqualTo(Button(Actions[0]).gameObject));
            _freshArenaRoot = new GameObject("Fresh camera session");
            var freshArena = _freshArenaRoot.AddComponent(Resolve("BeybladeCombat.ArenaPresentation"));
            Assert.That(Property(freshArena, "DynamicCamera"), Is.True, "A new session is independent of the old selection");
            AssertProfileUntouched();

            // Use the actual keyboard navigation and submit again, rather than setting the mode directly.
            for (int i = 0; i < index; i++) MoveDown(Button(Actions[i]));
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject));
            Submit(Button(Toggle));
            Assert.That(Dynamic, Is.True);
            AssertDashboard("Dynamic");
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Focus restored again");
            AssertProfileUntouched();
            yield return null;
            Assert.That(Selected, Is.EqualTo(Button(Toggle).gameObject), "Second toggle focus survives a UI frame");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
