using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class TenthPassCareerHudTests
    {
        private GameObject root;
        private Component hud;
        private Type buttonType, textType;
        private object events, profile;
        private ScriptableObject catalog, rules;
        private string directory;
        private readonly List<string> dispatched = new List<string>();
        private static readonly string[] CareerActions = { "Start career match", "Tournaments", "Encounters",
            "Challenges", "Achievements", "Statistics", "Main menu" };
        private static readonly string[] OpenCupActions = { "Enter cup: Rookie Cup", "Enter cup: Rift Cup", "Career", "Main menu" };
        private static readonly string[] ActiveCupActions = { "Next tournament round", "Abandon tournament", "Career", "Main menu" };

        private static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        private static object Read(object obj, string name) => obj.GetType().GetProperty(name).GetValue(obj);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x))
                .Invoke(obj, args);
        private static object Field(object obj, string name) => obj.GetType().GetField(name).GetValue(obj);

        [SetUp]
        public void Setup()
        {
            dispatched.Clear();
            directory = Path.Combine(Application.temporaryCachePath, "TenthCareerHud-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            rules = ScriptableObject.CreateInstance(Resolve("BeybladeCombat.RewardRules"));
            profile = Activator.CreateInstance(Resolve("BeybladeCombat.ProfileService"), Path.Combine(directory, "profile.json"), rules);
            catalog = (ScriptableObject)Resolve("BeybladeCombat.CombatCatalog").GetMethod("CreateStarter").Invoke(null, null);
            root = new GameObject("Career HUD test");
            hud = root.AddComponent(Resolve("BeybladeCombat.GameHud"));
            Call(hud, "Initialize", (Action<string>)(action => dispatched.Add(action)));
            buttonType = Resolve("UnityEngine.UI.Button");
            textType = Resolve("UnityEngine.UI.Text");
            events = Resolve("UnityEngine.EventSystems.EventSystem").GetProperty("current").GetValue(null);
            Assert.That(events, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (root) Object.Destroy(root);
            if (catalog)
            {
                foreach (string name in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (Object item in (IEnumerable)Field(catalog, name))
                        if (item) Object.Destroy(item);
                Object.Destroy(catalog);
            }
            if (rules) Object.Destroy(rules);
            yield return null;
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        private Component[] Buttons() => root.GetComponentsInChildren(buttonType, false);
        private Component Button(string caption) => Buttons().Single(b => b.GetComponentsInChildren(textType, false)
            .Any(t => (string)Read(t, "text") == caption));
        private RectTransform Region(string name) => root.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == name);
        private string Label(RectTransform parent, string name) => (string)Read(parent.GetComponentsInChildren<RectTransform>(false)
            .Single(t => t.name == name).GetComponent(textType), "text");
        private string Label(string name) => (string)Read(Region(name).GetComponent(textType), "text");
        private string Body => (string)hud.GetType().GetField("currentBody", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);

        private void AssertActions(string[] actions, Dictionary<string, Component> originals)
        {
            Assert.That(Buttons().Length, Is.EqualTo(actions.Length));
            var reachable = new HashSet<Component>();
            var todo = new Queue<Component>();
            todo.Enqueue(Button(actions[0]));
            while (todo.Count > 0)
            {
                var button = todo.Dequeue();
                if (!reachable.Add(button)) continue;
                var navigation = Read(button, "navigation");
                foreach (string direction in new[] { "selectOnUp", "selectOnDown", "selectOnLeft", "selectOnRight" })
                    if (Read(navigation, direction) is Component next && !reachable.Contains(next)) todo.Enqueue(next);
            }
            Assert.That(reachable.Count, Is.EqualTo(actions.Length), "Every action is reachable using native directional navigation");
            foreach (var action in actions)
            {
                var button = Button(action);
                Assert.That(button, Is.SameAs(originals[action]), action);
                Assert.That((bool)Read(button, "interactable"), Is.True, action);
                var rect = (RectTransform)button.transform;
                Assert.That(rect.rect.height, Is.GreaterThan(30f), action);
                Canvas.ForceUpdateCanvases();
                object pointer = Activator.CreateInstance(Resolve("UnityEngine.EventSystems.PointerEventData"), events);
                pointer.GetType().GetProperty("position").SetValue(pointer,
                    RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)));
                var results = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Resolve("UnityEngine.EventSystems.RaycastResult")));
                Call(events, "RaycastAll", pointer, results);
                Assert.That(results.Count, Is.GreaterThan(0), action);
                Assert.That(((GameObject)Read(results[0], "gameObject")).transform.IsChildOf(button.transform), Is.True, action);
                int count = dispatched.Count;
                Call(button, "OnSubmit", Activator.CreateInstance(Resolve("UnityEngine.EventSystems.BaseEventData"), events));
                Assert.That(dispatched.Count, Is.EqualTo(count + 1));
                Assert.That(dispatched.Last(), Is.EqualTo(action));
            }
        }

        [UnityTest]
        public IEnumerator CareerDashboardUsesCommittedValuesAndPreservesActionsAtBothScales()
        {
            var mode = Enum.Parse(Resolve("BeybladeCombat.MatchMode"), "Career");
            Assert.That(Call(profile, "RecordMatch", "career-ui-win", true, .95f, false, mode), Is.True);
            int balance = (int)Read(profile, "Balance");
            int experience = (int)Read(profile, "Experience");
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                const string body = "Committed career details for existing diagnostics.";
                Call(hud, "Show", "Career circuit", body, CareerActions);
                var originals = CareerActions.ToDictionary(a => a, Button);
                Call(hud, "ShowCareerDashboard", profile, catalog);
                yield return null;
                Assert.That(Body, Is.EqualTo(body));
                Assert.That(Label(Region("Career stat CAREER RECORD"), "Stat value"), Is.EqualTo("1 W / 0 L"));
                Assert.That(Label(Region("Career stat EXPERIENCE"), "Stat value"), Is.EqualTo($"{experience:N0} XP"));
                Assert.That(Label(Region("Career stat SUPI RESERVE"), "Stat value"), Is.EqualTo(balance.ToString("N0")));
                Assert.That(Label("Career cup access"), Is.EqualTo("2/5 CUPS UNLOCKED"));
                AssertActions(CareerActions, originals);
                Assert.That(Read(profile, "Balance"), Is.EqualTo(balance));
                Assert.That(Read(profile, "Experience"), Is.EqualTo(experience));
                Call(hud, "Show", "Challenges", "Ordinary scroll", new[] { "Career", "Main menu" });
                yield return null;
                Assert.That(Buttons().Length, Is.EqualTo(2));
                Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Career dashboard"), Is.False);
                Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Career action summary"), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator CupScoutingLockedEntriesAndActiveRunReflectActualDefinitions()
        {
            const string body = "Original tournament summary.";
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "Tournament circuit", body, OpenCupActions);
                var originals = OpenCupActions.ToDictionary(a => a, Button);
                Call(hud, "ShowTournamentDashboard", profile, catalog);
                yield return null;
                Assert.That(Body, Is.EqualTo(body));
                Assert.That(Label("Bracket title"), Is.EqualTo("Rookie Cup"));
                Assert.That(Label(Region("Cup card masters_cup"), "Cup title"), Does.Contain("LOCKED • TIER 3"));
                Assert.That(Label(Region("Cup card masters_cup"), "Cup reward and status"), Does.Contain("+650 SUPI / 450 XP"));
                Assert.That(Label(Region("Bracket round 1"), "Round opponent"), Does.Contain("Ember Talon"));
                Call(hud, "RestoreMenuActionFocus", "Enter cup: Rift Cup");
                yield return null;
                yield return null;
                Assert.That(Label("Bracket title"), Is.EqualTo("Rift Cup"));
                Assert.That(Label(Region("Bracket round 1"), "Round opponent"), Does.Contain("Zephyr Halo"));
                Assert.That(Label(Region("Bracket round 1"), "Round name"), Does.Contain("Rift"));
                AssertActions(OpenCupActions, originals);
                Assert.That(Read(profile, "ActiveTournament"), Is.Null);
            }
            Assert.That(Call(profile, "StartTournament", "rookie_cup"), Is.True);
            var run = Read(profile, "ActiveTournament");
            string runId = (string)Field(run, "RunId");
            Assert.That(Call(profile, "RecordTournamentRound", runId, 0, "career-ui-round", true, .95f, false, .95f), Is.True);
            Call(hud, "Show", "Tournament circuit", body, ActiveCupActions);
            var activeOriginals = ActiveCupActions.ToDictionary(a => a, Button);
            Call(hud, "ShowTournamentDashboard", profile, catalog);
            yield return null;
            Assert.That(Label("Bracket state"), Does.Contain("ROUND 2/3"));
            Assert.That(Label(Region("Bracket round 1"), "Round index"), Does.Contain("WON"));
            Assert.That(Label(Region("Bracket round 2"), "Round index"), Does.Contain("NEXT"));
            Assert.That(Label(Region("Bracket round 3"), "Round index"), Does.Contain("PENDING"));
            Assert.That(Label(Region("Bracket round 2"), "Round opponent"), Does.Contain("Aegis Ring"));
            AssertActions(ActiveCupActions, activeOriginals);
            Assert.That(Field(Read(profile, "ActiveTournament"), "RoundIndex"), Is.EqualTo(1));
            Assert.That(Call(profile, "RecordTournamentRound", runId, 1, "career-ui-loss", false, .8f, false, .8f), Is.True);
            Call(hud, "Show", "Tournament circuit", body, OpenCupActions);
            Call(hud, "ShowTournamentDashboard", profile, catalog);
            yield return null;
            Assert.That(Label("Career footer status"), Does.Contain("Eliminated"));
            Assert.That(Label(Region("Bracket round 1"), "Round index"), Does.Contain("WON"));
            Assert.That(Label(Region("Bracket round 2"), "Round index"), Does.Contain("LOST"));
            Assert.That(Label(Region("Bracket round 3"), "Round index"), Does.Contain("UNPLAYED"));
            Assert.That(Buttons().Length, Is.EqualTo(OpenCupActions.Length));
            Assert.That(Call(profile, "StartTournament", "rookie_cup"), Is.True);
            runId = (string)Field(Read(profile, "ActiveTournament"), "RunId");
            for (int round = 0; round < 3; round++)
                Assert.That(Call(profile, "RecordTournamentRound", runId, round, "career-ui-title-" + round, true, .95f, false, .95f), Is.True);
            var tierTwoActions = new[] { "Enter cup: Rookie Cup", "Enter cup: Elite Cup", "Enter cup: Rift Cup",
                "Enter cup: Endurance Cup", "Career", "Main menu" };
            int balance = (int)Read(profile, "Balance");
            Call(hud, "Show", "Tournament circuit", body, tierTwoActions);
            Call(hud, "ShowTournamentDashboard", profile, catalog);
            yield return null;
            Assert.That(Label("Bracket state"), Does.Contain("CHAMPION"));
            Assert.That(Label("Bracket state"), Does.Contain("+200 SUPI / 150 XP"));
            Assert.That(Label(Region("Cup card rookie_cup"), "Cup reward and status"), Does.Contain("Titles 1"));
            for (int round = 1; round <= 3; round++)
                Assert.That(Label(Region("Bracket round " + round), "Round index"), Does.Contain("WON"));
            Assert.That(Read(profile, "Balance"), Is.EqualTo(balance));
        }

        [UnityTest]
        public IEnumerator RivalAndChampionshipRevealRespectCommittedOutcomeAndClearOnNavigation()
        {
            object report = Activator.CreateInstance(Resolve("BeybladeCombat.MatchReport"));
            var reportType = report.GetType();
            reportType.GetField("Winner").SetValue(report, 0);
            reportType.GetField("Reason").SetValue(report, Enum.Parse(Resolve("BeybladeCombat.FinishReason"), "SpinOut"));
            reportType.GetField("Duration").SetValue(report, 12f);
            foreach (float scale in new[] { 1f, 1.25f })
            {
                Call(hud, "SetAccessibility", scale, scale > 1f);
                Call(hud, "Show", "Rival introduction", "Actual battle controls", new[] { "Prepare launch", "Main menu" });
                Call(hud, "ShowCareerRivalIntro", "Ember Talon", "Quarter-final / Easy", "Core 60 / Rush Flat", "Right spin / Circuit");
                yield return null;
                Assert.That(Label("Rival hero name"), Is.EqualTo("EMBER TALON"));
                Assert.That(Button("Prepare launch"), Is.Not.Null);
                foreach (bool committed in new[] { false, true })
                {
                    Call(hud, "Show", "VICTORY", "Actual result", new[] { "Replay", "Tournaments", "Main menu" });
                    Call(hud, "ShowCareerResults", report, .95f, 1243f, committed ? 470 : 0, committed ? 245 : 0,
                        2, 2, 3, 0, 1360, "Nova Prism", "Vortex", "Rookie Cup", committed, "Rookie Cup");
                    yield return null;
                    Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Career rival reveal"), Is.False);
                    Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Championship title"), Is.EqualTo(committed));
                    if (committed) Assert.That(Label("Championship title"), Is.EqualTo("CHAMPION  /  ROOKIE CUP"));
                    Assert.That(Label("Persistence status"), Is.EqualTo(committed ? "CAREER RESULT SAVED" : "CAREER RESULT NOT SAVED"));
                    Assert.That(Button("Replay"), Is.Not.Null);
                }
                Call(hud, "Show", "Main menu", "Menu", new[] { "Career" });
                yield return null;
                Assert.That(root.GetComponentsInChildren<RectTransform>(false).Any(t => t.name == "Career results debrief"), Is.False);
            }
        }
    }
}
