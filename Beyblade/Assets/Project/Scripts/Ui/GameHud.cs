using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Runtime presentation for the coordinator. No scene assets or prefabs required.</summary>
    [DisallowMultipleComponent]
    public sealed partial class GameHud : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(229, 239, 250, 255);
        private static readonly Color Muted = new Color32(157, 181, 204, 255);
        private static readonly Color Panel = new Color32(15, 25, 40, 244);
        private static readonly Color Line = new Color32(43, 65, 87, 255);
        private static readonly Color Cyan = new Color32(69, 218, 239, 255);
        private static readonly Color Orange = new Color32(255, 172, 92, 255);
        private static readonly Color Dark = new Color32(8, 14, 24, 255);

        private enum Screen { None, Menu, Battle, Launch }
        private Screen screen;
        private Action<string> dispatch;
        private GameObject overlay;
        private RectTransform menu, menuSafe, battle, launch, viewport, content;
        private RectTransform menuShell, scrollRegion, actionDock, resultsGraph, preview;
        private Image menuBackdrop;
        private Button inspectArena, returnFromInspection;
        private bool arenaInspectionEnabled, inspectingArena, labNavigationEnabled;
        private Action<bool> inspectionChanged;
        private Text menuFooter;
        private GameObject inspectionPreviousSelection;
        private float inspectionScroll;
        private RectTransform labNavigation, labSummary;
        private ScrollRect labSummaryScroll;
        private Text labSummaryText;
        private readonly List<Button> labJumpButtons = new List<Button>();
        private static readonly string[] LabJumpLabels = { "Presets", "Loadouts", "Launch inputs", "Overview" };
        private static readonly string[] LabJumpTargets = { "Cycle preset slot", "Cycle lab arena", "Lab RPM +" };
        private bool actionsPinned, previewSide;
        private int pinnedActionCount;
        private ScrollRect scroll;
        private Text menuTitle, menuBody, battleStatus, elapsedText, launchStatus, chargeText, aimText;
        private RectTransform battleStatusBanner;
        private RectTransform matchClock;
        private RectTransform battleActionDock;
        private RectTransform tacticalPanel;
        private Text tacticalDirection, tacticalCost, tacticalControls, liveKeyboardHint;
        private Image tacticalMomentum;
        private RectTransform tacticalMomentumTrack;
        private readonly List<Outline> battleFocusOutlines = new List<Outline>();
        private int liveFocus = -1, tacticalFrame = -1, displayedCostMilliJ = -1, displayedDirection = -1;
        private RectTransform liveHintPanel;
        private readonly List<Button> battleButtons = new List<Button>();
        private readonly List<Text> battleButtonLabels = new List<Text>();
        private readonly List<string> battleActions = new List<string>();
        private readonly List<string> actionBuffer = new List<string>(5);
        private int displayedSeconds = -1, displayedCharge = -1, displayedAim = int.MinValue;
        private int statusLines = 1;
        private bool statusWrap;
        private const float LiveDockBottom = 40f;
        private int liveColumns = 1;
        private CanvasScaler canvasScaler;
        private float hudScale = 1f;
        private bool highContrast;
        private int lastWidth, lastHeight;
        private Rect lastSafeArea, centralSafeArea;
        private Button launchButton;
        private Text launchFeedback;
        private RectTransform powerMarker;
        private bool launchEnabled = true;
        private static readonly Color TargetGreen = new Color32(126, 247, 172, 255);
        private Meter chargeMeter;
        private RectTransform aimMarker;
        private FighterCard player, rival;
        private readonly List<BattleHudSurface> battleSurfaces = new List<BattleHudSurface>();
        private readonly List<BattleHudActionIcon> battleIcons = new List<BattleHudActionIcon>();
        private bool battleStaticMotion;
        private BattleHudProfile battleHudProfile;
        private Font font;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Text> menuCaptions = new List<Text>(), menuReasons = new List<Text>();
        private readonly List<string> currentActions = new List<string>();
        private string currentTitle, currentBody;
        private GameObject lastSelection;

        /// <summary>Creates the Canvas once and replaces the action receiver on subsequent calls.</summary>
        public void Initialize(Action<string> onAction)
        {
            dispatch = onAction;
            if (overlay != null) return;

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            overlay = new GameObject("Beyblade HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvasScaler = overlay.GetComponent<CanvasScaler>();
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            RefreshScale();
            EnsureEventSystem();

            RectTransform root = overlay.GetComponent<RectTransform>();
            BuildMenu(root);
            BuildBattle(root);
            BuildLaunch(root);
            menu.gameObject.SetActive(false);
            battle.gameObject.SetActive(false);
            launch.gameObject.SetActive(false);
        }

        /// <summary>Adjusts HUD size and contrast without replacing the current screen or its actions.</summary>
        public void SetAccessibility(float scale, bool contrast)
        {
            Initialize(dispatch);
            float requestedScale = Mathf.Clamp(float.IsNaN(scale) || float.IsInfinity(scale) ? 1f : scale, 1f, 1.25f);
            bool scaleChanged = !Mathf.Approximately(hudScale, requestedScale);
            bool sizeChanged = DisplayGeometryChanged();
            if (!scaleChanged && !sizeChanged && highContrast == contrast) return;
            hudScale = requestedScale;
            if (highContrast != contrast)
            {
                foreach (var graphic in overlay.GetComponentsInChildren<Graphic>(true))
                    if (graphic is Text || (graphic is Image && graphic.GetComponent<Button>() == null))
                        graphic.color = RemapContrast(graphic.color, contrast);
                foreach (var button in overlay.GetComponentsInChildren<HudActionButton>(true))
                    button.SetHighContrast(contrast);
                foreach (var chrome in overlay.GetComponentsInChildren<HudChromeGraphic>(true))
                    chrome.SetContrast(contrast);
                highContrast = contrast;
                RefreshMenuVisualAccessibility();
                RefreshBattlePolish();
            }
            if (scaleChanged || sizeChanged)
            {
                RefreshDisplayLayout();
            }
            Canvas.ForceUpdateCanvases();
        }

        private void RefreshScale()
        {
            lastWidth = Mathf.Max(1, UnityEngine.Screen.width);
            lastHeight = Mathf.Max(1, UnityEngine.Screen.height);
            lastSafeArea = UnityEngine.Screen.safeArea;
            Rect anchors = DisplayOptions.SafeAreaAnchors(lastSafeArea, lastWidth, lastHeight);
            var pixels = new Rect(anchors.x * lastWidth, anchors.y * lastHeight,
                anchors.width * lastWidth, anchors.height * lastHeight);
            centralSafeArea = DisplayOptions.CentralSafeArea(pixels, 2f);
            float width = centralSafeArea.width, height = centralSafeArea.height;
            // Keep type readable on smaller displays without exhausting the logical
            // height required by the scroll viewport and live action dock.
            float baseline = Mathf.Max(.75f, Mathf.Sqrt(width / 1920f * (height / 1080f)));
            float cap = Mathf.Min(width / 1000f, height / 720f);
            canvasScaler.scaleFactor = Mathf.Max(.01f, Mathf.Min(baseline * hudScale, cap));
            ApplySafeArea(menuSafe);
            ApplySafeArea(battle);
            ApplySafeArea(launch);
        }

        private bool DisplayGeometryChanged() => lastWidth != UnityEngine.Screen.width ||
            lastHeight != UnityEngine.Screen.height || lastSafeArea != UnityEngine.Screen.safeArea;

        private void ApplySafeArea(RectTransform root)
        {
            if (!root) return;
            Rect anchors = DisplayOptions.SafeAreaAnchors(centralSafeArea, lastWidth, lastHeight);
            root.anchorMin = anchors.min;
            root.anchorMax = anchors.max;
            root.offsetMin = root.offsetMax = Vector2.zero;
        }

        private void RefreshDisplayLayout()
        {
            RefreshScale();
            Canvas.ForceUpdateCanvases();
            if (preview == null) RestoreMenuShell();
            else LayoutPreview(true);
            Canvas.ForceUpdateCanvases();
            LayoutDisplaySteppers();
            if (screen == Screen.Battle) LayoutLiveActions();
            if (homeShowcase != null) { LayoutHomeShowcase(); ConfigureHomeNavigation(); }
            if (careerDashboard != null) { LayoutCareerDashboard(); ConfigureCareerNavigation(); }
            if (settingsShowcase != null) LayoutSettingsShowcase();
            else if (shopLayoutActive) LayoutShopActions();
            else if (actionsPinned) SetActionsPinned(true, pinnedActionCount);
            Canvas.ForceUpdateCanvases();
            lastSelection = null;
        }

        private static readonly Color[] StandardColors =
        {
            Ink, Muted, Panel, Line, Dark, new Color32(7, 13, 23, 218),
            new Color32(12, 20, 33, 255)
        };
        private static readonly Color[] ContrastColors =
        {
            new Color32(255, 255, 255, 255), new Color32(221, 231, 240, 255),
            new Color32(3, 5, 8, 255), new Color32(122, 145, 165, 255),
            new Color32(0, 0, 0, 255), new Color32(1, 2, 4, 255),
            new Color32(6, 9, 14, 255)
        };
        private static Color RemapContrast(Color color, bool contrast)
        {
            // Action buttons own their state palettes; this remaps noninteractive graphics.
            var source = contrast ? StandardColors : ContrastColors;
            var destination = contrast ? ContrastColors : StandardColors;
            for (int i = 0; i < source.Length; i++)
                if (color == source[i]) return destination[i];
            return color;
        }

        private Color Theme(Color color) => highContrast ? RemapContrast(color, true) : color;

        /// <summary>Displays arbitrary menu, results, settings, or career content and its actions.</summary>
        public void Show(string title, string body, IReadOnlyList<string> actions)
        {
            Initialize(dispatch);
            ClearDisplayStepperLayout();
            bool hadCareer = ClearCareerDashboard();
            bool hadCareerResults = ClearCareerResults();
            ClearCareerRival();
            bool hadShop = ClearShopLayout();
            bool hadSettings = ClearSettingsShowcase();
            bool hadHome = ClearHomeShowcase();
            bool hadExtras = arenaInspectionEnabled || labNavigationEnabled;
            ClearMenuExtras();
            bool clearedGraph = ClearResultsGraph();
            bool clearedPreview = ClearPreview();
            bool wasPinned = actionsPinned;
            if (wasPinned) SetActionsPinned(false);
            title = title ?? string.Empty;
            body = body ?? string.Empty;
            bool changed = currentTitle != title || currentBody != body ||
                           currentActions.Count != (actions?.Count ?? 0);
            if (!changed && actions != null)
                for (int i = 0; i < actions.Count; i++)
                    if (currentActions[i] != actions[i]) { changed = true; break; }

            bool entering = screen != Screen.Menu;
            Switch(Screen.Menu);
            if (!changed && !entering && !clearedGraph && !clearedPreview && !wasPinned && !hadExtras && !hadHome && !hadSettings && !hadShop && !hadCareer && !hadCareerResults) return;
            currentTitle = title;
            currentBody = body;
            menuTitle.text = title;
            menuBody.text = body;
            menuBody.gameObject.SetActive(!string.IsNullOrWhiteSpace(body));

            ClearSettingsHeadings();
            foreach (var button in buttons)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            buttons.Clear();
            menuCaptions.Clear();
            menuReasons.Clear();
            currentActions.Clear();
            if (actions != null)
                for (int i = 0; i < actions.Count; i++)
                {
                    string action = actions[i];
                    if (title == "Settings") AddSettingsHeading(action);
                    currentActions.Add(action);
                    buttons.Add(ActionButton(action, i == 0));
                }

            ConfigureActionNavigation(1);
            if (title == "SUPI exchange") EnableShopLayout();

            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(buttons.Count == 0 ? null : buttons[0].gameObject);
            // Keep the beginning of long results and instructions visible on entry.
            lastSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        }

        /// <summary>Appends recorded RPM history to the current menu. Call after Show.</summary>
        public void ShowResultsGraph(MatchReplay replay)
        {
            Initialize(dispatch);
            ClearResultsGraph();
            if (screen != Screen.Menu) return;
            SetActionsPinned(true);
            if (replay == null || replay.Count == 0)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 1f;
                return;
            }

            int competitorCount=replay.CompetitorCount;
            float peak = 0f;
            for (int i = 0; i < replay.Count; i++)
            {
                var frame = replay[i];
                for(int slot=0;slot<competitorCount;slot++)
                    peak=Mathf.Max(peak,Mathf.Abs(Safe(frame.GetState(slot).Rpm)));
            }
            float rpmStep = Mathf.Max(100f, Mathf.Ceil(peak / 400f) * 100f);
            float maxRpm = rpmStep * 4f;
            float duration = Mathf.Max(0f, Safe(replay.Duration));

            resultsGraph = Region(content, "Recorded RPM history", Vector2.zero, Vector2.one);
            resultsGraph.SetSiblingIndex(menuBody.transform.GetSiblingIndex() + 1);
            var size = resultsGraph.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 350f;
            Image(resultsGraph, Dark, false);
            AddChrome(resultsGraph, false);
            Image(Region(resultsGraph, "Accent", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -3), Vector2.zero), Line, false);
            Label(Region(resultsGraph, "Heading", new Vector2(0, 1), Vector2.one,
                new Vector2(20, -47), new Vector2(-20, -13)),
                "SPIN SPEED  /  RPM OVER TIME", 24, Ink, TextAnchor.MiddleLeft, true);
            if(competitorCount==2)
            {
            Label(Region(resultsGraph, "Player legend", new Vector2(0, 1), new Vector2(.5f, 1),
                new Vector2(20, -77), new Vector2(0, -49)),
                "━  PLAYER 01", 19, Cyan, TextAnchor.MiddleLeft, true);
            Label(Region(resultsGraph, "Opponent legend", new Vector2(.5f, 1), Vector2.one,
                new Vector2(0, -77), new Vector2(-20, -49)),
                "━  OPPONENT 02", 19, Orange, TextAnchor.MiddleRight, true);
            }
            else
            {
                for(int slot=0;slot<competitorCount;slot++)
                {
                    int column=slot%4,row=slot/4;
                    var legend=Label(Region(resultsGraph,"Slot "+(slot+1)+" legend",
                        new Vector2(column/4f,1),new Vector2((column+1)/4f,1),
                        new Vector2(14,-75-row*27),new Vector2(-8,-49-row*27)),
                        $"━  SLOT {slot+1:00}",19,
                        ArenaPresentation.CompetitorTint(slot,0),TextAnchor.MiddleLeft,true);
                    FitText(legend,15,19);
                }
            }

            var plot = Region(resultsGraph, "Plot", Vector2.zero, Vector2.one,
                new Vector2(86, 62), new Vector2(-34, competitorCount>4?-121:-91));
            Image(plot, new Color32(12, 20, 33, 255), false);
            for (int i = 0; i <= 4; i++)
            {
                float tick = i / 4f;
                Image(Region(plot, "RPM grid", new Vector2(0, tick), new Vector2(1, tick),
                    new Vector2(0, -.5f), new Vector2(0, .5f)), Line, false);
                Label(Region(plot, "RPM tick", new Vector2(0, tick), new Vector2(0, tick),
                    new Vector2(-76, -13), new Vector2(-8, 13)),
                    (rpmStep * i).ToString("N0"), 17, Muted, TextAnchor.MiddleRight);
                if (duration <= 0f && i != 0) continue;
                Image(Region(plot, "Time grid", new Vector2(tick, 0), new Vector2(tick, 1),
                    new Vector2(-.5f, 0), new Vector2(.5f, 0)), Line, false);
                Label(Region(plot, "Time tick", new Vector2(tick, 0), new Vector2(tick, 0),
                    new Vector2(-35, -29), new Vector2(35, -4)),
                    (duration * tick).ToString(duration < 1f ? "0.00" : duration < 10f ? "0.0" : "0.#"),
                    17, Muted, TextAnchor.MiddleCenter);
            }
            Label(Region(resultsGraph, "Time unit", Vector2.zero, new Vector2(1, 0),
                new Vector2(86, 6), new Vector2(-34, 30)), "ELAPSED TIME (s)", 16, Muted, TextAnchor.MiddleCenter, true);

            var traceObject = Region(plot, "Replay traces", Vector2.zero, Vector2.one).gameObject;
            traceObject.AddComponent<CanvasRenderer>();
            var traces = traceObject.AddComponent<ReplayRpmGraphic>();
            traces.Configure(replay, duration, maxRpm, Cyan, Orange);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
        }

        private bool ClearResultsGraph()
        {
            if (resultsGraph == null) return false;
            resultsGraph.gameObject.SetActive(false);
            Destroy(resultsGraph.gameObject);
            resultsGraph = null;
            return true;
        }

        /// <summary>Opt in only while the coordinator has an arena to inspect.
        /// The local controls never dispatch coordinator actions or alter match state.</summary>
        public void EnableArenaInspection(Action<bool> onInspectionChanged = null)
        {
            if (screen != Screen.Menu) return;
            inspectionChanged = onInspectionChanged;
            if (arenaInspectionEnabled) return;
            arenaInspectionEnabled = true;
            inspectArena.gameObject.SetActive(true);
            menuFooter.rectTransform.anchorMax = new Vector2(.55f, 1);
            SetText(menuFooter, "PgUp / PgDn: read");
            ConfigureMenuNavigation();
        }

        private void SetArenaInspection(bool enabled)
        {
            if (!arenaInspectionEnabled || inspectingArena == enabled || screen != Screen.Menu) return;
            var events = EventSystem.current;
            if (enabled)
            {
                inspectionPreviousSelection = events != null ? events.currentSelectedGameObject : null;
                inspectionScroll = scroll.verticalNormalizedPosition;
                scroll.StopMovement();
            }
            inspectingArena = enabled;
            menuShell.gameObject.SetActive(!enabled);
            menuBackdrop.enabled = !enabled;
            if(enabled&&resultShowcaseRequested)RestoreMenuShell();
            returnFromInspection.gameObject.SetActive(enabled);
            if (events != null)
            {
                var target = enabled ? returnFromInspection.gameObject :
                    IsUsableMenuSelection(inspectionPreviousSelection)
                    ? inspectionPreviousSelection : inspectArena.gameObject;
                events.SetSelectedGameObject(target);
            }
            if (!enabled)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = inspectionScroll;
            }
            lastSelection = events != null ? events.currentSelectedGameObject : null;
            inspectionChanged?.Invoke(enabled);
            if(!enabled&&resultShowcaseRequested)RestoreMenuShell();
        }

        /// <summary>Compact laboratory navigation. All supplied actions remain active;
        /// the fixed shortcuts scroll to groups without changing coordinator labels.</summary>
        public void EnableLabNavigation()
        {
            if (screen != Screen.Menu) return;
            labNavigationEnabled = true;
            labNavigation.gameObject.SetActive(true);
            SetText(menuFooter, "PgUp / PgDn: read • Arrows: select");
            scrollRegion.offsetMax = new Vector2(-44, -224);
            SetText(labSummaryText, currentBody ?? string.Empty);
            if (preview != null) LayoutPreview(true);
            else LayoutLabNavigation();
            ConfigureMenuNavigation();
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            labSummaryScroll.verticalNormalizedPosition = 1f;
            lastSelection = null;
        }

        private void ClearMenuExtras()
        {
            ClearResultShowcase();
            if (inspectingArena) SetArenaInspection(false);
            inspectionChanged = null;
            arenaInspectionEnabled = false;
            inspectArena.gameObject.SetActive(false);
            returnFromInspection.gameObject.SetActive(false);
            menuFooter.rectTransform.anchorMax = Vector2.one;
            SetText(menuFooter, "PgUp / PgDn: read • Mouse / keyboard / gamepad");
            if (!labNavigationEnabled) return;
            labNavigationEnabled = false;
            labNavigation.gameObject.SetActive(false);
            labSummary.gameObject.SetActive(false);
            scrollRegion.offsetMax = new Vector2(-44, -164);
            menuBody.transform.SetAsFirstSibling();
            if (preview != null) LayoutPreview(true);
        }

        private void LayoutLabNavigation()
        {
            if (!labNavigationEnabled) return;
            // Actions start immediately below the fixed navigation strip; the full
            // original description remains reachable via Overview in the main scroll.
            menuBody.transform.SetAsLastSibling();
            bool side = preview != null && previewSide;
            labSummary.gameObject.SetActive(side);
            if (side)
            {
                preview.anchorMin = new Vector2(.64f, .64f);
                preview.anchorMax = new Vector2(.96f, .92f);
                preview.offsetMin = preview.offsetMax = Vector2.zero;
            }
            else if (preview != null) preview.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        private void JumpLab(int group)
        {
            if (screen != Screen.Menu || !labNavigationEnabled) return;
            if (group < LabJumpTargets.Length)
            {
                RestoreMenuActionFocus(LabJumpTargets[group]);
                // A group jump is not ordinary focus following: align the group
                // start at the top so the following controls are immediately useful.
                int index = currentActions.IndexOf(LabJumpTargets[group]);
                if (index >= 0 && index < buttons.Count)
                {
                    Canvas.ForceUpdateCanvases();
                    scroll.StopMovement();
                    var groupBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,
                        (RectTransform)buttons[index].transform);
                    float groupRange = Mathf.Max(0f, content.rect.height - viewport.rect.height);
                    if (groupRange > .1f)
                        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                            (groupBounds.max.y - viewport.rect.yMax + 4f) / groupRange);
                }
                return;
            }
            // Overview is accessible without a pointer; Page Up/Down scrolls
            // the full original description while this shortcut remains focused.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(labJumpButtons[group].gameObject);
            Canvas.ForceUpdateCanvases();
            scroll.StopMovement();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, menuBody.rectTransform);
            float range = Mathf.Max(0f, content.rect.height - viewport.rect.height);
            if (range > .1f)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                    (bounds.max.y - viewport.rect.yMax) / range);
            lastSelection = labJumpButtons[group].gameObject;
        }

        /// <summary>
        /// Shows a caller-owned texture (including a RenderTexture) beside the menu, or
        /// inside its scrolling body on narrow displays. Call after Show; null clears it.
        /// The next Show or transition to battle/launch also clears the preview.
        /// </summary>
        public void ShowPreview(Texture texture, string caption = "PREVIEW")
        {
            Initialize(dispatch);
            ClearPreview();
            if (screen != Screen.Menu || texture == null) return;

            preview = Region(menuSafe, "Preview panel", Vector2.zero, Vector2.one);
            var size = preview.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 320f;
            Image(preview, Panel, false);
            AddChrome(preview, false);
            Image(Region(preview, "Preview accent", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -4), Vector2.zero), Cyan, false);
            Label(Region(preview, "Preview caption", new Vector2(0, 1), Vector2.one,
                new Vector2(20, -58), new Vector2(-20, -13)),
                caption ?? "PREVIEW", 25, Ink, TextAnchor.MiddleLeft, true);
            var frame = Region(preview, "Preview frame", Vector2.zero, Vector2.one,
                new Vector2(16, 16), new Vector2(-16, -65));
            Image(frame, Dark, false);
            var previewObject = Region(frame, "Preview texture", Vector2.zero, Vector2.one).gameObject;
            previewObject.AddComponent<CanvasRenderer>();
            var image = previewObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspect.aspectRatio = Mathf.Max(1, texture.width) / (float)Mathf.Max(1, texture.height);
            Canvas.ForceUpdateCanvases();
            LayoutPreview(true);
            Canvas.ForceUpdateCanvases();
            GetComponent<ModelPreview>()?.BindPreview(image);
        }

        private void LayoutPreview(bool force = false)
        {
            if (preview == null) return;
            Rect available = menuSafe.rect;
            bool side = available.width >= available.height * 1.45f && available.width >= 1400f;
            if (!force && side == previewSide) return;
            previewSide = side;
            if (side)
            {
                menuShell.anchorMin = new Vector2(.04f, .08f);
                menuShell.anchorMax = new Vector2(.62f, .92f);
                preview.SetParent(menuSafe, false);
                preview.anchorMin = new Vector2(.64f, .08f);
                preview.anchorMax = new Vector2(.96f, .92f);
                preview.offsetMin = preview.offsetMax = Vector2.zero;
            }
            else
            {
                RestoreMenuShell();
                preview.SetParent(content, false);
                preview.SetSiblingIndex(menuBody.transform.GetSiblingIndex() + (preview.name=="Online loadout preview"?0:1));
                preview.anchorMin = Vector2.zero;
                preview.anchorMax = Vector2.one;
                preview.offsetMin = preview.offsetMax = Vector2.zero;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            LayoutLabNavigation();
        }

        private void RestoreMenuShell()
        {
            if (_vfxTestbedLayout) { ApplyVfxTestbedPane(); return; }
            if(ApplyResultShowcaseLayout())return;
            float width = Mathf.Max(1f, menuSafe.rect.width);
            float margin = settingsShowcase != null ? .025f : shopLayoutActive ? .05f : width < 1400f ? .035f : .12f;
            float maximum = settingsShowcase != null ? 1800f : 1500f;
            margin = Mathf.Max(margin, (1f - maximum / width) * .5f);
            menuShell.anchorMin = new Vector2(margin, .035f);
            menuShell.anchorMax = new Vector2(1f - margin, .965f);
        }

        private bool ClearPreview()
        {
            if (preview == null) return false;
            var raw = preview.GetComponentInChildren<RawImage>(true);
            if (raw != null) raw.texture = null;
            preview.gameObject.SetActive(false);
            Destroy(preview.gameObject);
            preview = null;
            RestoreMenuShell();
            return true;
        }

        /// <summary>Keep the leading continuation actions visible while the remaining choices scroll.</summary>
        public void PinPrimaryActions(int count)
        {
            if (screen != Screen.Menu) return;
            SetActionsPinned(count > 0, count);
            Canvas.ForceUpdateCanvases();
        }

        // Rebuilt selector menus should retain the user's current action rather
        // than returning focus to Start battle on every press.
        public void RestoreMenuActionFocus(string action)
        {
            if (screen != Screen.Menu || inspectingArena || EventSystem.current == null) return;
            int index = currentActions.IndexOf(action);
            if (index < 0 || index >= buttons.Count) return;
            var target = EnabledAt(index) ?? FindEnabled(index + 1, buttons.Count, 1) ??
                FindEnabled(index - 1, -1, -1) ?? AvailableLocalMenuAction();
            EventSystem.current.SetSelectedGameObject(target ? target.gameObject : null);
            lastSelection = null;
        }

        /// <summary>Sets availability on the current menu after Show. The action label remains
        /// unchanged. Reapply availability after a rebuilt menu; an unchanged Show retains it.</summary>
        public void SetMenuActionAvailability(string action, bool enabled, string reason)
        {
            if (screen != Screen.Menu) return;
            int index = currentActions.IndexOf(action);
            if (index < 0 || index >= buttons.Count) return;
            var button = buttons[index];
            string message = enabled ? string.Empty : "Unavailable — " +
                (string.IsNullOrWhiteSpace(reason) ? "Not available right now." : reason.Trim());
            var details = menuReasons[index];
            if (button.interactable == enabled && details.text == message) return;
            bool selected = EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == button.gameObject;
            bool sizeChanged = button.interactable != enabled;
            button.interactable = enabled;
            SetText(details, message);
            details.gameObject.SetActive(!enabled);
            var caption = menuCaptions[index].rectTransform;
            caption.anchorMin = new Vector2(0, enabled ? 0 : .58f);
            caption.offsetMin = new Vector2(22, enabled ? 4 : 0);
            var layout = button.GetComponent<LayoutElement>();
            // Reserve a complete second line for long availability explanations.
            layout.minHeight = layout.preferredHeight = enabled ? 62f : 120f;
            if (settingsShowcase != null)
                LayoutSettingsShowcase();
            else if (shopLayoutActive)
                LayoutShopActions();
            else if (sizeChanged && pinnedActionCount > 0 && index < pinnedActionCount)
                SetActionsPinned(true, pinnedActionCount);
            else
            {
                ConfigureMenuNavigation();
                LayoutRebuilder.MarkLayoutForRebuild(content);
            }
            if (selected && !enabled) RestoreMenuActionFocus(action);
            else if (enabled && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
                RestoreMenuActionFocus(action);
            lastSelection = null;
        }

        private Button EnabledAt(int index) =>
            index >= 0 && index < buttons.Count && buttons[index].IsInteractable() ? buttons[index] : null;

        private bool IsUsableMenuSelection(GameObject selection)
        {
            if (selection == null || !selection.activeInHierarchy || !selection.transform.IsChildOf(menu))
                return false;
            var button = selection.GetComponent<Button>();
            return button != null && button.isActiveAndEnabled && button.IsInteractable();
        }

        private Button AvailableLocalMenuAction()
        {
            if (arenaInspectionEnabled && inspectArena.isActiveAndEnabled && inspectArena.IsInteractable())
                return inspectArena;
            if (labNavigationEnabled)
                foreach (var jump in labJumpButtons)
                    if (jump.isActiveAndEnabled && jump.IsInteractable()) return jump;
            return null;
        }

        private Button FindEnabled(int start, int end, int step)
        {
            for (int i = start; step > 0 ? i < end : i > end; i += step)
            {
                var candidate = EnabledAt(i);
                if (candidate != null) return candidate;
            }
            return null;
        }

        // Results pin every action; setup menus pin only their leading continuation actions.
        private void SetActionsPinned(bool pinned, int limit = int.MaxValue)
        {
            int count = pinned ? Mathf.Clamp(limit, 0, buttons.Count) : 0;
            pinnedActionCount = count;
            actionsPinned = count > 0;
            int columns = count > 1 ? Mathf.Clamp(Mathf.FloorToInt((menuShell.rect.width - 88f) / 300f), 2, 3) : 1;
            int rows = actionsPinned ? (count + columns - 1) / columns : 0;
            float rowHeight = 62f;
            for (int i = 0; i < count; i++)
                if (!buttons[i].interactable) { rowHeight = 102f; break; }
            float height = rows > 0 ? rows * rowHeight + (rows - 1) * 10f : 0f;
            actionDock.gameObject.SetActive(actionsPinned);
            actionDock.offsetMax = new Vector2(-44, 60f + height);
            scrollRegion.offsetMin = new Vector2(44, actionsPinned ? 72f + height : 60f);

            for (int i = 0; i < buttons.Count; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                bool inDock = i < count;
                rect.SetParent(inDock ? actionDock : content, false);
                if (inDock)
                {
                    int row = i / columns, column = i % columns;
                    rect.anchorMin = new Vector2(column / (float)columns, 1f - (row + 1f) / rows);
                    rect.anchorMax = new Vector2((column + 1f) / columns, 1f - row / (float)rows);
                    rect.offsetMin = new Vector2(column == 0 ? 0 : 5, row == rows - 1 ? 0 : 5);
                    rect.offsetMax = new Vector2(column == columns - 1 ? 0 : -5, row == 0 ? 0 : -5);
                }
                else
                {
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
            }
            ConfigureMenuNavigation();
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            LayoutLabNavigation();
        }

        private void ConfigureMenuNavigation()
        {
            if (displayStepperRows.Count > 0)
            {
                ConfigureDisplayStepperNavigation();
                return;
            }
            if (shopLayoutActive)
            {
                ConfigureShopNavigation();
                return;
            }
            if (settingsShowcase != null)
            {
                ConfigureSettingsNavigation();
                return;
            }
            if (homeShowcase != null)
            {
                ConfigureHomeNavigation();
                return;
            }
            if (careerDashboard != null)
            {
                ConfigureCareerNavigation();
                return;
            }
            int count = pinnedActionCount;
            if (count > 0 && count < buttons.Count)
            {
                // Dock sits below the scrolling list. Keep all choices reachable
                // by keyboard/controller without forcing the primary offscreen.
                for (int i = 0; i < buttons.Count; i++)
                {
                    var navigation = new Navigation { mode = buttons[i].IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                    if (buttons[i].IsInteractable() && i < count)
                    {
                        navigation.selectOnUp = FindEnabled(buttons.Count - 1, count - 1, -1);
                        navigation.selectOnLeft = FindEnabled(i - 1, -1, -1);
                        navigation.selectOnRight = FindEnabled(i + 1, count, 1);
                    }
                    else if (buttons[i].IsInteractable())
                    {
                        navigation.selectOnUp = FindEnabled(i - 1, count - 1, -1);
                        navigation.selectOnDown = FindEnabled(i + 1, buttons.Count, 1) ??
                            FindEnabled(0, count, 1);
                    }
                    buttons[i].navigation = navigation;
                }
            }
            else ConfigureActionNavigation(count > 1 ? 2 : 1);
            ConfigureExtraNavigation();
        }

        private void ConfigureExtraNavigation()
        {
            if (arenaInspectionEnabled)
            {
                var target = FindEnabled(buttons.Count - 1, -1, -1);
                inspectArena.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = target };
                foreach (var button in buttons)
                    if (button.IsInteractable() && button.navigation.selectOnDown == null)
                    {
                        var nav = button.navigation;
                        nav.selectOnDown = inspectArena;
                        button.navigation = nav;
                    }
            }
            if (!labNavigationEnabled) return;
            for (int i = 0; i < labJumpButtons.Count; i++)
            {
                int target = i < LabJumpTargets.Length ? currentActions.IndexOf(LabJumpTargets[i]) : -1;
                labJumpButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? labJumpButtons[i - 1] : null,
                    selectOnRight = i + 1 < labJumpButtons.Count ? labJumpButtons[i + 1] : null,
                    selectOnDown = target >= 0 ? EnabledAt(target) ?? FindEnabled(target + 1, buttons.Count, 1) : FindEnabled(0, buttons.Count, 1),
                    selectOnUp = FindEnabled(0, pinnedActionCount, 1)
                };
            }
            foreach (var button in buttons)
            {
                if (!button.IsInteractable()) continue;
                var nav = button.navigation;
                if (nav.selectOnUp == null) nav.selectOnUp = labJumpButtons[0];
                if (nav.selectOnDown == null) nav.selectOnDown = labJumpButtons[0];
                button.navigation = nav;
            }
        }

        private void ConfigureActionNavigation(int columns)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var navigation = new Navigation { mode = buttons[i].IsInteractable() ? Navigation.Mode.Explicit : Navigation.Mode.None };
                if (buttons[i].IsInteractable())
                {
                    int rowStart = i - i % columns, rowEnd = Mathf.Min(rowStart + columns, buttons.Count);
                    navigation.selectOnLeft = FindEnabled(i - 1, rowStart - 1, -1);
                    navigation.selectOnRight = FindEnabled(i + 1, rowEnd, 1);
                    // Search successive rows, preferring the same column but allowing
                    // the other enabled cell in an incomplete/disabled row.
                    for (int row = rowStart - columns; row >= 0 && navigation.selectOnUp == null; row -= columns)
                        navigation.selectOnUp = EnabledAt(row + i % columns) ?? FindEnabled(row, Mathf.Min(row + columns, buttons.Count), 1);
                    for (int row = rowStart + columns; row < buttons.Count && navigation.selectOnDown == null; row += columns)
                        navigation.selectOnDown = EnabledAt(row + i % columns) ?? FindEnabled(row, Mathf.Min(row + columns, buttons.Count), 1);
                }
                buttons[i].navigation = navigation;
            }
        }

        /// <summary>Updates a nonblocking overlay. Call this every simulation frame.</summary>
        public void ShowBattle(TopState a, TopState b, float elapsed, string status)
        {
            Initialize(dispatch);
            SetIndexedHudVisible(false);
            bool entering = screen != Screen.Battle;
            Switch(Screen.Battle);
            battleStaticMotion = status != null && (status.StartsWith("REPLAY", StringComparison.Ordinal) ||
                status.StartsWith("LAB", StringComparison.Ordinal));
            bool snap = entering || battleStaticMotion || PresentationReducedMotion || highContrast;
            player.UpdateState(a, Time.unscaledDeltaTime, snap, highContrast);
            rival.UpdateState(b, Time.unscaledDeltaTime, snap, highContrast);
            float time = Mathf.Max(0, Safe(elapsed));
            int seconds = Mathf.FloorToInt(Mathf.Min(time, 359999f));
            if (displayedSeconds != seconds)
            {
                displayedSeconds = seconds;
                SetText(elapsedText, $"{seconds / 60:00}:{seconds % 60:00}");
            }
            int lines = 1;
            if (status != null)
                foreach (char character in status) if (character == '\n') lines++;
            bool wrap = status != null && status.Length > 80;
            if (statusLines != lines || statusWrap != wrap)
            {
                statusLines = lines;
                statusWrap = wrap;
                UpdateBattleStatusLayout();
                battleStatus.fontSize = lines > 1 ? 20 : 24;
                battleStatus.resizeTextMaxSize = lines > 1 ? 20 : 24;
            }
            SetText(battleStatus, status ?? string.Empty);
        }

        private void UpdateBattleStatusLayout()
        {
            if (IndexedLiveLayoutActive)
            {
                UpdateIndexedLiveStatusLayout();
                return;
            }
            int rows = battleActions.Count > 0 ? (battleActions.Count + liveColumns - 1) / liveColumns : 0;
            float dockHeight = rows > 0 ? rows * 58f + 10f : 0f;
            battleStatusBanner.offsetMin = new Vector2(0, LiveDockBottom + dockHeight);
            float statusHeight = statusLines <= 1 ? (statusWrap ? 112f : 58f) : Mathf.Clamp(44f + statusLines * 32f, 140f, 204f);
            float top = LiveDockBottom + statusHeight + dockHeight;
            battleStatusBanner.offsetMax = new Vector2(0, top);
            if (tacticalPanel != null)
            {
                bool narrow = centralSafeArea.width / Mathf.Max(.01f, canvasScaler.scaleFactor) < 1200f;
                tacticalPanel.offsetMin = new Vector2(0, top + 8f);
                tacticalPanel.offsetMax = new Vector2(0, top + (narrow ? 176f : 120f));
                SetRegionAnchors(tacticalDirection.rectTransform, new Vector2(0, narrow ? .75f : .5f), new Vector2(narrow ? 1f : .45f, 1));
                SetRegionAnchors(tacticalCost.rectTransform, new Vector2(narrow ? 0f : .45f, .5f), new Vector2(1, narrow ? .75f : 1f));
                SetRegionAnchors(tacticalControls.rectTransform, Vector2.zero, new Vector2(1, .5f));
                tacticalDirection.rectTransform.offsetMin = new Vector2(12, 0);
                tacticalDirection.rectTransform.offsetMax = new Vector2(-12, -4);
                tacticalCost.rectTransform.offsetMin = new Vector2(12, 0);
                tacticalCost.rectTransform.offsetMax = new Vector2(-12, -4);
                tacticalControls.rectTransform.offsetMin = new Vector2(12, 4);
                tacticalControls.rectTransform.offsetMax = new Vector2(-12, 0);
                tacticalDirection.alignment = narrow ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                tacticalCost.alignment = narrow ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            }
        }

        private void LayoutLiveActions()
        {
            int count = battleActions.Count;
            // A narrow six-action dock uses two rows instead of shrinking labels.
            float width = centralSafeArea.width / Mathf.Max(.01f, canvasScaler.scaleFactor);
            liveColumns = Mathf.Max(1, count >= 7 || (count >= 6 && width < 1200f) ? (count + 1) / 2 : count);
            int rows = count == 0 ? 0 : (count + liveColumns - 1) / liveColumns;
            float inset = count <= 2 ? .25f : .06f;
            battleActionDock.anchorMin = new Vector2(inset,0);
            battleActionDock.anchorMax = new Vector2(1f-inset,0);
            battleActionDock.offsetMin = new Vector2(0,LiveDockBottom);
            battleActionDock.offsetMax = new Vector2(0, LiveDockBottom + Mathf.Max(0, rows * 58f - 6f));
            for (int i = 0; i < count; i++)
            {
                int row = i / liveColumns, col = i % liveColumns;
                var rect = (RectTransform)battleButtons[i].transform;
                rect.anchorMin = new Vector2(col / (float)liveColumns, 1f - (row + 1f) / rows);
                rect.anchorMax = new Vector2((col + 1f) / liveColumns, 1f - row / (float)rows);
                rect.offsetMin = new Vector2(5, row == rows - 1 ? 0 : 5);
                rect.offsetMax = new Vector2(-5, row == 0 ? 0 : -5);
            }
            UpdateBattleStatusLayout();
            if (indexedRoot && indexedRoot.gameObject.activeSelf && indexedCount > 0) LayoutIndexedHud(indexedCount);
        }

        /// <summary>Displays local steering intent and cumulative measured steering energy spent (J).
        /// Call after ShowBattle every live tactical frame; it is not replay telemetry.</summary>
        public void ShowTacticalFeedback(Vector2 direction, float energyCost, string controls)
            => ShowTacticalFeedbackWithMomentum(direction,energyCost,controls,-1f);
        public void ShowTacticalFeedbackWithMomentum(Vector2 direction, float energyCost, string controls,float momentum)
        {
            Initialize(dispatch);
            if (screen != Screen.Battle) return;
            tacticalFrame = Time.frameCount;
            bool becameVisible = !tacticalPanel.gameObject.activeSelf;
            if (becameVisible) tacticalPanel.gameObject.SetActive(true);
            direction = Vector2.ClampMagnitude(new Vector2(Safe(direction.x), Safe(direction.y)), 1f);
            int x = direction.x < -.2f ? -1 : direction.x > .2f ? 1 : 0;
            int y = direction.y < -.2f ? -1 : direction.y > .2f ? 1 : 0;
            int code = (y + 1) * 3 + x + 1;
            if (displayedDirection != code)
            {
                displayedDirection = code;
                string horizontal = x < 0 ? "LEFT" : x > 0 ? "RIGHT" : "";
                string vertical = y < 0 ? "DOWN" : y > 0 ? "UP" : "";
                string intent = x == 0 ? vertical : y == 0 ? horizontal : vertical + " " + horizontal;
                SetText(tacticalDirection, intent.Length == 0 ? "STEERING / NEUTRAL" : "STEERING / " + intent);
            }
            int milliJ = Mathf.RoundToInt(Mathf.Clamp(Safe(energyCost), 0f, 1000000f) * 1000f);
            if (displayedCostMilliJ != milliJ)
            {
                displayedCostMilliJ = milliJ;
                SetText(tacticalCost, $"Steering energy spent: {milliJ / 1000f:F3} J");
            }
            bool showMomentum=momentum>=0f;
            tacticalMomentumTrack.gameObject.SetActive(showMomentum);
            string readout=controls??string.Empty;
            if(showMomentum)
            {
                float charge=Mathf.Clamp01(Safe(momentum));
                tacticalMomentum.rectTransform.anchorMax=new Vector2(charge,1f);
                tacticalMomentum.color=Theme(charge>=1f?TargetGreen:Cyan);
                readout+=$"  •  Momentum {(int)(charge*100f):000}%"+(charge>=1f?" CRITICAL READY":"");
            }
            bool controlsChanged = IndexedStatusShapeChanged(tacticalControls.text,readout);
            SetText(tacticalControls,readout);
            if (IndexedLiveLayoutActive && (becameVisible || controlsChanged))
                UpdateBattleStatusLayout();
        }

        public void ClearTacticalFeedback()
        {
            tacticalFrame = -1;
            if (tacticalPanel != null && tacticalPanel.gameObject.activeSelf)
            {
                tacticalPanel.gameObject.SetActive(false);
                if (IndexedLiveLayoutActive) UpdateBattleStatusLayout();
            }
        }

        /// <summary>Allocation-free call for the usual live battle actions.</summary>
        public void ShowBattleActions(string first, string second)
        {
            actionBuffer.Clear();
            actionBuffer.Add(first);
            actionBuffer.Add(second);
            ShowBattleActions(actionBuffer);
        }

        /// <summary>Allocation-free call for the five replay controls.</summary>
        public void ShowBattleActions(string first, string second, string third, string fourth, string fifth)
        {
            actionBuffer.Clear();
            actionBuffer.Add(first);
            actionBuffer.Add(second);
            actionBuffer.Add(third);
            actionBuffer.Add(fourth);
            actionBuffer.Add(fifth);
            ShowBattleActions(actionBuffer);
        }

        /// <summary>Displays only coordinator-supplied actions; exact labels are dispatched on click.</summary>
        public void ShowBattleActions(IReadOnlyList<string> actions)
        {
            Initialize(dispatch);
            if (screen != Screen.Battle) return;
            int count = actions?.Count ?? 0;
            bool changed = battleActions.Count != count;
            if (!changed)
                for (int i = 0; i < count; i++)
                    if (battleActions[i] != actions[i]) { changed = true; break; }
            if (!changed) return;
            int previousCount = battleActions.Count;
            string focusedAction = liveFocus >= 0 && liveFocus < previousCount ? battleActions[liveFocus] : null;
            battleActions.Clear();
            for (int i = 0; i < count; i++)
            {
                string action = actions[i];
                battleActions.Add(action);
                if (i == battleButtons.Count)
                {
                    int slot = i;
                    var rect = Region(battleActionDock, "Battle action", Vector2.zero, Vector2.one);
                    // Install a single listener per pooled slot; dispatch its CURRENT action.
                    var button = CreateLiveButton(rect, action, null, i == 0);
                    var surface = rect.gameObject.AddComponent<BattleHudSurface>();
                    surface.Configure(true,highContrast);
                    battleSurfaces.Add(surface);
                    button.onClick.AddListener(() =>
                    {
                        if (screen == Screen.Battle && slot < battleActions.Count &&
                            !string.IsNullOrWhiteSpace(battleActions[slot]))
                            dispatch?.Invoke(battleActions[slot]);
                    });
                    battleButtons.Add(button);
                    battleButtonLabels.Add(rect.GetComponentInChildren<Text>(true));
                    var icon=Region(rect,"Live action icon",new Vector2(0,.5f),new Vector2(0,.5f),
                        new Vector2(12,-14),new Vector2(40,14)).gameObject.AddComponent<BattleHudActionIcon>();
                    icon.color=Ink;
                    battleIcons.Add(icon);
                    var outline = rect.gameObject.AddComponent<Outline>();
                    outline.effectColor = Color.white;
                    outline.effectDistance = new Vector2(3, -3);
                    outline.useGraphicAlpha = false;
                    outline.enabled = false;
                    battleFocusOutlines.Add(outline);
                }
                var active = battleButtons[i];
                SetText(battleButtonLabels[i], action ?? string.Empty);
                int iconKind=action=="Toggle telemetry"?1:action=="Main menu"&&count<=2?2:0;
                if(count>2)iconKind=0;
                battleIcons[i].Configure(iconKind);
                var captionRect=(RectTransform)battleButtonLabels[i].transform;
                captionRect.offsetMin=new Vector2(iconKind==0?8:42,3);
                bool enabled = !string.IsNullOrWhiteSpace(action);
                if (active.interactable != enabled) active.interactable = enabled;
                if (!active.gameObject.activeSelf) active.gameObject.SetActive(true);
            }
            for (int i = count; i < previousCount; i++)
                battleButtons[i].gameObject.SetActive(false);
            if ((previousCount == 0) != (count == 0))
            {
                battleActionDock.gameObject.SetActive(count != 0);
                liveHintPanel.gameObject.SetActive(count != 0);
            }
            if (previousCount != count) LayoutLiveActions();
            if (focusedAction != null)
            {
                int nextFocus = battleActions.IndexOf(focusedAction);
                // Preserve the pause/resume toggle as a single logical action.
                if (nextFocus < 0 && (focusedAction.EndsWith(" pause") || focusedAction.EndsWith(" resume")))
                {
                    string other = focusedAction.EndsWith(" pause") ?
                        focusedAction.Substring(0, focusedAction.Length - 6) + " resume" :
                        focusedAction.Substring(0, focusedAction.Length - 7) + " pause";
                    nextFocus = battleActions.IndexOf(other);
                }
                SetLiveFocus(nextFocus >= 0 && battleButtons[nextFocus].interactable ? nextFocus : -1);
            }
        }

        private void ClearBattleActions()
        {
            if (battleActions.Count == 0) return;
            SetLiveFocus(-1);
            for (int i = 0; i < battleActions.Count; i++)
                battleButtons[i].gameObject.SetActive(false);
            battleActions.Clear();
            battleActionDock.gameObject.SetActive(false);
            liveHintPanel.gameObject.SetActive(false);
            UpdateBattleStatusLayout();
        }

        // Do not select an EventSystem object: keyboard Space/Enter/arrows may be
        // rebound gameplay keys. The reserved Tab chord is independent of UI submit.
        public bool MoveLiveActionFocus(int delta)
        {
            int count = battleActions.Count;
            if (screen != Screen.Battle || count == 0 || delta == 0) return false;
            int step = delta < 0 ? -1 : 1;
            int start = liveFocus < 0 ? (step > 0 ? -1 : 0) : liveFocus;
            for (int i = 1; i <= count; i++)
            {
                int slot = (start + step * i + count * 2) % count;
                if (!battleButtons[slot].isActiveAndEnabled || !battleButtons[slot].IsInteractable()) continue;
                SetLiveFocus(slot);
                return true;
            }
            SetLiveFocus(-1);
            return false;
        }

        public bool ActivateFocusedLiveAction()
        {
            if (screen != Screen.Battle || liveFocus < 0 || liveFocus >= battleActions.Count) return false;
            var button = battleButtons[liveFocus];
            if (!button.isActiveAndEnabled || !button.IsInteractable()) return false;
            button.onClick.Invoke();
            return true;
        }

        private void SetLiveFocus(int slot)
        {
            if (liveFocus == slot) return;
            if (liveFocus >= 0 && liveFocus < battleFocusOutlines.Count)
                battleFocusOutlines[liveFocus].enabled = false;
            liveFocus = slot;
            if (slot >= 0 && slot < battleFocusOutlines.Count)
                battleFocusOutlines[slot].enabled = true;
        }

        private void PollLiveActionKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.tabKey.wasPressedThisFrame) return;
            if (keyboard.ctrlKey.isPressed) ActivateFocusedLiveAction();
            else MoveLiveActionFocus(keyboard.shiftKey.isPressed ? -1 : 1);
        }

        /// <summary>Disables pointer launch after submission (the coordinator also validates the action).</summary>
        public void SetLaunchInteractable(bool canLaunch)
        {
            Initialize(dispatch);
            if (launchEnabled == canLaunch) return;
            launchEnabled = canLaunch;
            launchButton.interactable = canLaunch;
            if (!canLaunch) SetText(launchFeedback, "LAUNCH / SUBMITTED");
        }

        /// <summary>Charge is normalized (0 to 1); aim is the signed angle in degrees.</summary>
        public void ShowLaunch(float charge, float aim, string status)
        {
            Initialize(dispatch);
            Switch(Screen.Launch);
            float power = Mathf.Clamp01(Safe(charge));
            float angle = Safe(aim);
            chargeMeter.Set(power);
            int percentage = Mathf.RoundToInt(power * 100f);
            if (displayedCharge != percentage)
            {
                displayedCharge = percentage;
                SetText(chargeText, $"{percentage}%");
            }
            bool onTarget = Mathf.Abs(power - .8f) <= .04f;
            chargeText.color = onTarget ? TargetGreen : Cyan;
            SetText(launchFeedback, !launchEnabled ? "LAUNCH / SUBMITTED" :
                onTarget ? "LAUNCH / ON TARGET" : power < .8f ? "LAUNCH / BELOW TARGET" : "LAUNCH / ABOVE TARGET");
            launchFeedback.color = onTarget && launchEnabled ? TargetGreen : Cyan;
            powerMarker.anchorMin = new Vector2(power, 0);
            powerMarker.anchorMax = new Vector2(power, 1);
            int aimTenths = Mathf.RoundToInt(angle * 10f);
            if (displayedAim != aimTenths)
            {
                displayedAim = aimTenths;
                SetText(aimText, $"{aimTenths / 10f:+0.0;-0.0;0.0}°");
            }
            float position = Mathf.Clamp01(0.5f + angle / 90f);
            aimMarker.anchorMin = new Vector2(position, 0);
            aimMarker.anchorMax = new Vector2(position, 1);
            SetText(launchStatus, status ?? string.Empty);
        }

        private void Switch(Screen next)
        {
            if (screen == next) return;
            if (next != Screen.Menu)
            {
                ClearDisplayStepperLayout();
                ClearShopLayout();
                ClearSettingsShowcase();
                ClearHomeShowcase();
                ClearCareerDashboard();
                ClearCareerResults();
                ClearCareerRival();
                ClearMenuExtras();
                ClearPreview();
            }
            if (screen == Screen.Battle)
            {
                ClearBattleActions();
                ClearTacticalFeedback();
                SetIndexedHudVisible(false);
            }
            if (next == Screen.Launch) SetLaunchInteractable(true);
            screen = next;
            menu.gameObject.SetActive(next == Screen.Menu);
            battle.gameObject.SetActive(next == Screen.Battle);
            launch.gameObject.SetActive(next == Screen.Launch);
            if (next != Screen.Menu && EventSystem.current != null)
            {
                var selection = EventSystem.current.currentSelectedGameObject;
                if (selection != null && selection.transform.IsChildOf(menu))
                    EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var events = new GameObject("HUD Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(overlay.transform, false);
        }

        private void BuildMenu(RectTransform root)
        {
            menu = Region(root, "Menu screen", Vector2.zero, Vector2.one);
            menuBackdrop = Image(menu, new Color32(7, 13, 23, 218), false);
            InstallMenuBackdropVfx(menuBackdrop);
            menuSafe = Region(menu, "Menu safe area", Vector2.zero, Vector2.one);
            ApplySafeArea(menuSafe);
            var shell = menuShell = Region(menuSafe, "Menu panel", new Vector2(.18f, .06f), new Vector2(.82f, .94f));
            RestoreMenuShell();
            Image(shell, Panel, false);
            AddChrome(shell, false);
            var accent = Region(shell, "Header accent", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -5), Vector2.zero);
            Image(accent, Cyan, false);
            var brand = Region(shell, "Brand", new Vector2(0, 1), Vector2.one,
                new Vector2(44, -62), new Vector2(-44, -25));
            Label(brand, "BEYBLADE  /  COMBAT SIMULATOR", 20, Cyan, TextAnchor.MiddleLeft, true);
            var title = Region(shell, "Title", new Vector2(0, 1), Vector2.one,
                new Vector2(44, -132), new Vector2(-44, -64));
            menuTitle = Label(title, "", 44, Ink, TextAnchor.MiddleLeft, true);
            FitText(menuTitle, 26, 44);
            var rule = Region(shell, "Header divider", new Vector2(0, 1), Vector2.one,
                new Vector2(44, -148), new Vector2(-44, -146));
            Image(rule, Line, false);

            scrollRegion = Region(shell, "Scrollable content", Vector2.zero, Vector2.one,
                new Vector2(44, 60), new Vector2(-44, -164));
            scroll = scrollRegion.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45;
            viewport = Region(scrollRegion, "Viewport", Vector2.zero, Vector2.one,
                Vector2.zero, new Vector2(-18, 0));
            Image(viewport, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Region(viewport, "Content", new Vector2(0, 1), Vector2.one);
            content.pivot = new Vector2(.5f, 1);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 6, 4, 12);
            layout.spacing = 13;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            var track = Region(scrollRegion, "Scroll track", new Vector2(1, 0), Vector2.one,
                new Vector2(-9, 0), Vector2.zero);
            Image(track, Line, true);
            var area = Region(track, "Handle area", Vector2.zero, Vector2.one);
            var handle = Region(area, "Handle", Vector2.zero, Vector2.one);
            var handleImage = Image(handle, Muted, true);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var body = Region(content, "Description", Vector2.zero, Vector2.one);
            menuBody = Label(body, "", 26, Muted, TextAnchor.UpperLeft);
            menuBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            menuBody.verticalOverflow = VerticalWrapMode.Overflow;
            menuBody.lineSpacing = 1.2f;

            actionDock = Region(shell, "Pinned result actions", Vector2.zero, new Vector2(1, 0),
                new Vector2(44, 60), new Vector2(-44, 60));
            actionDock.gameObject.SetActive(false);
            var footer = Region(shell, "Footer", Vector2.zero, new Vector2(1, 0),
                new Vector2(44, 6), new Vector2(-44, 54));
            menuFooter = Label(Region(footer, "Footer instruction", Vector2.zero, Vector2.one),
                "PgUp / PgDn: read • Mouse / keyboard / gamepad", 21, Muted, TextAnchor.MiddleLeft);
            FitText(menuFooter, 19, 21);
            inspectArena = CreateLiveButton(Region(shell, "Inspect arena action", new Vector2(.58f, 0), new Vector2(1, 0),
                new Vector2(0, 8), new Vector2(-44, 54)), "Inspect arena", null, true);
            inspectArena.onClick.AddListener(() => SetArenaInspection(true));
            inspectArena.gameObject.SetActive(false);
            returnFromInspection = CreateLiveButton(Region(menuSafe, "Return from arena inspection", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-340, 18), new Vector2(-18, 80)), "Return to results view", null, true);
            returnFromInspection.onClick.AddListener(() => SetArenaInspection(false));
            returnFromInspection.gameObject.SetActive(false);

            labNavigation = Region(shell, "Lab navigation", new Vector2(0, 1), Vector2.one,
                new Vector2(44, -217), new Vector2(-44, -157));
            for (int i = 0; i < LabJumpLabels.Length; i++)
            {
                int group = i;
                var jump = CreateLiveButton(Region(labNavigation, "Lab jump", new Vector2(i / 4f, 0),
                    new Vector2((i + 1) / 4f, 1), new Vector2(3, 0), new Vector2(-3, 0)),
                    LabJumpLabels[i], null, false);
                jump.onClick.AddListener(() => JumpLab(group));
                labJumpButtons.Add(jump);
            }
            labNavigation.gameObject.SetActive(false);
            labSummary = Region(menuSafe, "Lab overview panel", new Vector2(.64f, .08f), new Vector2(.96f, .62f));
            Image(labSummary, Panel, false);
            FitText(Label(Region(labSummary, "Overview heading", new Vector2(0, 1), Vector2.one,
                new Vector2(16, -55), new Vector2(-16, -8)), "CURRENT CONFIGURATION", 22, Ink, TextAnchor.MiddleLeft, true), 16, 22);
            var summaryViewport = Region(labSummary, "Overview viewport", Vector2.zero, Vector2.one,
                new Vector2(16, 16), new Vector2(-34, -60));
            Image(summaryViewport, Color.clear, true);
            summaryViewport.gameObject.AddComponent<RectMask2D>();
            var summaryContent = Region(summaryViewport, "Overview content", new Vector2(0, 1), Vector2.one);
            summaryContent.pivot = new Vector2(.5f, 1);
            labSummaryText = Label(summaryContent, "", 22, Ink, TextAnchor.UpperLeft);
            labSummaryText.verticalOverflow = VerticalWrapMode.Overflow;
            labSummaryText.lineSpacing = 1.1f;
            summaryContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            labSummaryScroll = labSummary.gameObject.AddComponent<ScrollRect>();
            labSummaryScroll.horizontal = false;
            labSummaryScroll.vertical = true;
            labSummaryScroll.movementType = ScrollRect.MovementType.Clamped;
            labSummaryScroll.scrollSensitivity = 45;
            labSummaryScroll.viewport = summaryViewport;
            labSummaryScroll.content = summaryContent;
            var summaryTrack = Region(labSummary, "Overview scroll track", new Vector2(1, 0), Vector2.one,
                new Vector2(-27, 16), new Vector2(-16, -60));
            Image(summaryTrack, Line, true);
            var summaryHandleArea = Region(summaryTrack, "Overview handle area", Vector2.zero, Vector2.one);
            var summaryHandle = Region(summaryHandleArea, "Overview handle", Vector2.zero, Vector2.one);
            var summaryScrollbar = summaryTrack.gameObject.AddComponent<Scrollbar>();
            summaryScrollbar.direction = Scrollbar.Direction.BottomToTop;
            summaryScrollbar.handleRect = summaryHandle;
            summaryScrollbar.targetGraphic = Image(summaryHandle, Muted, true);
            summaryScrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            labSummaryScroll.verticalScrollbar = summaryScrollbar;
            labSummaryScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            labSummary.gameObject.SetActive(false);
        }

        private Button ActionButton(string action, bool primary)
        {
            var rect = Region(content, "Action", Vector2.zero, Vector2.one);
            var image = Image(rect, Dark, true);
            var size = rect.gameObject.AddComponent<LayoutElement>();
            size.minHeight = 62;
            size.preferredHeight = 62;
            var button = rect.gameObject.AddComponent<HudActionButton>();
            button.targetGraphic = image;

            var stripe = Region(rect, "Accent", Vector2.zero, new Vector2(0, 1),
                Vector2.zero, new Vector2(4, 0));
            Image(stripe, primary ? Cyan : Line, false);
            var caption = Region(rect, "Caption", Vector2.zero, Vector2.one,
                new Vector2(22, 4), new Vector2(-42, -4));
            var label = Label(caption, action ?? "", 25, Ink, TextAnchor.MiddleLeft, true);
            FitText(label, 18, 25);
            menuCaptions.Add(label);
            var reason = Label(Region(rect, "Availability reason", Vector2.zero, new Vector2(1, .58f),
                new Vector2(22, 5), new Vector2(-42, -2)), "", 20, Muted, TextAnchor.UpperLeft);
            FitText(reason, 19, 20);
            reason.gameObject.SetActive(false);
            menuReasons.Add(reason);
            var arrow = Region(rect, "Arrow", new Vector2(1, 0), Vector2.one,
                new Vector2(-43, 0), new Vector2(-12, 0));
            Label(arrow, "›", 32, Cyan, TextAnchor.MiddleCenter, true);
            button.ConfigureStyle(primary, highContrast, label);
            AddChrome(rect, true);
            InstallMenuButtonVfx(button);
            button.onClick.AddListener(() =>
            {
                if (button.isActiveAndEnabled && button.IsInteractable()) dispatch?.Invoke(action);
            });
            return button;
        }

        private Button CreateLiveButton(RectTransform rect, string caption, string action, bool primary)
        {
            var background = Image(rect, Dark, true);
            var button = rect.gameObject.AddComponent<HudActionButton>();
            button.targetGraphic = background;
            // Gameplay owns keyboard shortcuts, so avoid a simultaneous UI submit.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = Label(Region(rect, "Caption", Vector2.zero, Vector2.one,
                new Vector2(8, 3), new Vector2(-8, -3)), caption, 25, Ink, TextAnchor.MiddleCenter, true);
            FitText(label, 17, 25);
            button.ConfigureStyle(primary, highContrast, label);
            AddChrome(rect, true);
            if (action != null) button.onClick.AddListener(() => dispatch?.Invoke(action));
            return button;
        }

        private static void FitText(Text label, int min, int max)
        {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(max, Mathf.Max(min, 15));
            label.resizeTextMaxSize = max;
        }

        private void BuildBattle(RectTransform root)
        {
            battleHudProfile=Resources.Load<BattleHudProfile>("Vfx/BattleHudProfile");
            battle = Region(root, "Battle screen", Vector2.zero, Vector2.one);
            ApplySafeArea(battle);
            player = BuildFighter(battle, "PLAYER 01", Cyan, false);
            rival = BuildFighter(battle, "OPPONENT 02", Orange, true);

            var clock = matchClock = Region(battle, "Match clock", new Vector2(.42f, 1), new Vector2(.58f, 1),
                new Vector2(4, -86), new Vector2(-4, -16));
            BattleGlass(clock);
            var clockTag = Region(clock, "Clock label", new Vector2(0, .62f), Vector2.one);
            Label(clockTag, "MATCH TIME", 17, Muted, TextAnchor.MiddleCenter, true);
            var value = Region(clock, "Time", Vector2.zero, new Vector2(1, .66f));
            elapsedText = Label(value, "00:00", 34, Ink, TextAnchor.MiddleCenter, true);
            FitText(elapsedText, 20, 34);

            var banner = Region(battle, "Match status", new Vector2(.08f, 0), new Vector2(.92f, 0),
                new Vector2(0, 24), new Vector2(0, 88));
            battleStatusBanner = banner;
            BattleGlass(banner);
            AddChrome(banner, false);
            battleStatus = Label(Region(banner, "Text", Vector2.zero, Vector2.one,
                new Vector2(14, 5), new Vector2(-14, -5)), "", 24, Ink, TextAnchor.MiddleCenter);
            FitText(battleStatus, 20, 24);
            battleActionDock = Region(battle, "Battle action dock", new Vector2(.06f, 0), new Vector2(.94f, 0),
                new Vector2(0, 24), new Vector2(0, 86));
            battleActionDock.gameObject.SetActive(false);
            liveHintPanel = Region(battle, "Live keyboard navigation", new Vector2(.06f, 0), new Vector2(.94f, 0),
                new Vector2(0, 1), new Vector2(0, LiveDockBottom - 2f));
            BattleGlass(liveHintPanel);
            liveKeyboardHint = Label(Region(liveHintPanel, "Keyboard hint", Vector2.zero, Vector2.one),
                "Tab / Shift+Tab: choose action   •   Ctrl+Tab: activate focused action",
                21, Ink, TextAnchor.MiddleCenter, true);
            FitText(liveKeyboardHint, 20, 21);
            liveHintPanel.gameObject.SetActive(false);

            tacticalPanel = Region(battle, "Tactical feedback", new Vector2(.08f, 0), new Vector2(.92f, 0),
                new Vector2(0, 96), new Vector2(0, 192));
            BattleGlass(tacticalPanel);
            tacticalDirection = Label(Region(tacticalPanel, "Steering direction", new Vector2(0, .5f), new Vector2(.45f, 1),
                new Vector2(16, 0), new Vector2(-8, -4)), "STEERING / NEUTRAL", 22, Cyan, TextAnchor.MiddleLeft, true);
            FitText(tacticalDirection, 19, 22);
            tacticalCost = Label(Region(tacticalPanel, "Steering energy", new Vector2(.45f, .5f), Vector2.one,
                new Vector2(8, 0), new Vector2(-16, -4)), "", 22, Ink, TextAnchor.MiddleRight, true);
            FitText(tacticalCost, 19, 22);
            tacticalControls = Label(Region(tacticalPanel, "Steering controls", Vector2.zero, new Vector2(1, .5f),
                new Vector2(16, 4), new Vector2(-16, 0)), "", 20, Muted, TextAnchor.MiddleCenter);
            FitText(tacticalControls, 20, 20);
            tacticalMomentumTrack=Region(tacticalPanel,"Momentum track",new Vector2(.04f,1),new Vector2(.96f,1),new Vector2(0,-5),Vector2.zero);
            Image(tacticalMomentumTrack,Dark,false);
            tacticalMomentum=Image(Region(tacticalMomentumTrack,"Momentum fill",Vector2.zero,new Vector2(0,1)),Cyan,false);
            tacticalMomentumTrack.gameObject.SetActive(false);
            tacticalPanel.gameObject.SetActive(false);
            UpdateBattleStatusLayout();
        }

        private FighterCard BuildFighter(RectTransform parent, string name, Color color, bool right)
        {
            var card = Region(parent, name, new Vector2(right ? .63f : 0, 1),
                new Vector2(right ? 1 : .37f, 1),
                new Vector2(right ? 0 : 16, -226), new Vector2(right ? -16 : 0, -16));
            if(right)legacyRivalRoot=card;else legacyPlayerRoot=card;
            BattleGlass(card);
            AddChrome(card, false);
            var stripe = Region(card, "Color", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -4), Vector2.zero);
            Image(stripe, color, false);
            var identity = Region(card, "Identity", new Vector2(0, 1), Vector2.one,
                new Vector2(14, -43), new Vector2(-14, -6));
            identity.anchorMax = new Vector2(.56f, 1);
            FitText(Label(identity, name, 22, color, TextAnchor.MiddleLeft, true), 14, 22);
            var rpm = Region(card, "Spin speed", new Vector2(0, 1), Vector2.one,
                new Vector2(14, -84), new Vector2(-14, -43));
            var rpmText = Label(rpm, "0 RPM", 34, Ink, TextAnchor.MiddleLeft, true);
            FitText(rpmText,20,34);

            var cardState = Region(card, "State", new Vector2(.56f, 1), Vector2.one,
                new Vector2(0, -43), new Vector2(-14, -6));
            var stateText = Label(cardState, "READY", 21, Muted, TextAnchor.MiddleRight, true);
            FitText(stateText, 19, 21);

            var stability = CreateLabeledMeter(card, "STABILITY", color, -100, false);
            var stress = CreateLabeledMeter(card, "BURST STRESS", Orange, -151, true);
            var warning = Image(Region(card,"Low stability warning",Vector2.zero,new Vector2(1,0),
                Vector2.zero,new Vector2(0,3)),new Color32(255,75,95,255),false);
            warning.enabled=false;
            var corner=Image(Region(card,"RPM corner accent",new Vector2(1,1),Vector2.one,
                new Vector2(-30,-9),new Vector2(-8,-6)),color,false);
            return new FighterCard(rpmText, stateText, stability, stress,warning,corner,color,battleHudProfile);
        }

        private BattleHudMeter CreateLabeledMeter(RectTransform parent, string title, Color color, float top,bool stress)
        {
            var row = Region(parent, title, new Vector2(0, 1), Vector2.one,
                new Vector2(14, top - 40), new Vector2(-14, top + 4));
            // Leave a full font line box above the track at both reference
            // resolutions. The previous 16.96-unit text box could truncate all glyphs.
            var label = Region(row, "Label", new Vector2(0, .30f), new Vector2(.65f,1),
                Vector2.zero,new Vector2(-4,0));
            var heading = Label(label, title, 21, Muted, TextAnchor.MiddleLeft, true);
            FitText(heading,19,21);
            heading.verticalOverflow=VerticalWrapMode.Overflow;
            var value = Region(row, "Value", new Vector2(.65f, .30f), Vector2.one);
            var text = Label(value, "0%", 21, Ink, TextAnchor.MiddleRight, true);
            FitText(text,19,21);
            text.verticalOverflow=VerticalWrapMode.Overflow;
            var bar = Region(row, "Bar", Vector2.zero, new Vector2(1, .23f));
            Image(bar,Line,false);
            var fill=Region(bar,"Fill",Vector2.zero,new Vector2(0,1));
            var fillImage=Image(fill,color,false);
            var tip=Image(Region(fill,"Glow tip",new Vector2(1,0),Vector2.one,
                new Vector2(-3,0),Vector2.zero),new Color32(255,245,220,255),false);
            tip.enabled=false;
            return new BattleHudMeter(fill,fillImage,tip,text,color,stress,battleHudProfile);
        }

        private void BattleGlass(RectTransform rect)
        {
            Image(rect,Panel,false);
            var surface=rect.gameObject.AddComponent<BattleHudSurface>();
            surface.Configure(false,highContrast);
            battleSurfaces.Add(surface);
        }

        private void RefreshBattlePolish()
        {
            foreach(var surface in battleSurfaces)if(surface)surface.SetContrast(highContrast);
            if(player!=null)player.RefreshAccessibility(PresentationReducedMotion||battleStaticMotion||highContrast,highContrast);
            if(rival!=null)rival.RefreshAccessibility(PresentationReducedMotion||battleStaticMotion||highContrast,highContrast);
        }

        private void BuildLaunch(RectTransform root)
        {
            launch = Region(root, "Launch screen", Vector2.zero, Vector2.one);
            ApplySafeArea(launch);
            var panel = Region(launch, "Launch console", new Vector2(.10f, 0), new Vector2(.90f, 0),
                new Vector2(0, 32), new Vector2(0, 307));
            Image(panel, Panel, false);
            AddChrome(panel, false);
            Image(Region(panel, "Accent", new Vector2(0, 1), Vector2.one,
                new Vector2(0, -4), Vector2.zero), Cyan, false);
            launchFeedback = Label(Region(panel, "Title", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -51), new Vector2(-26, -9)),
                "LAUNCH  /  READY", 30, Cyan, TextAnchor.MiddleLeft, true);
            FitText(launchFeedback, 20, 30);

            Label(Region(panel, "Charge label", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -91), new Vector2(-26, -57)),
                "LAUNCH POWER  /  TARGET 80%", 21, Ink, TextAnchor.MiddleLeft, true);
            chargeText = Label(Region(panel, "Charge percent", new Vector2(.5f, 1), Vector2.one,
                new Vector2(0, -91), new Vector2(-26, -57)),
                "0%", 24, Cyan, TextAnchor.MiddleRight, true);
            var powerTrack = Region(panel, "Power gauge", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -116), new Vector2(-26, -97));
            chargeMeter = MakeMeter(powerTrack, Cyan, null);
            Image(Region(powerTrack, "Target zone", new Vector2(.76f, 0), new Vector2(.84f, 1)),
                new Color32(126, 247, 172, 95), false);
            Image(Region(powerTrack, "80 percent target", new Vector2(.8f, 0), new Vector2(.8f, 1),
                new Vector2(-4, -4), new Vector2(4, 4)), Dark, false);
            Image(Region(powerTrack, "Target line", new Vector2(.8f, 0), new Vector2(.8f, 1),
                new Vector2(-2, -4), new Vector2(2, 4)), Ink, false);
            powerMarker = Region(powerTrack, "Current charge marker", Vector2.zero, new Vector2(0, 1),
                new Vector2(-5, -5), new Vector2(5, 5));
            Image(powerMarker, Dark, false);
            Image(Region(powerMarker, "Current charge center", Vector2.zero, Vector2.one,
                new Vector2(3, 0), new Vector2(-3, 0)), Ink, false);

            Label(Region(panel, "Aim label", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -158), new Vector2(-26, -124)),
                "AIM ANGLE  /  ±45°", 21, Ink, TextAnchor.MiddleLeft, true);
            aimText = Label(Region(panel, "Aim degrees", new Vector2(.5f, 1), Vector2.one,
                new Vector2(0, -158), new Vector2(-26, -124)),
                "0.0°", 24, Cyan, TextAnchor.MiddleRight, true);
            var aimTrack = Region(panel, "Aim gauge", new Vector2(0, 1), Vector2.one,
                new Vector2(26, -181), new Vector2(-26, -169));
            Image(aimTrack, Line, false);
            Image(Region(aimTrack, "Center", new Vector2(.5f, 0), new Vector2(.5f, 1),
                new Vector2(-1, -4), new Vector2(1, 4)), Muted, false);
            aimMarker = Region(aimTrack, "Aim marker", new Vector2(.5f, 0), new Vector2(.5f, 1),
                new Vector2(-5, -4), new Vector2(5, 4));
            Image(aimMarker, Cyan, false);

            launchStatus = Label(Region(panel, "Instructions", Vector2.zero, new Vector2(1, 0),
                new Vector2(26, 13), new Vector2(-235, 79)), "", 24, Ink, TextAnchor.MiddleLeft);
            var execute = Region(panel,"Execute launch",new Vector2(1,0),new Vector2(1,0),
                new Vector2(-220,14),new Vector2(-26,76));
            launchButton = CreateLiveButton(execute, "LAUNCH", "Execute launch", true);
            FitText(launchStatus, 18, 24);
        }

        private Meter MakeMeter(RectTransform track, Color color, Text value)
        {
            Image(track, Line, false);
            var fill = Region(track, "Fill", Vector2.zero, new Vector2(0, 1));
            Image(fill, color, false);
            return new Meter(fill, value);
        }

        private static RectTransform Region(Transform parent, string name, Vector2 min, Vector2 max,
            Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin ?? Vector2.zero;
            rect.offsetMax = offsetMax ?? Vector2.zero;
            return rect;
        }

        private Text Label(RectTransform rect, string value, int size, Color color,
            TextAnchor align, bool bold = false)
        {
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.color = Theme(color);
            label.text = value;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private Image Image(RectTransform rect, Color color, bool raycast)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Theme(color);
            image.raycastTarget = raycast;
            return image;
        }

        private static void SetText(Text label, string value)
        {
            if (label.text != value) label.text = value;
        }

        private static float Safe(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
        }

        // Page keys also reach text and graphs when every action is pinned outside
        // the scroll viewport. They never dispatch or change the selected action.
        private bool PollMenuPaging()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            int direction = (keyboard.pageUpKey.wasPressedThisFrame ? 1 : 0) -
                            (keyboard.pageDownKey.wasPressedThisFrame ? 1 : 0);
            if (direction == 0) return false;
            Canvas.ForceUpdateCanvases();
            float range = content.rect.height - viewport.rect.height;
            if (range <= .1f) return false;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                direction * .85f * viewport.rect.height / range);
            return true;
        }

        // Keyboard/gamepad navigation keeps the focused action visible in the scrolling menu.
        private void LateUpdate()
        {
            if (overlay == null) return;
            if (DisplayGeometryChanged())
            {
                RefreshDisplayLayout();
            }
            if (DisplayConfirmationVisible)
            {
                MaintainDisplayConfirmationFocus();
                return;
            }
            if (screen == Screen.Battle)
            {
                RefreshBattlePolish();
                if (tacticalFrame != Time.frameCount) ClearTacticalFeedback();
                PollLiveActionKeyboard();
                return;
            }
            if (screen != Screen.Menu) return;
            if (inspectingArena) return;
            LayoutPreview();
            var events = EventSystem.current;
            if (events == null) return;
            // CombatGame deliberately disables this module during key capture.
            // Do not interpret the captured PageUp/PageDown binding as menu input.
            var inputModule = events.GetComponent<InputSystemUIInputModule>();
            if (inputModule != null && !inputModule.isActiveAndEnabled) return;
            var selection = events.currentSelectedGameObject;
            // A pointer click on a disabled action (or on the scroll background)
            // can clear EventSystem selection. Recover the previous enabled target
            // instead of leaving subsequent keyboard navigation stranded.
            if (selection == null || (selection.transform.IsChildOf(menu) && !IsUsableMenuSelection(selection)))
            {
                var fallback = IsUsableMenuSelection(lastSelection) ? lastSelection.GetComponent<Button>() :
                    FindEnabled(0, buttons.Count, 1) ?? AvailableLocalMenuAction();
                if (fallback != null)
                {
                    selection = fallback.gameObject;
                    events.SetSelectedGameObject(selection);
                }
            }
            if (careerDashboard != null)
            {
                UpdateCareerFocus(selection);
                lastSelection = selection;
                return;
            }
            if (PollMenuPaging())
            {
                lastSelection = selection;
                return;
            }
            if (selection == lastSelection) return;
            lastSelection = selection;
            if (selection == null || !selection.transform.IsChildOf(content)) return;
            var selected = selection.transform as RectTransform;
            if (selected == null) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected);
            var visible = viewport.rect;
            float range = Mathf.Max(0, content.rect.height - visible.height);
            if (range <= .1f) return;
            if (bounds.max.y > visible.yMax)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition +
                    (bounds.max.y - visible.yMax) / range);
            else if (bounds.min.y < visible.yMin)
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition -
                    (visible.yMin - bounds.min.y) / range);
        }

        private void OnDestroy()
        {
            if (indexedHudTextMeasure != null) ((IDisposable)indexedHudTextMeasure).Dispose();
            ClearResultShowcase();
            if (overlay != null) Destroy(overlay);
        }

        private sealed class Meter
        {
            private readonly RectTransform fill;
            private readonly Text value;
            private int displayedPercent = -1;
            public Meter(RectTransform fill, Text value) { this.fill = fill; this.value = value; }
            public void Set(float fraction)
            {
                fraction = Mathf.Clamp01(Safe(fraction));
                if (!Mathf.Approximately(fill.anchorMax.x, fraction))
                    fill.anchorMax = new Vector2(fraction, 1);
                int percent = Mathf.RoundToInt(fraction * 100f);
                if (value != null && displayedPercent != percent)
                {
                    displayedPercent = percent;
                    SetText(value, $"{percent}%");
                }
            }
        }

        private sealed class FighterCard
        {
            private readonly Text rpm, state;
            private readonly BattleHudMeter stability, stress;
            private readonly Image warning;
            private readonly Image corner;
            private readonly Color team;
            private readonly BattleHudProfile profile;
            private TopState last;
            private bool hasState,previousSnap,previousContrast;
            private float tick,warningPhase;
            private int displayedRpm = -1;
            public FighterCard(Text rpm, Text state, BattleHudMeter stability, BattleHudMeter stress,Image warning,Image corner,Color team,BattleHudProfile profile)
            {
                this.rpm = rpm; this.state = state; this.stability = stability; this.stress = stress;
                this.warning=warning;this.corner=corner;this.team=team;this.profile=profile;
            }

            public void UpdateState(TopState top,float dt,bool snap,bool contrast)
            {
                last=top;hasState=true;previousSnap=snap;previousContrast=contrast;
                float tickLifetime=profile?profile.RpmTickLifetime:.14f;
                int speed = Mathf.RoundToInt(Mathf.Min(Mathf.Abs(Safe(top.Rpm)), 1000000000f));
                if (displayedRpm != speed)
                {
                    if(displayedRpm>=0&&Mathf.Abs(speed-displayedRpm)>=(profile?profile.RpmTickThreshold:10))tick=tickLifetime;
                    displayedRpm = speed;
                    SetText(rpm, $"{speed:N0} RPM");
                }
                SetText(state, top.Burst ? "BURST" : top.Out ? "RING OUT" :
                    Mathf.Abs(Safe(top.Rpm)) < 1 ? "STOPPED" : "SPINNING");
                if(top.Burst||top.Out)snap=true;
                stability.Set(top.Stability,dt,snap,contrast);
                stress.Set(top.BurstStress,dt,snap,contrast);
                tick=snap?0:Mathf.Max(0,tick-dt);
                Color numeral=contrast?Color.white:Color.Lerp(Ink,team,tick/tickLifetime*(profile?profile.RpmTintBlend:.42f));
                if(rpm.color!=numeral)rpm.color=numeral;
                Color cornerTint=contrast?team:Color.Lerp(team,Color.white,tick/tickLifetime*.7f);
                if(corner.color!=cornerTint)corner.color=cornerTint;
                bool low=!top.Burst&&!top.Out&&speed>0&&BattleHudMotion.Fraction(top.Stability)<(profile?profile.WarningStability:.28f);
                if(warning.enabled!=low)warning.enabled=low;
                warningPhase=snap?0:Mathf.Repeat(warningPhase+dt,2f);
                Color edge=new Color32(255,75,95,255);
                edge.a=snap?1f:.72f+.28f*(.5f+.5f*Mathf.Sin(warningPhase*Mathf.PI));
                if(warning.color!=edge)warning.color=edge;
            }

            public void RefreshAccessibility(bool snap,bool contrast)
            {
                if(hasState&&(previousSnap!=snap||previousContrast!=contrast))
                    UpdateState(last,0,snap,contrast);
            }
        }
    }

    /// <summary>
    /// Selectable's default ColorTint multiplies the CanvasRenderer color against
    /// the graphic. Direct vertex colors keep the background dark even when a
    /// selectable is activated, reparented or its renderer is reset.
    /// </summary>
    internal sealed class HudActionButton : Button
    {
        private bool primary, contrast, gold;
        private Text caption;

        public void SetGold(bool value)
        {
            gold = value;
            DoStateTransition(currentSelectionState, true);
        }

        public void ConfigureStyle(bool isPrimary, bool highContrast, Text label)
        {
            primary = isPrimary;
            contrast = highContrast;
            caption = label;
            transition = Transition.None;
            DoStateTransition(currentSelectionState, true);
        }

        public void SetHighContrast(bool enabled)
        {
            contrast = enabled;
            DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            // No tween, ColorBlock multiplier or white source image. All backgrounds
            // are opaque and every state retains a light, readable caption.
            Color32 background;
            switch (state)
            {
                case SelectionState.Disabled:
                    background = contrast ? new Color32(29, 33, 41, 255) : new Color32(38, 46, 58, 255);
                    break;
                case SelectionState.Pressed:
                    background = contrast ? new Color32(10, 34, 48, 255) : new Color32(16, 49, 64, 255);
                    break;
                case SelectionState.Selected:
                    background = contrast ? new Color32(27, 68, 86, 255) : new Color32(36, 76, 100, 255);
                    break;
                case SelectionState.Highlighted:
                    background = contrast ? new Color32(23, 58, 74, 255) : new Color32(40, 79, 98, 255);
                    break;
                default:
                    background = primary
                        ? (contrast ? new Color32(15, 49, 65, 255) : new Color32(28, 65, 82, 255))
                        : (contrast ? new Color32(12, 18, 27, 255) : new Color32(26, 43, 63, 255));
                    break;
            }
            if (gold && state != SelectionState.Disabled)
            {
                switch (state)
                {
                    case SelectionState.Pressed: background = new Color32(218, 157, 57, 255); break;
                    case SelectionState.Selected: background = new Color32(255, 217, 111, 255); break;
                    case SelectionState.Highlighted: background = new Color32(255, 229, 151, 255); break;
                    default: background = new Color32(239, 187, 78, 255); break;
                }
            }
            if (targetGraphic != null)
            {
                targetGraphic.color = background;
                targetGraphic.canvasRenderer.SetColor(Color.white);
            }
            if (caption != null)
            {
                caption.color = state == SelectionState.Disabled
                    ? new Color32(193, 204, 216, 255)
                    : gold ? new Color32(25, 20, 12, 255)
                    : contrast ? Color.white : new Color32(229, 239, 250, 255);
                caption.canvasRenderer.SetColor(Color.white);
            }
        }
    }

    /// <summary>One masked mesh for both RPM traces, using every recorded sample.</summary>
    internal sealed class ReplayRpmGraphic : MaskableGraphic
    {
        private Vector2[][] samples;
        private Color[] colors;

        public void Configure(MatchReplay replay, float duration, float maxRpm, Color a, Color b)
        {
            raycastTarget = false;
            int count=replay.CompetitorCount;
            // A UI mesh must remain below the 65k vertex limit, even for a
            // full eight-slot archive. Preserve first/last recorded samples.
            int sampleCount=Mathf.Min(replay.Count,960);
            samples=new Vector2[count][];
            colors=new Color[count];
            for(int slot=0;slot<count;slot++)
            {
                samples[slot]=new Vector2[sampleCount];
                colors[slot]=slot==0?a:count==2?b:ArenaPresentation.CompetitorTint(slot,0);
            }
            for (int i = 0; i < sampleCount; i++)
            {
                int index=sampleCount==1?0:i*(replay.Count-1)/(sampleCount-1);
                var sample = replay[index];
                float time = duration > 0f ? Fraction(sample.Time / duration) : 0f;
                for(int slot=0;slot<count;slot++)
                    samples[slot][i]=new Vector2(time,Fraction(Mathf.Abs(sample.GetState(slot).Rpm)/maxRpm));
            }
            SetVerticesDirty();
        }

        private static float Fraction(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp01(value);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (samples == null || samples.Length == 0 || samples[0].Length==0) return;
            Rect r = rectTransform.rect;
            if (r.width < 8f || r.height < 8f) return;
            // Inset endpoints just enough to keep line caps inside the plot.
            r = new Rect(r.xMin + 3f, r.yMin + 3f, r.width - 6f, r.height - 6f);
            for(int slot=samples.Length-1;slot>=0;slot--)
                DrawTrace(mesh,samples[slot],r,colors[slot],slot==0?5f:2.5f);
        }

        private static Vector2 Position(Vector2 sample, Rect rect)
        {
            return new Vector2(rect.xMin + sample.x * rect.width, rect.yMin + sample.y * rect.height);
        }

        private static void DrawTrace(VertexHelper mesh, Vector2[] samples, Rect r, Color32 color, float width)
        {
            Vector2 previous = Position(samples[0], r);
            Dot(mesh, previous, width, color);
            for (int i = 1; i < samples.Length; i++)
            {
                Vector2 next = Position(samples[i], r);
                Vector2 direction = next - previous;
                if (direction.sqrMagnitude > 0.000001f)
                {
                    Vector2 side = new Vector2(-direction.y, direction.x).normalized * (width * .5f);
                    Quad(mesh, previous - side, previous + side, next + side, next - side, color);
                }
                Dot(mesh, next, width, color);
                previous = next;
            }
        }

        private static void Dot(VertexHelper mesh, Vector2 center, float width, Color32 color)
        {
            float half = width * .5f;
            Quad(mesh, center + new Vector2(-half, -half), center + new Vector2(-half, half),
                center + new Vector2(half, half), center + new Vector2(half, -half), color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
