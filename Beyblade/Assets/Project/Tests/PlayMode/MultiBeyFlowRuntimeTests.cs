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
    public sealed class MultiBeyFlowRuntimeTests
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        GameObject root;
        GameObject[] previousCameras;
        Component game, arena, hud;
        Object catalog;
        object profile, library;
        string directory, profilePath;
        Type buttonType, textType;
        readonly HashSet<string> completedIds = new HashSet<string>();

        static Type Resolve(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(name, false)).First(t => t != null);
        static Type GameType(string name) => Resolve("BeybladeCombat." + name);
        static object Get(object target, string name)
        {
            var type = target.GetType();
            var field = type.GetField(name, Members);
            return field != null ? field.GetValue(target) : type.GetProperty(name, Members).GetValue(target);
        }
        static void Inject(object target, string name, object value) =>
            target.GetType().GetField(name, Members).SetValue(target, value);
        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethods(Members)
                .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(v => v))
                .Invoke(target, args);
        Component Add(string type) => root.AddComponent(GameType(type));
        string ScreenName => Get(game, "_screen").ToString();
        int Count => (int)Get(game, "_normalCompetitorCount");
        int History => ((Array)Get(profile, "History")).Length;
        int ArchiveCount => ((Array)Call(library, "List")).Length;
        string MatchId => (string)Get(game, "_matchId");
        string ProfileSnapshot() => File.ReadAllText(profilePath);
        string[] Loadout() => ((Array)Get(game, "_selected")).Cast<object>()
            .Select(p => (string)Get(p, "Id")).ToArray();

        void Click(string caption)
        {
            var matches = hud.GetComponentsInChildren(buttonType, false)
                .Where(b => (bool)Call(b, "IsInteractable") &&
                    b.GetComponentsInChildren(textType, false).Any(t => (string)Get(t, "text") == caption)).ToArray();
            Assert.That(matches.Length, Is.EqualTo(1), ScreenName + ": " + caption);
            // Use the actual visible HUD button's registered production dispatcher.
            Call(Get(matches[0], "onClick"), "Invoke");
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            directory = Path.Combine(Application.temporaryCachePath, "MultiBeyFlow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            profilePath = Path.Combine(directory, "profile.json");
            catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
            Assert.That(catalog, Is.Not.Null);
            var rules = Resources.Load("RewardRules", GameType("RewardRules"));
            profile = Activator.CreateInstance(GameType("ProfileService"), profilePath, rules);
            Assert.That(Call(profile, "TrySave"), Is.True);
            library = Activator.CreateInstance(GameType("ReplayLibrary"), Path.Combine(directory, "Replays"), catalog);
            root = new GameObject("Isolated multi-bey coordinator");
            previousCameras = GameObject.FindGameObjectsWithTag("MainCamera");
            foreach (var camera in previousCameras) camera.tag = "Untagged";
            var cameraObject = new GameObject("Multi-bey test camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            cameraObject.tag = "MainCamera";
            if (!Object.FindFirstObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            game = Add("CombatGame");
            // Prevent Start opening the actual player profile. The production
            // dispatch, match creation, completion and archive paths still run.
            ((Behaviour)game).enabled = false;
            arena = Add("ArenaPresentation");
            Call(arena, "Initialize", catalog);
            var preview = Add("ModelPreview");
            var audio = Add("BattleAudio");
            Call(audio, "Initialize");
            foreach (var voice in root.GetComponents<AudioSource>()) voice.mute = true;
            hud = Add("GameHud");
            Inject(game, "_catalog", catalog);
            Inject(game, "_profile", profile);
            Inject(game, "_replayLibrary", library);
            Inject(game, "_arena", arena);
            Inject(game, "_preview", preview);
            Inject(game, "_audio", audio);
            Inject(game, "_hud", hud);
            Inject(game, "_simulationDebug", Add("SimulationDebugView"));
            Inject(game, "_input", Activator.CreateInstance(GameType("CombatInput"), "Beyblade.MultiBeyFlow." + Guid.NewGuid().ToString("N")));
            Inject(game, "_difficulty", Get(Get(profile, "Settings"), "Difficulty"));
            Inject(game, "_stadium", ((Array)Get(catalog, "Stadiums")).GetValue(0));
            var selected = Array.CreateInstance(GameType("TopPart"), 3);
            string[] ids = { "blade_ember", "ratchet_standard", "tip_flat" };
            for (int i = 0; i < ids.Length; i++)
                selected.SetValue(((Array)Get(catalog, "Parts")).Cast<object>().Single(p => (string)Get(p, "Id") == ids[i]), i);
            Inject(game, "_selected", selected);
            Inject(game, "_opponent", selected.Clone());
            Inject(game, "_direction", Enum.Parse(GameType("SpinDirection"), "Right"));
            var dispatch = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), game,
                game.GetType().GetMethod("HandleAction", Members));
            Call(hud, "Initialize", dispatch);
            buttonType = Resolve("UnityEngine.UI.Button");
            textType = Resolve("UnityEngine.UI.Text");
            Call(game, "Menu");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (root) Object.Destroy(root);
            yield return null;
            if (previousCameras != null)
                foreach (var camera in previousCameras) if (camera) camera.tag = "MainCamera";
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        IEnumerator CompleteThroughCoordinator(int count, object stadium, string oldId)
        {
            int oldHistory = History, oldArchives = ArchiveCount;
            if (ScreenName == "Intro") Click("Prepare launch");
            Assert.That(ScreenName, Is.EqualTo("Launch"));
            // Commit the visible launch button at the initial timing. No
            // injected state, scripted winner, or detached replacement match.
            Click("LAUNCH");
            Assert.That(ScreenName, Is.EqualTo("Battle"));
            var match = Get(game, "_match");
            var sim = Get(match, "Simulation");
            string id = MatchId;
            Assert.That(id, Is.Not.EqualTo(oldId));
            Assert.That(Get(match, "Count"), Is.EqualTo(count));
            Assert.That(Get(arena, "VisualCount"), Is.EqualTo(count));
            Assert.That(Get(sim, "Arena"), Is.EqualTo(Get(stadium, "Spec")));
            float timeout = (float)Get(match, "TimeoutSeconds");
            // Advance the actual coordinator-owned simulation using its public
            // fixed-step API, without relying on minutes of wall-clock rendering.
            // Completion uses the same production method called from Update.
            int limit = Mathf.CeilToInt((timeout + 1f) * 10f);
            for (int i = 0; i < limit && !(bool)Get(match, "Finished"); i++)
            {
                Call(match, "Step", .1f);
                if (i % 200 == 199) yield return null;
            }
            Assert.That(Get(match, "Finished"), Is.True);
            Assert.That((float)Get(sim, "Elapsed"), Is.GreaterThan(0f));
            Assert.That(Get(match, "Reason").ToString(), Is.Not.EqualTo("None"));
            Call(game, "CompleteMatch");
            Assert.That(ScreenName, Is.EqualTo("Results"));
            // Retention can prune earlier archives by count or aggregate bytes.
            // The just-completed match must still be saved and loadable below.
            int maxArchives = (int)GameType("ReplayLibrary").GetField("MaxFiles").GetRawConstantValue();
            Assert.That(ArchiveCount, Is.InRange(1, Math.Min(oldArchives + 1, maxArchives)));
            Assert.That(completedIds.Add(id), Is.True, "Fresh unique completed match ID");
            int winner = (int)Get(match, "Winner");
            Assert.That(History, Is.EqualTo(oldHistory + (winner >= 0 ? 1 : 0)));
            if (winner >= 0)
            {
                var row = ((Array)Get(profile, "History")).Cast<object>().Last();
                Assert.That(Get(row, "MatchId"), Is.EqualTo(id));
                Assert.That(Get(row, "CompetitorCount"), Is.EqualTo(count));
                Assert.That(Get(row, "Placement"), Is.EqualTo(Call(match, "GetPlacement", 0)));
                Assert.That(Get(row, "Knockouts"), Is.EqualTo(Call(match, "GetKnockouts", 0)));
            }
            object[] loadArgs = { id, null };
            Assert.That(library.GetType().GetMethod("TryLoad").Invoke(library, loadArgs), Is.True);
            var saved = loadArgs[1];
            Assert.That(Get(Get(saved, "Metadata"), "CompetitorCount"), Is.EqualTo(count));
            Assert.That(Get(Get(saved, "Metadata"), "StadiumId"), Is.EqualTo(Get(stadium, "Id")));
            TestContext.WriteLine($"MULTIBEY_FLOW count={count} arena={Get(stadium, "Id")} seconds={Get(sim, "Elapsed")} winner={winner} id={id}");
        }

        [UnityTest]
        public IEnumerator ActualRematchAndNextArenaCompleteAcrossEveryCount()
        {
            var stadiums = ((Array)Get(catalog, "Stadiums")).Cast<object>().ToArray();
            Assert.That(stadiums.Length, Is.GreaterThanOrEqualTo(2));
            var loadout = Loadout();
            var direction = Get(game, "_direction");
            Assert.That(Count, Is.EqualTo(4));
            foreach (int count in Enumerable.Range(2, 7))
            {
                Click("Play");
                for (int i = 0; i < 3 && Get(game, "_difficulty").ToString() != "Normal"; i++) Click("Change difficulty");
                for (int i = 0; i < 7 && Count != count; i++) Click("Competitors: " + Count);
                Assert.That(Count, Is.EqualTo(count));
                Assert.That(Get(game, "_difficulty").ToString(), Is.EqualTo("Normal"));
                var stadium = Get(game, "_stadium");
                Click("Start battle");
                yield return CompleteThroughCoordinator(count, stadium, MatchId);
                string firstId = MatchId, before = ProfileSnapshot();
                int archives = ArchiveCount;
                Click("Rematch");
                Assert.That(ScreenName, Is.EqualTo("Intro"));
                Assert.That(Get(game, "_stadium"), Is.SameAs(stadium));
                Assert.That(ProfileSnapshot(), Is.EqualTo(before), "Rematch navigation must not duplicate progression");
                Assert.That(ArchiveCount, Is.EqualTo(archives));
                Assert.That(Loadout(), Is.EqualTo(loadout));
                Assert.That(Get(game, "_direction"), Is.EqualTo(direction));
                yield return CompleteThroughCoordinator(count, stadium, firstId);
                string rematchId = MatchId;
                before = ProfileSnapshot();
                archives = ArchiveCount;
                Click("Next arena");
                Assert.That(ScreenName, Is.EqualTo("Stadium"));
                var next = stadiums.First(s => !ReferenceEquals(s, stadium));
                Click("Preview arena: " + Get(next, "DisplayName"));
                Click("Confirm arena");
                Assert.That(ScreenName, Is.EqualTo("Intro"));
                Assert.That(Get(game, "_stadium"), Is.SameAs(next));
                Assert.That(ProfileSnapshot(), Is.EqualTo(before), "Arena navigation must not duplicate progression");
                Assert.That(ArchiveCount, Is.EqualTo(archives));
                Assert.That(Count, Is.EqualTo(count));
                Assert.That(Get(game, "_difficulty").ToString(), Is.EqualTo("Normal"));
                Assert.That(Loadout(), Is.EqualTo(loadout));
                Assert.That(Get(game, "_direction"), Is.EqualTo(direction));
                yield return CompleteThroughCoordinator(count, next, rematchId);
                Click("Main menu");
                yield return null;
            }
            Assert.That(completedIds.Count, Is.EqualTo(21), "All three real matches at each roster size completed and archived");
            var transactions = ((Array)Get(profile, "Transactions")).Cast<object>().Select(t => Get(t, "Id")).ToArray();
            Assert.That(transactions.Distinct().Count(), Is.EqualTo(transactions.Length));
            Assert.That(((Array)Get(profile, "History")).Cast<object>().Select(h => Get(h, "MatchId")).Distinct().Count(), Is.EqualTo(History));
        }
    }
}
