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
    public sealed class SixthPassCareerContractTests
    {
        static readonly string[] Cups = {"rookie_cup","rift_cup","elite_cup","endurance_cup","masters_cup"};
        static readonly string[,] FreeDirections = {
            {"Left","Left","Left"}, {"Right","Left","Left"}, {"Left","Right","Left"},
            {"Left","Right","Left"}, {"Left","Left","Left"}
        };
        string directory,path;
        ScriptableObject rules;
        object catalog;

        [SetUp]
        public void Setup()
        {
            directory=Path.Combine(Path.GetTempPath(),"BeybladeCareer6-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path=Path.Combine(directory,"profile.json");
            rules=ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
            catalog=Resources.Load("CombatCatalog",GameApi.Type("CombatCatalog"));
            Assert.That(catalog,Is.Not.Null);
        }
        [TearDown]
        public void Cleanup()
        {
            if(rules!=null) UnityEngine.Object.DestroyImmediate(rules);
            if(directory!=null && Directory.Exists(directory)) Directory.Delete(directory,true);
        }

        object Open()=>GameApi.New("ProfileService",path,rules);
        static int I(object p,string name)=>GameApi.Get<int>(p,name);
        static string S(object p,string name)=>GameApi.Get<string>(p,name);
        static object Run(object p)=>GameApi.Get(p,"ActiveTournament");
        static object Find(Array a,string id)=>a.Cast<object>().Single(x=>S(x,"Id")==id);
        static int Count(object p,string id)=>(int)GameApi.Call(p,"ChampionshipCount",id);
        static object[] History(object p)=>((Array)GameApi.Get(p,"TournamentChampionshipHistory")).Cast<object>().ToArray();
        static object[] Rewards(object p)=>((Array)GameApi.Get(p,"Transactions")).Cast<object>()
            .Where(t=>S(t,"Type")=="Tournament reward").ToArray();
        object Part(string id)=>Find((Array)GameApi.Get(catalog,"Parts"),id);
        object Assemble(string blade,string ratchet,string tip,object direction)
            =>GameApi.Call(catalog,"Assemble",Part(blade),Part(ratchet),Part(tip),direction);

        static object Direction(string name)=>GameApi.Enum("SpinDirection",name);
        static bool Equip(object p,string ratchet,object direction)=>(bool)GameApi.Call(p,"Equip",
            "blade_zephyr",ratchet,"tip_needle",direction);

        object Play(object round,string ratchet,object direction,float quality,Vector2 initialControl)
        {
            var stadium=GameApi.Get(Find((Array)GameApi.Get(catalog,"Stadiums"),S(round,"StadiumId")),"Spec");
            var a=Assemble("blade_zephyr",ratchet,"tip_needle",direction);
            var b=Assemble(S(round,"OpponentId"),S(round,"OpponentRatchetId"),S(round,"OpponentTipId"),GameApi.Get(round,"RivalDirection"));
            var difficulty=GameApi.Get(round,"Difficulty");
            var launch=GameApi.Make("LaunchSignature",("Rpm",GameApi.Call(GameApi.Type("BattleTuning"),"LaunchRpm",a,quality)),
                ("Angle",8f),("Aim",0f),("Quality",quality),("Direction",direction));
            var ai=GameApi.Type("OpponentAI");
            var match=GameApi.New("BattleMatch",a,b,stadium,launch,GameApi.Call(ai,"ChooseLaunch",b,a,stadium,difficulty));
            var policy=GameApi.Call(ai,"CreateAdaptivePolicy",b,a,stadium,difficulty);
            GameApi.Call(match,"SetOpponentPolicy",policy,(int)GameApi.Call(ai,"DecisionIntervalTicks",difficulty));
            if(initialControl!=Vector2.zero)
            {
                var sim=GameApi.Get(match,"Simulation");
                GameApi.Call(sim,"SetControl",0,initialControl);
                GameApi.Step(match,.5f);
                GameApi.Call(sim,"SetControl",0,Vector2.zero);
            }
            GameApi.Step(match,GameApi.Get<float>(match,"TimeoutSeconds"));
            Assert.That(GameApi.Get<bool>(match,"Finished"),Is.True);
            var report=GameApi.Get(match,"Report");
            Assert.That(I(report,"Winner"),Is.Zero,S(round,"Name")+" / "+ratchet+" / "+direction+" / q="+quality);
            Assert.That(GameApi.Get<float>(report,"Duration"),Is.GreaterThan(0f).And.LessThanOrEqualTo(GameApi.Get<float>(match,"TimeoutSeconds")+.001f));
            if(initialControl!=Vector2.zero)
                Assert.That(GameApi.Get<float>(GameApi.Get(report,"A"),"ControlEnergySpent"),Is.GreaterThan(0f));
            return report;
        }

        [Test]
        public void AllFiveCups_ActualOwnedBuildWinsUnlockTiersAndPersistDistinctChampionships()
        {
            object p=Open();
            Assert.That(I(p,"CareerTier"),Is.EqualTo(1));
            foreach(string locked in Cups.Skip(2))
                Assert.That(GameApi.Call(p,"StartTournament",locked),Is.False);
            Assert.That(Equip(p,"ratchet_anchor",Direction("Left")),Is.False);
            Assert.That(History(p),Is.Empty);
            var runIds=new System.Collections.Generic.List<string>();
            const float quality=.95f;
            for(int c=0;c<Cups.Length;c++)
            {
                p=Open();
                string cup=Cups[c];
                var definition=Find((Array)GameApi.Get(p,"TournamentDefinitions"),cup);
                Assert.That(I(p,"CareerTier"),Is.GreaterThanOrEqualTo(I(definition,"MinimumTier")));
                Assert.That(GameApi.Call(p,"StartTournament",cup),Is.True);
                string runId=S(Run(p),"RunId");
                runIds.Add(runId);
                Assert.That(GameApi.Call(p,"StartTournament",cup),Is.False);
                for(int r=0;r<3;r++)
                {
                    p=Open();
                    Assert.That(S(Run(p),"RunId"),Is.EqualTo(runId));
                    Assert.That(I(Run(p),"RoundIndex"),Is.EqualTo(r));
                    var dir=Direction(FreeDirections[c,r]);
                    foreach(string id in new[]{"blade_zephyr","ratchet_standard","tip_needle"})
                    {
                        Assert.That(GameApi.Call(p,"Owns",id),Is.True);
                        Assert.That(I(Part(id),"Price"),Is.Zero);
                    }
                    Assert.That(Equip(p,"ratchet_standard",dir),Is.True);
                    var round=GameApi.Get(Run(p),"CurrentRound");
                    var report=Play(round,"ratchet_standard",dir,quality,Vector2.zero);
                    string stadium=S(round,"StadiumId"), matchId=cup+"-"+r;
                    int xp=I(p,"Experience"), expectedXp=I(rules,"WinExperience")+Mathf.RoundToInt(I(rules,"QualityExperience")*quality);
                    if(GameApi.Get(report,"Reason").ToString()=="Burst")expectedXp+=I(rules,"BurstExperience");
                    if(r==2)expectedXp+=I(definition,"RewardExperience");
                    Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,r,matchId,quality,report,stadium),Is.True);
                    p=Open();
                    int balance=I(p,"Balance");
                    Assert.That(I(p,"Experience"),Is.EqualTo(xp+expectedXp));
                    Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,r,matchId,quality,report,stadium),Is.False);
                    Assert.That(GameApi.Call(p,"RecordMatch",matchId,quality,GameApi.Enum("MatchMode","Career"),report,stadium),Is.False);
                    Assert.That(I(p,"Balance"),Is.EqualTo(balance));
                    Assert.That(I(p,"Experience"),Is.EqualTo(xp+expectedXp));
                    Assert.That(I(p,"CareerWins"),Is.EqualTo(c*3+r+1));
                    Assert.That(I(p,"CareerTier"),Is.EqualTo(1+(c*3+r+1)/I(rules,"CareerWinsPerTier")));
                    Assert.That(Count(p,cup),Is.EqualTo(r==2?1:0));
                    Assert.That(Rewards(p).Length,Is.EqualTo(c+(r==2?1:0)));
                }
                Assert.That(GameApi.Get(Run(p),"Status").ToString(),Is.EqualTo("Champion"));
                Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(c+1));
                var reward=Rewards(p).Single(t=>S(t,"Reason")==runId);
                Assert.That(I(reward,"Amount"),Is.EqualTo(I(definition,"RewardCoins")));
                Assert.That(History(p).Select(h=>S(h,"RunId")).ToArray(),Is.EqualTo(runIds.ToArray()));
                Assert.That(I(p,"UnattributedChampionshipCount"),Is.Zero);
                foreach(string previous in Cups.Take(c+1)) Assert.That(Count(p,previous),Is.EqualTo(1));
            }
            p=Open();
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(5));
            Assert.That(I(p,"CareerWins"),Is.EqualTo(15));
            Assert.That(I(p,"CareerLosses"),Is.Zero);
            Assert.That(Rewards(p).Length,Is.EqualTo(5));
            Assert.That(GameApi.Call(p,"Owns","ratchet_anchor"),Is.False);
            Assert.That(GameApi.Call(p,"Owns","ratchet_feather"),Is.False);
            // Returned history must not permit callers to mutate persisted IDs.
            var snapshot=History(p);
            snapshot[0].GetType().GetField("TournamentId").SetValue(snapshot[0],"tampered");
            Assert.That(Count(p,Cups[0]),Is.EqualTo(1));
            Assert.That(Count(Open(),Cups[0]),Is.EqualTo(1));
            int before=I(p,"Balance");
            Assert.That(GameApi.Call(p,"ClaimChallenge","cup_champion"),Is.True);
            Assert.That(GameApi.Call(p,"ClaimChallenge","cup_three"),Is.True);
            p=Open();
            Assert.That(GameApi.Call(p,"ClaimChallenge","cup_champion"),Is.False);
            Assert.That(GameApi.Call(p,"ClaimChallenge","cup_three"),Is.False);
            Assert.That(I(p,"Balance"),Is.EqualTo(before+500));
        }

        [TestCase("ratchet_anchor")]
        [TestCase("ratchet_feather")]
        public void PurchasedAlternative_AllHigherRoundsWinWithLegalOpeningSteer(string ratchet)
        {
            object p=Open();
            var part=Part(ratchet);
            Assert.That(I(p,"Level"),Is.GreaterThanOrEqualTo(I(part,"RequiredLevel")));
            Assert.That(Equip(p,ratchet,Direction("Left")),Is.False);
            int before=I(p,"Balance"), price=I(part,"Price");
            Assert.That(GameApi.Call(p,"Purchase",ratchet,price),Is.True);
            Assert.That(I(p,"Balance"),Is.EqualTo(before-price));
            Assert.That(GameApi.Call(p,"Purchase",ratchet,price),Is.False);
            p=Open();
            Assert.That(GameApi.Call(p,"Owns",ratchet),Is.True);
            int rounds=0;
            foreach(string id in Cups.Skip(1))
                foreach(object round in (Array)GameApi.Get(Find((Array)GameApi.Get(p,"TournamentDefinitions"),id),"Rounds"))
                {
                    object direction=GameApi.Get(round,"RivalDirection");
                    Assert.That(Equip(p,ratchet,direction),Is.True);
                    // A single normal full-magnitude +Y control for the opening .5 s;
                    // release thereafter. Detached battle: no fake progression rewards.
                    Play(round,ratchet,direction,.95f,Vector2.up);
                    rounds++;
                }
            Assert.That(rounds,Is.EqualTo(12));
            Assert.That(I(Open(),"CompletedTournaments"),Is.Zero);
        }

        [Serializable] sealed class Envelope { public int Version=3; public string Payload,Checksum; }

        [TestCase(true)]
        [TestCase(false)]
        public void LegacyZeroRewardCup_OnlyUniqueLedgerEvidenceIsAttributed(bool keepReward)
        {
            // A zero-reward cup is legal. This exercises save migration, not gameplay.
            var definitions=(Array)GameApi.Get(rules,"Tournaments");
            var rookie=Find(definitions,"rookie_cup");
            rookie.GetType().GetField("RewardCoins").SetValue(rookie,0);
            rookie.GetType().GetField("RewardExperience").SetValue(rookie,0);
            object p=Open();
            Assert.That(GameApi.Call(p,"StartTournament","rookie_cup"),Is.True);
            string run=S(Run(p),"RunId");
            for(int r=0;r<3;r++)
                Assert.That(GameApi.Call(p,"RecordTournamentRound",run,r,"zero-reward-"+r,true,.8f,false,.8f),Is.True);
            Assert.That(Count(p,"rookie_cup"),Is.EqualTo(1));
            Assert.That(I(Rewards(p).Single(),"Amount"),Is.Zero);
            int balance=I(p,"Balance"),xp=I(p,"Experience");
            var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            object payload=JsonUtility.FromJson(envelope.Payload,GameApi.Type("ProfileData"));
            if(!keepReward)
            {
                // A prior schema accepted a champion without a matching ledger
                // entry. Remove this zero-value entry without breaking the balance chain.
                var entries=(System.Collections.IList)GameApi.Get(payload,"Transactions");
                for(int i=entries.Count-1;i>=0;i--)
                    if(S(entries[i],"Type")=="Tournament reward") entries.RemoveAt(i);
            }
            envelope.Payload=Regex.Replace(JsonUtility.ToJson(payload),"\"TournamentChampionships\":\\[[^\\]]*\\],","");
            using(var sha=SHA256.Create())
                envelope.Checksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(envelope.Payload))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p=Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"),Is.False);
            Assert.That(GameApi.Get<bool>(p,"RecoveredFromBackup"),Is.False);
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(1));
            Assert.That(Count(p,"rookie_cup"),Is.EqualTo(keepReward?1:0));
            Assert.That(I(p,"UnattributedChampionshipCount"),Is.EqualTo(keepReward?0:1));
            Assert.That(I(p,"Balance"),Is.EqualTo(balance));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
            Assert.That(GameApi.Call(p,"TrySave"),Is.True);
            Assert.That(Rewards(Open()).Length,Is.EqualTo(keepReward?1:0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LegacyHistory_OnlyLatestKnownChampionIsAttributedAndRewardsAreUnchanged(bool latestChampion)
        {
            // Legacy fixture deliberately uses the old bool result API, not a gameplay test.
            object p=Open();
            for(int c=0;c<2;c++)
            {
                Assert.That(GameApi.Call(p,"StartTournament",Cups[c]),Is.True);
                string runId=S(Run(p),"RunId");
                for(int r=0;r<3;r++)
                    Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,r,"legacy-"+c+"-"+r,true,.8f,false,.8f),Is.True);
            }
            string lastChampion=S(Run(p),"RunId");
            if(!latestChampion)
                Assert.That(GameApi.Call(p,"StartTournament","elite_cup"),Is.True);
            int balance=I(p,"Balance"), xp=I(p,"Experience"), ledger=((Array)GameApi.Get(p,"Transactions")).Length;
            string latest=S(Run(p),"RunId");
            var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            // Remove just the additive history field; no other state is changed.
            var stripped=Regex.Replace(envelope.Payload,"\"TournamentChampionships\":\\[[^\\]]*\\],","");
            Assert.That(stripped,Is.Not.EqualTo(envelope.Payload));
            envelope.Payload=stripped;
            using(var sha=SHA256.Create())
                envelope.Checksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(stripped))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p=Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"),Is.False);
            Assert.That(GameApi.Get<bool>(p,"RecoveredFromBackup"),Is.False);
            Assert.That(I(p,"Balance"),Is.EqualTo(balance));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
            Assert.That(((Array)GameApi.Get(p,"Transactions")).Length,Is.EqualTo(ledger));
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(2));
            Assert.That(S(Run(p),"RunId"),Is.EqualTo(latest));
            Assert.That(Count(p,"rookie_cup"),Is.Zero);
            Assert.That(Count(p,"rift_cup"),Is.EqualTo(latestChampion?1:0));
            Assert.That(I(p,"UnattributedChampionshipCount"),Is.EqualTo(latestChampion?1:2));
            if(latestChampion)Assert.That(S(History(p).Single(),"RunId"),Is.EqualTo(lastChampion));
            Assert.That(GameApi.Call(p,"TrySave"),Is.True);
            p=Open();
            Assert.That(I(p,"UnattributedChampionshipCount"),Is.EqualTo(latestChampion?1:2));
            Assert.That(Rewards(p).Length,Is.EqualTo(2));
        }
    }
}
