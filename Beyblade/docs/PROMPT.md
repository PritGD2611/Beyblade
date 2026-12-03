# PROMPT.md — Fix Fullscreen, Resolution & Display-Mode Problems (Unity)

> Read `AGENTS.md` first and obey it (including §9: **use all 8 sub-agents**). Then read the images in `docs/reference/display/`. Then execute the phases below.

---

## 0. Role

You are the **orchestrator** of 8 sub-agents (AGENTS.md §9) working on an existing Unity game (a spinning-top combat simulator). Your job is to **fix the display system** so the game can run in real full screen at the correct resolution, with every screen laying out correctly at any resolution/aspect ratio, and with a Settings screen that really works.

## 1. What I observed in my screen recording (you can't watch video, so here it is)

Frames are in `docs/reference/display/`. The recording is a 1920×1080 desktop, ~75 seconds, repeatedly clicking **Cycle resolution** (and Cycle display mode) in the game's **Settings** screen.

- The game always runs as a **small floating window** on my desktop (other apps are visible around it). The window title bar shows only minimize and close; the **maximize button is greyed out**. The window never becomes full screen, no matter what I click.
- The Settings screen's Graphics & Gameplay section shows lines like **"1280×1024 • Windowed"**, later **"1440×1080 • Windowed"**, and in the overview also **1680×1050**. So "Cycle resolution" steps through windowed sizes (including **5:4 and 4:3-ish sizes that don't match my 16:9 monitor**), and the mode always stays **Windowed**. "Cycle display mode" visibly does nothing useful.
- Each resolution change **resizes and moves the window** rather than filling the screen.
- **Layout problems**: at **1280×1024** the Settings content is **clipped at the bottom**: the "Keyboard controls" button is cut off and a scrollbar appears. At **1440×1080** everything fits but the UI panel leaves **empty dark margins** around it instead of using the window. The UI doesn't scale/adapt consistently with the window size.
- Settings screen buttons: Change difficulty, Cycle display mode, Toggle camera shake, VFX quality, Cycle graphics quality, Cycle resolution, Toggle camera mode. Status text also shows "Quality: PC • VFX High", "Camera: Dynamic (session only)".

## 2. Goals in plain words (from the user)

"No matter how many times I change resolution settings, I'm not getting a **full-screen** video/game. **Fix these resolution issues.**"

So: the game must be able to go **properly fullscreen** (and by default should), match my monitor's resolution, look correct (no clipping, no stretching, no black or empty margins), and the settings must actually do what they say.

## 3. Required behavior (spec)

**3.1 Display modes**
- **Fullscreen Window (borderless)**: *default on first launch*; uses the monitor's native desktop resolution; fast alt-tab.
- **Exclusive Fullscreen**: where the platform supports it; selectable resolution + refresh rate.
- **Windowed**: resizable by dragging, **maximize button works**, remembers size and position between runs, never larger than the usable desktop area, title bar not off-screen.
- Mode changes take effect immediately and are **read back and verified** after a frame or two; if the engine didn't apply them, show an honest message and log it.

**3.2 Resolution list**
- Built from `Screen.resolutions` (real supported modes), de-duplicated, sorted, **minimum 1280×720** (allow lower only if nothing else exists), grouped/labelled by aspect (16:9, 16:10, 21:9, 4:3, 5:4…), with **refresh rate** options, and the **native resolution labelled "(Native)"** and pre-selected.
- In Fullscreen Window mode the resolution is the desktop's: disable the control and show "Native — 1920×1080", and offer a **Render scale** option (e.g. 50–100 %, default 100 %) as the way to trade quality for speed (only if the render pipeline supports it cleanly; otherwise document and skip).
- Replace "Cycle resolution" / "Cycle display mode" **cycle buttons** with proper **dropdown or left/right stepper controls** (keyboard, mouse and gamepad friendly) that show the current value, plus an **Apply** (or auto-apply with revert) flow.
- **Revert safety**: after changing mode/resolution/refresh, show "Keep these settings? Reverting in 15 s" with Keep / Revert; auto-revert if no answer. Always provide **Reset display settings** (Settings button, and a startup flag or key combo e.g. hold Shift on launch) to recover from a bad state.

