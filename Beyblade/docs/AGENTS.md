# AGENTS.md — Beyblade Combat Simulator (Unity) · Display, Resolution & Fullscreen Fix

Codex reads this file automatically at the start of every session. The current task is in `PROMPT.md`.
If you are also keeping the earlier tasks, save their files as `AGENTS_GAMEPLAY.md` / `PROMPT_GAMEPLAY.md` / `PROMPT_VFX.md` and use only this `AGENTS.md` while the display task is active.

---

## 1. Project summary

Unity game: physics-driven spinning-top combat simulator with a sci-fi UI (cyan/orange neon panels). Known screens: main menu, single-player setup, battle HUD, result/analytics screen, online room/lobby ("ONLINE / FUSION"), and a **Settings** screen ("SYSTEM CONFIGURATION") with sections Audio Mix, Graphics & Gameplay, Accessibility, Keyboard Controls. Earlier work added VFX, N-player (2–8) matches, and a rebalanced combat model. **Do not break any of that.**

## 2. The problem in one paragraph

On a 1920×1080 desktop the built game always runs as a small floating **Windowed** window. "Cycle resolution" only walks through odd windowed sizes (seen: 1280×1024, 1440×1080, 1680×1050), "Cycle display mode" never produces real fullscreen, the window's maximize button is disabled, and the UI does not adapt: at 1280×1024 the Settings content is **clipped at the bottom** (Keyboard controls button cut off, scrollbar appears) while at 1440×1080 the panel leaves empty margins. The player cannot get a proper full-screen game. See `docs/reference/display/`.

## 3. Hard rules (never violate)

