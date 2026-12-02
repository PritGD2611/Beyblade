# VFX upgrade changelog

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