**3.3 Hotkeys and system integration**
- **Alt+Enter** and **F11** toggle between Fullscreen Window and Windowed (remember the last windowed size/position).
- Works with multiple monitors: choose target display (list monitors by name/resolution), default to the display the window is on; handle monitor unplug/change gracefully (fall back to native of the primary display).
- Handles **Windows DPI scaling (100–200 %)** so "1920×1080" isn't bigger than the screen; document the Player Settings used.
- Handles focus loss/regain, minimize/restore, and desktop resolution change while running (react to `DisplayChanged`).
- Persist settings under versioned keys (`display.v2.*`), with migration from existing keys, and **apply them at startup before the first menu is drawn** (no flash of the wrong size).

**3.4 Layout correctness at every aspect/resolution**
- **All screens**: Main menu, Single-player setup, Battle HUD (with **2, 4 and 8** participants — the game now supports 2–8), Pause menu, Result/Analytics screen (with scoreboard for N), Online lobby (up to 8 slots), Settings, Replays/Statistics.
- No clipped or overlapping elements, no unreachable buttons, no accidental scrollbars unless content truly exceeds the height; no huge empty margins; text stays readable (min font size rule) and not truncated.
- Support aspects **4:3, 5:4, 16:10, 16:9, 21:9, 32:9**, and a narrow/tall window (e.g. 900×1200) without breaking (may switch to a compact layout). Support minimum window 1024×576 (document if you choose a higher minimum).
- Use proper anchors, `CanvasScaler` settings (reference resolution + match/expand mode chosen per aspect), layout groups with content size fitters, scroll views where needed, and **safe-area** handling (notches/ultrawide edges). Remove hard-coded pixel layouts. For ultrawide, keep HUD within a central safe region and let backgrounds extend.
- **Settings screen specifically**: all four sections (Audio, Graphics & Gameplay, Accessibility, Keyboard controls) must be fully visible/reachable at 1280×720 up to 3840×2160 and at 1280×1024; the panel should use available space sensibly (max width on ultrawide), and the page scrolls only if needed with a visible scrollbar and mouse-wheel/gamepad scrolling.

