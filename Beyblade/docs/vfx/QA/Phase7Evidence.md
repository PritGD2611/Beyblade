# Phase 7 verification — HUD, menus and equipment studio

Date: 2026-12-03 (local). Branch: `feature/visual-vfx-upgrade`.

## Verified candidate

- `Builds/WindowsVfxPhase7/BeybladeCombatSimulator.exe`
- Build GUID `8c1253395f8f4fafade9f1a5b64c771f`; 128,817,487 bytes; 24.5482197 seconds; zero errors/warnings.
- EXE SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`
- Assembly-CSharp.dll SHA-256 `FDE5348E577D6918E46BCD06B412A5F365C7BEB9DF75F397B66E475D5845A1C1`

## Actual verification

| Gate | Result |
|---|---|
| EditMode | 257/257, zero fail/skip/inconclusive; 13.662s |
| PlayMode | 68/68, zero fail/skip/inconclusive; 13.896s |
| Standalone 1920×1080 | 976 assertions passed, exit 0; 50 captures |
| Standalone 1000×600 | 976 assertions passed, exit 0; 50 captures |
| Runtime error scans | No matching shader errors or scanned exception signatures |
| HUD | Exact numeric telemetry, cosmetic damping, accessible static modes and existing action contract |
| Menu/studio | Native input/focus, contrast, reduced motion, actual imported mesh identity, reused orbit and swap meshes |
| Result | Authoritative winner/reason, exposed wide terminal viewport, compact fallback and restoration on inspection/replay |

Native XML/status: `QA/Native-20261203-022344/`; build report: `QA/Build-20261203-022442/status.txt`; standalone logs/status: `QA/Phase7Visual1920/`, `QA/Phase7Visual1000/`. Both runs terminated with `VISUAL_QA SUCCESS assertions=976 phase=visual capture file verification All assertions passed` and exit 0. Initial menu shader import used the reserved HLSL identifier `line`, corrected to `gridLine`. First native run `Native-20261203-022134` passed 257/65. Unity omitted two new test source files despite explicit refresh, so both complete fixtures were consolidated into `ImpactHudFeedbackTests.cs`; original newly authored source/meta copies are preserved locally in `QA/Phase7TestSourceArchive/`. Final XML explicitly records both MenuVisualThemeTests cases and PreviewStudioSwapTests as passed. No pre-existing asset GUID changed and no test was disabled. The compact fallback now explicitly checks physical screen width as well as effective layout dimensions.

## Actual match telemetry

| Scenario | Simulation seconds | Mean frame ms (1920 / 1000) | p95 frame ms (1920 / 1000) | Mean substep µs (1920 / 1000) |
|---|---:|---:|---:|---:|
| Career Easy | 3.04 | 1.200 / 1.129 | 1.665 / 1.638 | 22.827 / 21.513 |
| Career Easy | 22.70 | 1.231 / .995 | 1.664 / 1.433 | 4.603 / 5.295 |
| Career Normal | 22.51 | 1.248 / .997 | 1.686 / 1.421 | 4.788 / 5.254 |
| Practice Normal | 9.07 | 1.330 / 1.091 | 1.816 / 1.534 | 5.308 / 5.666 |

All eight actual matches ended with player SpinOut wins, matching previous equivalent QA scenarios. Actual Practice impact at t=.2791667s, impulse .07256734/.07253376 N·s, capture age .03750002s. Actual game-reported D3D12 frame/solver timing on RTX 5060 Laptop GPU, not isolated GPU cost or hardware-wide FPS guarantee. The actual medium contact generated the optional IMPACT label. Session-only toggling preserved both profile files. Existing controlled Surge captures remain previews, not gameplay attacks.

## Visual evidence and limitations

Selected screenshots: `screenshots/phase7-after-1920/`, `screenshots/phase7-after-1000/`; Phase 6 corresponding battle/result baseline: `screenshots/phase7-before/`. The final 1920 high-contrast result capture exposes actual top poses and luminous terminal rings on the left, with original actions and scrollable statistics on the right. The 1000 capture retains the full-width readable menu and Inspect arena. Directly inspected home pedestal, compact setup, compact battle and both result layouts; 1920 impact capture shows readable meters and contact tag. The early full-HD Career launch screenshot transiently omits the stability/stress labels despite visible bars; later impact and compact launch captures show labels, and native telemetry tests pass. The cause of this one-frame observation was not isolated. The standard studio retains stylized original meshes; reflection/cone are procedural approximations. Menu shader uses gradient/noise rather than real blur; button audio remains on the existing action path. Victory banner is duplicated by the result caption at wide resolution, but controls remain unobstructed. Actual rendering at 16:10, 21:9 and portrait, low-end GPU/isolated GC/draw-call profiling, full offline and independent-client online release verification remain outstanding. No gameplay, physics, stats, save format or protocol changes. Next: Phase 8 quality tiers and VFX testbed.
