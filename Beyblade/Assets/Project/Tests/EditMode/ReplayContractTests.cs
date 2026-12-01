using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class ReplayContractTests
    {
        string directory;
        ScriptableObject catalog;
        object library;
        object topA, topB;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeReplay-" + Guid.NewGuid().ToString("N"));
            catalog = (ScriptableObject)GameApi.Call(GameApi.Type("CombatCatalog"), "CreateStarter");
            library = Open();
            topA = Configuration("blade_ember", "Right");
            topB = Configuration("blade_aegis", "Left");
        }

        [TearDown]
        public void Cleanup()
        {
            if (catalog != null)
            {
                foreach (string name in new[] { "Parts", "Stadiums", "Cosmetics" })
                    foreach (UnityEngine.Object item in (Array)GameApi.Get(catalog, name))
                        if (item != null) UnityEngine.Object.DestroyImmediate(item);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ReplayLibrary", directory, catalog);
        object Configuration(string blade, string direction) => GameApi.Make("ReplayTopConfiguration",
            ("BladeId", blade), ("RatchetId","ratchet_standard"), ("TipId","tip_ball"),
            ("Direction",GameApi.Enum("SpinDirection", direction)));
        bool Save(string id, object replay, string mode = "Career", string stadium = "standard") =>
            (bool)GameApi.Call(library,"Save",id,GameApi.Enum("MatchMode",mode),stadium,topA,topB,replay);
        Array List() => (Array)GameApi.Call(library,"List");
        bool Load(string id, out object saved)
        {
            var args = new object[] { id, null };
            bool result = (bool)library.GetType().GetMethod("TryLoad").Invoke(library,args);
            saved = args[1];
            return result;
        }

        static object FinishedReplay()
        {
            var battle = GameApi.Battle("BattleMatch", 0f, 1200f);
            Assert.That(GameApi.Get<bool>(battle,"Finished"), Is.True);
            return GameApi.Get(battle,"Replay");
        }

        [Test]
        public void SaveReloadDelete_PreservesCatalogMetadataAndFrames()
        {
            object match = GameApi.New("BattleMatch", GameApi.Top(), GameApi.Top("Left"), GameApi.Stadium(),
                GameApi.Launch(1250f,90f), GameApi.Launch(1000f,90f,"Left"), .3f);
            GameApi.Step(match, .4f);
            Assert.That(GameApi.Get<bool>(match,"Finished"), Is.True);
            object replay = GameApi.Get(match,"Replay");
            Assert.That(Save("battle-1", replay), Is.True);
            Assert.That(Save("battle-1", replay), Is.False);
            library = Open();
            Assert.That(List().Length, Is.EqualTo(1));
            Assert.That(Load("battle-1", out var saved), Is.True);
            var metadata = GameApi.Get(saved,"Metadata");
            Assert.That(GameApi.Get<string>(metadata,"StadiumId"), Is.EqualTo("standard"));
            Assert.That(GameApi.Get<string>(GameApi.Get(metadata,"A"),"BladeId"), Is.EqualTo("blade_ember"));
            Assert.That(GameApi.Get(GameApi.Get(metadata,"B"),"Direction").ToString(), Is.EqualTo("Left"));
            var restored = GameApi.Get(saved,"Replay");
            var originalFrames = (Array)GameApi.Call(replay,"ToArray");
            var restoredFrames = (Array)GameApi.Call(restored,"ToArray");
            Assert.That(restoredFrames.Length, Is.EqualTo(originalFrames.Length));
            for (int i=0;i<restoredFrames.Length;i++)
            {
                var a=originalFrames.GetValue(i); var b=restoredFrames.GetValue(i);
                foreach (var field in new[]{"Time","Reason","Winner"})
                    Assert.That(GameApi.Get(b,field), Is.EqualTo(GameApi.Get(a,field)));
                foreach (var side in new[]{"A","B"})
                    foreach (var field in new[]{"Position","Velocity","Rpm","AngularMomentum","Energy","Stability",
                        "Wobble","BurstStress","Rotation","ScrapingTime","Burst","Out"})
                    {
                        var x=GameApi.Get(GameApi.Get(a,side),field);
                        var y=GameApi.Get(GameApi.Get(b,side),field);
                        if (x is float f) Assert.That((float)y, Is.EqualTo(f).Within(Math.Max(.00001f,Math.Abs(f)*.00001f)));
                        else if (x is Vector2 v) Assert.That(Vector2.Distance(v,(Vector2)y), Is.LessThan(.00001f));
                        else Assert.That(y, Is.EqualTo(x));
                    }
            }
            Assert.That(GameApi.Call(library,"Delete","battle-1"), Is.True);
            Assert.That(Load("battle-1",out _), Is.False);
            Assert.That(List().Length, Is.Zero);
        }

        [Test]
        public void OptionalLocalLaunchContext_RoundTripsAndLegacyRemainsUnspecified()
        {
            var replay=FinishedReplay();
            var a=GameApi.Make("LaunchSignature",("Rpm",1200f),("Angle",8f),("Aim",5f),("Quality",.9f),("Direction",GameApi.Enum("SpinDirection","Right")));
            var b=GameApi.Make("LaunchSignature",("Rpm",1000f),("Angle",12f),("Aim",-5f),("Quality",.8f),("Direction",GameApi.Enum("SpinDirection","Left")));
            bool SaveContext(string id,string mode,object launchA,string encounter)=>(bool)GameApi.Call(library,"SaveLocalWithLaunchInputs",id,GameApi.Enum("MatchMode",mode),"standard",topA,topB,replay,launchA,b,encounter);
            Assert.That(SaveContext("context","Career",a,"circuit_guard"),Is.True);
            Assert.That(SaveContext("online-context","Online",a,"circuit_guard"),Is.False);
            Assert.That(SaveContext("practice-context","Practice",a,"circuit_guard"),Is.False);
            Assert.That(SaveContext("wrong-direction","Career",b,"circuit_guard"),Is.False);
            Assert.That(Save("legacy-context",replay),Is.True);
            library=Open();
            Assert.That(Load("context",out var saved),Is.True);
            var m=GameApi.Get(saved,"Metadata");
            Assert.That(GameApi.Get<bool>(m,"HasLaunchInputs"),Is.True);
            Assert.That(GameApi.Get<string>(m,"EncounterId"),Is.EqualTo("circuit_guard"));
            Assert.That(GameApi.Get<float>(GameApi.Get(m,"LaunchA"),"Aim"),Is.EqualTo(5f));
            Assert.That(GameApi.Get<float>(GameApi.Get(m,"LaunchB"),"Angle"),Is.EqualTo(12f));
            Assert.That(Load("legacy-context",out saved),Is.True);
            Assert.That(GameApi.Get<bool>(GameApi.Get(saved,"Metadata"),"HasLaunchInputs"),Is.False);
        }

        [Test]
        public void InvalidIdsOnlineIncompleteAndUnknownCatalogItems_AreRejected()
        {
            object replay = FinishedReplay();
            Assert.That(Save("../escape",replay), Is.False);
            Assert.That(Save("online",replay,"Online"), Is.False);
            Assert.That(Save("unknown",replay,"Career","missing"), Is.False);
            topA = Configuration("tip_ball","Right");
            Assert.That(Save("wrong-kind",replay), Is.False);
            topA = Configuration("blade_ember","Right");
            Assert.That(Save("incomplete",GameApi.Get(GameApi.Battle("BattleMatch"),"Replay")), Is.False);
            Assert.That(List().Length, Is.Zero);
            Assert.That(GameApi.Call(library,"Delete","../escape"), Is.False);
        }

        [Test]
        public void CorruptAndUnsupportedFiles_AreSkippedWithoutBreakingValidEntries()
        {
            object replay=FinishedReplay();
            Assert.That(Save("valid",replay), Is.True);
            Assert.That(Save("corrupt",replay), Is.True);
            string corrupt=Path.Combine(directory,"replay-corrupt.json");
            File.WriteAllText(corrupt,"{\"Version\":1,\"Payload\":\"changed\",\"Checksum\":\"bad\"}");
            File.WriteAllText(Path.Combine(directory,"replay-future.json"),"{\"Version\":999}");
            File.WriteAllText(Path.Combine(directory,"unrelated.json"),"ignore me");
            Assert.That(List().Length, Is.EqualTo(1));
            Assert.That(Load("corrupt",out _), Is.False);
            Assert.That(Load("future",out _), Is.False);
            Assert.That(Load("valid",out _), Is.True);
            Assert.That(File.Exists(corrupt), Is.True);
            Assert.That(File.Exists(Path.Combine(directory,"unrelated.json")), Is.True);
        }

        [Test]
        public void OldestReplayEvicted_WhenFileLimitReached()
        {
            object replay=FinishedReplay();
            int count=(int)library.GetType().GetField("MaxFiles").GetRawConstantValue();
            for (int i=0;i<count+1;i++)
            {
                string id="r"+i;
                Assert.That(Save(id,replay), Is.True, id);
                File.SetLastWriteTimeUtc(Path.Combine(directory,"replay-"+id+".json"),DateTime.UtcNow.AddMinutes(i-count-2));
            }
            Assert.That(List().Length, Is.EqualTo(count));
            Assert.That(Load("r0",out _), Is.False);
            Assert.That(Load("r"+count,out _), Is.True);
        }

        [Test]
        public void ByteLimitAndOversizedFiles_AreHandledWithoutReadingLargePayloads()
        {
            Directory.CreateDirectory(directory);
            long maxFile = (long)library.GetType().GetField("MaxFileBytes").GetRawConstantValue();
            long maxTotal = (long)library.GetType().GetField("MaxTotalBytes").GetRawConstantValue();
            for (int i = 0; i <= maxTotal / maxFile; i++)
            {
                string file = Path.Combine(directory, "replay-large" + i + ".json");
                using (var stream = File.Create(file)) stream.SetLength(maxFile + 1);
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(-100+i));
            }
            Assert.That(Load("large0",out _), Is.False);
            Assert.That(Save("small",FinishedReplay()), Is.True);
            long total = 0;
            foreach (var file in new DirectoryInfo(directory).GetFiles("replay-*.json"))
                total += file.Length;
            Assert.That(total, Is.LessThanOrEqualTo(maxTotal));
            Assert.That(Load("small",out _), Is.True);
        }

        [Test]
        public void SampleAt_InterpolatesContinuousStateAndHoldsDiscreteResultUntilBoundary()
        {
            var a=GameApi.Make("TopState",("Position",Vector2.zero),("Velocity",Vector2.zero),
                ("Rpm",1000f),("AngularMomentum",2f),("Energy",4f),("Stability",1f),
                ("Wobble",2f),("BurstStress",.2f),("Rotation",350f),("ScrapingTime",0f));
            var b=GameApi.Make("TopState",("Position",new Vector2(2,4)),("Velocity",new Vector2(4,2)),
                ("Rpm",0f),("AngularMomentum",0f),("Energy",0f),("Stability",0f),
                ("Wobble",6f),("BurstStress",1f),("Rotation",10f),("ScrapingTime",1f),("Burst",true));
            var first=GameApi.Make("MatchSnapshot",("Time",0f),("A",a),("B",a),
                ("Reason",GameApi.Enum("FinishReason","None")),("Winner",-1));
            var last=GameApi.Make("MatchSnapshot",("Time",1f),("A",b),("B",a),
                ("Reason",GameApi.Enum("FinishReason","Burst")),("Winner",1));
            var frames=Array.CreateInstance(GameApi.Type("MatchSnapshot"),2);
            frames.SetValue(first,0); frames.SetValue(last,1);
            object replay=Activator.CreateInstance(GameApi.Type("MatchReplay"),
                BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{frames},null);
            object mid=GameApi.Call(replay,"SampleAt",.5f);
            object state=GameApi.Get(mid,"A");
            Assert.That(GameApi.Get<float>(mid,"Time"),Is.EqualTo(.5f));
            Assert.That(GameApi.Get<Vector2>(state,"Position"),Is.EqualTo(new Vector2(1,2)));
            Assert.That(GameApi.Get<Vector2>(state,"Velocity"),Is.EqualTo(new Vector2(2,1)));
            Assert.That(GameApi.Get<float>(state,"Rpm"),Is.EqualTo(500f));
            Assert.That(GameApi.Get<float>(state,"AngularMomentum"),Is.EqualTo(1f));
            Assert.That(GameApi.Get<float>(state,"Energy"),Is.EqualTo(2f));
            Assert.That(GameApi.Get<float>(state,"Stability"),Is.EqualTo(.5f));
            Assert.That(GameApi.Get<float>(state,"Wobble"),Is.EqualTo(4f));
            Assert.That(GameApi.Get<float>(state,"BurstStress"),Is.EqualTo(.6f).Within(.00001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(GameApi.Get<float>(state,"Rotation"),0f)),Is.LessThan(.001f));
            Assert.That(GameApi.Get<float>(state,"ScrapingTime"),Is.EqualTo(.5f));
            Assert.That(GameApi.Get<bool>(state,"Burst"),Is.False);
            Assert.That(GameApi.Get(mid,"Reason").ToString(),Is.EqualTo("None"));
            Assert.That(GameApi.Get<int>(mid,"Winner"),Is.EqualTo(-1));
            Assert.That(GameApi.Get<bool>(GameApi.Get(GameApi.Call(replay,"SampleAt",1f),"A"),"Burst"),Is.True);
            Assert.That(GameApi.Get<int>(GameApi.Call(replay,"SampleAt",1f),"Winner"),Is.EqualTo(1));
            Assert.That(GameApi.Get<float>(GameApi.Call(replay,"SampleRecordedAt",.5f),"Time"),Is.Zero);
            Assert.That(GameApi.Get<float>(GameApi.Call(replay,"SampleAt",-1f),"Time"),Is.Zero);
            Assert.That(GameApi.Get<float>(GameApi.Call(replay,"SampleAt",2f),"Time"),Is.EqualTo(1f));
        }
    }
}