**3.5 3D view, cameras and effects**
- Battle camera uses **Hor+ behavior** (keep the intended horizontal framing; widen on ultrawide, and cap to avoid showing outside the arena/skybox; on narrow/tall, increase vertical FOV so the arena isn't cropped). Offer an option **Pillarbox/Letterbox (lock 16:9)** as an alternative if users prefer; default = Hor+.
- Menu 3D previews (Assembled top, Current top, pedestal) use **render textures that resize** with their UI rect (and use correct aspect); no stretching/blurry upscaling.
- Post-processing, bloom, screen-space/full-screen VFX (white-out flashes, speed lines, vignettes), and any off-screen buffers **recreate/resize correctly** when resolution changes; no black bars, no one-frame glitches. Existing VFX quality tiers continue to work.

**3.6 Settings screen truthfulness**
- Show **actual** values read from the engine: mode, resolution, refresh rate, aspect, monitor, DPI scale, current FPS cap/VSync, and (if render scale exists) render resolution. If chosen ≠ actual, show both and a short reason.
- Add VSync (On/Off) and FPS cap (30/60/120/144/Unlimited) options if not present (applied via the display manager).
- Keep existing controls (Graphics quality, VFX quality, camera shake, camera mode, difficulty, audio, accessibility) working; keep the sci-fi visual style.

## 4. Phased plan (sub-agent assignment in brackets)

Work in order. Commit after each phase and post a short report (files changed, behavior change, how to verify, what's next).

### Phase 0 — Recon & root causes (read-only) [Sub-agent 1; others assist read-only]
- Follow AGENTS.md §4. Write `docs/display/PROJECT_NOTES.md` and `docs/display/ROOT_CAUSES.md`.
- **Confirm or reject these hypotheses with evidence** (file/line or setting values):
  1. Player Settings default to **Windowed** (`fullscreenMode`), **Resizable Window off** (explains the greyed maximize button), **Allow Fullscreen Switch** off, and a small default window size.
  2. The code calls `Screen.SetResolution(w, h, false)` or `FullScreenMode.Windowed` always; or the "display mode" setting is saved but never applied (or applied before the resolution, so it's overwritten).
  3. The resolution list is **hard-coded** (including 1280×1024, 1440×1080, 1680×1050) instead of `Screen.resolutions`, and is not filtered by the monitor's aspect/native resolution.
  4. In borderless fullscreen the code requests a resolution ≠ desktop, so nothing happens.
  5. UI uses a `CanvasScaler` with a fixed reference resolution/match value (or absolute sizes), so it clips at 5:4 and leaves margins at 4:3; the Settings layout has a fixed-height panel and a scroll view that doesn't size to content.
  6. Cameras/render textures assume 16:9 or are created once at a fixed size.
  7. Windows DPI scaling affects the window size.
- Write `docs/display/PLAN.md` + `docs/display/CONTRACTS.md` (API for `DisplaySettingsManager`, `DisplayChanged` event, `ResolutionOption`, settings schema). **No code changes until both exist.**

### Phase 1 — Layout test harness first [Sub-agent 8, with 1]
- Build the harness from AGENTS.md §7.3 and capture a **baseline** (screenshots + a report listing every clipped/overlapping/unreachable element per screen per resolution). Save to `docs/display/reports/baseline.md`. This proves the problems and later proves the fix.

### Phase 2 — Display Manager core [Sub-agent 2; Sub-agent 3 supplies option lists]
- Implement `DisplaySettingsManager` (single owner of display APIs): set mode + resolution + refresh with the correct `Screen.SetResolution(w, h, FullScreenMode, RefreshRate)` overload, apply-then-verify over 1–2 frames, persistence with versioned keys + migration, **startup apply**, `DisplayChanged` event, revert timer API, reset-to-defaults, and logging of every request/result.
- Windowed mode: remember size/position (clamp to visible desktop), restore on switch back.
- Hotkeys Alt+Enter / F11 (coordinate with Sub-agent 6).

### Phase 3 — Resolution & monitor logic [Sub-agent 3]
- Pure, unit-tested code: enumerate from `Screen.resolutions`, dedupe by size (keep refresh variants), filter (≥ 1280×720), classify aspect, mark native, choose sensible defaults, find nearest-valid for saved values that no longer exist (monitor changed), multi-monitor list/selection, DPI handling notes. Render-scale option if feasible.

### Phase 4 — UI scaling & layout [Sub-agent 4]
- Audit and fix every screen (list in §3.4). Choose a consistent canvas strategy (e.g. `Scale With Screen Size`, reference 1920×1080, `Match` driven by aspect: width-biased for wide, height-biased for tall/narrow, or a custom adaptive scaler), anchors/stretch, layout groups, scroll views, safe area. Add compact layouts for narrow aspects. Ensure 8-participant HUD and scoreboard fit.
- Fix the **Settings** layout first (it's the screen in my recording): no clipping at 1280×1024 and no dead margins at 1440×1080.

### Phase 5 — Camera & rendering for aspect [Sub-agent 5]
- Implement Hor+ camera handling (+ optional lock-16:9 letterbox mode), resizable menu render textures, and resize-safe post/VFX buffers. Verify the existing VFX system (white-out, speed lines, vignette, bloom) still looks right at ultrawide and tall aspects; fix issues in your own code and hand requests to the VFX owners via `REQUESTS.md`.

### Phase 6 — Settings UI/UX & input [Sub-agent 6]
- Replace the cycle buttons with real dropdown/stepper controls; add Display Mode, Resolution, Refresh rate, Monitor, VSync, FPS cap, (Render scale), Apply / Keep-or-Revert dialog, Reset display settings. Show **actual vs chosen** values. Keyboard/mouse/gamepad navigation. Alt+Enter and F11. Keep the neon style and all existing settings.

### Phase 7 — Build & Player Settings [Sub-agent 7; orchestrator applies edits]
- Set sensible defaults in Player Settings for Windows standalone: **Fullscreen Mode = Fullscreen Window**, **Resizable Window = on**, **Allow Fullscreen Switch = on**, reasonable default window size (e.g. 1280×720, never above desktop), correct DPI handling, Run In Background as appropriate. Show the exact diff in `ProjectSettings.asset`. Add a **build-time check** (editor script/CI step) that fails or warns if these settings regress, and document the command-line args (`-screen-fullscreen`, `-screen-width`, `-screen-height`, `-popupwindow`, `-window-mode`) that can override display at launch.
- Note mobile/WebGL/Mac/Linux handling only if the project targets them; otherwise document as out of scope.

### Phase 8 — QA, fix loop, docs [Sub-agent 8 leads; all assist]
- Re-run the harness at the full matrix (AGENTS.md §7.3) and compare with baseline; sub-agents fix findings; repeat until clean.
- **EditMode tests** for all pure logic; PlayMode layout tests per screen; settings migration test.
- If a standalone build can run here, test with CLI args and logs. Otherwise mark window/fullscreen behavior **UNVERIFIED** and produce `docs/display/MANUAL_TEST_CHECKLIST.md` for me, covering at minimum:
  1. Fresh install → launches borderless fullscreen at native resolution.
  2. Alt+Enter / F11 toggles and restores the previous window size/position.
  3. Windowed: drag-resize, maximize button works, size remembered after restart.
  4. Exclusive fullscreen at each listed resolution/refresh; revert dialog works and auto-reverts.
  5. Change desktop scaling to 125 % / 150 % and re-test.
  6. Multi-monitor: move window, switch target display, unplug a monitor while running.
  7. Alt-tab, minimize/restore, sleep/wake.
  8. Walk through each screen at 1280×720, 1280×1024, 1440×1080, 1920×1080, 2560×1080, 3840×2160 — nothing clipped or stretched; 3D previews not stretched; battle camera not cropped.
  9. Hold Shift on launch / use Reset display settings after forcing a bad config.
- Docs: `docs/display/DISPLAY_GUIDE.md` (how it works, how to add screens correctly, how to debug), `DECISIONS.md`, `CHANGELOG.md`.

## 5. Constraints (summary — full list in AGENTS.md)

- One owner of display APIs (`DisplaySettingsManager`); pure logic unit-tested; no per-frame allocations.
- Don't fake it: the **real** engine state must change and be read back and shown.
- Don't break gameplay, VFX, N-player UI, networking, or save data. Existing settings keys must migrate.
- ProjectSettings edits are surgical and made only by the orchestrator, with the diff reported.
- Be honest about what you could not run or verify.

## 6. Acceptance criteria (I will check these)

1. On a 1920×1080 monitor, a fresh launch is **fullscreen (borderless) at 1920×1080**, with no clipped or misplaced UI.
2. In Settings I can choose **Fullscreen Window / Exclusive Fullscreen / Windowed**, and the choice **actually applies**. The screen shows the **real** mode and resolution afterward.
3. The resolution list shows only modes my monitor supports, **native is marked and selected**, refresh rates are selectable, and 5:4/4:3 junk modes don't appear on a 16:9 monitor (unless the display truly supports them).
4. In Windowed mode the window is **resizable and maximizable**; size/position persist.
5. **Alt+Enter / F11** work. A bad setting **auto-reverts** in 15 s, and **Reset display settings** always recovers.
6. **All screens** (including the Settings screen at 1280×1024, and the 2/4/8-player HUD) have **no clipping/overlap** at every size in the test matrix; ultrawide and 4:3/5:4 look intentional.
7. The battle camera and menu 3D previews are **not cropped, stretched, or blurry** at any supported aspect; VFX still look right.
8. All existing tests pass; new tests added; project compiles clean; the final report lists root causes with evidence, before/after harness results, files changed, the `ProjectSettings` diff, and **everything UNVERIFIED** with the manual checklist.

## 7. How to start

1. Create branch `feature/display-fullscreen-fix`; read `AGENTS.md` (especially §9 on the 8 sub-agents) and the images in `docs/reference/display/`.
2. **Wave 0**: spawn Sub-agent 1 for Phase 0 (notes, root causes, plan, contracts); Sub-agent 8 starts the harness skeleton in parallel.
3. After the contracts exist, **Wave 2**: Sub-agents 2 and 3 first (core + option logic), then 4, 5, 6, 7 in parallel on their owned files, each on its own branch/worktree.
4. Merge in dependency order (core → resolution logic → UI scaling → camera → settings UI → project settings), run Sub-agent 8's harness, and fix until clean.
5. Post a report after each wave. Ask me a question **only when blocked**; otherwise decide, document, and continue.

If something here conflicts with how the project is actually built (for example UI Toolkit instead of uGUI, or a different render pipeline), say exactly what you found, choose the closest equivalent, and continue.
