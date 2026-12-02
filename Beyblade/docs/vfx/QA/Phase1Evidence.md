# Phase 1 — HDR render foundation: verification

## Scope and disposition

Phase 1 is verified on Windows x64. The render foundation adds independent, editable Battle, Menu and Cinematic URP volume profiles, camera-local blending and restoration, medium SMAA when the battle camera has no existing AA, refined stage lighting and static HDR reflection, and bounded atmospheric haze/motes. No gameplay solver, AI, progression, save format or network protocol changes were made. The cinematic profile is infrastructure, not the completed Power Surge cinematic; arena materials, camera composition, special effects and HUD upgrades remain later phases.

## Actual builds

| Candidate | Build GUID | Errors | Warnings | Build duration |
|---|---|---:|---:|---:|
| WindowsVfxPhase1 | fbaabaea88814f83a23eb72c839cf576 | 0 | 0 | 27.125 s |
| WindowsVfxPhase1Refined | 09fb898498fb4d11814ba0cef694d649 | 0 | 0 | 18.526 s |

Accepted executable: `Builds/WindowsVfxPhase1Refined/BeybladeCombatSimulator.exe`.

Refined build total: 128,597,535 bytes. Managed Assembly-CSharp.dll SHA-256: `588FFED1DA3B2DE19D42691FFE2B1A5B4DA5DFFE65FC675BE2527BAA6C588291`. Unity launcher EXE SHA-256: `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`. The initial candidate is preserved separately. Only nonsemantic whitespace normalization of newly authored YAML and documentation followed the refined build.

## Verification gates

| Gate | Initial | Refined |
|---|---:|---:|
| Native EditMode | 201/201 | 201/201 |
| Native PlayMode | 47/47 | 47/47 |
| Standalone visual assertions, 1920 x 1080 | 913/913 | 913/913 |
| Completed visual QA matches | 4 | 4 |
| Standalone screenshots | 43 | 43 |
| Standalone exit code | 0 | 0 |

Both native runs had zero failures, skips or inconclusive tests. Refined native durations: 11.927 s EditMode, 11.932 s PlayMode. The new profile tests (three cases) and render-foundation lifecycle tests (two cases) passed. Refined standalone terminal marker: `VISUAL_QA SUCCESS assertions=913 phase=visual capture file verification All assertions passed`. The final player log contained no matching shader errors or runtime exceptions. Real match outcomes: expected wins in Career Easy (3.04 s and 22.70 s), Career Normal (22.51 s), Practice Normal (9.07 s). A real 0.07254675 N·s impact was captured at 0.2791667 s, with capture age 0.0375 s.

## Direct visual review and correction

The archived Career visual QA frames from the previous accepted build are copied into `docs/vfx/screenshots/phase1-before/`. Initial and refined frames are in `phase1-initial/` and `phase1-after/` respectively. The initial numerical gates passed, but direct review revealed a washed-out amber highlight on the opponent blade. The warm spotlight was reduced from 2.15 to 1.15 times radius squared, moved outward and softened; key/fill and probe intensity were also restrained. The refined battle capture preserves red/gold blade detail while retaining colored reflections. The floor still uses the existing material and the HUD/composition remain unchanged; this is not final visual acceptance. Captures are from the same QA scenario, not pixel-identical deterministic poses.

## Performance and limitations

Refined standalone telemetry on RTX 5060 Laptop GPU (7899 MB), D3D12, 1920 x 1080: mean frame 1.365–1.411 ms; p95 frame 1.775–1.966 ms during four QA matches. These are uncapped QA frame timings, not isolated GPU feature costs, a mid-range hardware benchmark, or a general FPS guarantee. Mobile and compact/ultrawide resolutions were not tested in this phase. Networking EditMode coverage passed as part of the native suite; independent-client online smoke and full offline release verification were not rerun. No new packages. Motion blur, depth of field, chromatic aberration and film grain are disabled in the baseline profiles; quality controls and per-event cinematic overrides are future work.

## Local evidence (preserved, excluded from git)

- `docs/vfx/QA/Native-20261203-001817/` — initial native XML/status.
- `docs/vfx/QA/Native-20261203-002233/` — refined native XML/status.
- `docs/vfx/QA/Build-20261203-002010/status.txt` — initial build.
- `docs/vfx/QA/Build-20261203-002315/status.txt` — refined build.
- `docs/vfx/QA/Phase1Visual1920/` — initial standalone logs/status/captures.
- `docs/vfx/QA/Phase1RefinedVisual1920/` — refined standalone logs/status/captures.

Selected original PNG captures and this report are retained in git; generated builds and raw run output are not committed. Next: Phase 2 arena materials and visual themes.
