# Phase 0 — Project discovery

Inspected the existing project on 2026-12-02, starting from `main` commit `59f8f4b` (V0.03). Work branch: `feature/visual-vfx-upgrade`. No runtime or art assets changed in this phase.

## Environment

| Item | Observed configuration |
|---|---|
| Unity | 6000.3.8f1 (1c7db571dde0); installed and an existing Editor is open on CombatSimulator, DX12. |
| Pipeline | URP 17.3.0; GraphicsSettings and Standalone PC quality reference PC_RPAsset, with PC_Renderer. Mobile quality has Mobile_RPAsset/Mobile_Renderer. |
| Color/HDR | Linear (`m_ActiveColorSpace: 1`); both URP assets support HDR. PC grading mode 0, render scale 1, depth and opaque textures on. Mobile scale .8, depth/opaque off. Actual camera post settings must be confirmed in Play Mode. |
| AA | Both assets MSAA 1 (off); legacy QualitySettings antiAliasing 0. Evaluate SMAA on battle camera, not global physics or preview changes. |
| Rendering | SRP Batcher enabled; PC reflection blending, box projection, atlas and soft shadows enabled; four additional lights per object. |
| Input/UI | Input System 1.18.0 (`activeInputHandler: 1`); runtime uGUI 2.0.0 ScreenSpaceOverlay Canvas with UnityEngine.UI.Text, not a TMP-dependent HUD. Timeline 1.8.10 is installed; no Cinemachine or VFX Graph dependency in manifest. |
| Target | Windows x64 standalone confirmed by existing builds; Mobile preset is fallback rather than a new release target. |
| Scene | Assets/Project/Scenes/CombatSimulator.unity is first enabled build scene; SampleScene also enabled. Runtime bootstrap is CombatGame. |

## Actual presentation architecture

All paths below are relative to `Assets/Project/Scripts` unless stated. `Core/CombatGame.cs` initializes ArenaPresentation, ModelPreview, GameHud, BattleAudio and OnlineSession. `Core/ArenaPresentation.cs` owns stage construction, model assembly, markers, pose presentation and visibility; `Build` consumes catalog models rather than a fixed battle prefab. WorldScale is 10 render units per simulated metre. `Core/CombatCatalog.cs` and `Assets/Project/Resources/CombatCatalog.asset` reference original meshes, stadiums, cosmetics and existing effect models. Stadium assets: standard = Circuit, attack = Rift, bank = Vortex. Top models are composed from `TopPart` Blade/Ratchet/Tip definitions. Preserve their authored sizes, GUIDs and stats.

`Core/ArenaVenue.cs` already batches stands, trim and spectator lights, creates three finite-range colored spotlights, local reflection and a stage-scoped HDR Bloom volume (layer 30, threshold 1.05, intensity .36, scatter .58, clamp 8). It attaches/restores camera post settings on visibility transitions. `Core/ModelPreview.cs` uses its own camera/layer with HDR and post off. `Core/ArenaCinematics.cs` already has Intro/Launch/Battle/Results/Replay framing, aspect fit, deterministic replay framing and bounded shake. Current battle offset is (0,2.05,-1.6)*radius; FOV 43. Do not replace it wholesale. `Core/ArenaEffects.cs` initializes reusable ring/spark/flash/launch/victory pools; `Core/ArenaEnergyVfx.cs` supplies baseline trails/energy. Existing shader `Assets/Project/Resources/BCSAdditiveEnergyRibbon.shader` is a starting point. Art includes OriginalMaterials and PrestigeMaterials. HUD is runtime `Ui/GameHud.cs` with Settings/Showcase/Career partials; overlay avoids camera bloom. Preserve accessible navigation, rebinds, high contrast and reduced motion.

## Read-only observation seam

