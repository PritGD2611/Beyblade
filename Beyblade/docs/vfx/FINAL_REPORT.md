# Visual and VFX upgrade — final implementation report

Branch: `feature/visual-vfx-upgrade`. Windows candidate: `Builds/WindowsVfxPhase8/BeybladeCombatSimulator.exe`. Exact binary identity, measured verification and any release-gate exceptions are in `QA/Phase8Evidence.md`.

## Delivered work

| Phase | Deliverable | Main files / locations |
|---|---|---|
| 0 | Discovery, constraints, read-only hooks | `PROJECT_NOTES.md`, `PLAN.md` |
| 1 | HDR, lighting, atmosphere, owned volume blending | `VolumeBlender.cs`, `ArenaAtmosphere.cs`, `ArenaVenue.cs`, Battle/Menu/Cinematic volume assets |
| 2 | Reactive alloy arena, theme/fallback palettes, rim/venue details | `ArenaSurfaceVfx.cs`, `ArenaVisualTheme.cs`, `BCSArenaSurface.shader`, Circuit/Rift/Vortex/Fallback theme assets |
| 3 | Original top alloys, spin/floor trails, scrape sparks, team markers | `TopMaterialVfx.cs`, `TopVfxTheme.cs`, `ArenaEnergyVfx.cs`, `TopContactSparks.cs`, `TopTeamMarkers.cs` |
| 4 | Strength-tiered impacts, pooled sparks/dust/rings, wall response, bounded visual punch | `ImpactVfxController.cs`, `ImpactParticles.cs`, `ArenaEffects.cs`, impact profiles |
| 5 | Cosmetic Power Surge, isolated render stage, three original spirit designs | `SpecialMoveCinematic.cs`, `SurgeEnergyRig.cs`, `SpecialMoveProfile.cs`, `SpiritVariant.cs`, FirePhoenix/StormDragon/AstralWings assets |
| 6 | Dynamic/Classic camera, actual launch/result banners, terminal energy celebration | `ArenaCinematics.cs`, `ArenaCameraProfile.cs`, `MatchCinematicBanner.cs`, `FinishPresentationVfx.cs` |
| 7 | Compact accessible HUD, impact feedback, original menu styling and equipment studio | `BattleHudSurface.cs`, `ImpactHudFeedback.cs`, `GameHud` partials, `PreviewStudioVfx.cs`, `ModelPreview.cs` |
| 8 | Quality tier budgets, post toggle, isolated effect testbed and performance telemetry | `VfxQualitySettings.cs`, `CombatGame.VfxTestbed.cs`, `GameHud.VfxTestbed.cs`, `VisualPrestigeRegression.cs`, effect budget tests |

Runtime source is under `Assets/Project/Scripts/` (Core, Vfx, Ui); profiles are under `Assets/Project/Resources/Vfx/`. Original shader sources are `BCSArenaSurface`, `BCSAtmosphere`, `BCSImpactDust`, `BCSImpactWave`, `BCSMenuBackdrop`, `BCSPreviewStudio`, `BCSSurgeEnergy`, `BCSTeamChevron`, `BCSTopAlloy`, and `BCSTopContactSpark` in Resources. No new third-party package, copied reference character, logo, texture or audio. The existing original catalog geometry is retained. All new asset metadata is tracked. Full exact file list: `git diff --name-status 59f8f4b HEAD` from the feature branch after the final commit.

## How to preview

Normal game: launch the candidate above. In Settings, choose VFX quality (High default), post preference or Classic/Dynamic camera. Testbed: start the same executable in PowerShell with `-vfxTestbed`, then Settings → VFX quality → VFX testbed. Editor Play Mode/development builds expose the entry without a flag. Select individual effects; Escape or the pinned Return action restores the previous state. The testbed uses two actual catalog assemblies and controlled visual samples only, not invented match rewards or gameplay attacks. The release flag is an explicit local review opt-in, not a normal player menu action.

## Quality and expected cost

| Tier | Max concurrent contacts | Contact sparks/dust | Surge ribbons | Private post-processing | Expected relative cost |
|---|---:|---:|---:|---|---|
| Low | 2 | 18/0 | 13 | Forced off | Lowest |
| Medium | 4 | 36/8 | 27 | On, reduced AA | Lower |
| High | 8 | 72/18 | 48 | On | Baseline |
| Ultra | 8 | 72/18 | 48 | On | Similar/slightly higher |

See `VFX_GUIDE.md` for all actual budgets and `QA/Phase8Evidence.md` for measured whole-frame costs at both resolutions. Low is not merely a renamed preset: it reduces allocated work, active effect caps and preview backing resolution. Ultra increases selected budgets, not every effect. The 1080p short sample on the RTX 5060 Laptop GPU measured .969/1.122/1.157/1.158 ms mean at Low/Medium/High/Ultra respectively; these are not isolated GPU times or a universal hardware performance guarantee.

## Compatibility, deviations and recommended follow-up

The new effect layer consumes existing snapshots, contacts, phases and authoritative results. Testbed hooks are explicitly isolated; no solver, part-stat, protocol, input mapping, balance, save schema or package changes. The original project renderer/quality configuration remains. Quality selection is session-local instead of a new persisted setting. To protect match timing and readability, no actual time slowdown/hit-stop or fake countdown is introduced; Surge uses a skippable isolated inset and localized flash, not full-screen white-out or radial-blur distortion. No replay reconstruction of Surge, finish particles or full transient ribbon history. The studio's reflection and light cone are analytical approximations, not a realtime mirror or volumetric renderer. Some existing UI results must be scrolled; compact layout prioritizes actions, and wide layout exposes the actual final pose. See each phase evidence report for scope and previous corrections.

Recommended next steps: test actual rendered 16:10/21:9/portrait and lower-end GPUs; capture dedicated GPU/GC/overdraw and batching counters in the Unity Profiler/Frame Debugger; review natural strong-hit Surge frequency and artistic intensity with the player. Original local reference JPEGs were unavailable; the supplied contact-sheet direction and earlier actual builds informed the design. Multiplayer acceptance status is explicitly tracked in Phase 8 evidence, not inferred from historical passes.
