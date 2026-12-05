using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    public sealed class CareerEncounterBalanceTests
    {
        static readonly string[] EncounterIds = {"circuit_guard","rift_pursuit","vortex_reserve","prism_trial"};
        object catalog;
        ScriptableObject rules;
        string directory, path;

        [SetUp]
        public void Setup()
        {
            directory=Path.Combine(Path.GetTempPath(),"BeybladeEncounterBalance-"+Guid.NewGuid().ToString("N"));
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
        static string S(object x,string field)=>GameApi.Get<string>(x,field);
        static int I(object x,string field)=>GameApi.Get<int>(x,field);
        static float F(object x,string field)=>GameApi.Get<float>(x,field);
        static bool B(object x,string field)=>GameApi.Get<bool>(x,field);
        static object Find(Array entries,string id)=>entries.Cast<object>().Single(x=>S(x,"Id")==id);
        static Array Definitions()=>(Array)GameApi.Call(GameApi.Type("CareerEncounterDefinition"),"Defaults");
        static object Encounter(string id)=>Find(Definitions(),id);
        object Part(string id)=>Find((Array)GameApi.Get(catalog,"Parts"),id);
        object Assemble(string blade,string ratchet,string tip,object direction)
            =>GameApi.Call(catalog,"Assemble",Part(blade),Part(ratchet),Part(tip),direction);

        static string Combination(object round)=>string.Join("/",new[]{
            S(round,"StadiumId"),S(round,"OpponentId"),S(round,"OpponentRatchetId"),S(round,"OpponentTipId"),
            GameApi.Get(round,"RivalDirection").ToString()
        });

        [Test]
        public void Definitions_AreDistinctLegalReachableAndDetachedFromOriginalCups()
        {
            Array definitions=Definitions();
            Assert.That(definitions.Cast<object>().Select(d=>S(d,"Id")).ToArray(),Is.EqualTo(EncounterIds));
            var combinations=new HashSet<string>();
            var cupCombinations=new HashSet<string>();
            foreach(object cup in (Array)GameApi.Get(Open(),"TournamentDefinitions"))
                foreach(object round in (Array)GameApi.Get(cup,"Rounds"))
                    cupCombinations.Add(Combination(round));
            var arenas=new HashSet<string>();
            var tiers=new HashSet<int>();
            foreach(object definition in definitions)
            {
                object round=GameApi.Get(definition,"Round");
                Assert.That(S(definition,"Name"),Is.Not.Empty);
                Assert.That(S(definition,"ObjectiveDescription"),Is.Not.Empty);
                Assert.That(S(round,"Brief"),Is.Not.Empty);
                Assert.That(I(definition,"MinimumTier"),Is.InRange(1,3));
                Assert.That(I(definition,"RewardCoins"),Is.InRange(1,200));
                Assert.That(I(definition,"RewardExperience"),Is.Positive);
                tiers.Add(I(definition,"MinimumTier"));
                arenas.Add(S(round,"StadiumId"));
                Assert.That(combinations.Add(Combination(round)),Is.True);
                Assert.That(cupCombinations.Contains(Combination(round)),Is.False,
                    "Encounter should not simply duplicate an existing cup round.");
                Assert.That(GameApi.Get(Part(S(round,"OpponentId")),"Kind").ToString(),Is.EqualTo("Blade"));
                Assert.That(GameApi.Get(Part(S(round,"OpponentRatchetId")),"Kind").ToString(),Is.EqualTo("Ratchet"));
                Assert.That(GameApi.Get(Part(S(round,"OpponentTipId")),"Kind").ToString(),Is.EqualTo("Tip"));
                Assert.That(Find((Array)GameApi.Get(catalog,"Stadiums"),S(round,"StadiumId")),Is.Not.Null);
                object objective=GameApi.Get(definition,"Objective");
                Assert.That(objective,Is.Not.Null);
                Assert.That(B(objective,"CareerOnly"),Is.True);
                Assert.That(S(objective,"StadiumId"),Is.EqualTo(S(round,"StadiumId")));
            }
            Assert.That(arenas.SetEquals(new[]{"standard","attack","bank"}),Is.True);
            Assert.That(tiers.SetEquals(new[]{1,2,3}),Is.True);

            object first=definitions.GetValue(0);
            GameApi.Get(first,"Round").GetType().GetField("OpponentId").SetValue(GameApi.Get(first,"Round"),"mutated");
            GameApi.Get(first,"Objective").GetType().GetField("MinimumTopContacts").SetValue(GameApi.Get(first,"Objective"),999);
            var fresh=Encounter("circuit_guard");
            Assert.That(S(GameApi.Get(fresh,"Round"),"OpponentId"),Is.EqualTo("blade_aegis"));
            Assert.That(I(GameApi.Get(fresh,"Objective"),"MinimumTopContacts"),Is.EqualTo(2));
        }

        object Play(object definition,string blade,string ratchet,string tip,object direction,float quality,Vector2 steer)
        {
            var round=GameApi.Get(definition,"Round");
            var stadium=GameApi.Get(Find((Array)GameApi.Get(catalog,"Stadiums"),S(round,"StadiumId")),"Spec");
            var a=Assemble(blade,ratchet,tip,direction);
            var b=Assemble(S(round,"OpponentId"),S(round,"OpponentRatchetId"),S(round,"OpponentTipId"),GameApi.Get(round,"RivalDirection"));
            var difficulty=GameApi.Get(round,"Difficulty");
            var launch=GameApi.Make("LaunchSignature",("Rpm",GameApi.Call(GameApi.Type("BattleTuning"),"LaunchRpm",a,quality)),("Angle",8f),
                ("Aim",0f),("Quality",quality),("Direction",direction));
            var ai=GameApi.Type("OpponentAI");
            var match=GameApi.New("BattleMatch",a,b,stadium,launch,GameApi.Call(ai,"ChooseLaunch",b,a,stadium,difficulty));
            GameApi.Call(match,"SetOpponentPolicy",GameApi.Call(ai,"CreateAdaptivePolicy",b,a,stadium,difficulty),
                (int)GameApi.Call(ai,"DecisionIntervalTicks",difficulty));
            var sim=GameApi.Get(match,"Simulation");
            GameApi.Call(sim,"SetControl",0,steer);
            GameApi.Step(match,.5f);
            GameApi.Call(sim,"SetControl",0,Vector2.zero);
            GameApi.Step(match,GameApi.Get<float>(match,"TimeoutSeconds"));
            Assert.That(B(match,"Finished"),Is.True);
            var report=GameApi.Get(match,"Report");
            Assert.That(F(report,"Duration"),Is.GreaterThan(0f).And.LessThanOrEqualTo(GameApi.Get<float>(match,"TimeoutSeconds")+.001f));
            var local=GameApi.Get(report,"A");
            Assert.That(I(local,"TopContacts")+I(local,"WallContacts"),Is.EqualTo(I(local,"CollisionCount")));
            if(steer==Vector2.zero) Assert.That(F(local,"ControlEnergySpent"),Is.Zero);
            else Assert.That(F(local,"ControlEnergySpent"),Is.GreaterThan(0f));
            return report;
        }

        // Independent check of every enabled predicate used by these definitions.
        // Also compare against the actual progression evaluator, not a fabricated report.
        static bool Qualifies(object definition,object report,float quality)
        {
            var objective=GameApi.Get(definition,"Objective");
            var local=GameApi.Get(report,"A");
            bool expected=I(report,"Winner")==0 &&
                quality>=F(objective,"MinimumQuality") &&
                F(report,"Duration")>=F(objective,"MinimumDuration") &&
                I(local,"TopContacts")>=I(objective,"MinimumTopContacts") &&
                F(local,"FinalRpm")>=F(objective,"MinimumFinalRpm") &&
                (!B(objective,"LimitControlEnergy") ||
                    F(local,"ControlEnergySpent")<=F(objective,"MaximumControlEnergy"));
            var method=GameApi.Type("ProfileService").GetMethod("MeetsObjective",
                BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,
                new[]{GameApi.Type("MatchObjective"),GameApi.Type("MatchReport"),typeof(string),typeof(float),GameApi.Type("MatchMode")},null);
            Assert.That(method,Is.Not.Null,"Use the production measured-objective evaluator.");
            bool actual=(bool)method.Invoke(null,new[]{objective,report,S(GameApi.Get(definition,"Round"),"StadiumId"),quality,
                GameApi.Enum("MatchMode","Career")});
            Assert.That(actual,Is.EqualTo(expected));
            return actual;
        }

        [TestCase("circuit_guard")]
        [TestCase("rift_pursuit")]
        [TestCase("vortex_reserve")]
        [TestCase("prism_trial")]
        public void FreeAndPurchasedLegalStrategies_QualifyAcrossSixLaunchSamples(string id)
        {
            object definition=Encounter(id), p=Open();
            var direction=GameApi.Get(GameApi.Get(definition,"Round"),"RivalDirection");
            foreach(string part in new[]{"blade_zephyr","ratchet_standard","tip_needle"})
            {
                Assert.That(GameApi.Call(p,"Owns",part),Is.True);
                Assert.That(I(Part(part),"Price"),Is.Zero);
            }
            Assert.That(GameApi.Call(p,"Equip","blade_zephyr","ratchet_standard","tip_needle",direction),Is.True);
            Assert.That(GameApi.Call(p,"Equip","blade_zephyr","ratchet_anchor","tip_needle",direction),Is.False);
            foreach(float quality in new[]{.95f,.96f,.97f,.98f,.99f,1f})
            {
                var report=Play(definition,"blade_zephyr","ratchet_standard","tip_needle",direction,quality,Vector2.zero);
                Assert.That(Qualifies(definition,report,quality),Is.True,id+" free launch "+quality);
            }

            var anchor=Part("ratchet_anchor");
            int balance=I(p,"Balance"), price=I(anchor,"Price");
            Assert.That(I(p,"Level"),Is.GreaterThanOrEqualTo(I(anchor,"RequiredLevel")));
            Assert.That(GameApi.Call(p,"Purchase","ratchet_anchor",price),Is.True);
            p=Open();
            Assert.That(I(p,"Balance"),Is.EqualTo(balance-price));
            Assert.That(GameApi.Call(p,"Owns","ratchet_anchor"),Is.True);
            Assert.That(GameApi.Call(p,"Equip","blade_zephyr","ratchet_anchor","tip_needle",direction),Is.True);
            foreach(float quality in new[]{.95f,.96f,.97f,.98f,.99f,1f})
            {
                var report=Play(definition,"blade_zephyr","ratchet_anchor","tip_needle",direction,quality,Vector2.up);
                Assert.That(Qualifies(definition,report,quality),Is.True,id+" paid launch "+quality);
            }
            // Detached balance probes do not record progression or pretend
            // to satisfy the real encounter tier gate on a fresh profile.
            p=Open();
            Assert.That(I(p,"CareerWins"),Is.Zero);
            Assert.That(I(p,"CompletedTournaments"),Is.Zero);
            Assert.That(I(p,"Balance"),Is.EqualTo(balance-price));
        }

        [TestCase("circuit_guard","blade_ember","tip_flat","Right")]
        [TestCase("rift_pursuit","blade_ember","tip_flat","Right")]
        [TestCase("vortex_reserve","blade_ember","tip_flat","Right")]
        [TestCase("prism_trial","blade_ember","tip_flat","Right")]
        public void PoorLaunch_CanGenuinelyLoseAndNeverQualify(string id,string blade,string tip,string spin)
        {
            object p=Open(), definition=Encounter(id);
            object direction=GameApi.Enum("SpinDirection",spin);
            Assert.That(GameApi.Call(p,"Equip",blade,"ratchet_standard",tip,direction),Is.True);
            var report=Play(definition,blade,"ratchet_standard",tip,direction,.25f,Vector2.zero);
            Assert.That(I(report,"Winner"),Is.EqualTo(1));
            Assert.That(Qualifies(definition,report,.25f),Is.False);
        }

        [Test]
        public void RiftPursuit_ActualLowQualityWinDoesNotMeetBonusObjective()
        {
            object definition=Encounter("rift_pursuit"), p=Open();
            // Native calibration after the contact/AI migration: the original
            // poor-launch loss build now wins without qualifying; the former
            // low-quality win build genuinely loses. Keep the two outcomes distinct.
            var direction=GameApi.Enum("SpinDirection","Left");
            Assert.That(GameApi.Call(p,"Equip","blade_zephyr","ratchet_standard","tip_needle",direction),Is.True);
            var report=Play(definition,"blade_zephyr","ratchet_standard","tip_needle",direction,.25f,Vector2.zero);
            Assert.That(I(report,"Winner"),Is.Zero);
            Assert.That(F(report,"Duration"),Is.GreaterThanOrEqualTo(8f));
            Assert.That(Qualifies(definition,report,.25f),Is.False);
        }
    }
}
