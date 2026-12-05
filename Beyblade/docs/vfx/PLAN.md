# Visual & VFX upgrade — ordered implementation plan

## Non-negotiable boundaries

Work within the existing scene and catalog. Reuse the existing presentation architecture, authored original models, pools and camera lifecycle. No change to simulation, AI, rules, balance, progression, save schema, online protocol or control behavior. No copyrighted reference artwork or audio. Small additive presentation changes, one reviewed commit per phase, no broad YAML rewrites or regenerated GUIDs. Never commit build binaries, secrets, or assets over 10 MB without approval.

## Technology decision

URP 17.3: built-in Volume profiles, URP Lit and concise URP HLSL shaders (SRP Batcher compatible), ParticleSystem and TrailRenderer/pooled ribbon meshes/LineRenderers. Keep material variants referenced by assets to avoid shader stripping; use property blocks only where necessary and profile batching. No VFX Graph, Cinemachine or added packages. Use a bounded unscaled-time state machine for cinematic beats rather than a dependency or Timeline coupling. Procedural original silhouettes, authored geometry and small generated textures; no external art. Existing stage-scoped volume layer 30 and separate preview layer must not leak into each other. For refraction, PC opaque texture allows optional effect, fallback additive ring; Mobile has neither depth nor opaque texture, so no required screen texture sampling.

New code under `Assets/Project/Scripts/Vfx/` namespace `BeybladeCombat.Vfx`, test files alongside existing EditMode/PlayMode assemblies (follow their reflection strategy where needed; no new assembly boundary for runtime without justification). Art under `Assets/Project/Art/Vfx/{Shaders,Materials,Prefabs,Textures,Profiles}`. Keep existing Resources references or explicitly serialized profiles; new assets and metas together. Preview tooling under existing Editor scripts and testbed scene. Documentation in docs/vfx.

## Phases and gates

| Phase | Implementation | Verify before commit |
|---|---|---|
| 0 | Discovery, reference review, hook map and plan | Docs complete; no code/assets changed; note missing references and historical baseline evidence. |
| 1 | Render foundation: camera-scoped Battle/Menu/Cinematic volumes, VolumeBlender with state restoration, HDR/SMAA check, restrained ACES/Neutral grading, arena lighting/probe improvements, bounded atmosphere. Keep HUD overlay and preview isolation. | Compare before/after same arena/pose/resolution; no volume leak across menus, replay, inspection, pause, preview; compile/tests. |
| 2 | ArenaVisualTheme for standard/Circuit cyan-tech, attack/Rift violet, bank/Vortex teal-gold, fallback. Brushed metal, wear, circuit glow, local top proximity and capped impact ripple, flowing emissive rings, batched venue dressing. Visual surface only. | All themes, fallback, no occlusion/z-fighting or change to collision geometry; batch/draw counts. |
| 3 | TopVfxTheme data, metal PBR/rim, RPM glow and stability fatigue, path ribbon and air spirals, scrape sparks based on Grounded/velocity/scrape state, clear cyan/amber markers and chevrons. Enhance existing pools not duplicate them. | Both slots, low/high RPM, fatigue, left/right spin, replay/inspection/paused cleanup, reduced motion. |
| 4 | ImpactVfxController: three impulse bands derived from measured input; core flash, shockwave/ripple, sparks, dust, wall flare, capped camera kick, optional audio events. Visual-only punch/pose echo; no physics hit-stop or global timescale. | Real collisions light/medium/heavy/wall, invalid values rejected, bounded pool reuse, no repeated network/replay events. |
| 5 | SpecialMoveCinematic, SpecialMoveProfile and two original SpiritVariant assets: Fire-Phoenix red/gold, Storm-Dragon cyan/blue with green lightning; generic energy-wing fallback. Cosmetic-only trigger and dev panel. | Each beat/cancel path, both spirit variants, pause/menu/end, no time/input/network/progression change, reduced-flash and Low fallbacks. |
| 6 | Extend ArenaCinematics: preserve Classic, Dynamic closer/lower with both tops fit and smoothing, visual-only punch; intro/launch/outro/victory and deterministic replay. | Extremes at 16:9/16:10/21:9, ring-outs, replay seek, inspection, reduced motion; controls unchanged. |
| 7 | Compact accessible HUD, smoother visual-only bars, warning pulse, hit cues, premium menu pedestal and part-swap effects, hover animation/audio hooks. Preserve displayed measured values and focus/navigation. | All modes and menus, high contrast, text scaling, keyboard, 1000x600/1920x1080 and additional aspect ratios. |
| 8 | Quality settings UI, budgets, testbed with all effect triggers, performance profiling, guide/changelog, full verification and new build. | Existing full native tests; standalone offline and independent-client online; screenshots and measured CPU/GPU/frame timings. No claim of 60 FPS before measurement. |

