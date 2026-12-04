using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        private RectTransform settingsShowcase;
        private LayoutElement settingsLayout;
        private readonly List<SettingsCard> settingsCards = new List<SettingsCard>();
        private readonly List<int> settingsOrder = new List<int>();
        private int settingsReturnIndex = -1;
        private static readonly string[][] SettingsActions =
        {
            new[] { "Volume +", "Volume -", "Music +", "Music -", "SFX +", "SFX -" },
            new[] { "Change difficulty", "Cycle graphics quality", "Display settings", "Toggle camera shake", "Toggle camera mode", "VFX quality" },
            new[] { "Accessibility" },
            new[] { "Keyboard controls", "How to play" }
        };
        private static readonly string[] SettingsTitles =
        {
            "01  /  AUDIO MIX", "02  /  GRAPHICS & GAMEPLAY", "03  /  ACCESSIBILITY", "04  /  KEYBOARD CONTROLS"
        };
        private sealed class SettingsCard
        {
            public RectTransform Rect;
            public Text Summary;
            public readonly List<int> Indices = new List<int>();
            public float SummaryHeight, Height, RowHeight;
            public int Columns;
        }

        /// <summary>
        /// Opt-in dashboard for the existing settings actions, after Show.
        /// The four summaries come from real coordinator state; all original
        /// controls remain available and dispatch their exact original strings.
        /// </summary>
        public void ShowSettingsShowcase(string graphics, string audio, string accessibility, string controls)
        {
            Initialize(dispatch);
            if (screen != Screen.Menu || currentTitle != "Settings") return;
            int expected = 1;
            foreach (var group in SettingsActions)
            {
                expected += group.Length;
                foreach (string action in group)
                    if (!currentActions.Contains(action)) return;
            }
            if (currentActions.Count != expected || !currentActions.Contains("Main menu")) return;

            ClearSettingsShowcase();
            ClearHomeShowcase();
            ClearMenuExtras();
            ClearPreview();
            if (actionsPinned) SetActionsPinned(false);
            ClearSettingsHeadings();
            menuBody.gameObject.SetActive(false);
            settingsShowcase = Region(content, "Settings dashboard", Vector2.zero, Vector2.one);
            settingsLayout = settingsShowcase.gameObject.AddComponent<LayoutElement>();
            string[] summaries = { audio, graphics, accessibility, controls };
            for (int i = 0; i < SettingsActions.Length; i++)
            {
                var card = new SettingsCard();
                card.Rect = HomePanel(settingsShowcase, "Settings card " + i, Vector2.zero, Vector2.one);
                var heading = HomeText(card.Rect, "Settings category", SettingsTitles[i], new Vector2(0, 1), Vector2.one,
                    27, Cyan, TextAnchor.MiddleLeft, true);
                heading.rectTransform.offsetMin = new Vector2(18, -47);
                heading.rectTransform.offsetMax = new Vector2(-18, -7);
                var summaryRect = Region(card.Rect, "Current setting values", new Vector2(0, 1), Vector2.one,
                    new Vector2(18, -130), new Vector2(-18, -50));
                card.Summary = Label(summaryRect, summaries[i] ?? string.Empty, 23, Ink, TextAnchor.UpperLeft);
                card.Summary.verticalOverflow = VerticalWrapMode.Overflow;
                card.Summary.lineSpacing = 1.13f;
                foreach (string action in SettingsActions[i])
                {
                    int index = currentActions.IndexOf(action);
                    card.Indices.Add(index);
                    settingsOrder.Add(index);
                    var rect = (RectTransform)buttons[index].transform;
                    rect.SetParent(card.Rect, false);
                    menuCaptions[index].alignment = TextAnchor.MiddleLeft;
                }
                settingsCards.Add(card);
            }
            settingsReturnIndex = currentActions.IndexOf("Main menu");
            settingsOrder.Add(settingsReturnIndex);
            actionDock.gameObject.SetActive(true);
            var back = (RectTransform)buttons[settingsReturnIndex].transform;
            back.SetParent(actionDock, false);
            back.anchorMin = new Vector2(.65f, 0);
            back.anchorMax = Vector2.one;
            back.offsetMin = back.offsetMax = Vector2.zero;
            SetText(menuFooter, "SYSTEM CONFIGURATION   •   PgUp / PgDn: read   •   Arrows: select");
            RestoreMenuShell();
            LayoutSettingsShowcase();
            if (EventSystem.current != null)
            {
                var first = FindEnabled(0, buttons.Count, 1);
                EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
            }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            lastSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        }

        private void LayoutSettingsShowcase()
        {
            if (settingsShowcase == null) return;
            float backHeight = buttons[settingsReturnIndex].IsInteractable() ? 54f : 96f;
            actionDock.offsetMax = new Vector2(-44, 60 + backHeight);
            scrollRegion.offsetMin = new Vector2(44, 72 + backHeight);
            Canvas.ForceUpdateCanvases();
            const float gap = 12f;
            float width = Mathf.Max(1f, viewport.rect.width - 6f);
            int columns = width >= 990f ? 2 : 1;
            float cardWidth = (width - gap * (columns - 1)) / columns;

            // Measure real wrapped values at the final card width. The summary
            // grows, never disappears behind the buttons. Disabled rows reserve
            // the same explanation space as the ordinary menu.
            for (int i = 0; i < settingsCards.Count; i++)
            {
                var card = settingsCards[i];
                var rect = card.Rect;
                rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 1);
                rect.sizeDelta = new Vector2(cardWidth, 300f);
                card.Columns = cardWidth >= 470f && card.Indices.Count > 1 ? 2 : 1;
                // At enlarged HUD scale a two-column caption may wrap. Reserve
                // two full lines plus the caption's eight-unit vertical inset.
                // Keep the existing card/column breakpoints and font sizes.
                card.RowHeight = card.Columns == 2 && hudScale > 1.01f ? 84f : 54f;
                foreach (int index in card.Indices)
                    if (!buttons[index].IsInteractable()) card.RowHeight = 96f;
            }
            Canvas.ForceUpdateCanvases();
            foreach (var card in settingsCards)
            {
                card.SummaryHeight = Mathf.Max(42f, card.Summary.preferredHeight + 10f);
                card.Summary.rectTransform.offsetMin = new Vector2(18, -50f - card.SummaryHeight);
                card.Summary.rectTransform.offsetMax = new Vector2(-18, -50f);
                int rows = (card.Indices.Count + card.Columns - 1) / card.Columns;
                card.Height = 50f + card.SummaryHeight + rows * card.RowHeight + Mathf.Max(0, rows - 1) * 6f + 14f;
            }
            // Pack independent column stacks by their actual content height.
            // Equal-height grid rows left a large blank region below Audio and
            // forced the final keyboard controls offscreen even when space existed.
            float leftHeight = 0f, rightHeight = 0f;
            foreach (var card in settingsCards)
            {
                int col = columns == 2 && rightHeight < leftHeight ? 1 : 0;
                float y = col == 0 ? leftHeight : rightHeight;
                card.Rect.anchoredPosition = new Vector2(col * (cardWidth + gap), -y);
                card.Rect.sizeDelta = new Vector2(cardWidth, card.Height);
                for (int i = 0; i < card.Indices.Count; i++)
                {
                    int index = card.Indices[i];
                    int row = i / card.Columns, cell = i % card.Columns;
                    float top = 50f + card.SummaryHeight + row * (card.RowHeight + 6f);
                    var rect = (RectTransform)buttons[index].transform;
                    rect.anchorMin = new Vector2(cell / (float)card.Columns, 1);
                    rect.anchorMax = new Vector2((cell + 1f) / card.Columns, 1);
                    rect.offsetMin = new Vector2(cell == 0 ? 14f : 4f, -top - card.RowHeight);
                    rect.offsetMax = new Vector2(cell == card.Columns - 1 ? -14f : -4f, -top);
                }
                if (col == 0) leftHeight += card.Height + gap;
                else rightHeight += card.Height + gap;
            }
            settingsLayout.minHeight = settingsLayout.preferredHeight = Mathf.Max(0, Mathf.Max(leftHeight, rightHeight) - gap);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            ConfigureSettingsNavigation();
            Canvas.ForceUpdateCanvases();
            lastSelection = null;
        }

        private void ConfigureSettingsNavigation()
        {
            for (int i = 0; i < settingsOrder.Count; i++)
            {
                var button = buttons[settingsOrder[i]];
                var nav = new Navigation { mode = button.IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (button.IsInteractable())
                {
                    // Logical traversal always reaches every action even when
                    // the card is clipped by the viewport. Left/right also step
                    // through the paired decrement/increment controls.
                    for (int j = i - 1; j >= 0; j--)
                        if (EnabledAt(settingsOrder[j]) != null) { nav.selectOnUp = EnabledAt(settingsOrder[j]); break; }
                    for (int j = i + 1; j < settingsOrder.Count; j++)
                        if (EnabledAt(settingsOrder[j]) != null) { nav.selectOnDown = EnabledAt(settingsOrder[j]); break; }
                    nav.selectOnLeft = nav.selectOnUp;
                    nav.selectOnRight = nav.selectOnDown;
                }
                button.navigation = nav;
            }
        }

        private bool ClearSettingsShowcase()
        {
            if (settingsShowcase == null) return false;
            // Reparent original instances before destroying the card hierarchy.
            foreach (var button in buttons)
            {
                if (button == null) continue;
                var rect = (RectTransform)button.transform;
                rect.SetParent(content, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            settingsShowcase.gameObject.SetActive(false);
            Destroy(settingsShowcase.gameObject);
            settingsShowcase = null;
            settingsLayout = null;
            settingsCards.Clear();
            settingsOrder.Clear();
            settingsReturnIndex = -1;
            menuBody.gameObject.SetActive(!string.IsNullOrWhiteSpace(currentBody));
            actionDock.gameObject.SetActive(false);
            actionDock.offsetMax = new Vector2(-44, 60);
            scrollRegion.offsetMin = new Vector2(44, 60);
            RestoreMenuShell();
            ConfigureMenuNavigation();
            return true;
        }

        // Shop uses the coordinator's existing exact display-name/price lines.
        // Keep the unmodified original body as a scrollable reference, while
        // placing the balance and actionable priced items first.
        private bool shopLayoutActive;
        private Text shopSummary;
        private readonly Dictionary<int, Text> shopPrices = new Dictionary<int, Text>();

        private void EnableShopLayout()
        {
            int count = currentActions.Count;
            if (count < 2 || currentActions[count - 2] != "Inventory" ||
                currentActions[count - 1] != "Main menu") return;
            for (int i = 0; i < count - 2; i++)
                if (!currentActions[i].StartsWith("Inspect: ", System.StringComparison.Ordinal)) return;

            shopLayoutActive = true;
            var lines = (currentBody ?? "").Split('\n');
            var matched = new HashSet<int>();
            for (int i = 0; i < count - 2; i++)
            {
                string name = currentActions[i].Substring("Inspect: ".Length);
                string prefix = name + " — ";
                for (int j = 0; j < lines.Length; j++)
                {
                    if (!lines[j].StartsWith(prefix, System.StringComparison.Ordinal)) continue;
                    string price = lines[j].Substring(prefix.Length);
                    // Unknown or changed source formats remain in the full body;
                    // never guess a price or fabricate availability.
                    if (string.IsNullOrWhiteSpace(price)) break;
                    matched.Add(j);
                    var rect = (RectTransform)buttons[i].transform;
                    var label = Label(Region(rect, "Actual shop price", new Vector2(.63f, 0),
                        Vector2.one, new Vector2(4, 4), new Vector2(-44, -4)),
                        price, 21, Ink, TextAnchor.MiddleRight, true);
                    FitText(label, 16, 21);
                    shopPrices.Add(i, label);
                    menuCaptions[i].rectTransform.anchorMax = new Vector2(.63f, 1);
                    menuCaptions[i].rectTransform.offsetMax = new Vector2(-4, -4);
                    break;
                }
            }
            var summaryLines = new List<string>();
            for (int i = 0; i < lines.Length; i++)
                if (!matched.Contains(i) && !string.IsNullOrWhiteSpace(lines[i]))
                    summaryLines.Add(lines[i]);
            // Coordinator currently supplies balance, optional notice, then
            // priced items. Preserve unmatched text in the original body.
            var heading = Region(content, "Shop balance and notice", Vector2.zero, Vector2.one);
            shopSummary = Label(heading, string.Join("\n", summaryLines), 26, Ink, TextAnchor.UpperLeft);
            shopSummary.horizontalOverflow = HorizontalWrapMode.Wrap;
            shopSummary.verticalOverflow = VerticalWrapMode.Overflow;
            heading.SetAsFirstSibling();
            menuBody.transform.SetAsLastSibling();
            RestoreMenuShell();
            LayoutShopActions();
        }

        private void LayoutShopActions()
        {
            if (!shopLayoutActive) return;
            int count = buttons.Count;
            float height = buttons[count - 2].IsInteractable() && buttons[count - 1].IsInteractable() ? 62f : 102f;
            actionDock.gameObject.SetActive(true);
            actionDock.offsetMax = new Vector2(-44, 60 + height);
            scrollRegion.offsetMin = new Vector2(44, 72 + height);
            for (int i = count - 2; i < count; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                int col = i - count + 2;
                rect.SetParent(actionDock, false);
                rect.anchorMin = new Vector2(col * .5f, 0);
                rect.anchorMax = new Vector2((col + 1) * .5f, 1);
                rect.offsetMin = new Vector2(col == 0 ? 0 : 5, 0);
                rect.offsetMax = new Vector2(col == 0 ? -5 : 0, 0);
            }
            foreach (var pair in shopPrices)
            {
                bool enabled = buttons[pair.Key].IsInteractable();
                pair.Value.rectTransform.anchorMin = new Vector2(.63f, enabled ? 0 : .58f);
            }
            ConfigureShopNavigation();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        private void ConfigureShopNavigation()
        {
            int end = buttons.Count - 2;
            for (int i = 0; i < buttons.Count; i++)
            {
                var nav = new Navigation { mode = buttons[i].IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (buttons[i].IsInteractable())
                {
                    if (i < end)
                    {
                        nav.selectOnUp = FindEnabled(i - 1, -1, -1);
                        nav.selectOnDown = FindEnabled(i + 1, buttons.Count, 1);
                    }
                    else
                    {
                        nav.selectOnUp = FindEnabled(end - 1, -1, -1);
                        nav.selectOnLeft = i == end + 1 ? EnabledAt(end) : null;
                        nav.selectOnRight = i == end ? EnabledAt(end + 1) : null;
                        if (i == end) nav.selectOnDown = EnabledAt(end + 1);
                    }
                }
                buttons[i].navigation = nav;
            }
        }

        private bool ClearShopLayout()
        {
            if (!shopLayoutActive) return false;
            shopLayoutActive = false;
            if (shopSummary != null)
            {
                shopSummary.gameObject.SetActive(false);
                Destroy(shopSummary.gameObject);
                shopSummary = null;
            }
            foreach (var pair in shopPrices)
            {
                if (pair.Value != null)
                {
                    pair.Value.gameObject.SetActive(false);
                    Destroy(pair.Value.gameObject);
                }
                var caption = menuCaptions[pair.Key].rectTransform;
                caption.anchorMax = Vector2.one;
                caption.offsetMax = new Vector2(-42, -4);
            }
            shopPrices.Clear();
            for (int i = buttons.Count - 2; i < buttons.Count; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.SetParent(content, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            menuBody.transform.SetAsFirstSibling();
            actionDock.gameObject.SetActive(false);
            actionDock.offsetMax = new Vector2(-44, 60);
            scrollRegion.offsetMin = new Vector2(44, 60);
            RestoreMenuShell();
            ConfigureMenuNavigation();
            return true;
        }
    }
}
