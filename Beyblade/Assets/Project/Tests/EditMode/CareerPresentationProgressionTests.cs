using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BeybladeCombat.Tests
{
    // Presentation may sort, format and cache these public snapshots. None of
    // those operations may change the authoritative profile or its ledger.
    public sealed class CareerPresentationProgressionTests
    {
        string directory, path;
        ScriptableObject rules;

        [SetUp]
        public void Setup()
        {
            directory = Path.Combine(Path.GetTempPath(), "BeybladeCareerPresentation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "profile.json");
            rules = ScriptableObject.CreateInstance(GameApi.Type("RewardRules"));
        }

        [TearDown]
        public void Cleanup()
        {
            if (rules) UnityEngine.Object.DestroyImmediate(rules);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        object Open() => GameApi.New("ProfileService", path, rules);
        static object Run(object profile) => GameApi.Get(profile, "ActiveTournament");
        static string S(object value, string member) => GameApi.Get<string>(value, member);
        static int I(object value, string member) => GameApi.Get<int>(value, member);
        static object[] Items(object value, string member) => ((Array)GameApi.Get(value, member)).Cast<object>().ToArray();
        static void Set(object value, string field, object replacement) => value.GetType().GetField(field).SetValue(value, replacement);
        static bool Start(object p) => (bool)GameApi.Call(p, "StartTournament", "rookie_cup");
        static bool Round(object p, string runId, int index, string matchId, bool win) =>
            (bool)GameApi.Call(p, "RecordTournamentRound", runId, index, matchId, win, .8f, false, .8f);

        [Test]
        public void CareerShowcaseSnapshotsCannotChangeCommittedBracketOrRewardEvidence()
        {
            var p = Open();
            Assert.That(Start(p), Is.True);
            string runId = S(Run(p), "RunId");
            Assert.That(Round(p, runId, 0, "opening", true), Is.True);
            var originalRun = Run(p);
            string before = File.ReadAllText(path);
            string originalRoundName = S(GameApi.Get(originalRun, "CurrentRound"), "Name");
            string originalRival = S(GameApi.Get(originalRun, "CurrentRound"), "OpponentId");
            var definition = Items(p, "TournamentDefinitions").Single(d => S(d, "Id") == "rookie_cup");
            int cupReward = I(definition, "RewardCoins");
            var challenge = Items(p, "ChallengeProgress").Single(d => S(d, "Id") == "cup_champion");
            int challengeProgress = I(challenge, "Progress");
            var ledgerEntry = Items(p, "Transactions").Single(t => S(t, "Reason") == "opening" && S(t, "Type") == "Match reward");
            int matchCoins = I(ledgerEntry, "Amount");

            // Simulate a view model decorating/reordering its own returned data.
            Set(definition, "RewardCoins", cupReward + 999);
            Set(Items(definition, "Rounds")[1], "OpponentId", "display-only");
            Set(originalRun, "RoundIndex", 2);
            Set(Items(originalRun, "Rounds")[1], "Name", "Display label");
            GameApi.Get<string[]>(originalRun, "MatchIds")[0] = "display-only";
            Set(challenge, "Progress", I(challenge, "Target"));
            Set(challenge, "Claimed", true);
            Set(ledgerEntry, "Amount", 0);
            Set(Items(p, "History").Single(h => S(h, "MatchId") == "opening"), "Win", false);

            var fresh = Run(p);
            Assert.That(I(fresh, "RoundIndex"), Is.EqualTo(1));
            Assert.That(S(GameApi.Get(fresh, "CurrentRound"), "Name"), Is.EqualTo(originalRoundName));
            Assert.That(S(GameApi.Get(fresh, "CurrentRound"), "OpponentId"), Is.EqualTo(originalRival));
            Assert.That(GameApi.Get<string[]>(fresh, "MatchIds"), Is.EqualTo(new[] { "opening" }));
            var freshDefinition = Items(p, "TournamentDefinitions").Single(d => S(d, "Id") == "rookie_cup");
            Assert.That(I(freshDefinition, "RewardCoins"), Is.EqualTo(cupReward));
            Assert.That(S(Items(freshDefinition, "Rounds")[1], "OpponentId"), Is.EqualTo(originalRival));
            var freshChallenge = Items(p, "ChallengeProgress").Single(d => S(d, "Id") == "cup_champion");
            Assert.That(I(freshChallenge, "Progress"), Is.EqualTo(challengeProgress));
            Assert.That(GameApi.Get<bool>(freshChallenge, "Claimed"), Is.False);
            Assert.That(I(Items(p, "Transactions").Single(t => S(t, "Reason") == "opening" && S(t, "Type") == "Match reward"), "Amount"), Is.EqualTo(matchCoins));
            Assert.That(GameApi.Get<bool>(Items(p, "History").Single(h => S(h, "MatchId") == "opening"), "Win"), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo(before));

            Assert.That(Round(p, runId, 1, "semi", true), Is.True);
            Assert.That(Round(p, runId, 2, "final", true), Is.True);
            p = Open();
            Assert.That(I(p, "CompletedTournaments"), Is.EqualTo(1));
            var title = Items(p, "TournamentChampionshipHistory").Single();
            Set(title, "TournamentId", "display-only");
            Assert.That(GameApi.Call(p, "ChampionshipCount", "rookie_cup"), Is.EqualTo(1));
            Assert.That(I(Items(p, "Transactions").Single(t => S(t, "Type") == "Tournament reward" && S(t, "Reason") == runId), "Amount"), Is.EqualTo(cupReward));
        }

        [TestCase("Champion", 3)]
        [TestCase("Eliminated", 2)]
        [TestCase("Abandoned", 1)]
        public void TerminalBracketRetainsPlayedRoundsButHasNoNextOpponent(string terminal, int played)
        {
            var p = Open();
            Assert.That(Start(p), Is.True);
            string runId = S(Run(p), "RunId");
            var originalNames = Items(Run(p), "Rounds").Select(r => S(r, "Name")).ToArray();
            for (int i = 0; i < played; i++)
            {
                var active = Run(p);
                Assert.That(I(active, "RoundIndex"), Is.EqualTo(i));
                Assert.That(S(GameApi.Get(active, "CurrentRound"), "Name"), Is.EqualTo(originalNames[i]));
                Assert.That(Round(p, runId, i, "match-" + i, terminal != "Eliminated" || i < played - 1), Is.True);
            }
            if (terminal == "Abandoned") Assert.That(GameApi.Call(p, "AbandonTournament", runId), Is.True);
            p = Open();
            var run = Run(p);
            Assert.That(GameApi.Get(run, "Status").ToString(), Is.EqualTo(terminal));
            Assert.That(GameApi.Get(run, "CurrentRound"), Is.Null);
            Assert.That(I(run, "RoundIndex"), Is.EqualTo(played));
            Assert.That(Items(run, "Rounds").Select(r => S(r, "Name")), Is.EqualTo(originalNames));
            Assert.That(GameApi.Get<string[]>(run, "MatchIds"), Is.EqualTo(Enumerable.Range(0, played).Select(i => "match-" + i)));
            var history = Items(p, "History");
            for (int i = 0; i < played; i++)
                Assert.That(GameApi.Get<bool>(history.Single(h => S(h, "MatchId") == "match-" + i), "Win"), Is.EqualTo(terminal != "Eliminated" || i < played - 1));
            Assert.That(Items(p, "Transactions").Count(t => S(t, "Type") == "Tournament reward" && S(t, "Reason") == runId), Is.EqualTo(terminal == "Champion" ? 1 : 0));
        }

        // This additional case uses measured reports from the actual fixed-step
        // simulator, not the legacy bool-result API used in snapshot unit tests.
        [Test]
        public void ActualEliteLossAndAbandonmentPreserveCommittedRookieTitleAndFailedWriteIsAtomic()
        {
            var catalog = Resources.Load("CombatCatalog", GameApi.Type("CombatCatalog"));
            Assert.That(catalog, Is.Not.Null);
            object Part(string id) => Items(catalog, "Parts").Single(part => S(part, "Id") == id);
            object Play(object round, string blade, string tip, string spin, float quality, float tilt)
            {
                var direction = GameApi.Enum("SpinDirection", spin);
                var a = GameApi.Call(catalog, "Assemble", Part(blade), Part("ratchet_standard"), Part(tip), direction);
                var b = GameApi.Call(catalog, "Assemble", Part(S(round,"OpponentId")), Part(S(round,"OpponentRatchetId")),
                    Part(S(round,"OpponentTipId")), GameApi.Get(round,"RivalDirection"));
                var stadium = GameApi.Get(Items(catalog,"Stadiums").Single(s => S(s,"Id") == S(round,"StadiumId")),"Spec");
                var difficulty = GameApi.Get(round,"Difficulty");
                var launch = GameApi.Make("LaunchSignature", ("Rpm",GameApi.Call(GameApi.Type("BattleTuning"),"LaunchRpm",a,quality)), ("Angle",tilt),
                    ("Aim",0f), ("Quality",quality), ("Direction",direction));
                var ai = GameApi.Type("OpponentAI");
                var match = GameApi.New("BattleMatch",a,b,stadium,launch,GameApi.Call(ai,"ChooseLaunch",b,a,stadium,difficulty));
                GameApi.Call(match,"SetOpponentPolicy",GameApi.Call(ai,"CreateAdaptivePolicy",b,a,stadium,difficulty),
                    (int)GameApi.Call(ai,"DecisionIntervalTicks",difficulty));
                GameApi.Step(match,GameApi.Get<float>(match,"TimeoutSeconds")+.1f);
                Assert.That(GameApi.Get<bool>(match,"Finished"),Is.True);
                var result = GameApi.Get(match,"Report");
                Assert.That(GameApi.Get<float>(result,"Duration"),Is.GreaterThan(0f));
                return result;
            }
            var p = Open();
            Assert.That(GameApi.Call(p,"StartTournament","elite_cup"),Is.False);
            Assert.That(Start(p),Is.True);
            string rookie = S(Run(p),"RunId");
            for(int i=0;i<3;i++)
            {
                var round = GameApi.Get(Run(p),"CurrentRound");
                var report = Play(round,"blade_zephyr","tip_needle","Left",.99f,8f);
                Assert.That(I(report,"Winner"),Is.Zero,"Actual starter Rookie win, round " + i);
                Assert.That(GameApi.Call(p,"RecordTournamentRound",rookie,i,"measured-rookie-"+i,.99f,report,S(round,"StadiumId")),Is.True);
            }
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(1));
            Assert.That(GameApi.Call(p,"StartTournament","elite_cup"),Is.True);
            string elite = S(Run(p),"RunId");
            var first = GameApi.Get(Run(p),"CurrentRound");
            var loss = Play(first,"blade_ember","tip_flat","Right",.05f,25f);
            Assert.That(I(loss,"Winner"),Is.EqualTo(1),"Actual poor legal launch must lose to the Elite opponent");
            TestContext.WriteLine("Measured Elite loss: " + GameApi.Get(loss,"Reason") + ", " + GameApi.Get<float>(loss,"Duration") + "s");
            string before = File.ReadAllText(path), backup = File.ReadAllText(path+".bak");
            int coins = I(p,"Balance"), xp = I(p,"Experience");
            // Deny replacement of the real backup target; the current profile is
            // readable, so this exercises write failure, not an invalid input.
            using (var blocker = new FileStream(path+".bak", FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.That(GameApi.Call(p,"RecordTournamentRound",elite,0,"measured-elite-loss",.05f,loss,S(first,"StadiumId")),Is.False);
                Assert.That(S(p,"LastError"),Is.Not.Empty);
                Assert.That(I(p,"Balance"),Is.EqualTo(coins));
                Assert.That(I(p,"Experience"),Is.EqualTo(xp));
                Assert.That(GameApi.Get(Run(p),"Status").ToString(),Is.EqualTo("Active"));
                Assert.That(File.ReadAllText(path),Is.EqualTo(before));
            }
            Assert.That(File.ReadAllText(path+".bak"),Is.EqualTo(backup));
            Assert.That(GameApi.Call(p,"RecordTournamentRound",elite,0,"measured-elite-loss",.05f,loss,S(first,"StadiumId")),Is.True);
            p=Open();
            Assert.That(GameApi.Get(Run(p),"Status").ToString(),Is.EqualTo("Eliminated"));
            Assert.That(I(p,"CareerLosses"),Is.EqualTo(1));
            Assert.That(Items(p,"Transactions").Count(t=>S(t,"Type")=="Tournament reward" && S(t,"Reason")==elite),Is.Zero);
            Assert.That(GameApi.Call(p,"RecordTournamentRound",elite,0,"measured-elite-loss",.05f,loss,S(first,"StadiumId")),Is.False);
            Assert.That(GameApi.Call(p,"StartTournament","elite_cup"),Is.True);
            string retry=S(Run(p),"RunId"); coins=I(p,"Balance"); xp=I(p,"Experience");
            Assert.That(GameApi.Call(p,"AbandonTournament",retry),Is.True);
            p=Open();
            Assert.That(GameApi.Get(Run(p),"Status").ToString(),Is.EqualTo("Abandoned"));
            Assert.That(I(p,"Balance"),Is.EqualTo(coins));
            Assert.That(I(p,"Experience"),Is.EqualTo(xp));
            Assert.That(I(p,"CompletedTournaments"),Is.EqualTo(1));
            Assert.That(GameApi.Call(p,"RecordTournamentRound",retry,0,"late-abandoned",.05f,loss,S(first,"StadiumId")),Is.False);
        }
    }
}
