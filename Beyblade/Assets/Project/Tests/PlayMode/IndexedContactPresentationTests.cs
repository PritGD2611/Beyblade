using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BeybladeCombat.Tests
{
    public sealed class IndexedContactPresentationTests
    {
        const float Tick = 1f / 240f;
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("BeybladeCombat." + name, false)).First(t => t != null);
        static object Get(object target, string name)
            => target.GetType().GetField(name, Fields)?.GetValue(target)
                ?? target.GetType().GetProperty(name, Fields).GetValue(target);
        static object Call(object target, string name, params object[] args)
            => target.GetType().GetMethods(Fields).Single(m => m.Name == name &&
                m.GetParameters().Length == args.Length && m.GetParameters().Select((p, i) =>
                    args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(x => x)).Invoke(target, args);
        static object Make(string name, params (string field, object value)[] fields)
        {
            var result = Activator.CreateInstance(GameType(name));
            foreach (var f in fields) result.GetType().GetField(f.field).SetValue(result, f.value);
            return result;
        }
        static object Spin => Enum.Parse(GameType("SpinDirection"), "Right");
        static object Top(bool attack) => Make("TopSpec", ("Mass", .04f), ("Radius", .035f),
            ("CenterOfMass", .017f), ("Grip", attack ? 1.25f : .65f),
            ("Attack", attack ? 1.4f : .8f), ("Defense", 1f), ("Stamina", attack ? .8f : 1.5f),
            ("Balance", 1f), ("BurstResistance", 2.5f), ("Direction", Spin));
        static object Launch(float angle) => Make("LaunchSignature", ("Rpm", 7000f), ("Angle", angle),
            ("Aim", 0f), ("Quality", 1f), ("Direction", Spin));
        static Array Snapshot(object sim)
        {
            var array = Array.CreateInstance(GameType("TopState"), 8);
            for (int i = 0; i < 8; i++) array.SetValue(Call(sim, "GetState", i), i);
            return array;
        }
        sealed class Capture
        {
            public Component Arena, Audio;
            public float Impulse;
            public void Receive<T>(T impact)
            {
                if ((int)Get(impact, "A") != 6 || (int)Get(impact, "B") != 7 || Impulse > 0f) return;
                Impulse = (float)Get(impact, "Impulse");
                Call(Arena, "Impact", impact);
                Call(Audio, "Impact", Impulse);
            }
        }

        [UnityTest]
        public IEnumerator RealEightTopImpactShowsContactPoseThenHoldsWhileSimulationContinues()
        {
            var originalCameras = GameObject.FindGameObjectsWithTag("MainCamera");
            var root = new GameObject("Indexed contact presentation test");
            foreach (var original in originalCameras) original.tag = "Untagged";
            try
            {
                var cameraRoot = new GameObject("Contact test camera", typeof(Camera));
                cameraRoot.transform.SetParent(root.transform);
                cameraRoot.tag = "MainCamera";
                if (!Object.FindAnyObjectByType<AudioListener>()) cameraRoot.AddComponent<AudioListener>();
                var audio = root.AddComponent(GameType("BattleAudio"));
                Call(audio, "Initialize");
                var arena = root.AddComponent(GameType("ArenaPresentation"));
                var catalog = Resources.Load("CombatCatalog", GameType("CombatCatalog"));
                Assert.That(catalog, Is.Not.Null);
                Call(arena, "Initialize", catalog);
                var parts = ((Array)Get(catalog, "Parts")).Cast<object>().ToArray();
                object Find(string id) => parts.Single(p => (string)Get(p, "Id") == id);
                var stadium = ((Array)Get(catalog, "Stadiums")).Cast<object>()
                    .Single(s => (string)Get(s, "Id") == "standard");
                var partType = GameType("TopPart");
                var loadouts = Array.CreateInstance(partType.MakeArrayType(), 8);
                var specs = Array.CreateInstance(GameType("TopSpec"), 8);
                var launches = Array.CreateInstance(GameType("LaunchSignature"), 8);
                var spawns = new Vector2[8];
                for (int i = 0; i < 8; i++)
                {
                    var loadout = Array.CreateInstance(partType, 3);
                    loadout.SetValue(Find(i == 6 ? "blade_ember" : "blade_zephyr"), 0);
                    loadout.SetValue(Find("ratchet_standard"), 1);
                    loadout.SetValue(Find("tip_ball"), 2);
                    loadouts.SetValue(loadout, i);
                    specs.SetValue(Top(i == 6), i);
                    launches.SetValue(Launch(i == 6 ? 25f : 0f), i);
                    float angle = i * Mathf.PI / 3f;
                    spawns[i] = i < 6 ? new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .35f
                        : Vector2.right * (i == 6 ? -.055f : .055f);
                }
                Call(arena, "Build", stadium, loadouts);
                Call(arena, "SetCameraPhase", Enum.Parse(GameType("ArenaCameraPhase"), "Battle"), -1);
                Assert.That(Get(arena, "VisualCount"), Is.EqualTo(8));
                var sim = Activator.CreateInstance(GameType("BattleSimulation"), specs, Get(stadium, "Spec"), launches, spawns);
                var capture = new Capture { Arena = arena, Audio = audio };
                var evt = sim.GetType().GetEvent("Collided");
                var handler = Delegate.CreateDelegate(evt.EventHandlerType, capture,
                    typeof(Capture).GetMethod(nameof(Capture.Receive)).MakeGenericMethod(GameType("Impact")));
                evt.AddEventHandler(sim, handler);
                try
                {
                    var eliminated = new bool[8];
                    Call(arena, "Render", Snapshot(sim), eliminated);
                    var indexed = (Array)Get(arena, "_indexed");
                    Transform TopRoot(int slot) => (Transform)Get(indexed.GetValue(slot), "Root");
                    for (int i = 0; i < 80 && capture.Impulse <= 0f; i++)
                    {
                        Call(sim, "Step", Tick);
                        if (capture.Impulse <= 0f) Call(arena, "Render", Snapshot(sim), eliminated);
                    }
                    Assert.That(capture.Impulse, Is.GreaterThanOrEqualTo(.035f));
                    var contact = Snapshot(sim);
                    Call(arena, "Render", contact, eliminated);
                    Vector3 displayed = TopRoot(7).position;
                    var contactPosition = (Vector2)Get(contact.GetValue(7), "Position") * 10f;
                    Assert.That(Vector2.Distance(new Vector2(displayed.x, displayed.z), contactPosition), Is.LessThan(.0001f),
                        "Show the real contact snapshot before freezing presentation.");
                    Assert.That((float)Get(arena, "_indexedShake"), Is.GreaterThan(0f));
                    Call(arena, "TickIndexedCamera", .01f);
                    var cameraCenter = (Vector3)Get(arena, "_indexedCameraCenter");
                    var cameraPosition = cameraRoot.transform.position;
                    Assert.That(Vector2.Distance(new Vector2(cameraPosition.x, cameraPosition.z),
                        new Vector2(cameraCenter.x, cameraCenter.z)), Is.GreaterThan(.0001f));
                    var sparks = Get(arena, "_impactParticles");
                    var impactVfx = Get(arena, "_impactVfx");
                    if ((bool)Get(sparks, "Ready"))
                        Assert.That((int)Get(sparks, "ActiveSparkCount"), Is.GreaterThan(0));
                    else TestContext.WriteLine("Impact particle shader unavailable on this test graphics device.");
                    if ((bool)Get(impactVfx, "Ready"))
                        Assert.That((int)Get(impactVfx, "ActiveCount"), Is.GreaterThan(0));
                    else TestContext.WriteLine("Impact ring shader unavailable on this test graphics device.");
                    Assert.That((float)Get(arena, "_visualHitStopUntil") - Time.unscaledTime,
                        Is.InRange(.029f, .061f));
                    var voice = (AudioSource)Get(audio, "_contactVoice");
                    Assert.That(voice.clip, Is.EqualTo(Get(audio, capture.Impulse >= .09f ? "_heavyImpact" : "_impact")));
                    var beforeTime = (float)Get(sim, "Elapsed");
                    float timeScale = Time.timeScale;
                    for (int i = 0; i < 8; i++) Call(sim, "Step", Tick);
                    var next = Snapshot(sim);
                    Assert.That((float)Get(sim, "Elapsed"), Is.GreaterThan(beforeTime));
                    Assert.That(Time.timeScale, Is.EqualTo(timeScale));
                    yield return null;
                    Call(arena, "Render", next, eliminated);
                    Assert.That(TopRoot(7).position, Is.EqualTo(displayed),
                        "At least one displayed frame repeats the impact pose.");
                    yield return new WaitForSecondsRealtime(.08f);
                    Call(arena, "Render", next, eliminated);
                    var resumed = (Vector2)Get(next.GetValue(7), "Position") * 10f;
                    Assert.That(Vector2.Distance(new Vector2(TopRoot(7).position.x, TopRoot(7).position.z), resumed),
                        Is.LessThan(.0001f));
                    Assert.That(Vector3.Distance(TopRoot(7).position, displayed), Is.GreaterThan(.001f));
                }
                finally { evt.RemoveEventHandler(sim, handler); }
            }
            finally
            {
                Object.Destroy(root);
                foreach (var original in originalCameras) if (original) original.tag = "MainCamera";
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator HeavyContactPreemptsLightWithoutAddingAudioVoices()
        {
            var root = new GameObject("Contact audio priority test");
            if (!Object.FindAnyObjectByType<AudioListener>()) root.AddComponent<AudioListener>();
            try
            {
                var audio = root.AddComponent(GameType("BattleAudio"));
                Call(audio, "Initialize");
                int voices = root.GetComponents<AudioSource>().Length;
                var contact = (AudioSource)Get(audio, "_contactVoice");
                Call(audio, "Impact", .02f);
                Assert.That(contact.clip, Is.EqualTo(Get(audio, "_impact")));
                Call(audio, "Impact", .14f);
                Assert.That(contact.clip, Is.EqualTo(Get(audio, "_heavyImpact")));
                Call(audio, "Impact", .025f);
                Assert.That(contact.clip, Is.EqualTo(Get(audio, "_heavyImpact")));
                Assert.That(root.GetComponents<AudioSource>().Length, Is.EqualTo(voices));
            }
            finally { Object.Destroy(root); }
            yield return null;
        }
    }
}
