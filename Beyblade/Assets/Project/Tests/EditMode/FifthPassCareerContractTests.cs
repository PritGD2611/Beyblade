using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class FifthPassCareerContractTests
    {
        string directory, path;
        ScriptableObject rules;
        object catalog;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeCareer5-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            // The shipped Resources asset (not an invented or weakened test-only opponent).
            catalog = Resources.Load("CombatCatalog", GameApi.Type("CombatCatalog"));
            Assert.That(catalog, Is.Not.Null);
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules != null) UnityEngine.Object.DestroyImmediate(rules);
            if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static object GetRun(object p) => GameApi.Get(p, "ActiveTournament");
        static int Balance(object p) => GameApi.Get<int>(p, "Balance");
        static object FindId(Array values, string id) =>
            values.Cast<object>().Single(v => GameApi.Get<string>(v, "Id") == id);
        object Part(string id, string kind)
        {
            object part = FindId((Array)GameApi.Get(catalog, "Parts"), id);
            Assert.That(GameApi.Get(part, "Kind").ToString(), Is.EqualTo(kind));
            return part;
        }

        object Assemble(string blade, string ratchet, string tip, object direction)
            => GameApi.Call(catalog, "Assemble", Part(blade,"Blade"), Part(ratchet,"Ratchet"), Part(tip,"Tip"), direction);

        object StarterPlayer() => Assemble("blade_zephyr","ratchet_standard","tip_needle",GameApi.Enum("SpinDirection","Left"));

        object PlayRound(object round)
        {
            string stadiumId=GameApi.Get<string>(round,"StadiumId");
            object stadium=GameApi.Get(FindId((Array)GameApi.Get(catalog,"Stadiums"),stadiumId),"Spec");
            object a=StarterPlayer();
            object b=Assemble(GameApi.Get<string>(round,"OpponentId"),
                GameApi.Get<string>(round,"OpponentRatchetId"), GameApi.Get<string>(round,"OpponentTipId"),
                GameApi.Get(round,"RivalDirection"));
            object difficulty=GameApi.Get(round,"Difficulty");
            // Exactly attainable via the normal launch charge, default tilt, zero aim,
            // owned starter parts, left spin and neutral (no-key) battle steering.
            const float quality=.95f;
            object launch=GameApi.Make("LaunchSignature",("Rpm",GameApi.Call(GameApi.Type("BattleTuning"),"LaunchRpm",a,quality)),
                ("Angle",8f),("Aim",0f),("Quality",quality),("Direction",GameApi.Enum("SpinDirection","Left")));
            Type ai=GameApi.Type("OpponentAI");
            object enemyLaunch=GameApi.Call(ai,"ChooseLaunch",b,a,stadium,difficulty);
            object match=GameApi.New("BattleMatch",a,b,stadium,launch,enemyLaunch);
            object policy=GameApi.Call(ai,"CreateAdaptivePolicy",b,a,stadium,difficulty);
            int cadence=(int)GameApi.Call(ai,"DecisionIntervalTicks",difficulty);
            GameApi.Call(match,"SetOpponentPolicy",policy,cadence);
            GameApi.Step(match,GameApi.Get<float>(match,"TimeoutSeconds"));
            Assert.That(GameApi.Get<bool>(match,"Finished"),Is.True);
            object report=GameApi.Get(match,"Report");
            Assert.That(GameApi.Get<float>(report,"Duration"),Is.GreaterThan(0f).And.LessThanOrEqualTo(GameApi.Get<float>(match,"TimeoutSeconds")+.001f));
            Assert.That(GameApi.Get(report,"Reason").ToString(),Is.Not.EqualTo("None"));
            Assert.That(GameApi.Get<int>(report,"Winner"),Is.InRange(-1,1));
            return report;
        }

        static object Challenge(object p,string id) => FindId((Array)GameApi.Get(p,"ChallengeProgress"),id);
        static int Progress(object p,string id) => GameApi.Get<int>(Challenge(p,id),"Progress");
        static bool Claim(object p,string id) => (bool)GameApi.Call(p,"ClaimChallenge",id);

        [Test]
        public void AllFifteenRounds_ResolveWithRealCatalogAndAdaptiveOpponent()
        {
            var p=Open();
            int total=0;
            var builds=new System.Collections.Generic.HashSet<string>();
            foreach(var cup in (Array)GameApi.Get(p,"TournamentDefinitions"))
                foreach(var round in (Array)GameApi.Get(cup,"Rounds"))
                {
                    Assert.That(GameApi.Get<string>(round,"Brief"),Is.Not.Empty);
                    builds.Add(GameApi.Get<string>(round,"OpponentId") + "/" +
                        GameApi.Get<string>(round,"OpponentRatchetId") + "/" +
                        GameApi.Get<string>(round,"OpponentTipId") + "/" + GameApi.Get(round,"RivalDirection"));
                    PlayRound(round);
                    total++;
                }
            Assert.That(total,Is.EqualTo(15));
            Assert.That(builds.Count,Is.GreaterThanOrEqualTo(10));
        }

        [Test]
        public void RookieCup_ThreeActualWinsPersistAndGrantOneChampionship()
        {
            object p=Open();
            foreach(var id in new[]{"blade_zephyr","ratchet_standard","tip_needle"})
                Assert.That(GameApi.Call(p,"Owns",id),Is.True);
            Assert.That(GameApi.Call(p,"Equip","blade_zephyr","ratchet_standard","tip_needle",
                GameApi.Enum("SpinDirection","Left")),Is.True);
            Assert.That(GameApi.Call(p,"StartTournament","rookie_cup"),Is.True);
            string runId=GameApi.Get<string>(GetRun(p),"RunId");
            for(int i=0;i<3;i++)
            {
                p=Open();
                object run=GetRun(p);
                Assert.That(GameApi.Get<string>(run,"RunId"),Is.EqualTo(runId));
                Assert.That(GameApi.Get<int>(run,"RoundIndex"),Is.EqualTo(i));
                Assert.That(GameApi.Get(run,"Status").ToString(),Is.EqualTo("Active"));
                object round=GameApi.Get(run,"CurrentRound");
                object report=PlayRound(round);
                Assert.That(GameApi.Get<int>(report,"Winner"),Is.Zero,
                    "Legitimate starter loadout must be able to win " + GameApi.Get<string>(round,"Name"));
                string stadium=GameApi.Get<string>(round,"StadiumId"), id="actual-round-"+i;
                Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,i,id,.95f,report,stadium),Is.True);
                int coins=Balance(p), xp=GameApi.Get<int>(p,"Experience");
                p=Open();
                Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,i,id,.95f,report,stadium),Is.False);
                Assert.That(GameApi.Call(p,"RecordMatch",id,.95f,GameApi.Enum("MatchMode","Career"),report,stadium),Is.False);
                Assert.That(Balance(p),Is.EqualTo(coins));
                Assert.That(GameApi.Get<int>(p,"Experience"),Is.EqualTo(xp));
                Assert.That(GameApi.Get<int>(p,"CareerWins"),Is.EqualTo(i+1));
            }
            p=Open();
            Assert.That(GameApi.Get(GetRun(p),"Status").ToString(),Is.EqualTo("Champion"));
            Assert.That(GameApi.Get<int>(GetRun(p),"RoundIndex"),Is.EqualTo(3));
            Assert.That(GameApi.Get<int>(p,"CompletedTournaments"),Is.EqualTo(1));
            Assert.That(GameApi.Get<string[]>(GetRun(p),"MatchIds"),Is.EqualTo(new[]{"actual-round-0","actual-round-1","actual-round-2"}));
            var rewards=((Array)GameApi.Get(p,"Transactions")).Cast<object>()
                .Where(x=>GameApi.Get<string>(x,"Type")=="Tournament reward").ToArray();
            Assert.That(rewards.Length,Is.EqualTo(1));
            Assert.That(GameApi.Get<string>(rewards[0],"Reason"),Is.EqualTo(runId));
            Assert.That(GameApi.Get<int>(rewards[0],"Amount"),Is.EqualTo(200));
            int before=Balance(p);
            Assert.That(Claim(p,"cup_champion"),Is.True);
            Assert.That(Balance(p),Is.EqualTo(before+200));
            Assert.That(Claim(Open(),"cup_champion"),Is.False);
            Assert.That(Progress(Open(),"precision_wins"),Is.EqualTo(3));
        }

        static object Report(float stability=.85f,int topContacts=3,int wallContacts=0,float efficiency=.5f,float energy=.02f)
            => GameApi.Make("MatchReport",("Reason",GameApi.Enum("FinishReason","SpinOut")),("Winner",0),
                ("Duration",20f),("CollisionCount",topContacts+wallContacts),
                ("A",GameApi.Make("TopMatchAnalytics",("AverageStability",stability),("ScrapingTime",.1f),
                    ("CollisionCount",topContacts+wallContacts),("TopContacts",topContacts),("WallContacts",wallContacts),
                    ("Efficiency",efficiency),("ControlEnergySpent",energy),("PeakImpulse",.07f),
                    ("DistanceTravelled",3f),("PeakRpm",1200f),("FinalRpm",600f))));

        static bool Record(object p,string id,object report,string stadium="attack",string mode="Career",float quality=.95f)
            => (bool)GameApi.Call(p,"RecordMatch",id,quality,GameApi.Enum("MatchMode",mode),report,stadium);

        [Test]
        public void CompoundObjectives_OnlyQualifyingOfflineReportsProgressAndClaimOnce()
        {
            object p=Open();
            var report=Report();
            Assert.That(Record(p,"qualifying",report),Is.True);
            Assert.That(Record(p,"qualifying",report),Is.False);
            Assert.That(Record(p,"online",report,mode:"Online"),Is.False);
            Assert.That(Record(p,"practice",report,mode:"Practice"),Is.False);
            p=Open();
            Assert.That(Progress(p,"contact_control"),Is.EqualTo(1));
            Assert.That(Progress(p,"rim_precision"),Is.EqualTo(1));
            Assert.That(Progress(p,"energy_conserver"),Is.EqualTo(1));
            Assert.That(Progress(p,"clean_duelist"),Is.EqualTo(1));
            Assert.That(Progress(p,"career_pressure"),Is.EqualTo(1));
            Assert.That(Progress(p,"timeout_master"),Is.Zero);
            Assert.That(Record(p,"notqualifying",Report(stability:.6f,topContacts:1,wallContacts:2,efficiency:.1f),
                "standard", "SinglePlayer", .7f),Is.True);
            Assert.That(Progress(p,"contact_control"),Is.EqualTo(1));
            Assert.That(Progress(p,"energy_conserver"),Is.EqualTo(1));
            Assert.That(Progress(p,"career_pressure"),Is.EqualTo(1));
            Assert.That(Record(p,"second",report),Is.True);
            Assert.That(Progress(p,"energy_conserver"),Is.EqualTo(2));
            int before=Balance(p);
            Assert.That(Claim(p,"energy_conserver"),Is.True);
            Assert.That(Balance(p),Is.EqualTo(before+180));
            Assert.That(Claim(Open(),"energy_conserver"),Is.False);
        }

        [Test]
        public void ConfiguredCompoundObjective_ChangedPredicateCannotInheritProgressOrRepeatClaim()
        {
            var predicate=GameApi.Make("MatchObjective",("MinimumQuality",.9f),("MinimumTopContacts",2),
                ("LimitControlEnergy",true),("MaximumControlEnergy",.03f),("CareerOnly",true));
            var definition=GameApi.Make("ChallengeDefinition",("Id","custom5"),("Name","Custom"),
                ("Description","Qualifying match"),("Metric",GameApi.Enum("ChallengeMetric","ReportObjective")),
                ("Target",1),("RewardCoins",11),("RewardExperience",13),("Objective",predicate));
            var array=Array.CreateInstance(GameApi.Type("ChallengeDefinition"),1);
            array.SetValue(definition,0);
            rules.GetType().GetField("Challenges").SetValue(rules,array);
            object p=Open();
            Assert.That(Record(p,"old",Report()),Is.True);
            Assert.That(Progress(p,"custom5"),Is.EqualTo(1));
            predicate.GetType().GetField("MinimumTopContacts").SetValue(predicate,4);
            p=Open();
            Assert.That(Progress(p,"custom5"),Is.Zero);
            Assert.That(Claim(p,"custom5"),Is.False);
            Assert.That(Record(p,"excess-energy",Report(topContacts:4,energy:.04f)),Is.True);
            Assert.That(Progress(p,"custom5"),Is.Zero);
            Assert.That(Record(p,"new",Report(topContacts:4)),Is.True);
            Assert.That(Progress(p,"custom5"),Is.EqualTo(1));
            Assert.That(Claim(p,"custom5"),Is.True);
            predicate.GetType().GetField("MinimumTopContacts").SetValue(predicate,2);
            p=Open();
            Assert.That(Claim(p,"custom5"),Is.False);
        }

        [Serializable] sealed class Envelope { public int Version=3; public string Payload,Checksum; }

        [Test]
        public void LegacyRun_MissingNewFieldsKeepsSnapshotAndRewards()
        {
            object p=Open();
            Assert.That(GameApi.Call(p,"StartTournament","rookie_cup"),Is.True);
            string runId=GameApi.Get<string>(GetRun(p),"RunId");
            // Legacy API intentionally simulates only persistence history, not a gameplay win test.
            Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,0,"legacy",true,.8f,false,.8f),Is.True);
            int coins=Balance(p);
            var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            envelope.Payload=Regex.Replace(envelope.Payload,"\"ObjectiveCounters\":\\[\\],","");
            envelope.Payload=Regex.Replace(envelope.Payload,",\"(?:OpponentRatchetId|OpponentTipId|Brief)\":\"[^\"]*\"","");
            envelope.Payload=Regex.Replace(envelope.Payload,",\"OpponentDirection\":-?\\d+","");
            using(var sha=SHA256.Create())
                envelope.Checksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p=Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"),Is.False);
            Assert.That(Balance(p),Is.EqualTo(coins));
            object run=GetRun(p);
            Assert.That(GameApi.Get<string>(run,"RunId"),Is.EqualTo(runId));
            Assert.That(GameApi.Get<int>(run,"RoundIndex"),Is.EqualTo(1));
            var round=GameApi.Get(run,"CurrentRound");
            Assert.That(GameApi.Get<string>(round,"OpponentRatchetId"),Is.Null.Or.Empty);
            Assert.That(GameApi.Get(round,"RivalDirection").ToString(),Is.EqualTo("Right"));
            Assert.That(Progress(p,"contact_control"),Is.Zero);
            Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,1,"new-report",.95f,Report(),"attack"),Is.True);
            Assert.That(Progress(Open(),"contact_control"),Is.EqualTo(1));
        }
    }
}