## Power Surge choreography (all durations tunable)

0–.4s dark/spotlight isolated visual stage; .4–1.2s inward spiral, thin beam, glyph ring; 1.2–1.8s thick HDR pillar and sharp starburst/shockwave; 1.4–2.4s branching lightning; ~1.8–2.0s optional brief controlled flash; 2.0–3.2s layered original winged/serpentine spirit reveal, orbital sweep/dive and speed lines; 3.2–3.8s dissolution, energy return and cleanup. Callout POWER SURGE, not a gameplay claim. Full cinematic only in dev preview or a safe offline opt-in presentation context; live/online use brief in-world effect while simulation continues. An overlay may be skipped/dismissed without swallowing existing controls; never freeze match, modify timer, or block steering. Reduced motion disables camera motion and full-screen flash; add a separate flash intensity cap/off option. All exit paths restore camera, volumes, visibility and transient resources; preserve inspection bounds. No fabricated special move or attack ownership.

## Initial quality budgets (targets, not measurements)

Hard limits are global concurrent effects, not per contact. Preallocate pools on initialization; reclaim oldest/lowest priority on exhaustion. No per-hit Instantiate/Destroy or per-frame Find/LINQ/collection allocations in new code. Use shared materials, bounded ring buffers, precomputed mesh indices, pooled line points. Keep one full cinematic maximum and cap transparent screen coverage.

| Tier | Total live particles cap | Concurrent contact effect slots | Rendering strategy | Incremental GPU budget target at 1080p |
|---|---:|---:|---|---|
| Low | 128 | 4 | Short ribbons, additive rings, static/simple spirit, restrained bloom or off, no distortion/blur, minimal lighting | <= 1 ms |
| Medium | 320 | 8 | Bloom/tonemap, modest sparks, no distortion by default, limited atmosphere | <= 2 ms |
| High | 640 | 12 | HDR layered effects, bounded light/atmosphere, PC-only optional distortion, full spirit | <= 4 ms |
| Ultra | 1024 | 16 | Higher ribbon/particle sampling, optional cinematic blur, enhanced lighting | <= 6 ms |

Targets are provisional and hardware-dependent; 16.67ms total frame target at 60FPS on mid-range PC, not a guarantee. Choose High as candidate default only after profiling. Quality is local presentation config (separate versioned preference, not existing profile schema); preserve current reduced-motion/camera-shake/high-contrast settings. On weak systems prefer fewer particles/transparent layers over reduced gameplay readability. Low retains team markers, clash feedback and basic surge silhouette.

Phase 8 implementation update: the actual per-effect caps in `VFX_GUIDE.md` supersede these provisional targets. The quality and post preferences are session-local, with High retaining the original baseline. `QA/Phase8Evidence.md` records the measured whole-frame and draw-call samples, not isolated incremental GPU costs. The testbed is an isolated runtime menu/arena equivalent, with release opt-in via `-vfxTestbed`.

## Risks and acceptance

- Existing game uses unscaled time and host-authoritative physics; global timescale is not safe, even offline. No gameplay pause invented. Network/replay effects must follow recorded sequence and cleanup on round/reset/seek; no new events across network.
- Layer 30 volume ownership and preview isolation: one profile owner per camera, restore exact prior settings; no global RenderSettings leakage. Test post disabled and HDR unavailable.
- A lower camera can hide tops behind rim or UI: fit both centers plus rendered radius and boundary, preserve Classic mode, test wide/narrow aspect and results inspection.
- Bloom/flash/overdraw: cap HDR peak and screen coverage, avoid repeated flashes; reduced motion and flash-off are required. Keep UI and team colors readable.
- Preserve existing GUIDs, paths and catalog fingerprints where assets unchanged. Add new assets with valid unique metas; no copyrighted reference imports.
- Actual reference current-game JPEGs missing; prior candidate screenshots are provisional comparison, not fresh captures. Record a matched before/after from existing testbed or build. Existing Editor open: use single Editor, never run a concurrent batch instance for same project. Document test exits and logs, not assumptions.

Final gate: real normal gameplay screenshot must look premium, real clash feedback, original complete cinematic, clean compilation and existing regressions, no gameplay contract diff, accessible quality options, testbed controls, measured performance, docs and original art inventory. Record exact build identity and scope; no inherited test results represented as current passes.
