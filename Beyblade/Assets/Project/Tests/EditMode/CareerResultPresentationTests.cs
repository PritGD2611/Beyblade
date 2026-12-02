using System;
using NUnit.Framework;

namespace BeybladeCombat.Tests
{
    public sealed class CareerResultPresentationTests
    {
        static object Report(int winner, string reason)
        {
            return GameApi.Make("MatchReport", ("Winner", winner), ("Reason", GameApi.Enum("FinishReason", reason)),
                ("Duration", 17.5f), ("TopContacts", 3), ("WallContacts", 8),
                ("A", GameApi.Make("TopMatchAnalytics", ("AverageStability", .82f))),
                ("B", GameApi.Make("TopMatchAnalytics", ("AverageStability", .41f))));
        }

        static object Snapshot(int winner, string reason, int coins, int xp, bool committed)
        {
            return GameApi.New("CareerResultPresentation", Report(winner, reason), .95f, 6123f,
                coins, xp, 8, 3, 14, 6, 2191, committed);
        }

        static string Text(object model, string field) => GameApi.Get<string>(model, field);

        [Test]
        public void CareerResultShowsSuppliedDeltasAndMeasuredValuesWithoutEstimatingRewards()
        {
            // Non-default values can include tier, cup and first-clear bonuses or caps.
            var result = Snapshot(0, "RingOut", 687, 294, true);
            Assert.That(Text(result, "Outcome"), Is.EqualTo("VICTORY"));
            Assert.That(Text(result, "Finish"), Is.EqualTo("Ring out  •  17.5 s"));
            Assert.That(Text(result, "Coins"), Is.EqualTo("+687"));
            Assert.That(Text(result, "Experience"), Is.EqualTo("+294"));
            Assert.That(Text(result, "Level"), Is.EqualTo("LV 8  /  TIER 3"));
            Assert.That(Text(result, "Record"), Is.EqualTo("14 W  /  6 L"));
            Assert.That(Text(result, "Balance"), Is.EqualTo("2,191"));
            // Invariant percentage formatting may contain a space before the symbol.
            Assert.That(Text(result, "Launch").Replace(" %", "%"), Is.EqualTo("95%  /  6,123 RPM"));
            Assert.That(Text(result, "Contacts"), Is.EqualTo("3 TOP  /  8 WALL"));
            Assert.That(Text(result, "Stability").Replace(" %", "%"), Is.EqualTo("82%  /  41%"));
            Assert.That(Text(result, "SaveStatus"), Is.EqualTo("CAREER RESULT SAVED"));
        }

        [Test]
        public void DrawDistinguishesOrdinaryNoProgressionFromCommittedTournamentElimination()
        {
            var ordinary = Snapshot(-1, "Draw", 0, 0, false);
            Assert.That(Text(ordinary, "Outcome"), Is.EqualTo("DRAW"));
            Assert.That(Text(ordinary, "Coins"), Is.EqualTo("0"));
            Assert.That(Text(ordinary, "Experience"), Is.EqualTo("0"));
            Assert.That(Text(ordinary, "SaveStatus"), Is.EqualTo("NO SAVED PROGRESSION"));
            // Tournament draws are non-wins and may commit normal loss rewards.
            var cup = Snapshot(-1, "Draw", 30, 15, true);
            Assert.That(Text(cup, "Outcome"), Is.EqualTo("DRAW"));
            Assert.That(Text(cup, "Coins"), Is.EqualTo("+30"));
            Assert.That(Text(cup, "Experience"), Is.EqualTo("+15"));
            Assert.That(Text(cup, "SaveStatus"), Is.EqualTo("CAREER RESULT SAVED"));
        }

        [Test]
        public void UncommittedVictoryDoesNotAdvertiseAnAwardAndZeroDeltaCanBeCommitted()
        {
            var failure = Snapshot(0, "SpinOut", 0, 0, false);
            Assert.That(Text(failure, "Outcome"), Is.EqualTo("VICTORY"));
            Assert.That(Text(failure, "Coins"), Is.EqualTo("0"));
            Assert.That(Text(failure, "Experience"), Is.EqualTo("0"));
            Assert.That(Text(failure, "SaveStatus"), Is.EqualTo("CAREER RESULT NOT SAVED"));
            var capped = Snapshot(1, "Burst", 0, 0, true);
            Assert.That(Text(capped, "Outcome"), Is.EqualTo("DEFEAT"));
            Assert.That(Text(capped, "SaveStatus"), Is.EqualTo("CAREER RESULT SAVED"));
        }

        [Test]
        public void EightCompetitorLossShowsActualPlacementAndKnockouts()
        {
            var report=Report(7,"RingOut");
            report.GetType().GetField("ExtraAnalytics").SetValue(report,Array.CreateInstance(GameApi.Type("TopMatchAnalytics"),6));
            report.GetType().GetField("Placements").SetValue(report,new[]{3,8,7,6,5,4,2,1});
            report.GetType().GetField("Knockouts").SetValue(report,new[]{2,0,0,0,1,0,1,3});
            var result=GameApi.New("CareerResultPresentation",report,.95f,7123f,30,15,8,3,14,6,2191,true);
            Assert.AreEqual("DEFEAT",Text(result,"Outcome"));
            Assert.AreEqual("#3 OF 8",Text(result,"Placement"));
            Assert.AreEqual("2",Text(result,"Knockouts"));
        }
    }
}
