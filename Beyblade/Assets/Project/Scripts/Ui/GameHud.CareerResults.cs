using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace BeybladeCombat
{
    // A display-only snapshot. In particular, the two deltas are actual committed
    // profile differences supplied by the coordinator, never reward-rule estimates.
    internal sealed class CareerResultPresentation
    {
        public readonly string Outcome, Finish, Coins, Experience, SaveStatus, Level, Record, Balance;
        public readonly string Launch, Contacts, Stability, Placement, Knockouts;

        public CareerResultPresentation(MatchReport report, float quality, float rpm,
            int coins, int xp, int level, int tier, int wins, int losses, int balance, bool committed)
        {
            Outcome = report.Winner == 0 ? "VICTORY" : report.Winner >= 1 ? "DEFEAT" : "DRAW";
            string reason = report.Reason == FinishReason.SpinOut ? "Spin out" :
                report.Reason == FinishReason.RingOut ? "Ring out" : report.Reason.ToString();
            Finish = $"{reason}  •  {Number(report.Duration, "F1")} s";
            Coins = Signed(coins);
            Experience = Signed(xp);
            SaveStatus = committed ? "CAREER RESULT SAVED" : report.Winner < 0 && coins == 0 && xp == 0
                ? "NO SAVED PROGRESSION" : "CAREER RESULT NOT SAVED";
            Level = $"LV {Whole(level)}  /  TIER {Whole(tier)}";
            Record = $"{Whole(wins)} W  /  {Whole(losses)} L";
            Balance = Whole(balance);
            Launch = $"{Number(quality, "P0")}  /  {Number(rpm, "N0")} RPM";
            Contacts = $"{Whole(report.TopContacts)} TOP  /  {Whole(report.WallContacts)} WALL";
            float fieldStability=0;
            for(int slot=1;slot<report.Count;slot++)fieldStability+=report.GetAnalytics(slot).AverageStability;
            fieldStability/=report.Count-1;
            Stability = $"{Number(report.A.AverageStability, "P0")}  /  {Number(fieldStability, "P0")}";
            int placement=report.GetPlacement(0);
            Placement=placement>0?$"#{Whole(placement)} OF {Whole(report.Count)}":"—";
            Knockouts=Whole(report.GetKnockouts(0));
        }

        private static string Whole(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
        private static string Signed(int value) => value > 0 ? "+" + Whole(value) : Whole(value);
        private static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }

    public sealed partial class GameHud
    {
        private RectTransform careerResults;

        /// <summary>
        /// Adds the career debrief to the current results menu after ShowResultsGraph.
        /// Does not alter the existing body, graph, action dock, selection or arena inspection.
        /// The coordinator supplies the real profile deltas and persistence outcome and
        /// retains those values when returning from replay/analytics.
        /// </summary>
        public void ShowCareerResults(MatchReport report, float quality, float rpm,
            int coins, int xp, int level, int tier, int wins, int losses, int balance,
            string rival, string arena, string context, bool committed, string championship = null)
        {
            Initialize(dispatch);
            ClearCareerResults();
            if (screen != Screen.Menu) return;

            var view = new CareerResultPresentation(report, quality, rpm, coins, xp, level, tier,
                wins, losses, balance, committed);
            Color outcomeTint = report.Winner == 0 ? Gold : report.Winner >= 1 ? Orange : Cyan;
            careerResults = Region(content, "Career results debrief", Vector2.zero, Vector2.one);
            careerResults.SetSiblingIndex(menuBody.transform.GetSiblingIndex());
            var stack = careerResults.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 10;
            stack.childControlHeight = stack.childControlWidth = true;
            stack.childForceExpandHeight = false;
            stack.childForceExpandWidth = true;

            // Only the coordinator's committed terminal run can supply a title.
            // A win with a failed write must never display this award.
            if (committed && report.Winner == 0 && !string.IsNullOrWhiteSpace(championship))
            {
                var award = CareerResultRow("Committed championship celebration", 112);
                var surface = CareerResultPanel(award, "Championship award", 0, 1, Gold);
                Image(Region(surface, "Championship gold top rail", new Vector2(.025f,.96f), new Vector2(.975f,.99f)), Gold, false);
                var medal = Region(surface, "Championship medal", new Vector2(.025f,.12f), new Vector2(.18f,.88f));
                Image(medal, Gold, false);
                Image(Region(medal, "Medal inset", new Vector2(.06f,.07f), new Vector2(.94f,.93f)), Dark, false);
                HomeText(medal, "Title emblem", "CUP", new Vector2(.06f,.12f), new Vector2(.94f,.91f), 34, Gold, TextAnchor.MiddleCenter, true);
                CareerResultText(surface, "Championship title", "CHAMPION  /  " + championship.ToUpperInvariant(), .205f, .43f, .98f, .94f, 35, Gold, true);
                CareerResultText(surface, "Championship confirmation", "TITLE SECURED  •  PRIZE COMMITTED", .205f, .06f, .98f, .43f, 22, Ink, true);
            }

            var headline = CareerResultRow("Result and reward", 132);
            var result = CareerResultPanel(headline, "Battle verdict", 0f, .53f, outcomeTint);
            CareerResultText(result, "Result eyebrow", "01  /  CAREER DEBRIEF", .035f, .73f, .97f, .97f, 20, Cyan, true);
            CareerResultText(result, "Result verdict", view.Outcome, .035f, .38f, .97f, .74f, 37, outcomeTint, true);
            CareerResultText(result, "Finish", view.Finish, .035f, .18f, .97f, .39f, 22, Ink, true);
            CareerResultText(result, "Rival and venue", report.Count>2?$"{report.Count} competitors  •  {arena}":$"vs {rival}  •  {arena}", .035f, .015f, .97f, .20f, 19, Muted, false);

            var reward = CareerResultPanel(headline, "Actual rewards", .53f, 1f, Gold);
            CareerResultText(reward, "Persistence status", view.SaveStatus, .035f, .73f, .97f, .97f, 20,
                committed ? Cyan : Orange, true);
            CareerResultText(reward, "SUPI delta", view.Coins, .035f, .28f, .49f, .72f, 35, Gold, true);
            CareerResultText(reward, "XP delta", view.Experience, .53f, .28f, .97f, .72f, 35, Cyan, true);
            CareerResultText(reward, "SUPI caption", "SUPI CHANGE", .035f, .04f, .49f, .29f, 18, Ink, true);
            CareerResultText(reward, "XP caption", "XP CHANGE", .53f, .04f, .97f, .29f, 18, Ink, true);
            Image(Region(reward, "Reward divider", new Vector2(.5f, .12f), new Vector2(.5f, .71f),
                new Vector2(-1, 0), new Vector2(1, 0)), Line, false);

            var progression = CareerResultRow("Profile progression", 91);
            CareerResultTile(progression, "Circuit standing", "02  /  CIRCUIT STANDING", view.Level, 0f, .38f, Gold);
            CareerResultTile(progression, "Career record", "CAREER RECORD", view.Record, .38f, .70f, Cyan);
            CareerResultTile(progression, "Current SUPI balance", "CURRENT SUPI", view.Balance, .70f, 1f, Gold);

            if(report.Count>2||report.Placements!=null)
            {
                var placing=CareerResultRow("Free-for-all performance",91);
                CareerResultTile(placing,"Final placement","YOUR PLACEMENT",view.Placement,0f,.5f,outcomeTint);
                CareerResultTile(placing,"Credited knockouts","KNOCKOUTS",view.Knockouts,.5f,1f,Cyan);
            }

            if (!string.IsNullOrWhiteSpace(context))
            {
                // Use a layout-driven text row rather than a fixed-height caption:
                // encounter objectives and measured context can span several lines.
                var contextLabel = Label(Region(careerResults, "Cup or encounter outcome", Vector2.zero, Vector2.one),
                    context.Trim(), 23, Ink, TextAnchor.UpperLeft);
                contextLabel.verticalOverflow = VerticalWrapMode.Overflow;
                contextLabel.lineSpacing = 1.12f;
            }

            var telemetry = CareerResultRow("Measured performance", 91);
            CareerResultTile(telemetry, "Launch telemetry", "03  /  LAUNCH QUALITY & RPM", view.Launch, 0f, .38f, Cyan);
            CareerResultTile(telemetry, "Contact telemetry", "CONTACTS", view.Contacts, .38f, .70f, Ink);
            CareerResultTile(telemetry, "Stability telemetry", report.Count>2?"STABILITY  /  YOU : FIELD":"STABILITY  /  YOU : RIVAL", view.Stability, .70f, 1f, Cyan);

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private RectTransform CareerResultRow(string name, float height)
        {
            var row = Region(careerResults, name, Vector2.zero, Vector2.one);
            var sizing = row.gameObject.AddComponent<LayoutElement>();
            sizing.minHeight = sizing.preferredHeight = height;
            return row;
        }

        private RectTransform CareerResultPanel(RectTransform parent, string name, float left, float right, Color accent)
        {
            var panel = Region(parent, name, new Vector2(left, 0), new Vector2(right, 1),
                new Vector2(left > 0 ? 5 : 0, 0), new Vector2(right < 1 ? -5 : 0, 0));
            Image(panel, Dark, false);
            AddChrome(panel, true);
            Image(Region(panel, "Result accent", new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(0, 8), new Vector2(4, -8)), accent, false);
            return panel;
        }

        private void CareerResultTile(RectTransform row, string name, string caption, string value,
            float left, float right, Color accent)
        {
            var tile = CareerResultPanel(row, name, left, right, accent);
            CareerResultText(tile, "Metric caption", caption, .045f, .59f, .97f, .96f, 19, Muted, true);
            CareerResultText(tile, "Metric value", value, .045f, .06f, .97f, .61f, 29, accent, true);
        }

        private void CareerResultText(RectTransform panel, string name, string value,
            float left, float bottom, float right, float top, int size, Color tint, bool bold)
        {
            var rect = Region(panel, name, new Vector2(left, bottom), new Vector2(right, top));
            var label = Label(rect, value, size, tint, TextAnchor.MiddleLeft, bold);
            FitText(label, Mathf.Min(size, 17), size);
        }

        // The standard menu owns this lifecycle just as it owns the results graph.
        // Deactivate immediately because Destroy is deferred until the end of frame.
        private bool ClearCareerResults()
        {
            if (careerResults == null) return false;
            careerResults.gameObject.SetActive(false);
            Destroy(careerResults.gameObject);
            careerResults = null;
            return true;
        }
    }
}
