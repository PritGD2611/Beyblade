using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private RectTransform homeShowcase;
        private RawImage homePreview;
        private readonly List<GameObject> homeButtonDecorations = new List<GameObject>();
        private readonly List<GameObject> settingsHeadings = new List<GameObject>();
        private static readonly string[] HomeActions =
        {
            "Play", "Practice", "Simulation lab", "Career", "Multiplayer", "Configure",
            "Shop", "Inventory", "Statistics", "Replays", "Settings", "How to play", "Exit"
        };
        private static readonly string[] HomeModes = { "Practice", "Simulation lab", "Career", "Multiplayer" };
        private static readonly string[] HomeModeDescriptions =
        {
            "Refine your launch", "Experiment with physics", "Tournaments and encounters", "Online head-to-head"
        };
        private static readonly string[] HomeHeader = { "Statistics", "Replays", "Settings", "How to play", "Exit" };
        private static readonly string[] HomeGarage = { "Configure", "Shop", "Inventory" };
        private static readonly Color Gold = new Color32(255, 213, 108, 255);

        /// <summary>
        /// Optional main-menu presentation after Show. All action instances and labels are
        /// the original menu's; the texture is the caller's actual live assembled preview.
        /// Caller supplies real profile and equipment data. No new coordinator dispatch labels.
        /// </summary>
        public void ShowHomeShowcase(Texture actualPreview, string equippedName, string profileSummary, string garageSummary)
        {
            Initialize(dispatch);
            if (screen != Screen.Menu || currentActions.Count != HomeActions.Length) return;
            foreach (string action in HomeActions)
                if (!currentActions.Contains(action)) return;

            ClearHomeShowcase();
            ClearMenuExtras();
            ClearPreview();
            if (actionsPinned) SetActionsPinned(false);
            menuShell.gameObject.SetActive(false);
            homeShowcase = Region(menuSafe, "Home showcase", Vector2.zero, Vector2.one);
            var backdrop = Region(homeShowcase, "Holographic stadium backdrop", Vector2.zero, Vector2.one);
            backdrop.gameObject.AddComponent<CanvasRenderer>();
            backdrop.gameObject.AddComponent<HudChromeGraphic>().Configure(false, highContrast, true);

            // One top navigation rail, a mode column, a central live equipment stage,
            // and actual local profile/garage panels. Rects are proportional with
            // internal padding in logical HUD units (including 125% scaling).
            var header = HomePanel(homeShowcase, "Home header", new Vector2(.02f, .88f), new Vector2(.98f, .98f));
            HomeText(header, "Brand", "BEYBLADE", new Vector2(.012f, .39f), new Vector2(.36f, .96f),
                43, Ink, TextAnchor.MiddleLeft, true);
            HomeText(header, "Subtitle", "C O M B A T   S I M U L A T O R", new Vector2(.015f, .04f), new Vector2(.36f, .42f),
                20, Cyan, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < HomeHeader.Length; i++)
                PlaceHomeAction(HomeHeader[i], header, new Vector2(.39f + i * .12f, .13f),
                    new Vector2(.39f + (i + 1) * .12f, .87f), 20, false);

            var left = HomePanel(homeShowcase, "Mode selection", new Vector2(.02f, .13f), new Vector2(.265f, .86f));
            HomeText(left, "Modes heading", "01   /   GAME MODES", new Vector2(.045f, .88f), new Vector2(.955f, .99f),
                25, Cyan, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < HomeModes.Length; i++)
            {
                var rect = PlaceHomeAction(HomeModes[i], left, new Vector2(.035f, .68f - i * .205f),
                    new Vector2(.965f, .875f - i * .205f), 30, false);
                int index = currentActions.IndexOf(HomeModes[i]);
                menuCaptions[index].rectTransform.anchorMin = new Vector2(0, .43f);
                menuCaptions[index].rectTransform.offsetMin = new Vector2(22, 0);
                var subtitle = HomeText(rect, "Mode description", HomeModeDescriptions[i],
                    new Vector2(.06f, .08f), new Vector2(.92f, .43f), 20, Muted, TextAnchor.UpperLeft, false);
                FitText(subtitle, 19, 20);
                homeButtonDecorations.Add(subtitle.gameObject);
            }

            var stage = HomePanel(homeShowcase, "Live equipment showcase", new Vector2(.275f, .13f), new Vector2(.715f, .86f));
            HomeText(stage, "Stage eyebrow", "02   /   CURRENT TOP", new Vector2(.04f, .9f), new Vector2(.96f, .99f),
                23, Cyan, TextAnchor.MiddleCenter, true);
            HomeText(stage, "Equipped top name", equippedName ?? "", new Vector2(.04f, .81f), new Vector2(.96f, .91f),
                41, Ink, TextAnchor.MiddleCenter, true);
            var frame = Region(stage, "Live preview frame", new Vector2(.02f, .23f), new Vector2(.98f, .82f));
            Image(frame, new Color32(5, 12, 27, 255), false);
            if (actualPreview != null)
            {
                var imageRect = Region(frame, "Home live preview texture", Vector2.zero, Vector2.one,
                    new Vector2(2, 2), new Vector2(-2, -2));
                imageRect.gameObject.AddComponent<CanvasRenderer>();
                homePreview = imageRect.gameObject.AddComponent<RawImage>();
                homePreview.texture = actualPreview;
                homePreview.raycastTarget = false;
                var aspect = imageRect.gameObject.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = Mathf.Max(1, actualPreview.width) / (float)Mathf.Max(1, actualPreview.height);
            }
            else HomeText(frame, "Preview unavailable", "Live preview unavailable", Vector2.zero, Vector2.one,
                24, Muted, TextAnchor.MiddleCenter, true);
            AddChrome(frame, false);
            HomeText(stage, "Battle callout", "B A T T L E   N O W", new Vector2(.08f, .145f), new Vector2(.92f, .23f),
                26, Gold, TextAnchor.MiddleCenter, true);
            PlaceHomeAction("Play", stage, new Vector2(.13f, .025f), new Vector2(.87f, .145f), 37, true);

            var right = HomePanel(homeShowcase, "Profile and garage", new Vector2(.725f, .13f), new Vector2(.98f, .86f));
            HomeText(right, "Profile heading", "03   /   PLAYER PROFILE", new Vector2(.045f, .89f), new Vector2(.955f, .99f),
                25, Cyan, TextAnchor.MiddleLeft, true);
            var profile = HomePanel(right, "Actual player statistics", new Vector2(.035f, .73f), new Vector2(.965f, .89f));
            HomeText(profile, "Profile values", profileSummary ?? "", new Vector2(.05f, .06f), new Vector2(.95f, .94f),
                25, Ink, TextAnchor.MiddleLeft, true);
            HomeText(right, "Garage heading", "04   /   CURRENT LOADOUT", new Vector2(.045f, .635f), new Vector2(.955f, .73f),
                25, Cyan, TextAnchor.MiddleLeft, true);
            var garage = HomePanel(right, "Actual garage statistics", new Vector2(.035f, .31f), new Vector2(.965f, .64f));
            HomeText(garage, "Garage values", garageSummary ?? "", new Vector2(.05f, .04f), new Vector2(.95f, .96f),
                24, Ink, TextAnchor.MiddleLeft, false);
            for (int i = 0; i < HomeGarage.Length; i++)
                PlaceHomeAction(HomeGarage[i], right, new Vector2(.035f, .207f - i * .098f),
                    new Vector2(.965f, .3f - i * .098f), 24, false);

            var footer = HomePanel(homeShowcase, "Home footer", new Vector2(.02f, .02f), new Vector2(.98f, .11f));
            var context = HomeText(footer, "Home context", currentBody ?? "", new Vector2(.014f, .04f), new Vector2(.68f, .96f),
                22, Muted, TextAnchor.MiddleLeft, false);
            FitText(context, 19, 22);
            HomeText(footer, "Home controls", "ARROWS / GAMEPAD   •   SELECT\nENTER / CLICK   •   ACTIVATE",
                new Vector2(.68f, .04f), new Vector2(.986f, .96f), 20, Ink, TextAnchor.MiddleRight, true);

            LayoutHomeShowcase();
            Canvas.ForceUpdateCanvases();
            if (homePreview) GetComponent<ModelPreview>()?.BindPreview(homePreview);
            ConfigureHomeNavigation();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(buttons[currentActions.IndexOf("Play")].gameObject);
            lastSelection = null;
        }

        // A tall window has room for a full-width equipment stage and two
        // wider lower panels; a three-column landscape composition wastes its height.
        private void LayoutHomeShowcase()
        {
            if (!homeShowcase) return;
            bool tall = centralSafeArea.width < centralSafeArea.height * 1.15f;
            float scale = Mathf.Max(.01f, canvasScaler.scaleFactor);
            float logicalWidth = centralSafeArea.width / scale, logicalHeight = centralSafeArea.height / scale;
            // Large text in a short landscape window needs more room for the
            // profile/garage copy and two-line descriptions, not smaller type.
            bool compact = !tall && hudScale > 1.01f && logicalWidth >= 1400f && logicalHeight < 1050f;
            bool narrow = !tall && logicalWidth < 1200f;
            var header = homeShowcase.Find("Home header") as RectTransform;
            var left = homeShowcase.Find("Mode selection") as RectTransform;
            var stage = homeShowcase.Find("Live equipment showcase") as RectTransform;
            var right = homeShowcase.Find("Profile and garage") as RectTransform;
            var footer = homeShowcase.Find("Home footer") as RectTransform;
            float lower = tall ? .10f : compact ? .15f : .13f;
            float upper = tall ? .51f : compact ? .835f : .86f;
            SetRegionAnchors(header, new Vector2(.02f, tall ? .84f : compact ? .85f : .88f), new Vector2(.98f, .98f));
            SetRegionAnchors(left, new Vector2(.02f, lower), new Vector2(tall ? .49f : compact || narrow ? .295f : .265f, upper));
            SetRegionAnchors(stage, new Vector2(tall ? .02f : compact || narrow ? .305f : .275f, tall ? .53f : lower), new Vector2(tall ? .98f : compact ? .645f : .715f, tall ? .82f : upper));
            SetRegionAnchors(right, new Vector2(tall ? .51f : compact ? .655f : .725f, lower), new Vector2(.98f, upper));
            // At 125% the two-line context needs a slightly taller footer on
            // the shortest landscape canvas. Use the existing lower margin
            // rather than taking space from the already-fit dashboard panels.
            SetRegionAnchors(footer, new Vector2(.02f, compact ? .005f : .02f),
                new Vector2(.98f, tall ? .085f : compact ? .14f : .11f));
            SetRegionAnchors(header.Find("Brand") as RectTransform,
                new Vector2(.012f, tall ? .64f : compact ? .34f : .39f), new Vector2(tall ? .43f : .36f, .96f));
            SetRegionAnchors(header.Find("Subtitle") as RectTransform,
                new Vector2(tall ? .44f : .015f, tall ? .64f : .04f), new Vector2(tall ? .98f : .36f, tall ? .96f : compact ? .33f : .42f));
            for (int i = 0; i < HomeHeader.Length; i++)
            {
                var action = (RectTransform)buttons[currentActions.IndexOf(HomeHeader[i])].transform;
                action.anchorMin = new Vector2(tall ? i * .2f : .39f + i * .12f, tall ? .04f : .13f);
                action.anchorMax = new Vector2(tall ? (i + 1) * .2f : .39f + (i + 1) * .12f, tall ? .62f : .87f);
            }
            for (int i = 0; i < HomeModes.Length; i++)
            {
                int index = currentActions.IndexOf(HomeModes[i]);
                var rect = (RectTransform)buttons[index].transform;
                // The Career description is the longest mode subtitle. At
                // 1000x600 / 125% the ordinary landscape layout gives it
                // only 33 logical units, but a real wrap needs two lines
                // (41+ units). Reserve that height from the single-line
                // Career caption's band, not from the font-size range.
                bool careerWrap = HomeModes[i] == "Career" && !tall && !compact && logicalHeight < 850f;
                float split = compact ? .56f : careerWrap ? .55f : narrow ? .53f : .43f;
                menuCaptions[index].rectTransform.anchorMin = new Vector2(0, split);
                SetRegionAnchors(rect.Find("Mode description") as RectTransform,
                    new Vector2(.06f, compact ? .025f : careerWrap ? .035f : .08f),
                    new Vector2(compact ? .99f : .92f, split));
            }
            SetRegionAnchors(right.Find("Profile heading") as RectTransform,
                new Vector2(.045f, compact ? .90f : .89f), new Vector2(.955f, .99f));
            SetRegionAnchors(right.Find("Actual player statistics") as RectTransform,
                new Vector2(.035f, compact ? .735f : .73f), new Vector2(.965f, compact ? .90f : .89f));
            SetRegionAnchors(right.Find("Actual player statistics/Profile values") as RectTransform,
                new Vector2(compact ? .02f : .05f, compact ? .01f : .06f),
                new Vector2(compact ? .98f : .95f, compact ? .99f : .94f));
            SetRegionAnchors(right.Find("Garage heading") as RectTransform,
                new Vector2(.045f, compact ? .64f : .635f), new Vector2(.955f, compact ? .735f : .73f));
            SetRegionAnchors(right.Find("Actual garage statistics") as RectTransform,
                new Vector2(.035f, compact ? .205f : .31f), new Vector2(.965f, .64f));
            for (int i = 0; i < HomeGarage.Length; i++)
            {
                var action = (RectTransform)buttons[currentActions.IndexOf(HomeGarage[i])].transform;
                if (compact)
                {
                    action.anchorMin = i == 0 ? new Vector2(.035f, .105f) : new Vector2(i == 1 ? .035f : .5f, .005f);
                    action.anchorMax = i == 0 ? new Vector2(.965f, .205f) : new Vector2(i == 1 ? .5f : .965f, .105f);
                }
                else
                {
                    action.anchorMin = new Vector2(.035f, .207f - i * .098f);
                    action.anchorMax = new Vector2(.965f, .3f - i * .098f);
                }
            }
            // Retain a broad live preview and move the main action alongside it
            // in the shallower portrait stage rather than squeezing its label.
            SetRegionAnchors(stage.Find("Stage eyebrow") as RectTransform,
                new Vector2(.04f, tall ? .83f : .9f), new Vector2(tall ? .57f : .96f, .99f));
            SetRegionAnchors(stage.Find("Equipped top name") as RectTransform,
                new Vector2(tall ? .61f : .04f, tall ? .63f : .81f), new Vector2(.96f, tall ? .91f : .91f));
            SetRegionAnchors(stage.Find("Live preview frame") as RectTransform,
                new Vector2(.02f, tall ? .04f : .23f), new Vector2(tall ? .57f : .98f, tall ? .83f : .82f));
            SetRegionAnchors(stage.Find("Battle callout") as RectTransform,
                new Vector2(tall ? .60f : .08f, tall ? .37f : .145f), new Vector2(.96f, tall ? .60f : .23f));
            var play = (RectTransform)buttons[currentActions.IndexOf("Play")].transform;
            play.anchorMin = new Vector2(tall ? .60f : .13f, tall ? .08f : .025f);
            play.anchorMax = new Vector2(tall ? .96f : .87f, tall ? .34f : .145f);
        }

        private static void SetRegionAnchors(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (!rect) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private RectTransform HomePanel(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = Region(parent, name, min, max);
            var chrome = Region(rect, "Angular panel surface", Vector2.zero, Vector2.one);
            chrome.gameObject.AddComponent<CanvasRenderer>();
            chrome.gameObject.AddComponent<HudChromeGraphic>().Configure(false, highContrast, false, true);
            return rect;
        }

        private Text HomeText(Transform parent, string name, string value, Vector2 min, Vector2 max,
            int size, Color tint, TextAnchor anchor, bool bold)
        {
            var label = Label(Region(parent, name, min, max), value, size, tint, anchor, bold);
            FitText(label, Mathf.Min(size, 17), size);
            return label;
        }

        private RectTransform PlaceHomeAction(string action, Transform parent, Vector2 min, Vector2 max, int size, bool gold)
        {
            int index = currentActions.IndexOf(action);
            var button = buttons[index];
            var rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(4, 4);
            rect.offsetMax = new Vector2(-4, -4);
            var label = menuCaptions[index];
            label.alignment = gold ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            FitText(label, 17, size);
            label.rectTransform.offsetMin = new Vector2(gold ? 16 : 18, 4);
            label.rectTransform.offsetMax = new Vector2(gold ? -16 : -30, -4);
            var arrow = rect.Find("Arrow");
            if (arrow != null) arrow.gameObject.SetActive(!gold);
            var accent = rect.Find("Accent");
            if (accent != null) accent.gameObject.SetActive(!gold);
            if (button is HudActionButton styled) styled.SetGold(gold);
            return rect;
        }

        private bool ClearHomeShowcase()
        {
            if (homeShowcase == null) return false;
            if (homePreview != null) homePreview.texture = null;
            homePreview = null;
            foreach (var decoration in homeButtonDecorations)
                if (decoration != null)
                {
                    decoration.SetActive(false);
                    Destroy(decoration);
                }
            homeButtonDecorations.Clear();
            for (int i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                if (button == null) continue;
                var rect = (RectTransform)button.transform;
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
            homeShowcase.gameObject.SetActive(false);
            Destroy(homeShowcase.gameObject);
            homeShowcase = null;
            menuShell.gameObject.SetActive(true);
            ConfigureMenuNavigation();
            return true;
        }

        private void ConfigureHomeNavigation()
        {
            if (homeShowcase == null) return;
            Canvas.ForceUpdateCanvases();
            foreach (var button in buttons)
            {
                var nav = new Navigation { mode = button.IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (button.IsInteractable())
                {
                    nav.selectOnLeft = NearestHomeAction(button, Vector2.left);
                    nav.selectOnRight = NearestHomeAction(button, Vector2.right);
                    nav.selectOnUp = NearestHomeAction(button, Vector2.up);
                    nav.selectOnDown = NearestHomeAction(button, Vector2.down);
                    // Keep the established native menu contract: Play starts
                    // selected and Down reaches Practice, even in the dashboard.
                    if (currentActions.IndexOf("Play") == buttons.IndexOf(button))
                        nav.selectOnDown = EnabledAt(currentActions.IndexOf("Practice")) ?? nav.selectOnDown;
                }
                button.navigation = nav;
            }
        }

        private Button NearestHomeAction(Button source, Vector2 direction)
        {
            var origin = (RectTransform)source.transform;
            Vector2 start = origin.TransformPoint(origin.rect.center);
            float bestScore = float.PositiveInfinity;
            Button best = null;
            foreach (var candidate in buttons)
            {
                if (candidate == source || !candidate.IsInteractable() || !candidate.isActiveAndEnabled) continue;
                var rect = (RectTransform)candidate.transform;
                Vector2 delta = (Vector2)rect.TransformPoint(rect.rect.center) - start;
                float along = Vector2.Dot(delta, direction);
                if (along <= 1f) continue;
                float across = Mathf.Abs(Vector2.Dot(delta, new Vector2(-direction.y, direction.x)));
                float score = along + across * 3f + across * across / Mathf.Max(1f, along);
                if (score < bestScore) { bestScore = score; best = candidate; }
            }
            return best;
        }

        private void AddChrome(RectTransform parent, bool compact)
        {
            var region = Region(parent, "Angular chrome", Vector2.zero, Vector2.one);
            region.gameObject.AddComponent<CanvasRenderer>();
            region.gameObject.AddComponent<HudChromeGraphic>().Configure(compact, highContrast, false);
        }

        // These noninteractive dividers group the existing settings actions,
        // without introducing tabs with hidden/inert controls or new labels.
        private void AddSettingsHeading(string action)
        {
            string heading = action == "Volume +" ? "01   /   AUDIO MIX" :
                action == "Change difficulty" ? "02   /   GAMEPLAY & DISPLAY" :
                action == "Accessibility" ? "03   /   ACCESSIBILITY & INPUT" : null;
            if (heading == null) return;
            var row = Region(content, "Settings section", Vector2.zero, Vector2.one);
            var size = row.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 36;
            Image(row, Panel, false);
            HomeText(row, "Section heading", heading, new Vector2(.015f, 0), Vector2.one,
                21, Cyan, TextAnchor.MiddleLeft, true);
            AddChrome(row, true);
            settingsHeadings.Add(row.gameObject);
        }

        private void ClearSettingsHeadings()
        {
            foreach (var heading in settingsHeadings)
                if (heading != null)
                {
                    heading.SetActive(false);
                    Destroy(heading);
                }
            settingsHeadings.Clear();
        }
    }

    /// <summary>
    /// Original procedural geometric esports chrome. Non-interactive, no textures or
    /// copyrighted marks, static mesh rebuilt only with dimensions/contrast changes.
    /// </summary>
    internal sealed class HudChromeGraphic : MaskableGraphic
    {
        private bool compact, contrast, stadium, filled;

        public void Configure(bool small, bool highContrast, bool isStadium, bool fillPanel = false)
        {
            compact = small;
            contrast = highContrast;
            stadium = isStadium;
            filled = fillPanel;
            raycastTarget = false;
            SetVerticesDirty();
        }

        public void SetContrast(bool value)
        {
            if (contrast == value) return;
            contrast = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width < 8 || r.height < 8) return;
            if (stadium) { DrawStadium(mesh, r); return; }
            float cut = Mathf.Min(compact ? 13f : 27f, Mathf.Min(r.width, r.height) * .22f);
            float x0 = r.xMin + 1f, x1 = r.xMax - 1f, y0 = r.yMin + 1f, y1 = r.yMax - 1f;
            Color32 edge = contrast ? new Color32(102, 200, 237, 255) : new Color32(40, 115, 182, 205);
            Color32 glow = contrast ? new Color32(153, 238, 255, 255) : new Color32(73, 221, 255, 255);
            float width = compact ? 1.4f : 2f;
            Vector2 a = new Vector2(x0 + cut, y1), b = new Vector2(x1, y1);
            Vector2 c = new Vector2(x1, y0 + cut), d = new Vector2(x1 - cut, y0);
            Vector2 e = new Vector2(x0, y0), f = new Vector2(x0, y1 - cut);
            if (filled)
            {
                Color32 upper = contrast ? new Color32(5, 13, 24, 255) : new Color32(14, 37, 67, 231);
                Color32 lower = contrast ? new Color32(2, 6, 12, 255) : new Color32(5, 17, 34, 225);
                int start = mesh.currentVertCount;
                mesh.AddVert(r.center, lower, Vector2.zero);
                mesh.AddVert(a, upper, Vector2.zero);
                mesh.AddVert(b, upper, Vector2.zero);
                mesh.AddVert(c, lower, Vector2.zero);
                mesh.AddVert(d, lower, Vector2.zero);
                mesh.AddVert(e, lower, Vector2.zero);
                mesh.AddVert(f, upper, Vector2.zero);
                for (int i = 0; i < 6; i++)
                    mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 6);
            }
            Stroke(mesh, a, b, width, edge);
            Stroke(mesh, b, c, width, edge);
            Stroke(mesh, c, d, width, glow);
            Stroke(mesh, d, e, width, edge);
            Stroke(mesh, e, f, width, edge);
            Stroke(mesh, f, a, width + 1f, glow);
            float segment = Mathf.Min(r.width * .2f, compact ? 48f : 110f);
            Stroke(mesh, a + Vector2.right * 2f, a + Vector2.right * segment, width + 1.2f, glow);
            Stroke(mesh, d - Vector2.right * segment, d, width + .5f, glow);
            if (!compact)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = x1 - 18f - i * 12f;
                    Stroke(mesh, new Vector2(x - 7f, y1 - 9f), new Vector2(x, y1 - 2f), 2.5f, glow);
                }
            }
        }

        private void DrawStadium(VertexHelper mesh, Rect r)
        {
            Color32 bottom = contrast ? new Color32(2, 6, 14, 255) : new Color32(3, 10, 24, 255);
            Color32 top = contrast ? new Color32(4, 15, 29, 255) : new Color32(12, 29, 53, 255);
            Quad(mesh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax),
                new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin), bottom, top, top, bottom);
            Vector2 center = new Vector2(r.center.x, r.yMin + r.height * .38f);
            Color32 line = contrast ? new Color32(20, 77, 108, 200) : new Color32(19, 117, 189, 160);
            Color32 bright = contrast ? new Color32(29, 107, 140, 210) : new Color32(30, 164, 239, 200);
            // A restrained original architectural grid, behind every live
            // control and preview. Static even when reduced motion is enabled.
            Color32 grid = contrast ? new Color32(18, 48, 64, 120) : new Color32(25, 62, 95, 100);
            for (int i = 1; i < 12; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, i / 12f);
                Stroke(mesh, new Vector2(x, r.yMin), new Vector2(x, r.yMax), .75f, grid);
            }
            for (int i = 1; i < 7; i++)
            {
                float y = Mathf.Lerp(r.yMin, r.yMax, i / 7f);
                Stroke(mesh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), .75f, grid);
            }
            for (int ring = 0; ring < 5; ring++)
            {
                float rx = r.width * (.18f + ring * .085f), ry = r.height * (.065f + ring * .035f);
                for (int i = 0; i < 96; i++)
                {
                    if (i % 12 >= 10) continue;
                    float a = i * Mathf.PI * 2f / 96f, b = (i + 1) * Mathf.PI * 2f / 96f;
                    Vector2 p = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                    Vector2 q = center + new Vector2(Mathf.Cos(b) * rx, Mathf.Sin(b) * ry);
                    Stroke(mesh, p, q, ring == 3 ? 3f : 1.5f, ring == 3 ? bright : line);
                }
            }
            // Abstract tier accents and perspective floor lines, not a second game arena.
            for (int i = 0; i <= 12; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, i / 12f);
                Stroke(mesh, new Vector2(x, r.yMin), new Vector2(Mathf.Lerp(x, center.x, .78f), center.y), 1f, line);
            }
            for (int i = 1; i <= 5; i++)
            {
                float y = r.yMin + r.height * i * .055f;
                Stroke(mesh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), 1f, line);
            }
        }

        private static void Stroke(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color32 color)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < .001f) return;
            Vector2 side = new Vector2(-delta.y, delta.x).normalized * width * .5f;
            Quad(mesh, a - side, a + side, b + side, b - side, color, color, color, color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, ca, Vector2.zero);
            mesh.AddVert(b, cb, Vector2.zero);
            mesh.AddVert(c, cc, Vector2.zero);
            mesh.AddVert(d, cd, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
