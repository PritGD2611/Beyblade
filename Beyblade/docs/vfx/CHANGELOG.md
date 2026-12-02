# VFX upgrade changelog

## Phase 8 — 2026-12-03

- Added session-local Low/Medium/High/Ultra VFX budgets and independent post-processing preference without changing the existing persisted renderer setting or simulation contracts.
- Integrated tier-dependent atmosphere, scrape, ribbon, contact, finish, Surge, lighting and equipment-studio budgets; retained bounded pools and moved Surge preparation out of the collision callback.
- Added an isolated developer VFX testbed with all effect triggers, quality/post/camera controls, two original catalog assemblies and exact restoration on return. Normal release menus require explicit `-vfxTestbed` opt-in.
- Corrected compact HUD text row height/fit and a new native fixture's premature canvas measurement. Final native 262 EditMode and 74 PlayMode passed; both standalone visual resolutions passed 1,117 assertions with 66 screenshots each. See `QA/Phase8Evidence.md` for measured performance and release gate status.
- Full offline regression passed 3,145 assertions, 30 real matches and 25 captures; independent archive audits passed. Independent-client cloud smoke passed on an unchanged-binary fresh-room retry after the first attempt failed with Photon GameNotFound during reconnect. Six-role disk validation passed.

## Phase 7 — 2026-12-03

- Added compact glass-gradient HUD, smoothed decorative meters with exact telemetry, RPM ticks, stability warning, stress colors, icon-labelled actions, and optional contact-driven HUD feedback.
- Added procedural menu decoration, native button emphasis, private equipment studio pedestal, approximate reflection/light cone and fixed orbit/swap meshes. Accessibility remains authoritative.
- Added split terminal camera/results on wide screens and full-width compact fallback; actual terminal state is unchanged and inspection/replay restore the camera.
- Corrected the menu shader reserved identifier and ensured all new fixtures were imported. Final native 257 EditMode and 68 PlayMode; both 1920×1080 and 1000×600 standalone visual suites passed 976 assertions and produced 50 captures each. See `QA/Phase7Evidence.md`.

## Phase 6 — 2026-12-03

- Added default Dynamic camera with closer, lower framing, speed-dependent FOV, analytic two-top/marker fitting and a session-only Classic top-down selector. Retained reduced-motion framing, replay seeking and bounded impact punch.
- Added launch/finish banners driven by actual game phases, pooled terminal rings and energy/confetti for authoritative results. No synthetic countdown or simulation slow-motion. Existing result menu obscures the arena celebration; improve visibility in Phase 7.
- Corrected portrait projection precision, explicit resource cleanup, and isolated settings test import/AudioListener issues. Final native regression: 252 EditMode and 61 PlayMode; standalone 965 assertions, 50 captures, exit 0. Windows build zero errors/warnings. See `QA/Phase6Evidence.md`.

## Phase 5 — 2026-12-03

- Added data-driven, skippable 3.8-second Power Surge with isolated private camera/volume, render-only copy of the selected top, procedural HDR energy column, spiral ribbons, glyphs, radial crown, lightning, localized flash and element reveal/release.
- Authored Fire Phoenix, Storm Dragon and Astral Wings variants. Fixed 48-ribbon pool and reusable render target; read-only strong-contact observer with cooldown and optional audio events. Editor/development F8/F9 preview; no new attack, damage, simulation slowdown or save/network changes.
- Corrected Unity initialization of the material-property block, beam/creature overlap, upper wing framing, and 125% HUD inset layout/speed-line clipping after actual captures. Native suites pass 235 EditMode and 57 PlayMode; initial full-HD standalone 941 assertions passed. Refined evidence in `QA/Phase5Evidence.md`.

## Phase 4 — 2026-12-03

- Added editable impact and particle profiles, three impulse tiers, pooled HDR core, additive floor shockwave and heavy vertical ring, directional wall accents, bounded heat sparks and floor dust. Eight contact slots, 72 sparks and 18 dust puffs; existing authored accents and ribbon capacity retained.
- Added visual-only capped camera punch and heavy chromatic/vignette pulse with cooldown. Reduced motion, replay and lifecycle gates preserve authoritative simulation. Hit-stop disabled; no changes to timeScale, solver, input, protocol or catalog.
- First EditMode cleanup failure corrected via explicit idempotent resource release; softened chromatic target following capture review. Final native regression: 227 EditMode and 56 PlayMode, all passed; Windows build zero errors/warnings; 913 standalone assertions and 43 actual screenshots. See `QA/Phase4Evidence.md`.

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
