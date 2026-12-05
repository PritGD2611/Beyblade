using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private RectTransform careerDashboard, careerBracket;
        private TournamentDefinition[] careerCups;
        private TournamentRun careerRun;
        private CombatCatalog careerCatalog;
        private string featuredCup;
        private int careerTier;

        /// <summary>Read-only view of the committed local profile. Call after Show.</summary>
        public void ShowCareerDashboard(ProfileService profile, CombatCatalog catalog)
        {
            if (profile == null || screen != Screen.Menu || currentTitle != "Career circuit" ||
                !CareerHasActions("Start career match", "Tournaments", "Encounters", "Challenges",
                    "Achievements", "Statistics", "Main menu")) return;
            BeginCareerDashboard("CAREER CIRCUIT", "01   /   COMPETITIVE PROGRESSION",
                $"TIER {profile.CareerTier}   •   LEVEL {profile.Level}");

            var stats = HomePanel(careerDashboard, "Career profile overview", new Vector2(.02f, .69f), new Vector2(.98f, .86f));
            CareerStat(stats, 0, 4, "EXPERIENCE", $"{profile.Experience:N0} XP");
            CareerStat(stats, 1, 4, "CAREER RECORD", $"{profile.CareerWins:N0} W / {profile.CareerLosses:N0} L");
            CareerStat(stats, 2, 4, "CHAMPIONSHIPS", profile.CompletedTournaments.ToString("N0"));
            CareerStat(stats, 3, 4, "SUPI RESERVE", profile.Balance.ToString("N0"));

            var stage = HomePanel(careerDashboard, "Career featured event", new Vector2(.02f, .13f), new Vector2(.49f, .67f));
            HomeText(stage, "Career event heading", "02   /   CIRCUIT STATUS", new Vector2(.04f, .86f), new Vector2(.96f, .98f),
                24, Cyan, TextAnchor.MiddleLeft, true);
            var run = profile.ActiveTournament;
            var definitions = profile.TournamentDefinitions;
            var nextTier = definitions.Where(c => c.MinimumTier > profile.CareerTier)
                .Select(c => c.MinimumTier).DefaultIfEmpty(0).Min();
            var nextCups = definitions.Where(c => c.MinimumTier == nextTier).Select(c => c.Name);
            bool active = run?.Status == TournamentStatus.Active;
            HomeText(stage, "Career featured title", active ? run.Name : "Climb the circuit",
                new Vector2(.04f, .68f), new Vector2(.96f, .86f), 42, Gold, TextAnchor.MiddleLeft, true);
            HomeText(stage, "Career featured description", active
                    ? $"Active cup • Round {run.RoundIndex + 1}/{run.Rounds.Length}\n{run.CurrentRound?.Name} • {run.CurrentRound?.Difficulty}\nRival: {CareerPartName(catalog, run.CurrentRound?.OpponentId)}"
                    : nextTier > 0
                        ? $"Win career matches to advance.\nNext cup unlock • Tier {nextTier}\n{string.Join(" / ", nextCups)}"
                        : "All published cups are unlocked.\nCompete for additional titles, complete encounters and claim earned challenges.",
                new Vector2(.04f, .33f), new Vector2(.96f, .68f), 27, Ink, TextAnchor.MiddleLeft, false);
            var unlocked = definitions.Count(c => c.MinimumTier <= profile.CareerTier);
            var track = Region(stage, "Career cup access track", new Vector2(.05f, .26f), new Vector2(.95f, .295f));
            Image(track, Line, false);
            float fraction = definitions.Length == 0 ? 0 : unlocked / (float)definitions.Length;
            Image(Region(track, "Career cup access fill", Vector2.zero, new Vector2(fraction, 1)), Cyan, false);
            HomeText(stage, "Career cup access", $"{unlocked}/{definitions.Length} CUPS UNLOCKED",
                new Vector2(.05f, .16f), new Vector2(.95f, .26f), 21, Muted, TextAnchor.MiddleLeft, true);
            PlaceHomeAction("Start career match", stage, new Vector2(.04f, .02f), new Vector2(.96f, .16f), 28, true);

            var modes = HomePanel(careerDashboard, "Career action center", new Vector2(.50f, .13f), new Vector2(.98f, .67f));
            HomeText(modes, "Career destinations heading", "03   /   COMPETE & COLLECT",
                new Vector2(.04f, .86f), new Vector2(.96f, .98f), 24, Cyan, TextAnchor.MiddleLeft, true);
            var challenges = profile.ChallengeProgress;
            var encounterDefinitions = CareerEncounterDefinition.Defaults();
            CareerDestination(modes, "Tournaments", active ? "Active cup • resume or inspect" : $"{unlocked} cups available", .67f);
            CareerDestination(modes, "Encounters", $"{profile.EncounterClearHistory.Length}/{encounterDefinitions.Length} first clears", .45f);
            CareerDestination(modes, "Challenges", $"{challenges.Count(c => c.Complete && !c.Claimed)} rewards ready • {challenges.Count(c => c.Claimed)} claimed", .23f);
            PlaceHomeAction("Achievements", modes, new Vector2(.03f, .025f), new Vector2(.49f, .23f), 24, false);
            PlaceHomeAction("Statistics", modes, new Vector2(.51f, .025f), new Vector2(.97f, .23f), 24, false);
            CareerFooter("Career rewards and records are saved locally.", "Main menu");
            FinishCareerDashboard();
        }

        /// <summary>Shows the real cup definitions and latest committed run without changing eligibility or actions.</summary>
        public void ShowTournamentDashboard(ProfileService profile, CombatCatalog catalog)
        {
            if (profile == null || screen != Screen.Menu || currentTitle != "Tournament circuit") return;
            var cups = profile.TournamentDefinitions;
            var run = profile.ActiveTournament;
            bool active = run?.Status == TournamentStatus.Active;
            var expected = active
                ? new[] { "Next tournament round", "Abandon tournament", "Career", "Main menu" }
                : cups.Where(c => c.MinimumTier <= profile.CareerTier).Select(c => "Enter cup: " + c.Name)
                    .Concat(new[] { "Career", "Main menu" }).ToArray();
            // The standard five-cup catalogue fits the fixed overview. Retain
            // the original scroll menu for expanded/custom definitions.
            if (cups.Length == 0 || cups.Length > 5 || !CareerHasActions(expected)) return;
            BeginCareerDashboard("TOURNAMENT CIRCUIT", "02   /   CHAMPIONSHIP SERIES",
                $"TIER {profile.CareerTier}   •   {profile.CompletedTournaments:N0} TITLES");
            careerCups = cups;
            careerRun = run;
            careerCatalog = catalog;
            careerTier = profile.CareerTier;
            var list = HomePanel(careerDashboard, "Tournament cup directory", new Vector2(.02f, .13f), new Vector2(.45f, .86f));
            HomeText(list, "Cup directory heading", "01   /   CUP DIRECTORY", new Vector2(.035f, .90f), new Vector2(.965f, .99f),
                24, Cyan, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < cups.Length; i++)
            {
                var cup = cups[i];
                float top = .90f - i * .176f;
                var card = HomePanel(list, "Cup card " + cup.Id,
                    new Vector2(.025f, top - .17f), new Vector2(.975f, top - .006f));
                bool available = cup.MinimumTier <= profile.CareerTier;
                bool current = active && run.TournamentId == cup.Id;
                string state = current ? "ACTIVE" : !available ? $"LOCKED • TIER {cup.MinimumTier}" : active ? "AVAILABLE AFTER RUN" : "AVAILABLE";
                string action = "Enter cup: " + cup.Name;
                if (!active && available)
                {
                    var buttonRect = PlaceHomeAction(action, card, new Vector2(.025f, .37f), new Vector2(.975f, .96f), 25, false);
                    var hover = buttonRect.GetComponent<CareerCupHover>() ?? buttonRect.gameObject.AddComponent<CareerCupHover>();
                    hover.Entered = () => RefreshCareerBracket(cup);
                    // The exact entry action itself indicates availability.
                    // Reserve the entire lower line for rewards and titles.
                }
                else
                    HomeText(card, "Cup title", $"{cup.Name}  •  {state}", new Vector2(.035f, .43f), new Vector2(.965f, .98f),
                        25, available ? Ink : Muted, TextAnchor.MiddleLeft, true);
                HomeText(card, "Cup reward and status", $"+{cup.RewardCoins:N0} SUPI / {cup.RewardExperience:N0} XP   •   Titles {profile.ChampionshipCount(cup.Id)}",
                    new Vector2(.04f, .02f), new Vector2(.96f, .40f), 19, available ? Gold : Muted, TextAnchor.MiddleLeft, false);
            }
            careerBracket = HomePanel(careerDashboard, "Tournament opponent bracket", new Vector2(.46f, .13f), new Vector2(.98f, .86f));
            var initial = cups.FirstOrDefault(c => c.Id == run?.TournamentId)
                ?? cups.FirstOrDefault(c => c.MinimumTier <= profile.CareerTier) ?? cups[0];
            RefreshCareerBracket(initial);
            string history = run == null ? "No previous run." : $"Last run: {run.Name} • {run.Status} • {run.RoundIndex}/{run.Rounds?.Length ?? 0}";
            if (profile.UnattributedChampionshipCount > 0) history += $"   •   Older unassigned titles: {profile.UnattributedChampionshipCount}";
            CareerFooter(history, active
                ? new[] { "Next tournament round", "Abandon tournament", "Career", "Main menu" }
                : new[] { "Career", "Main menu" });
            FinishCareerDashboard();
            // Retain the last actual terminal bracket on return. Subsequent keyboard
            // or pointer focus still scouts other eligible cups normally.
            if (!active && run != null && initial != null && EventSystem.current != null)
            {
                int index = currentActions.IndexOf("Enter cup: " + initial.Name);
                if (index >= 0 && buttons[index].IsInteractable())
                    EventSystem.current.SetSelectedGameObject(buttons[index].gameObject);
            }
        }

        private bool CareerHasActions(params string[] expected) =>
            expected.Length == currentActions.Count && expected.All(currentActions.Contains);

        private void BeginCareerDashboard(string heading, string eyebrow, string status)
        {
            ClearCareerDashboard();
            ClearMenuExtras();
            ClearPreview();
            if (actionsPinned) SetActionsPinned(false);
            menuShell.gameObject.SetActive(false);
            careerDashboard = Region(menuSafe, "Career dashboard", Vector2.zero, Vector2.one);
            var backdrop = Region(careerDashboard, "Career holographic backdrop", Vector2.zero, Vector2.one);
            backdrop.gameObject.AddComponent<CanvasRenderer>();
            backdrop.gameObject.AddComponent<HudChromeGraphic>().Configure(false, highContrast, true);
            var header = HomePanel(careerDashboard, "Career dashboard header", new Vector2(.02f, .88f), new Vector2(.98f, .98f));
            HomeText(header, "Career dashboard section", eyebrow, new Vector2(.015f, .55f), new Vector2(.65f, .99f),
                22, Cyan, TextAnchor.MiddleLeft, true);
            HomeText(header, "Career dashboard title", heading, new Vector2(.015f, .02f), new Vector2(.67f, .60f),
                42, Ink, TextAnchor.MiddleLeft, true);
            HomeText(header, "Career dashboard rank", status, new Vector2(.68f, .07f), new Vector2(.985f, .93f),
                27, Gold, TextAnchor.MiddleRight, true);
        }

        private void CareerStat(RectTransform parent, int index, int count, string name, string value)
        {
            var card = HomePanel(parent, "Career stat " + name,
                new Vector2((index + .035f) / count, .08f), new Vector2((index + .965f) / count, .92f));
            HomeText(card, "Stat label", name, new Vector2(.05f, .57f), new Vector2(.95f, .97f),
                20, Cyan, TextAnchor.MiddleLeft, true);
            HomeText(card, "Stat value", value, new Vector2(.05f, .06f), new Vector2(.95f, .59f),
                35, Ink, TextAnchor.MiddleLeft, true);
        }

        private void CareerDestination(RectTransform parent, string action, string summary, float bottom)
        {
            var button = PlaceHomeAction(action, parent, new Vector2(.03f, bottom), new Vector2(.97f, bottom + .19f), 28, false);
            var label = menuCaptions[currentActions.IndexOf(action)];
            label.rectTransform.anchorMin = new Vector2(0, .42f);
            label.rectTransform.offsetMin = new Vector2(18, 0);
            HomeText(button, "Career action summary", summary, new Vector2(.04f, .03f), new Vector2(.88f, .43f),
                19, Muted, TextAnchor.MiddleLeft, false);
        }

        private void CareerFooter(string summary, params string[] actions)
        {
            var footer = HomePanel(careerDashboard, "Career dashboard footer", new Vector2(.02f, .02f), new Vector2(.98f, .11f));
            float first = actions.Length > 2 ? .24f : .54f;
            HomeText(footer, "Career footer status", summary, new Vector2(.012f, .08f), new Vector2(first - .01f, .92f),
                19, Muted, TextAnchor.MiddleLeft, false);
            for (int i = 0; i < actions.Length; i++)
            {
                float min = first + (1 - first) * i / actions.Length;
                float max = first + (1 - first) * (i + 1) / actions.Length;
                if (actions.Length == 4)
                {
                    var edges = new[] { first, .50f, .71f, .84f, 1f };
                    min = edges[i];
                    max = edges[i + 1];
                }
                PlaceHomeAction(actions[i], footer, new Vector2(min, .06f), new Vector2(max, .94f), 24,
                    actions[i] == "Next tournament round");
            }
        }

        private void RefreshCareerBracket(TournamentDefinition cup)
        {
            if (careerBracket == null) return;
            // The persisted run snapshot is authoritative while active, even
            // if a later catalogue definition has been edited.
            bool active = careerRun?.Status == TournamentStatus.Active;
            string id = active ? careerRun.TournamentId : cup?.Id;
            if (featuredCup == id && careerBracket.childCount > 1) return;
            featuredCup = id;
            for (int i = careerBracket.childCount - 1; i >= 1; i--)
            {
                var child = careerBracket.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            bool lastRun = careerRun != null && careerRun.TournamentId == id;
            var rounds = lastRun ? careerRun.Rounds : cup?.Rounds;
            string title = lastRun ? careerRun.Name : cup?.Name ?? "Cup";
            HomeText(careerBracket, "Bracket title", title, new Vector2(.04f, .88f), new Vector2(.96f, .99f),
                34, Gold, TextAnchor.MiddleLeft, true);
            string subtitle = active
                ? $"LIVE RUN   •   ROUND {careerRun.RoundIndex + 1}/{rounds.Length}   •   +{careerRun.RewardCoins} SUPI / {careerRun.RewardExperience} XP"
                : lastRun
                    ? careerRun.Status == TournamentStatus.Champion
                        ? $"LAST RUN   •   CHAMPION   •   CUP PRIZE +{careerRun.RewardCoins} SUPI / {careerRun.RewardExperience} XP"
                        : $"LAST RUN   •   {careerRun.Status.ToString().ToUpperInvariant()}   •   {careerRun.RoundIndex}/{rounds.Length} ROUNDS PLAYED"
                : $"OPPONENT SCOUTING   •   TIER {cup?.MinimumTier}   •   {(cup?.MinimumTier <= careerTier ? "AVAILABLE" : "LOCKED")}";
            bool crowned = lastRun && careerRun.Status == TournamentStatus.Champion;
            if (crowned) Image(Region(careerBracket, "Committed title rail", new Vector2(.025f,.795f), new Vector2(.975f,.802f)), Gold, false);
            HomeText(careerBracket, "Bracket state", subtitle, new Vector2(.04f, .80f), new Vector2(.96f, .88f),
                21, crowned ? Gold : Cyan, TextAnchor.MiddleLeft, true);
            if (rounds == null || rounds.Length == 0) return;
            for (int i = 0; i < rounds.Length; i++)
            {
                var round = rounds[i];
                float top = .80f - i * .79f / rounds.Length;
                float bottom = .80f - (i + 1) * .79f / rounds.Length;
                var row = HomePanel(careerBracket, "Bracket round " + (i + 1),
                    new Vector2(.025f, bottom + .006f), new Vector2(.975f, top - .006f));
                string state = !lastRun ? "SCOUT" :
                    careerRun.Status == TournamentStatus.Eliminated && i == careerRun.RoundIndex - 1 ? "LOST" :
                    i < careerRun.RoundIndex ? "WON" : active && i == careerRun.RoundIndex ? "NEXT" :
                    active ? "PENDING" : "UNPLAYED";
                Color accent = state == "NEXT" ? Gold : state == "WON" ? TargetGreen : state == "LOST" ? Orange : Cyan;
                HomeText(row, "Round index", $"{i + 1:00}\n{state}", new Vector2(.02f, .06f), new Vector2(.19f, .94f),
                    24, accent, TextAnchor.MiddleCenter, true);
                Image(Region(row, "Round divider", new Vector2(.205f, .07f), new Vector2(.205f, .93f),
                    Vector2.zero, new Vector2(2, 0)), accent, false);
                HomeText(row, "Round name", $"{round.Name}  •  {round.Difficulty}  •  {CareerStadiumName(careerCatalog, round.StadiumId)}",
                    new Vector2(.23f, .70f), new Vector2(.98f, .98f), 24, Ink, TextAnchor.MiddleLeft, true);
                HomeText(row, "Round opponent", $"{CareerPartName(careerCatalog, round.OpponentId)}  /  {CareerPartName(careerCatalog, round.OpponentRatchetId)}  /  {CareerPartName(careerCatalog, round.OpponentTipId)}  •  {round.RivalDirection} spin",
                    new Vector2(.23f, .40f), new Vector2(.98f, .70f), 20, accent, TextAnchor.MiddleLeft, true);
                HomeText(row, "Round tactical brief", round.Brief ?? "", new Vector2(.23f, .025f), new Vector2(.98f, .40f),
                    19, Muted, TextAnchor.MiddleLeft, false);
            }
        }

        private static string CareerPartName(CombatCatalog catalog, string id)
        {
            if (string.IsNullOrEmpty(id)) return "Unspecified";
            var part = catalog?.Parts?.FirstOrDefault(p => p != null && p.Id == id);
            return part != null ? part.DisplayName : id;
        }

        private static string CareerStadiumName(CombatCatalog catalog, string id)
        {
            var arena = catalog?.Stadiums?.FirstOrDefault(s => s != null && s.Id == id);
            return arena != null ? arena.DisplayName : id ?? "Unspecified";
        }

        private void FinishCareerDashboard()
        {
            LayoutCareerDashboard();
            ConfigureCareerNavigation();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(FindEnabled(0, buttons.Count, 1)?.gameObject);
            lastSelection = null;
        }

        private void LayoutCareerDashboard()
        {
            if (!careerDashboard) return;
            bool tall = centralSafeArea.width < centralSafeArea.height * 1.05f;
            var stage = careerDashboard.Find("Career featured event") as RectTransform;
            var modes = careerDashboard.Find("Career action center") as RectTransform;
            if (stage && modes)
            {
                SetRegionAnchors(stage, new Vector2(.02f, tall ? .43f : .13f),
                    new Vector2(tall ? .98f : .49f, .67f));
                SetRegionAnchors(modes, new Vector2(tall ? .02f : .50f, .13f),
                    new Vector2(.98f, tall ? .42f : .67f));
            }
            var directory = careerDashboard.Find("Tournament cup directory") as RectTransform;
            if (directory && careerBracket)
            {
                // The bracket has the longer descriptions; give it the full
                // width on portrait windows while retaining all cup controls.
                SetRegionAnchors(directory, new Vector2(.02f, tall ? .54f : .13f),
                    new Vector2(tall ? .98f : .45f, .86f));
                SetRegionAnchors(careerBracket, new Vector2(tall ? .02f : .46f, .13f),
                    new Vector2(.98f, tall ? .53f : .86f));
            }
        }

        private void ConfigureCareerNavigation()
        {
            if (careerDashboard == null) return;
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                var nav = new Navigation { mode = button.IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (button.IsInteractable())
                {
                    nav.selectOnLeft = NearestHomeAction(button, Vector2.left);
                    nav.selectOnRight = NearestHomeAction(button, Vector2.right);
                    nav.selectOnUp = NearestHomeAction(button, Vector2.up) ?? FindEnabled(i - 1, -1, -1);
                    nav.selectOnDown = NearestHomeAction(button, Vector2.down) ?? FindEnabled(i + 1, buttons.Count, 1);
                }
                button.navigation = nav;
            }
        }

        private void UpdateCareerFocus(GameObject selection)
        {
            if (careerBracket == null || careerRun?.Status == TournamentStatus.Active || selection == null ||
                selection == lastSelection) return;
            int i = buttons.FindIndex(b => b.gameObject == selection);
            if (i < 0) return;
            var cup = careerCups.FirstOrDefault(c => currentActions[i] == "Enter cup: " + c.Name);
            if (cup != null) RefreshCareerBracket(cup);
        }

        private bool ClearCareerDashboard()
        {
            if (careerDashboard == null) return false;
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                if (button == null) continue;
                var rect = (RectTransform)button.transform;
                // Career summaries are attached to original buttons; remove
                // them before restoring the ordinary scrolling layout.
                var summary = rect.Find("Career action summary");
                if (summary != null)
                {
                    summary.gameObject.SetActive(false);
                    summary.SetParent(careerDashboard, false);
                    Destroy(summary.gameObject);
                }
                var hover = rect.GetComponent<CareerCupHover>();
                if (hover != null) hover.Entered = null;
                rect.SetParent(content, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var label = menuCaptions[i];
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.anchorMin = new Vector2(0, button.interactable ? 0 : .58f);
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(22, button.interactable ? 4 : 0);
                label.rectTransform.offsetMax = new Vector2(-42, -4);
                FitText(label, 18, 25);
                var arrow = rect.Find("Arrow");
                if (arrow != null) arrow.gameObject.SetActive(true);
                var accent = rect.Find("Accent");
                if (accent != null) accent.gameObject.SetActive(true);
                if (button is HudActionButton styled) styled.SetGold(false);
            }
            careerDashboard.gameObject.SetActive(false);
            Destroy(careerDashboard.gameObject);
            careerDashboard = careerBracket = null;
            careerCups = null;
            careerRun = null;
            careerCatalog = null;
            featuredCup = null;
            menuShell.gameObject.SetActive(true);
            ConfigureMenuNavigation();
            return true;
        }
    }

    /// <summary>Scouting follows mouse hover without changing focus, dispatching
    /// actions, or adding a selectable UI control.</summary>
    internal sealed class CareerCupHover : MonoBehaviour, IPointerEnterHandler
    {
        public Action Entered;
        public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();
    }
}
