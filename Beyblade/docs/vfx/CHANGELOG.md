# VFX upgrade changelog

## Phase 3 — 2026-12-03

- Added three modular part VFX themes and stage-owned URP PBR top materials with original colors, narrow emissive inlays, team edges, RPM glow and fatigue response.
- Extended the existing ribbon pool to 52 fixed renderers (40 transient, 12 spin); sampled curved wakes and grounded streaks, signed air spirals, capped history and seek cleanup. Added two 12-particle grounded scrape pools and floating single/double team chevrons. No simulation or catalog changes.
- Final native regression: 214 EditMode and 52 PlayMode passed. Windows candidate built with zero errors/warnings; 913 standalone visual assertions and 43 screenshots. Initial test failures and corrections documented in `QA/Phase3Evidence.md`.

## Phase 2 — 2026-12-03

- Added original procedural URP arena alloy shader, four data-driven theme assets, and stage-local material rebinding with safe fallback. Brushed metal, hex/radial floor circuits, top proximity response, four capped impact ripples, flowing rim channels and themed venue LEDs.
- Preserved imported mesh identity, physical geometry, gameplay and network contracts. Added venue panel/fastener detail to the existing four mesh batches.
- Corrected a new shader metadata GUID import issue and an older regression's stock-shader-only expectation; refined overly broad rim emission after direct capture inspection. Final native tests: 206 EditMode, 48 PlayMode. Windows build succeeded with zero errors/warnings; 913 standalone assertions at 1920×1080 and 43 actual captures. See `QA/Phase2Evidence.md`.

## Phase 1 — 2026-12-03

- Added separate editable Battle, Menu and Cinematic URP profiles, bounded unscaled `VolumeBlender`, camera-owned SMAA and exact cleanup; PC HDR grading, three revised spotlights and 32px HDR reflection with RGBA32 fallback.
- Added original analytic atmosphere shader and stage-owned rear haze/24-mote system. Static in replay, pause, result and reduced-motion paths. No gameplay or network contracts changed.
- Added three EditMode profile cases and two PlayMode lifecycle cases; existing-Editor native validation and fresh Windows candidate tooling. Initial and refined native suites passed 201 EditMode and 47 PlayMode each. First candidate visual regression passed but direct screenshot review found excessive amber highlights; refined light intensity/placement and probe intensity, preserving both builds and initial capture.
- See `QA/Phase1Evidence.md` for final candidate and evidence. No added dependencies, no special gameplay or full Power Surge effect yet.

## Phase 0 — 2026-12-02

- Created feature/visual-vfx-upgrade from main 59f8f4b.
- Read docs/AGENTS.md and docs/PROMPT.md, reviewed uploaded visual contact sheets, inventoried actual URP settings and read-only gameplay presentation hooks.
- Added PROJECT_NOTES, PLAN, VFX_GUIDE and this changelog. No runtime code, render settings, gameplay data, models or dependencies changed.
- Historical verification evidence recorded with scope; fresh compile/test/capture pending a single-Editor verification session. Missing local docs/reference directory and current-game reference JPEGs documented.
