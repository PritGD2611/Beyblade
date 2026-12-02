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
    public sealed class SeventhPassCareerContractTests
    {
        static readonly string[] Cups = {"rookie_cup","rift_cup","elite_cup","endurance_cup","masters_cup"};
        static readonly string[] DefenceIds = {"rookie_defence","rift_defence","elite_defence","endurance_defence","masters_defence"};
        static readonly string[,] Directions = {
            {"Left","Left","Left"}, {"Right","Left","Left"}, {"Left","Right","Left"},
            {"Left","Right","Left"}, {"Left","Left","Left"}
        };
        string directory, path;
        ScriptableObject rules;
        object catalog;

        [SetUp]
        public void Setup()
        {
            directory=Path.Combine(Path.GetTempPath(),"BeybladeCareer7-"+Guid.NewGuid().ToString("N"));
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
        static int I(object x,string field)=>GameApi.Get<int>(x,field);
        static string S(object x,string field)=>GameApi.Get<string>(x,field);
        static object Find(Array entries,string id)=>entries.Cast<object>().Single(x=>S(x,"Id")==id);
        static object Run(object p)=>GameApi.Get(p,"ActiveTournament");
        static object Challenge(object p,string id)=>Find((Array)GameApi.Get(p,"ChallengeProgress"),id);
        static int Progress(object p,string id)=>I(Challenge(p,id),"Progress");
        static bool Claim(object p,string id)=>(bool)GameApi.Call(p,"ClaimChallenge",id);
        static int TitleCount(object p,string id)=>(int)GameApi.Call(p,"ChampionshipCount",id);
        static object[] Rewards(object p,string type)=>((Array)GameApi.Get(p,"Transactions")).Cast<object>().Where(x=>S(x,"Type")==type).ToArray();
        object Part(string id)=>Find((Array)GameApi.Get(catalog,"Parts"),id);
        object Assemble(string blade,string ratchet,string tip,object direction)
            =>GameApi.Call(catalog,"Assemble",Part(blade),Part(ratchet),Part(tip),direction);

        object Play(object round,string ratchet,object direction,Vector2 steer)
        {
            var stadium=GameApi.Get(Find((Array)GameApi.Get(catalog,"Stadiums"),S(round,"StadiumId")),"Spec");
            var a=Assemble("blade_zephyr",ratchet,"tip_needle",direction);
            var b=Assemble(S(round,"OpponentId"),S(round,"OpponentRatchetId"),S(round,"OpponentTipId"),GameApi.Get(round,"RivalDirection"));
            var difficulty=GameApi.Get(round,"Difficulty");
            const float quality=.95f;
            var launch=GameApi.Make("LaunchSignature",("Rpm",GameApi.Call(GameApi.Type("BattleTuning"),"LaunchRpm",a,quality)),("Angle",8f),
                ("Aim",0f),("Quality",quality),("Direction",direction));
            var ai=GameApi.Type("OpponentAI");
            var match=GameApi.New("BattleMatch",a,b,stadium,launch,GameApi.Call(ai,"ChooseLaunch",b,a,stadium,difficulty));
            GameApi.Call(match,"SetOpponentPolicy",GameApi.Call(ai,"CreateAdaptivePolicy",b,a,stadium,difficulty),
                (int)GameApi.Call(ai,"DecisionIntervalTicks",difficulty));
            if(steer!=Vector2.zero)
            {
                var sim=GameApi.Get(match,"Simulation");
                GameApi.Call(sim,"SetControl",0,steer);
                GameApi.Step(match,.5f);
                GameApi.Call(sim,"SetControl",0,Vector2.zero);
            }
            GameApi.Step(match,GameApi.Get<float>(match,"TimeoutSeconds"));
            Assert.That(GameApi.Get<bool>(match,"Finished"),Is.True);
            var report=GameApi.Get(match,"Report");
            Assert.That(I(report,"Winner"),Is.Zero,S(round,"Name")+"/"+ratchet+"/"+direction);
            float spent=GameApi.Get<float>(GameApi.Get(report,"A"),"ControlEnergySpent");
            if(steer==Vector2.zero) Assert.That(spent,Is.Zero);
            else Assert.That(spent,Is.GreaterThan(0f));
            return report;
        }

        // Real catalog, ordinary launch and steering, normal record transaction.
        // Returns the reloaded committed profile, never injects a result or currency.
        object CompleteCup(object p,int cupIndex,bool alternate=false)
        {
            string cup=Cups[cupIndex], defence=DefenceIds[cupIndex];
            var definition=Find((Array)GameApi.Get(p,"TournamentDefinitions"),cup);
            int previous=TitleCount(p,cup), total=I(p,"CompletedTournaments");
            int breadth=Progress(p,"titles_all_five");
            Assert.That(GameApi.Call(p,"StartTournament",cup),Is.True);
            string runId=S(Run(p),"RunId");
            for(int r=0;r<3;r++)
            {
                p=Open();
                Assert.That(S(Run(p),"RunId"),Is.EqualTo(runId));
                Assert.That(I(Run(p),"RoundIndex"),Is.EqualTo(r));
                Assert.That(TitleCount(p,cup),Is.EqualTo(previous));
                Assert.That(Progress(p,defence),Is.EqualTo(Math.Min(previous,2)));
                var round=GameApi.Get(Run(p),"CurrentRound");
                string ratchet=alternate?"ratchet_anchor":"ratchet_standard";
                object dir=alternate?GameApi.Get(round,"RivalDirection"):GameApi.Enum("SpinDirection",Directions[cupIndex,r]);
                foreach(string id in new[]{"blade_zephyr",ratchet,"tip_needle"})
                    Assert.That(GameApi.Call(p,"Owns",id),Is.True);
                Assert.That(GameApi.Call(p,"Equip","blade_zephyr",ratchet,"tip_needle",dir),Is.True);
                var report=Play(round,ratchet,dir,alternate?Vector2.up:Vector2.zero);
                string matchId=runId+"-"+r, stadium=S(round,"StadiumId");
                int neutralBefore=Progress(p,"neutral_endurance"), longBefore=Progress(p,"career_marathon");
                float duration=GameApi.Get<float>(report,"Duration");
                bool neutral=duration>=20f && GameApi.Get<float>(GameApi.Get(report,"A"),"ControlEnergySpent")==0f;
                Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,r,matchId,.95f,report,stadium),Is.True);
                p=Open();
                if(!GameApi.Get<bool>(Challenge(p,"neutral_endurance"),"Claimed"))
                    Assert.That(Progress(p,"neutral_endurance"),Is.EqualTo(Math.Min(2,neutralBefore+(neutral?1:0))));
                if(!GameApi.Get<bool>(Challenge(p,"career_marathon"),"Claimed"))
                    Assert.That(Progress(p,"career_marathon"),Is.EqualTo(Math.Min(1,longBefore+(duration>=40f?1:0))));
                int balance=I(p,"Balance"), xp=I(p,"Experience");
                Assert.That(GameApi.Call(p,"RecordTournamentRound",runId,r,matchId,.95f,report,stadium),Is.False);
                Assert.That(GameApi.Call(p,"RecordMatch",matchId,.95f,GameApi.Enum("MatchMode","Career"),report,stadium),Is.False);
                Assert.That(I(p,"Balance"),Is.EqualTo(balance));
                Assert.That(I(p,"Experience"),Is.EqualTo(xp));
                Assert.That(TitleCount(p,cup),Is.EqualTo(previous+(r==2?1:0)));
                Assert.That(Progress(p,"titles_all_five"),Is.EqualTo(breadth+(previous==0 && r==2?1:0)));
            }
            Assert.That(GameApi.Get(Run(p),"Status").ToString(),Is.EqualTo("Champion"));
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(total+1));
            var reward=Rewards(p,"Tournament reward").Single(x=>S(x,"Reason")==runId);
            Assert.That(I(reward,"Amount"),Is.EqualTo(I(definition,"RewardCoins")));
            return p;
        }

        object ClaimOnce(object p,string id)
        {
            object challenge=Challenge(p,id);
            Assert.That(GameApi.Get<bool>(challenge,"Complete"),Is.True);
            int balance=I(p,"Balance"),xp=I(p,"Experience");
            Assert.That(Claim(p,id),Is.True);
            p=Open();
            Assert.That(I(p,"Balance"),Is.EqualTo(balance+I(challenge,"RewardCoins")));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp+I(challenge,"RewardExperience")));
            Assert.That(GameApi.Get<bool>(Challenge(p,id),"Claimed"),Is.True);
            Assert.That(Claim(p,id),Is.False);
            Assert.That(Rewards(p,"Challenge reward").Count(x=>S(x,"Reason")==id),Is.EqualTo(1));
            return p;
        }

        [Test]
        public void ActualCareerCampaignAndTitleDefences_RewardBreadthAndRepeatWinsSeparately()
        {
            object p=Open();
            Assert.That(((Array)GameApi.Get(p,"ChallengeProgress")).Length,Is.EqualTo(32));
            Assert.That(((Array)GameApi.Get(p,"TournamentDefinitions")).Length,Is.EqualTo(5));
            foreach(string id in DefenceIds.Concat(new[]{"titles_three","titles_all_five","neutral_endurance","career_marathon"}))
            {
                Assert.That(Progress(p,id),Is.Zero);
                Assert.That(Claim(p,id),Is.False);
            }
            // Repeat Rookie before other cups: the two run IDs earn defence,
            // but a repeated title must never substitute for a distinct cup.
            p=CompleteCup(p,0);
            p=CompleteCup(p,0);
            Assert.That(Progress(p,"titles_three"),Is.EqualTo(1));
            Assert.That(Progress(p,"titles_all_five"),Is.EqualTo(1));
            Assert.That(Claim(p,"titles_three"),Is.False);
            p=ClaimOnce(p,"rookie_defence");
            // Earn breadth with the five known winning free-build routes.
            for(int c=1;c<Cups.Length;c++)
            {
                p=CompleteCup(p,c);
                Assert.That(Progress(p,DefenceIds[c]),Is.EqualTo(1));
                Assert.That(Claim(p,DefenceIds[c]),Is.False);
            }
            Assert.That(Progress(p,"titles_three"),Is.EqualTo(3));
            Assert.That(Progress(p,"titles_all_five"),Is.EqualTo(5));
            p=ClaimOnce(p,"titles_three");
            p=ClaimOnce(p,"titles_all_five");
            p=ClaimOnce(p,"neutral_endurance");
            p=ClaimOnce(p,"career_marathon");
            // Paid alternative uses only actual earned/owned catalog parts.
            var anchor=Part("ratchet_anchor");
            Assert.That(I(p,"Level"),Is.GreaterThanOrEqualTo(I(anchor,"RequiredLevel")));
            Assert.That(GameApi.Call(p,"Owns","ratchet_anchor"),Is.False);
            int before=I(p,"Balance"),price=I(anchor,"Price");
            Assert.That(GameApi.Call(p,"Purchase","ratchet_anchor",price),Is.True);
            Assert.That(I(p,"Balance"),Is.EqualTo(before-price));
            Assert.That(GameApi.Call(p,"Purchase","ratchet_anchor",price),Is.False);
            for(int c=1;c<Cups.Length;c++)
            {
                p=CompleteCup(p,c,true);
                p=ClaimOnce(p,DefenceIds[c]);
            }
            p=Open();
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(10));
            Assert.That(I(p,"CareerWins"),Is.EqualTo(30));
            Assert.That(I(p,"UnattributedChampionshipCount"),Is.Zero);
            Assert.That(Rewards(p,"Tournament reward").Length,Is.EqualTo(10));
            Assert.That(Rewards(p,"Tournament reward").Select(x=>S(x,"Reason")).Distinct().Count(),Is.EqualTo(10));
            foreach(string id in Cups)Assert.That(TitleCount(p,id),Is.EqualTo(2));
            foreach(string id in DefenceIds.Concat(new[]{"titles_three","titles_all_five","neutral_endurance","career_marathon"}))
                Assert.That(Claim(p,id),Is.False);

            // An already claimed ID stays completed in the display even if a
            // designer changes its scope. No title, ledger entry or payout is
            // fabricated to make that display state true.
            var configured=(Array)GameApi.Get(rules,"Challenges");
            var defence=Find(configured,"rookie_defence");
            defence.GetType().GetField("CupIds").SetValue(defence,new[]{"other_cup"});
            int balance=I(p,"Balance"), xp=I(p,"Experience");
            p=Open();
            Assert.That(TitleCount(p,"other_cup"),Is.Zero);
            Assert.That(Progress(p,"rookie_defence"),Is.EqualTo(2));
            Assert.That(GameApi.Get<bool>(Challenge(p,"rookie_defence"),"Claimed"),Is.True);
            Assert.That(Claim(p,"rookie_defence"),Is.False);
            Assert.That(I(p,"Balance"),Is.EqualTo(balance));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
        }

        [Test]
        public void TitleScopeValidation_RejectsAmbiguousAndImpossibleDefinitions()
        {
            object Definition(string id,string metric,string[] cups,int target)
                =>GameApi.Make("ChallengeDefinition",("Id",id),("Name",id),("Description","Scoped title objective"),
                    ("Metric",GameApi.Enum("ChallengeMetric",metric)),("CupIds",cups),("Target",target),
                    ("RewardCoins",10),("RewardExperience",10));
            var defs=new[]{
                Definition("valid_repeat","CupTitles",new[]{"rookie_cup"},2),
                Definition("valid_distinct","DistinctCupTitles",new[]{"rookie_cup","rift_cup"},2),
                Definition("repeat_missing","CupTitles",Array.Empty<string>(),2),
                Definition("repeat_ambiguous","CupTitles",new[]{"rookie_cup","rift_cup"},2),
                Definition("distinct_duplicate","DistinctCupTitles",new[]{"rookie_cup","rookie_cup"},2),
                Definition("distinct_impossible","DistinctCupTitles",new[]{"rookie_cup"},2),
                Definition("distinct_invalid","DistinctCupTitles",new[]{""},1),
                Definition("unrelated_scope","Wins",new[]{"rookie_cup"},1)
            };
            var typed=Array.CreateInstance(GameApi.Type("ChallengeDefinition"),defs.Length);
            for(int i=0;i<defs.Length;i++)typed.SetValue(defs[i],i);
            rules.GetType().GetField("Challenges").SetValue(rules,typed);
            object p=Open();
            var available=((Array)GameApi.Get(p,"ChallengeProgress")).Cast<object>().Select(x=>S(x,"Id")).ToArray();
            Assert.That(available,Is.EqualTo(new[]{"valid_repeat","valid_distinct"}));
            foreach(var bad in defs.Skip(2))Assert.That(Claim(p,S(bad,"Id")),Is.False);
        }

        [Serializable] sealed class Envelope { public int Version=3; public string Payload,Checksum; }

        [Test]
        public void LegacyUnattributedTitle_DoesNotSatisfyBreadthOrDefence()
        {
            object p=CompleteCup(Open(),0);
            p=CompleteCup(p,1);
            int balance=I(p,"Balance"), xp=I(p,"Experience"), total=I(p,"CompletedTournaments");
            var envelope=JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            // Isolated old-v3 fixture: remove the newly introduced sixth-pass
            // history field, retaining genuine match/reward records and last cup.
            var stripped=Regex.Replace(envelope.Payload,"\"TournamentChampionships\":\\[[^\\]]*\\],","");
            Assert.That(stripped,Is.Not.EqualTo(envelope.Payload));
            envelope.Payload=stripped;
            using(var sha=SHA256.Create())
                envelope.Checksum=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(stripped))).Replace("-","");
            File.WriteAllText(path,JsonUtility.ToJson(envelope));
            p=Open();
            Assert.That(GameApi.Get<bool>(p,"IsReadOnly"),Is.False);
            Assert.That(GameApi.Get<bool>(p,"RecoveredFromBackup"),Is.False);
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(total));
            Assert.That(I(p,"Balance"),Is.EqualTo(balance));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
            Assert.That(I(p,"UnattributedChampionshipCount"),Is.EqualTo(1));
            Assert.That(Progress(p,"titles_all_five"),Is.EqualTo(1));
            Assert.That(Progress(p,"rookie_defence"),Is.Zero);
            Assert.That(Progress(p,"rift_defence"),Is.EqualTo(1));
            Assert.That(Claim(p,"titles_three"),Is.False);
            Assert.That(Claim(p,"rookie_defence"),Is.False);
            Assert.That(Claim(p,"rift_defence"),Is.False);
            Assert.That(Rewards(p,"Tournament reward").Length,Is.EqualTo(2));

            // Abandoning a fresh repeat cannot fill in a missing legacy title.
            Assert.That(GameApi.Call(p,"StartTournament","rookie_cup"),Is.True);
            Assert.That(GameApi.Call(p,"AbandonTournament",S(Run(p),"RunId")),Is.True);
            p=Open();
            Assert.That(TitleCount(p,"rookie_cup"),Is.Zero);
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(total));
            Assert.That(Progress(p,"titles_all_five"),Is.EqualTo(1));
            Assert.That(I(p,"Balance"),Is.EqualTo(balance));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
        }
    }
}