1. **Never edit** `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, or generated `*.csproj`/`*.sln`.
2. **Keep every `.meta` file with its asset.** Never delete or change GUIDs of existing assets.
3. **Work on a git branch** `feature/display-fullscreen-fix`. Small commits, clear messages. Never force-push or rewrite history.
4. **Do not break save data or existing settings.** Existing PlayerPrefs/save keys must still load; add migration for any new/renamed key and a test for it.
5. **ProjectSettings edits are surgical.** `ProjectSettings/ProjectSettings.asset` is a large YAML file: change only the specific fields needed, show the diff in your report, and only the orchestrator edits it (see §9).
6. **Do not "fake" the fix.** Showing text that says "Fullscreen" is not a fix. The actual `Screen.fullScreenMode`, `Screen.width/height`, and window state must change, and the settings screen must display the **real** current values read back from the engine.
7. **Don't regress gameplay, VFX, 2–8 player HUD, or networking.** Display code must not touch physics or match rules.
8. **No secrets, no large binaries (>10 MB).** No copied copyrighted assets.

## 4. First thing every session: discover the project

Write findings to `docs/display/PROJECT_NOTES.md`. Do not assume:

- Unity version; render pipeline (Built-in/URP/HDRP); Input System (old/new); UI system (uGUI / UI Toolkit); TextMeshPro?
- **Player Settings** (`ProjectSettings/ProjectSettings.asset`): `fullscreenMode`, `defaultScreenWidth/Height`, `resizableWindow`, `allowFullscreenSwitch`, `runInBackground`, `useFlipModelSwapchain`, `visibleInBackground`, `forceSingleInstance`, `d3d11FullscreenMode`/exclusive mode, `usePlayerLog`, and the **"Resolution and Presentation"** block (and `windowsGamepadBackendHint` irrelevant). Report values found.
- **All code that touches display**: search for `Screen.SetResolution`, `Screen.fullScreen`, `Screen.fullScreenMode`, `Screen.resolutions`, `Screen.currentResolution`, `Screen.width`, `Screen.height`, `Screen.safeArea`, `Display.`, `Application.targetFrameRate`, `QualitySettings.vSyncCount`, `Camera.aspect`, `Camera.rect`, `pixelRect`, `RenderTexture` creation, `CanvasScaler`, `[ExecuteAlways]` layout scripts, any hard-coded `1920`, `1080`, `16f/9f`, `1.777`, `referenceResolution`.
- **How the settings buttons work**: "Cycle resolution", "Cycle display mode", "Cycle graphics quality", "VFX quality": find the handlers, the hard-coded resolution list (if any), where choices are saved/loaded, and whether anything is applied at startup.
- **UI construction**: canvases, scalers (reference resolution, match mode), anchors, layout groups, safe-area handling; which screens are built in code vs prefabs; the Settings screen's layout (fixed-size panel? `ScrollRect`?).
- **Cameras**: main battle camera (FOV/aspect handling, any letterbox script), menu 3D-preview cameras (render textures: fixed size?), VFX cameras/overlay cameras, post-processing, and any full-screen shader/VFX that assumes a fixed aspect.

## 5. Code conventions

- C#, Unity style: `PascalCase` types/methods, `_camelCase` private fields, `[SerializeField] private`. Follow existing project style where it differs.
- **One owner for display state**: a single `DisplaySettingsManager` (service) is the only code allowed to call `Screen.SetResolution`/set `Screen.fullScreenMode`/`Application.targetFrameRate`/`QualitySettings.vSyncCount`. All UI talks to it; nothing else calls those APIs.
- **Pure logic is separated from engine calls** (resolution filtering, aspect math, option cycling, validation, migration) so it can be unit-tested in EditMode without a display.
- Never poll the screen size every frame with allocations; detect changes with a cheap cached `(width, height, fullScreenMode, safeArea)` compare and raise a `DisplayChanged` event.
- Settings persisted under a versioned key (e.g. `display.v2.*`) with migration from old keys.
- XML summaries on public APIs; comments for non-obvious math (aspect ratios, FOV conversion).

## 6. Target behavior (summary — full spec in PROMPT.md)

- First launch: **borderless fullscreen at the monitor's native resolution** (Fullscreen Window), no manual action needed.
- Modes: **Fullscreen Window (borderless)**, **Exclusive Fullscreen** (where supported), **Windowed** (resizable, maximizable, remembers size/position).
- Resolution list built from what the display actually supports (`Screen.resolutions`), de-duplicated, sorted, filtered to sensible minimums (≥ 1280×720), with refresh-rate selection; **native resolution marked "(Native)"**. In borderless fullscreen the resolution always equals the desktop resolution (and the resolution control explains why/is disabled or shows render scale instead).
- **Every screen's UI fits at every supported aspect ratio** (4:3, 5:4, 16:10, 16:9, 21:9, 32:9, and portrait-window edge cases): no clipping, no overlap, no unexplained margins, scroll only where content truly exceeds height.
- **No cropping or stretching in the 3D view**: horizontal-plus FOV handling (or pillar/letterbox as an explicit option), menu 3D previews and render textures resize with the screen.
- **Alt+Enter** and **F11** toggle fullscreen; Esc/gamepad flow unchanged. Changes that risk an unusable screen (exclusive fullscreen / resolution change) show a **"Keep these settings? Reverting in 15 s"** confirmation.
- Settings screen shows the **actual** current mode/resolution/refresh/aspect read back from the engine, plus the chosen value if it differs.

## 7. Verification (do this, don't just claim it)

After each phase:
1. Project **compiles with zero errors**, no new warnings from your code.
2. Run all existing tests; add **EditMode tests** for the pure logic (resolution enumeration/filtering, aspect classification, option cycling, validation, settings migration, safe-area math).
3. Build a **layout test harness**: a PlayMode test (or editor tool) that opens each screen (Main menu, Setup, Battle HUD with 2/4/8 participants, Result, Online lobby, Settings, Pause) at a matrix of resolutions/aspects (e.g. 1280×720, 1366×768, 1280×1024, 1440×1080, 1600×900, 1680×1050, 1920×1080, 1920×1200, 2560×1080, 2560×1440, 3440×1440, 3840×2160, 1024×768, 800×600, and a narrow 900×1200), and asserts: every interactive element's rect is inside the screen safe area, no overlaps between sibling panels, text not truncated beyond a threshold. Save screenshots to `docs/display/screenshots/<WxH>/<screen>.png` when capture is possible.
4. **Honesty about what the Editor can't prove**: the Editor's Game view ignores real fullscreen/window behavior. If you cannot run a standalone player here, say so plainly and mark window/fullscreen behavior **UNVERIFIED**, and provide the exact manual test checklist (see PROMPT.md Phase 8) for the user to run on a built player. If a Windows standalone build is possible, build it and test via command-line args (e.g. `-screen-fullscreen 1 -screen-width 1920 -screen-height 1080`) and logs.
5. Update docs in `docs/display/`.

## 8. Communication / reporting

- Work in **phases**. After each phase: files changed, behavior change, how to verify, what's next.
- Be honest about uncertainty and unverified items. Ask the user a question **only when blocked**; otherwise decide, record in `docs/display/DECISIONS.md`, and continue.
- Final report: root causes found (with evidence), what changed, test matrix results, files list, **UNVERIFIED items**, and known limitations.

## 9. Sub-agents (use all 8 for this task)

The user explicitly wants **all 8 sub-agents** used to speed this up. The main Codex agent is the **orchestrator**: it spawns the 8 sub-agents below (in parallel where dependencies allow) and integrates their work. If your Codex setup caps parallel agents below 8, run them in waves of the maximum allowed and say so in the report. If sub-agents are unavailable, do the roles sequentially in the same order and say so.

| # | Sub-agent | Owns (exclusive write access) | Main output |
|---|-----------|-------------------------------|-------------|
| 1 | **Recon / Root-cause** | `docs/display/PROJECT_NOTES.md`, `docs/display/ROOT_CAUSES.md` (read-only on code) | Where and why the display is wrong, with evidence |
| 2 | **Display Manager core** | `DisplaySettingsManager` + settings data/persistence/migration | Real fullscreen/windowed switching, startup apply, revert logic |
| 3 | **Resolution & monitor logic** | resolution enumeration/filter, aspect classification, refresh rate, multi-monitor, DPI | Correct option lists, native detection |
| 4 | **UI scaling & layout** | CanvasScalers, anchors, safe area, layout of all screens | Every screen fits every aspect |
| 5 | **Camera & rendering for aspect** | camera rigs, render textures, 3D previews, post/VFX full-screen effects | No crop/stretch, correct FOV, resizable RTs |
| 6 | **Settings UI/UX & input** | Settings screen, hotkeys (Alt+Enter, F11), confirm/revert dialog, gamepad nav | Clear controls that show real state |
| 7 | **Build & Player Settings** | `ProjectSettings` edits (via orchestrator), build scripts, CLI args, platform notes | Correct defaults in builds, build-time checks |
| 8 | **QA / Layout harness / Docs** | `Tests/`, layout harness, `docs/display/` test reports | Resolution matrix results, checklists |

**Collaboration rules:**
1. **Contracts first.** Sub-agent 1 + orchestrator publish `docs/display/CONTRACTS.md` (the `DisplaySettingsManager` API, `DisplayChanged` event, `ResolutionOption` data type, settings schema) **before** 2–7 write code.
2. **Exclusive file ownership.** A sub-agent edits only files it owns. Needs elsewhere → file a request in `docs/display/REQUESTS.md` or to the orchestrator. Shared files (scenes, prefabs, `*.asmdef`, **ProjectSettings**) are edited **only by the orchestrator**.
3. **Separate branches/worktrees per sub-agent** where possible (`feature/display-fullscreen-fix/<role>`); orchestrator merges in dependency order. Never force-push.
4. **Waves:** Wave 0 = #1 · Wave 1 = contracts (orchestrator) · Wave 2 = #2, #3 first, then #4, #5, #6, #7 in parallel against the contracts · Wave 3 = #8 harness + integration · Wave 4 = fix loop from harness findings · Wave 5 = final regression + report.
5. Each sub-agent ends with a **handoff note**: files changed, public API added, tests added, what's unverified.
6. **#8 is the gatekeeper**: a wave isn't "done" until tests pass or failures are documented.

## 10. Things that commonly go wrong (avoid)

- Calling `Screen.SetResolution(w, h, false)` (the old bool overload means *windowed*). Use the `FullScreenMode` overload and pass the intended mode explicitly.
- Setting resolution and mode in separate calls on the same frame, or reading `Screen.width` immediately after setting it (the change applies at end of frame / next frame). Apply, wait a frame or two, then read back and verify.
- In **Fullscreen Window** mode the resolution is the desktop's; asking for another size silently does nothing. Don't offer a resolution list that has no effect — explain or offer render scale instead.
- Hard-coded resolution lists with 5:4/4:3 sizes on a 16:9 monitor; lists containing duplicates by refresh rate; ignoring refresh rate.
- `Resizable Window` off in Player Settings (maximize button disabled, can't drag-resize); `Allow Fullscreen Switch` off (Alt+Enter dead).
- Windows display scaling (125–200 %) making a "1920×1080" window larger than the monitor; check DPI-awareness/`Screen.dpi` and Player Settings DPI handling.
- `CanvasScaler` with fixed `Scale With Screen Size` reference + wrong `Match` → clipped on tall/narrow aspects; layouts built with absolute pixel sizes; scroll views with no content size fitter.
- Cameras with a locked `aspect`/`rect`, or RenderTextures created once at a fixed size (menu 3D preview becomes stretched/blurry); post-processing/VFX buffers not recreated on resize.
- Persisting a bad mode (e.g. exclusive at an unsupported refresh rate) with no way back: always have the revert timer and a **reset display settings** path (also a command-line/`-reset-display` flag or key combo at startup).
- Editor-only success: the Editor Game view has its own aspect dropdown and ignores `Screen.SetResolution` fullscreen. Always test a built player (or mark UNVERIFIED).