| Source | Existing path / contract | Use |
|---|---|---|
| Physics | Gameplay/Physics/BattleSimulation.cs: public `Collided` event, A/B/SpecA/SpecB/Arena/Elapsed; fixed 240 Hz | Never modify integration or event ordering. |
| Contacts | Core/Contracts.cs `Impact`: Point in metres, Impulse N.s, A/B slot indices, B < 0 wall | Reuse ArenaPresentation.Impact; converts point into render space and surface height. Do not infer an attacking slot from A/B alone. |
| Live/lab | CombatGame.OnImpact -> audio, ArenaPresentation.Impact, telemetry; lab subscribes same event | No new subscription or duplicate impact. Queue bounded cosmetic requests outside simulation callback if needed. |
| Network | Networking/OnlineMatchState.cs records authoritative impacts; CombatGame.Online.cs ConsumeOnlineImpacts dedupes by match/round/sequence | Use same presentation seam, no RPC, protocol, authority or reward changes. Suppress automatic full-screen cinematic online. |
| Replay | Gameplay/Match/MatchReplay.cs has recorded collisions and snapshots; CombatGame.Replays.cs uses ReplayCollisionCursor, routes forward impacts through OnImpact, resets transients on seeks | Replay only recorded events; no inventing missing tracks or auto cinematic during seek. |
| State | Core/Contracts.cs `TopState`: Position, Velocity, Rpm, Stability, BurstStress, Wobble, Rotation, Grounded, Height, LandingCount/Impulse, Burst, Out | ArenaPresentation.Render consumes copies; use authoritative pose and state, not Rigidbody callbacks. |
| Terminal | BattleMatch.Finished/Reason/Winner; ArenaPresentation.SetCameraPhase(Results,winner), RenderTop burst rising edge, LaunchEffects and VictoryEffects | Preserve finish, inspection, draw, landing, victory and cleanup paths. Ring-out is Out flag / FinishReason, not invented HP. |
| Lifecycle | ArenaPresentation.Build, SetVisible, SetPresentationPaused, SetReplayTime/Paused, ClearReplayTime, result inspection | Cancel and clear transient effects on every lifecycle boundary, including lab terminal and scene exit. |

No special attack/power meter is exposed in the inspected gameplay contracts. Implement **Power Surge**, a presentation-only configurable effect triggered manually in dev/testbed or by a qualifying real top contact. A collision alone cannot identify an attacker: select focus only by explicit visual policy (e.g. local slot, clearly labeled cosmetic), never claim damage attribution. Default automatic cinematic disabled until accessibility/online/readability QA; optional offline-only threshold and cooldown, no wall hits. Existing >= .075 N.s strong-contact treatment and .14 N.s normalization are useful initial calibration, not new balance values. Match loop uses unscaledDeltaTime; ESC returns to menu, not a universal safe pause. No Time.timeScale changes, match freeze, input interception, physics or progression mutations. Use an isolated visual stage or non-obstructive in-world surge, cancel on existing transitions.

## Reference review and baseline

The user-provided overview and special-move contact sheets show readable closer normal combat, curved paths, contact ring/sparks, then black spotlight, inward spirals, white/cyan pillar, white-blue radial crown, green arcs, brief white/pink flash, red/gold winged spirit and speed-line release. Use this timing/shape language only; no imported character, brand, logo, audio or frame imagery in the game. Uploaded video is 720x1280, approximately 10.077 seconds; contact sheets establish the sequence. The requested `docs/reference/` directory is absent on the Windows workspace; the two current-game JPEGs named in PROMPT.md were not supplied. Do not pretend to have reviewed those exact files. Historical local baseline screenshots exist in `Documentation/QA/Evidence/Windows10CareerOutcomeCandidate2/FinalVisual1920/IsolatedData/Screenshots/` (e.g. `25-career-battle-100.png`, `01-home-100.png`, `22-career-setup-100.png`). These are previous captures, not freshly generated Phase 0 evidence.

Prior exact candidate gate record `Documentation/QA/Evidence/Windows10CareerOutcomeCandidate2/ReleaseGateReconciliation.json` reports PASS with 5,425 graphical assertions, 46 matches, 131 screenshots, two visual resolutions, offline and online exit 0, build GUID d5fab1ac89c84a7f8370f85609045ddc. Historical native XMLs under Windows10Career report 29/29 EditMode, 2/2 PlayMode, 4/4 isolation, 3/3 refined PlayMode, 5/5 refined progression EditMode (filtered suites, not full aggregate). These are not new tests. Editor PID 1428 is already open; do not launch another Editor on the same project. Phase 0 is docs-only, so compile/test/screenshot changes are not applicable; fresh baseline tests and captures must precede or accompany Phase 1. Use existing Editor Test Runner or authorized single-Editor batch run once available, without closing the user's Editor or touching generated files.
