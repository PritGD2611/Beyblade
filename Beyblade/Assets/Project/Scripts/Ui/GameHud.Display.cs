using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeybladeCombat
{
    public sealed partial class GameHud
    {
        static readonly string[] DisplayStepperNames =
        {
            "Display mode", "Resolution", "Refresh rate", "Monitor", "VSync", "FPS cap", "Camera framing"
        };
        readonly List<RectTransform> displayStepperRows = new List<RectTransform>();
        readonly List<Text> displayStepperValues = new List<Text>();
        RectTransform displayConfirmation, displayConfirmationPanel;
        Text displayConfirmationText;
        Button displayKeepButton, displayRevertButton;
        GameObject displayPreviousSelection;

        public bool IsDisplaySettingsMenu => screen == Screen.Menu && currentTitle == "Display settings";
        public bool DisplayConfirmationVisible => displayConfirmation != null && displayConfirmation.gameObject.activeSelf;

        /// <summary>Updates the graphics card on the main settings dashboard without rebuilding controls.</summary>
        public void RefreshSettingsDisplaySummary(string summary)
        {
            if (screen != Screen.Menu || currentTitle != "Settings" || !settingsShowcase || settingsCards.Count < 2)
                return;
            var label = settingsCards[1].Summary;
            if (!label || label.text == summary) return;
            SetText(label, summary);
            LayoutSettingsShowcase();
        }

        /// <summary>Groups stable action buttons into left/right selectors without rebuilding focus on changes.</summary>
        public void ShowDisplaySteppers()
        {
            if (!IsDisplaySettingsMenu || buttons.Count != DisplayStepperNames.Length * 2 + 3) return;
            ClearDisplayStepperLayout();
            for (int i = 0; i < DisplayStepperNames.Length; i++)
            {
                string name = DisplayStepperNames[i];
                int left = i * 2, right = left + 1;
                var row = Region(content, name + " stepper", Vector2.zero, Vector2.one);
                var layout = row.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = layout.preferredHeight = 86f;
                Image(row, Panel, false);
                row.SetSiblingIndex(buttons[left].transform.GetSiblingIndex());
                displayStepperRows.Add(row);

                var value = Label(Region(row, name + " value", new Vector2(.27f, 0),
                    new Vector2(.73f, 1), new Vector2(5, 4), new Vector2(-5, -4)),
                    name, 23, Ink, TextAnchor.MiddleCenter, true);
                // Keep the value readable; allocate vertical space for wrapped
                // status/reason text instead of squeezing a fixed-height row.
                value.resizeTextForBestFit = false;
                displayStepperValues.Add(value);
                PlaceDisplayStepperButton(left, row, false);
                PlaceDisplayStepperButton(right, row, true);
            }
            ConfigureDisplayStepperNavigation();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            RestoreMenuActionFocus("Display mode -");
        }

        void PlaceDisplayStepperButton(int index, RectTransform row, bool right)
        {
            var rect = (RectTransform)buttons[index].transform;
            rect.SetParent(row, false);
            rect.anchorMin = new Vector2(right ? .73f : 0, 0);
            rect.anchorMax = new Vector2(right ? 1 : .27f, 1);
            rect.offsetMin = new Vector2(3, 4);
            rect.offsetMax = new Vector2(-3, -4);
            var caption = menuCaptions[index];
            caption.alignment = TextAnchor.MiddleCenter;
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = new Vector2(6, 4);
            caption.rectTransform.offsetMax = new Vector2(-6, -4);
            FitText(caption, 16, 23);
            var arrow = rect.Find("Arrow");
            if (arrow) arrow.gameObject.SetActive(false);
        }

        /// <summary>Refreshes the current engine readback and draft values in place.</summary>
        public void UpdateDisplaySteppers(string body, string[] values, bool[] enabled, string[] reasons,
            bool applyEnabled, bool resetEnabled)
        {
            if (!IsDisplaySettingsMenu || displayStepperRows.Count != DisplayStepperNames.Length) return;
            if (currentBody != body)
            {
                currentBody = body;
                SetText(menuBody, body);
                LayoutRebuilder.MarkLayoutForRebuild(content);
            }

            var events = EventSystem.current;
            GameObject selected = events ? events.currentSelectedGameObject : null;
            for (int i = 0; i < displayStepperRows.Count; i++)
            {
                SetText(displayStepperValues[i], DisplayStepperNames[i] + "\n" + values[i] +
                    (enabled[i] ? "" : "\n" + reasons[i]));
                for (int j = 0; j < 2; j++)
                {
                    int index = i * 2 + j;
                    buttons[index].interactable = enabled[i];
                    menuReasons[index].gameObject.SetActive(false);
                }
            }
            int apply = DisplayStepperNames.Length * 2;
            buttons[apply].interactable = applyEnabled;
            buttons[apply + 1].interactable = resetEnabled;
            LayoutDisplaySteppers();
            ConfigureDisplayStepperNavigation();

            // Restore the nearest enabled action when a selected stepper becomes unavailable.
            if (!DisplayConfirmationVisible && events &&
                (selected == null || (selected.transform.IsChildOf(menu) && !IsUsableMenuSelection(selected))))
            {
                int old = buttons.FindIndex(button => button.gameObject == selected);
                var target = FindEnabled(Mathf.Max(0, old), buttons.Count, 1) ??
                    FindEnabled(Mathf.Max(0, old - 1), -1, -1);
                events.SetSelectedGameObject(target ? target.gameObject : null);
                lastSelection = null;
            }
        }

        // Called on value changes and viewport/accessibility scale changes.
        // Measure the actual wrapped text in the current logical geometry.
        void LayoutDisplaySteppers()
        {
            if (displayStepperRows.Count == 0) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            bool changed = false;
            var generator = new TextGenerator();
            for (int i = 0; i < displayStepperRows.Count; i++)
            {
                var row = displayStepperRows[i];
                var layout = row.GetComponent<LayoutElement>();
                float height = 86f;
                for (int column = 0; column < 3; column++)
                {
                    var label = column == 0 ? displayStepperValues[i] : menuCaptions[i * 2 + column - 1];
                    float width = label.rectTransform.rect.width;
                    if (width <= 1f) continue;
                    var settings = label.GetGenerationSettings(new Vector2(width, 0f));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = label.resizeTextForBestFit ? label.resizeTextMaxSize : label.fontSize;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    float required = generator.GetPreferredHeight(label.text, settings) /
                        Mathf.Max(.001f, settings.scaleFactor);
                    height = Mathf.Max(height, Mathf.Ceil(required + 16f));
                }
                if (Mathf.Abs(layout.preferredHeight - height) < .5f) continue;
                layout.minHeight = layout.preferredHeight = height;
                changed = true;
            }
            if (changed)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                LayoutRebuilder.MarkLayoutForRebuild(content);
                lastSelection = null;
            }
        }

        void ConfigureDisplayStepperNavigation()
        {
            if (displayStepperRows.Count == 0) return;
            int pairs = displayStepperRows.Count * 2;
            for (int i = 0; i < buttons.Count; i++)
            {
                var nav = new Navigation { mode = buttons[i].IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (buttons[i].IsInteractable())
                {
                    if (i < pairs)
                    {
                        int row = i / 2, col = i % 2;
                        nav.selectOnLeft = col == 1 ? EnabledAt(i - 1) : null;
                        nav.selectOnRight = col == 0 ? EnabledAt(i + 1) : null;
                        for (int r = row - 1; r >= 0 && nav.selectOnUp == null; r--)
                            nav.selectOnUp = EnabledAt(r * 2 + col) ?? EnabledAt(r * 2 + 1 - col);
                        for (int r = row + 1; r < displayStepperRows.Count && nav.selectOnDown == null; r++)
                            nav.selectOnDown = EnabledAt(r * 2 + col) ?? EnabledAt(r * 2 + 1 - col);
                        if (nav.selectOnDown == null) nav.selectOnDown = FindEnabled(pairs, buttons.Count, 1);
                    }
                    else
                    {
                        nav.selectOnUp = FindEnabled(i - 1, -1, -1);
                        nav.selectOnDown = FindEnabled(i + 1, buttons.Count, 1);
                    }
                }
                buttons[i].navigation = nav;
            }
        }

        // Called before Show/Switch clears its existing action buttons.
        void ClearDisplayStepperLayout()
        {
            if (displayStepperRows.Count == 0) return;
            foreach (var row in displayStepperRows)
            {
                if (!row) continue;
                foreach (var button in buttons)
                    if (button && button.transform.parent == row)
                        button.transform.SetParent(content, false);
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            displayStepperRows.Clear();
            displayStepperValues.Clear();
        }

        /// <summary>Global confirmation overlay; deliberately independent of the current gameplay screen.</summary>
        public void ShowDisplayConfirmation(int seconds)
        {
            Initialize(dispatch);
            if (!DisplayConfirmationVisible)
            {
                var events = EventSystem.current;
                displayPreviousSelection = events ? events.currentSelectedGameObject : null;
                displayConfirmation = Region(overlay.transform, "Display confirmation", Vector2.zero, Vector2.one);
                Image(displayConfirmation, new Color32(2, 5, 12, 222), true);
                displayConfirmationPanel = HomePanel(displayConfirmation, "Keep or revert panel", new Vector2(.5f, .5f), new Vector2(.5f, .5f));
                var heading = Label(Region(displayConfirmationPanel, "Display confirmation heading",
                    new Vector2(.06f, .66f), new Vector2(.94f, .94f)), "Keep these settings?", 38, Cyan, TextAnchor.MiddleCenter, true);
                FitText(heading, 20, 38);
                displayConfirmationText = Label(Region(displayConfirmationPanel, "Display countdown",
                    new Vector2(.06f, .36f), new Vector2(.94f, .65f)), "", 26, Ink, TextAnchor.MiddleCenter);
                FitText(displayConfirmationText, 16, 26);
                displayKeepButton = CreateLiveButton(Region(displayConfirmationPanel, "Keep display",
                    new Vector2(.06f, .08f), new Vector2(.48f, .31f)), "Keep", "Keep", true);
                displayRevertButton = CreateLiveButton(Region(displayConfirmationPanel, "Revert display",
                    new Vector2(.52f, .08f), new Vector2(.94f, .31f)), "Revert", "Revert", false);
                displayKeepButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnRight = displayRevertButton,
                    selectOnDown = displayRevertButton, selectOnUp = displayRevertButton
                };
                displayRevertButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnLeft = displayKeepButton,
                    selectOnDown = displayKeepButton, selectOnUp = displayKeepButton
                };
                if (events) events.SetSelectedGameObject(displayRevertButton.gameObject);
            }
            SetText(displayConfirmationText, $"Reverting in {Mathf.Max(0, seconds)} s\nChoose Keep to confirm. Escape reverts.");
            MaintainDisplayConfirmationFocus();
        }

        public void MaintainDisplayConfirmationFocus()
        {
            if (!DisplayConfirmationVisible) return;
            // The panel follows the real safe area, while the shield covers the whole canvas.
            var safe = UnityEngine.Screen.safeArea;
            float width = Mathf.Max(1, UnityEngine.Screen.width), height = Mathf.Max(1, UnityEngine.Screen.height);
            var center = new Vector2(safe.center.x / width, safe.center.y / height);
            if (safe.width <= 0 || safe.height <= 0) center = new Vector2(.5f, .5f);
            var rootSize = displayConfirmation.rect.size;
            var panelSize = new Vector2(
                Mathf.Min(850f, rootSize.x * Mathf.Clamp01(safe.width / width) * .90f),
                Mathf.Min(330f, rootSize.y * Mathf.Clamp01(safe.height / height) * .84f));
            if (panelSize.x <= 0 || panelSize.y <= 0)
                panelSize = new Vector2(Mathf.Min(850, rootSize.x * .9f), Mathf.Min(330, rootSize.y * .84f));
            displayConfirmationPanel.anchorMin = displayConfirmationPanel.anchorMax = center;
            displayConfirmationPanel.anchoredPosition = Vector2.zero;
            displayConfirmationPanel.sizeDelta = panelSize;
            if (displayConfirmation.GetSiblingIndex() != displayConfirmation.parent.childCount - 1)
                displayConfirmation.SetAsLastSibling();
            var events = EventSystem.current;
            if (events && events.currentSelectedGameObject != displayKeepButton.gameObject &&
                events.currentSelectedGameObject != displayRevertButton.gameObject)
                events.SetSelectedGameObject(displayRevertButton.gameObject);
        }

        public void HideDisplayConfirmation()
        {
            if (!displayConfirmation) return;
            var events = EventSystem.current;
            displayConfirmation.gameObject.SetActive(false);
            Destroy(displayConfirmation.gameObject);
            displayConfirmation = null;
            displayConfirmationPanel = null;
            displayConfirmationText = null;
            displayKeepButton = displayRevertButton = null;
            if (events)
            {
                var previous = displayPreviousSelection;
                var button = previous ? previous.GetComponent<Button>() : null;
                if (button && button.isActiveAndEnabled && button.IsInteractable()) events.SetSelectedGameObject(previous);
                else if (screen == Screen.Menu)
                {
                    var target = FindEnabled(0, buttons.Count, 1);
                    events.SetSelectedGameObject(target ? target.gameObject : null);
                }
                else events.SetSelectedGameObject(null);
            }
            displayPreviousSelection = null;
            lastSelection = null;
        }
    }
}
