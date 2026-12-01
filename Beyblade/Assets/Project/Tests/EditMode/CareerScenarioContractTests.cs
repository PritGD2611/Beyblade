using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class CareerScenarioContractTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeCareer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }
        [TearDown]
        public void Cleanup()
        {
            if (rules != null) UnityEngine.Object.DestroyImmediate(rules);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        object Open() => GameApi.New("ProfileService", path, rules);
        static object Report(string reason, int winner, float duration, float scrape) => GameApi.Make("MatchReport",
            ("Reason",GameApi.Enum("FinishReason",reason)), ("Winner",winner), ("Duration",duration),
            ("A",GameApi.Make("TopMatchAnalytics",("AverageStability",.8f),("ScrapingTime",scrape))));
        static bool Record(object p, string id, object report, string stadium="attack", string mode="Career", float quality=.92f)
            => (bool)GameApi.Call(p,"RecordMatch",id,quality,GameApi.Enum("MatchMode",mode),report,stadium);
        static object Challenge(object p, string id)
        {
            foreach (var item in (Array)GameApi.Get(p,"ChallengeProgress"))
                if (GameApi.Get<string>(item,"Id")==id) return item;
            Assert.Fail("Missing challenge "+id);
            return null;
        }
        static int Progress(object p,string id) => GameApi.Get<int>(Challenge(p,id),"Progress");
        static bool Claim(object p,string id) => (bool)GameApi.Call(p,"ClaimChallenge",id);

        [Test]
        public void DefaultContent_HasUniqueCatalogValidCupsAndChallenges()
        {
            object p=Open();
            var cups=(Array)GameApi.Get(p,"TournamentDefinitions");
            Assert.That(cups.Length,Is.EqualTo(5));
            var ids=new System.Collections.Generic.HashSet<string>();
            var combos=new System.Collections.Generic.HashSet<string>();
            foreach(var cup in cups)
            {
                Assert.That(ids.Add(GameApi.Get<string>(cup,"Id")),Is.True);
                var rounds=(Array)GameApi.Get(cup,"Rounds");
                Assert.That(rounds.Length,Is.EqualTo(3));
                foreach(var round in rounds)
                {
                    string stadium=GameApi.Get<string>(round,"StadiumId"), blade=GameApi.Get<string>(round,"OpponentId");
                    Assert.That(new[]{"standard","attack","bank"},Does.Contain(stadium));
                    Assert.That(new[]{"blade_ember","blade_aegis","blade_zephyr","blade_nova"},Does.Contain(blade));
                    combos.Add(stadium+"/"+blade);
                }
            }
            Assert.That(combos.Count,Is.GreaterThanOrEqualTo(9));
            Assert.That(((Array)GameApi.Get(p,"ChallengeProgress")).Length,Is.EqualTo(32));
            Assert.That(GameApi.Call(p,"StartTournament","masters_cup"),Is.False);
            Assert.That(GameApi.Call(p,"StartTournament","rift_cup"),Is.True);
        }

        [Test]
        public void ReportObjectives_RequireRealQualifyingWinsAndCannotBeDuplicated()
        {
            object p=Open();
            var ring=Report("RingOut",0,16f,.2f);
            Assert.That(Record(p,"one",ring),Is.True);
            Assert.That(Record(p,"one",ring),Is.False);
            Assert.That(Record(p,"online",ring,mode:"Online"),Is.False);
            Assert.That(Record(p,"practice",ring,mode:"Practice"),Is.False);
            Assert.That(Record(p,"loss",Report("SpinOut",1,20f,0f)),Is.True);
            Assert.That(Record(p,"invalid",Report("None",0,20f,0f)),Is.False);
            Assert.That(Record(p,"nan",Report("SpinOut",0,float.NaN,0f)),Is.False);
            p=Open();
            Assert.That(Progress(p,"ringout_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"endurance_two"),Is.EqualTo(1));
            Assert.That(Progress(p,"clean_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"precision_wins"),Is.EqualTo(1));
            Assert.That(Progress(p,"rift_two"),Is.EqualTo(1));
            Assert.That(Progress(p,"spinout_three"),Is.Zero);
            Assert.That(Claim(p,"ringout_three"),Is.False);
            Assert.That(Record(p,"two",Report("SpinOut",0,2f,0f),"standard",quality:.8f),Is.True);
            Assert.That(Record(p,"three",Report("RingOut",0,16f,.5f)),Is.True);
            Assert.That(Progress(p,"clean_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"spinout_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"circuit_two"),Is.EqualTo(1));
            Assert.That(Progress(p,"endurance_two"),Is.EqualTo(2));
            int balance=GameApi.Get<int>(p,"Balance");
            Assert.That(Claim(p,"endurance_two"),Is.True);
            Assert.That(GameApi.Get<int>(p,"Balance"),Is.EqualTo(balance+140));
            p=Open();
            Assert.That(Claim(p,"endurance_two"),Is.False);
        }

        [Test]
        public void TournamentReport_UsesRoundStadiumAndAtomicProgression()
        {
            object p=Open();
            Assert.That(GameApi.Call(p,"StartTournament","rift_cup"),Is.True);
            string run=GameApi.Get<string>(GameApi.Get(p,"ActiveTournament"),"RunId");
            var report=Report("RingOut",0,16f,0f);
            Assert.That(GameApi.Call(p,"RecordTournamentRound",run,0,"round",.92f,report,"standard"),Is.False);
            Assert.That(GameApi.Call(p,"RecordTournamentRound",run,0,"round",.92f,report,"attack"),Is.True);
            p=Open();
            Assert.That(GameApi.Call(p,"RecordTournamentRound",run,0,"round",.92f,report,"attack"),Is.False);
            Assert.That(GameApi.Get<int>(p,"CareerWins"),Is.EqualTo(1));
            Assert.That(GameApi.Get<int>(GameApi.Get(p,"ActiveTournament"),"RoundIndex"),Is.EqualTo(1));
            Assert.That(Progress(p,"ringout_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"rift_two"),Is.EqualTo(1));
        }

        [Serializable] sealed class Envelope { public int Version = 3; public string Payload, Checksum; }
        [Test]
        public void OldVersionThreePayload_MissingScenarioCountersPreservesRunAndClaims()
        {
            object p=Open();
            Assert.That(GameApi.Call(p,"StartTournament","rookie_cup"),Is.True);
            string run=GameApi.Get<string>(GameApi.Get(p,"ActiveTournament"),"RunId");
            for(int i=0;i<3;i++)
                Assert.That(GameApi.Call(p,"RecordTournamentRound",run,i,"old"+i,true,.8f,false,.8f),Is.True);
            Assert.That(Claim(p,"cup_champion"),Is.True);
            int balance=GameApi.Get<int>(p,"Balance");
            var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            foreach(string field in new[]{"RingOutWins","SpinOutWins","EnduranceWins","CleanWins","PrecisionWins","CircuitWins","RiftWins","VortexWins"})
                envelope.Payload=Regex.Replace(envelope.Payload,"\""+field+"\":\\d+,","");
            using(var sha=SHA256.Create())
                envelope.Checksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p=Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"),Is.False);
            Assert.That(GameApi.Get<int>(p,"Balance"),Is.EqualTo(balance));
            Assert.That(GameApi.Get<int>(p,"CompletedTournaments"),Is.EqualTo(1));
            Assert.That(GameApi.Get<string>(GameApi.Get(p,"ActiveTournament"),"RunId"),Is.EqualTo(run));
            Assert.That(Claim(p,"cup_champion"),Is.False);
            Assert.That(Progress(p,"ringout_three"),Is.Zero);
            Assert.That(Record(p,"new",Report("RingOut",0,16f,.1f)),Is.True);
            Assert.That(Progress(Open(),"ringout_three"),Is.EqualTo(1));
        }
    }
}
