# Asset pipeline

See Assets/Project/Art/AssetPipeline.md for the exact BlendRelay MCP jobs, reproduction scripts, source dimensions, FBX export/import checks and material assignments.

Thirty-five original FBXs and thirteen URP materials are stored in `Assets/Project/Models/Original` and `Assets/Project/Art/OriginalMaterials`. All passed Blender topology and round-trip checks. The latest six FBXs are fifth-pass additions; the prior Unity-verified baseline contained 29. Five original VFX meshes (impact ring, spark, radial spark burst, energy trail and flash) were created by the actual BlendRelay MCP job `auto-2bfcbe854a34f9e8`. See `Assets/Project/Art/VFXPipeline.md` for validation and generation instructions. The runtime uses the simulation's physical dimensions to fit top modules rather than relying on model colliders. The visual world is scaled by 10 relative to physical metres for presentation.

## Arena dressing and cosmetic expansion

Eight further original FBXs were created in Blender 5.3 using BlendRelay MCP 0.7.9 job `auto-2d48268523c9259b` (completed). They reuse the existing metallic, graphite, teal and emissive URP material palette. No new materials or third-party assets were needed.

| FBX basename | Width × depth × height (m) | Triangles | Integration |
| --- | --- | ---: | --- |
| `Arena_LightTower` | 0.128 × 0.128 × 0.300 | 984 | Four perimeter towers |
| `Arena_BannerPanel` | 0.190 × 0.064 × 0.245 | 504 | Two decorative panels |
| `Arena_Console` | 0.126 × 0.093 × 0.160 | 552 | Two control stations |
| `Arena_FloorAccents` | 2.160 × 2.160 × 0.004 | 4096 | Annular arena floor overlay |
| `Arena_RimBeacon` | 0.054 × 0.054 × 0.090 | 420 | Eight perimeter beacons |
| `VFX_LaunchPulse` | 0.110 × 0.105 × 0.002 | 1104 | Nova Ignition launch cosmetic |
| `VFX_VictoryCrown` | 0.090 × 0.090 × 0.038 | 1280 | Champion Flare victory cosmetic |
| `VFX_SpinHalo` | 0.083 × 0.084 × 0.002 | 888 | Ember Trace spinning cosmetic |

The eight new meshes passed both source and FBX reimport topology checks with zero nonmanifold edges and zero degenerate faces. Each reimport contained one mesh with the original triangle count, material-name set and zero pivot; the maximum round-trip bounds deviation was 1.75954e-7 m. The original Blender scene and datablock sets were preserved, and all 24 pre-existing FBX and JSON files retained their SHA-256 hashes. See `Assets/Project/Models/Original/DressingManifest.json` for measured results and `Assets/Project/Art/ArenaDressingPipeline.md` for reproduction and placement guidance. These topology checks do not establish absence of self-intersections in intentionally overlapping decorative shells.

## Fourth-pass Unity import and integration verification

The lead executed the Unity content builder and reference validator after the new assets were integrated into `CombatCatalog`, `CombatContentBuilder`, `ArenaPresentation` and `ArenaEffects`. Actual Unity import/reference validation passed: 29 original FBXs, 32 model reference entries (including cosmetic references), zero missing meshes, zero missing materials and zero non-URP shaders. Startup scene and prefab checks also passed. The reference count describes catalog entries, not unique FBX files.

The five dressing models are instantiated under the arena presentation root; launch and victory effects use bounded pools, and Ember Trace uses the new spin halo while Ion Trace retains the original energy trail. Existing material remapping, camera APIs and reduced-motion handling are preserved.

**Fourth-pass validation boundary:** Unity import, serialized references, startup and prefab checks were verified for the 29-FBX baseline. Three native PlayMode tests passed (2.81 s total), including all three arenas with imported assets and no fallback geometry, real battle impacts, replay reset, burst animation and reduced motion. The first fourth-pass release also completed offline combat and UI regression; see TestingReport.md for exact build-specific evidence. These tests do not constitute exhaustive visual acceptance or verification of the fifth-pass additions.

## Fifth-pass stadium identity and cosmetics

BlendRelay MCP 0.7.9 / Blender 5.3 job `auto-ff8aa9daa1bdf4e1` completed six new original FBX exports and their Blender round-trip checks. All reuse the thirteen existing URP material assets; each referenced material file was confirmed present. No downloaded art or new materials were needed.

| FBX basename | Width × depth × height (m) | Triangles | Catalog reference / purpose |
| --- | --- | ---: | --- |
| `Arena_CircuitRail` | 2.530 × 2.530 × 0.027 | 3584 | `CircuitRail`, segmented cobalt rails for Circuit |
| `Arena_RiftPylon` | 2.476 × 2.476 × 0.079 | 4736 | `RiftPylon`, amber barrier pairs for Rift |
| `Arena_VortexFin` | 2.554 × 2.479 × 0.065 | 1896 | `VortexFin`, swept teal fins for Vortex |
| `VFX_CometWake` | 0.094 × 0.055 × 0.0045 | 892 | `CometWake`, swept mint trail with satellite glints |
| `VFX_PrismIgnition` | 0.122 × 0.112 × 0.022 | 1080 | `PrismIgnition`, rising crystalline launch flares |
| `VFX_AuroraCoronation` | 0.104 × 0.098 × 0.054 | 2088 | `AuroraCoronation`, six raised aurora curtains |

All six exports contain a single mesh at zero origin in metre units (Blender Z-up, FBX Y-up/-Z-forward). Both source and reimported meshes passed topology checks with zero nonmanifold edges and degenerate faces; reimports preserved triangle counts, material-name sets and zero pivots. Maximum bounds deviation was 2.06097e-7 m. The original Blender scene, selection, active object, filepath and object/mesh/material/image/collection datablock sets were preserved; SHA-256 comparison confirmed all 33 earlier FBX and JSON files unchanged. The source generator is `Assets/Project/Art/GenerateFifthPassAssets.py`, exact evidence is `Assets/Project/Models/Original/FifthPassManifest.json`, and reproduction instructions are in `Assets/Project/Art/FifthPassAssetPipeline.md`. Intentional shell overlap is not excluded by these topology checks.

### Implemented coordinator placement

In `Assets/Project/Scripts/Core/ArenaPresentation.cs`, `Build` calls `BuildDressing(stadium.Id)`. Under the stage-owned `Arena dressing` root (local scale `WorldScale=10`), the coordinator places one centered stadium ornament at local `(0, -0.185, 0)` with zero additional yaw, alongside the existing floor accents. The selection is `attack` → `RiftPylon`, `bank` → `VortexFin`, otherwise `CircuitRail` (including `standard`). These meshes are already complete annular sets, at radius approximately 1.23–1.28 m; they are not repeated or additionally scaled. Common dressing remains four towers at radius 1.16 m and angles ±35°/±75°, two panels at 1.12 m and ±17°, two consoles at 0.90 m and ±110°, and eight beacons at 0.78 m spaced 45° with a 22.5° offset. Radial fixture bases are at local Y=-0.19 m and yaw is angle+180°. All are visual-only outside the playable bowl. Missing environment skips dressing, and null model references are skipped. These are code-confirmed placements, not observations from a fifth-pass render.

### Shop and effect wiring

`Core/CombatCatalog.cs` appends the following definitions after the four existing cosmetics, preserving their IDs/order and values. `Core/CosmeticDefinition.cs` introduces explicit `CosmeticVisual` values with a legacy Ember fallback, and `Editor/CombatContentBuilder.cs` loads the six named FBXs through the existing material-remapping path and assigns preview models using `CombatCatalog.CosmeticModel`.

| Cosmetic ID | Display name | Kind | SUPI | Required level |
| --- | --- | --- | ---: | ---: |
| `cosmetic_comet` | Comet wake | Trail | 260 | 2 |
| `cosmetic_prism` | Prism ignition | Launch | 280 | 3 |
| `cosmetic_aurora` | Aurora coronation | Victory | 380 | 4 |

`Core/ArenaEffects.cs` selects the comet as a single active trail variant and adds two pooled prism launches and two pooled aurora celebrations, with previous effects as fallbacks, bounded lifetimes, reduced-motion handling and cleanup. `ArenaPresentation` now passes the full cosmetic definition to `LaunchPulse` and `VictoryCrown` (local-slot root position plus 0.05 and 0.28 world units respectively). Trails receive the rendered root position and are suppressed when burst or out. `RenderTop` includes nonnegative authoritative `TopState.Height` multiplied by `WorldScale` above the visual bowl surface, so root-relative effects follow the elevated visual position; slot markers remain on the bowl. No simulation collider or balance changes are introduced by this art expansion.

**Fifth-pass Unity import/reference verification:** the lead regenerated the Unity catalog and completed actual native catalog/reference validation: 35 original FBXs, 41 model reference entries (including cosmetics), zero errors; startup scene and Fusion prefab checks passed. This supersedes the prior 29-FBX/32-reference count for the current import. All three tests in `Assets/Project/Tests/PlayMode/FifthPassArenaArtTests.cs` passed within the original 9/9 native PlayMode suite and the later 10/10 suite for Windows5UIVerified: correct imported dressing/scale/pivot/materials and bounds, all three cosmetic pool routes and reduced motion, actual top height/ground markers and replay rewind. The final standalone run passed all three new cosmetic purchase/equip/clear paths and persistence. Read-only reconciliation confirmed 35 original FBXs and no newer content or production sources than the final player assembly; the additional setup test changes test code only. Camera clearance across every view and exhaustive visual review remain outside the established coverage. See TestingReport.md.

Original blade, ratchet, tip, stadium, launcher, podium and environment meshes are used in the game. The existing third-party model was preserved but is not a game content dependency. Native procedural audio is generated in code; no third-party sounds or textures were downloaded.

End-to-end flow follow-up: no model or serialized content changes; original FBX count remains 35, prior 41-reference native catalog validation remains applicable, and all original asset fixtures passed in the later 12/12 PlayMode suite. The Windows5FlowVerified 899-assertion standalone run additionally inspected each selected part's actual imported sharedMesh identity and multiplicity, assembled holder stack heights, live preview camera/RenderTexture binding, rotation and reduced-motion freeze. Alternate stadium model/physics/presentation/archive identity passed, all three new cosmetics were bought/equipped/cleared, and five actual screenshots were reviewed. See TestingReport.md for exact results; exhaustive camera coverage and independent listening remain open.

## Sixth-pass presentation and read-only import validation

No FBX, original material, or serialized catalog replacement was needed. `Documentation/QA/Validate-IntegratedContent.cs` replaces the unavailable temporary validator for read-only CLI use (`unity command script eval --file Documentation/QA/Validate-IntegratedContent.cs --json`). Actual result: 35 imported original FBXs, 41 valid serialized model entries, 34 distinct direct references; retained VFX_Spark.fbx is not directly referenced. All referenced meshes have nonempty finite bounds, zero root pivots, mesh renderers and URP materials; startup scene first enabled, Fusion NetworkObject/OnlineMatchState prefab and prior protocol digest checks passed. No validation errors (script evaluator emitted Fusion mscorlib reference-assumption CS1701 warnings, not build warnings). Slot rings now follow the bowl surface and distinguish rival notches; default launch/landing/result cues are bounded and reduced-motion aware. Original generated launch and landing clips and separate limited contact/landing/UI audio sources require no external audio assets. Native PlayMode PCM/geometry/lifecycle tests passed; this is not human listening or exhaustive camera testing.

## Seventh-pass content and presentation

No original model or catalog replacement. Read-only validator (unity command script eval --file Documentation/QA/Validate-IntegratedContent.cs --json) again returned 35 imported FBXs, 41 references, 34 distinct direct references (retained VFX_Spark.fbx not directly referenced), no validation errors, unchanged protocol-4 digest e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8. Evaluator emitted CS1701 reference-assumption warnings distinct from build warnings. Inspection camera fits actual imported renderer bounds and marker outlines in the central viewport with aspect/near-plane margins, including stopped/burst/out states; explicit static cut honors reduced motion. Replay camera is deterministic from sampled positions, without shake/drift; separated recorded burst pose is static because exact onset is not recorded. Replay audio transitions clear stale transient/spin sources, preserve UI/menu bed, play recorded contact cues only while unpaused; no live launch/finish/landing/spin cue leakage. No human listening claims.

The corrected wide inspection camera explicitly fits sampled physical rim points (82% viewport safe region) separately from actual top geometry (60% region). Actual corrected 100% capture retains the orange rim, stadium dressing and both final markers, replacing the initial overly close inspection. No assets were reauthored or added.


## Eighth integrated pass - implementation and initial native evidence

No new original assets were necessary. Eighth native read-only content validation returned 35 imported original FBXs, 41 valid model references, 34 distinct referenced FBXs, retained unreferenced VFX_Spark.fbx, protocol 4 and fingerprint e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8; errors empty. Three evaluator CS1701 reference-assumption warnings are separate from the zero-warning player build. Paused lab audio consumes new authoritative landing counts and permits bounded contact cues without spin; resume seeds the current landing counters rather than skipping a fresh observation. Native PlayMode verifies the audio lifecycle with actual simulated landing events, not independent human listening.


## Eighth-pass actual offline evidence

All 25 Windows8 graphical captures were directly reviewed. New encounter setup and results preserve the assembled preview and pinned actions; comparison reports remain readable at both 100% and 125% with a pinned Return to lab action. The 125% long body/secondary actions require scrolling, as designed; the wide results inspection still includes the full playable rim. No original FBX or serialized catalog changes. Actual captures are retained in Documentation/QA/Evidence/Windows8/Screenshots.


## Eighth integrated pass - final accepted release

Final acceptance: Windows8 retains the same validated 35 FBX/41 references/34 distinct directly referenced original meshes and protocol4 fingerprint; no validation errors on final native content recheck. No new art required. All 25 actual screenshots retained, no blocking visible issue in tested captures. Existing URP and original scenes preserved. Final build zero errors/warnings; three separate evaluator CS1701 warnings are not player build warnings.

## Ninth-pass Prestige — final art and initial native verification

The 17 final Prestige FBXs (ten blades, three ratchets, three tips, one pedestal) are separate from the 35 retained originals. Final independent Blender 5.3 audit exited 0 with `PRESTIGE_AUDIT_PASS 17`: all 17 current hashes confirmed, final A roundtrip and B validation evidence matched, all seven underbody/pedestal hashes unchanged. The immutable snapshot is [ArtSource/PrestigeAuditFinal.json](ArtSource/PrestigeAuditFinal.json) with full per-file SHA-256 and geometry; see [ArtSource/PrestigeAuditFinal.md](ArtSource/PrestigeAuditFinal.md). Its JSON SHA-256 is `705d0497727882542a5b4e03a3418fadb96f78be41f436ab8975567d8e9d8bc6`. The earlier audit remains historical.

| Final collection | Meshes | Vertices | Triangles | Used material slots |
| --- | ---: | ---: | ---: | ---: |
| Blade A | 29 | 50,516 | 98,012 | 29 |
| Blade B | 5 | 101,372 | 200,960 | 25 |
| Underbody and pedestal | 7 | 46,080 | 91,208 | 32 |
| Total | 41 | 197,968 | 390,180 | 86 |

Eleven unique named Prestige URP Lit materials, 6,147,788 FBX bytes. A has 285 triangles below 1e-15 m² (previous audit 529); B/underbody have none. All ten authored blade radii/heights are 37/9 mm; the pedestal is 58/15 mm. The successful native binder measured the true Unity-imported XZ radius and Y bounds for all 17 models, verified metre scale and base alignment, and logged heights. Serialized AuthoredVisualRadius values confirm actual imported blade radii .036999997–.037000004 m, Core .023369424, Anchor .023853721, Feather .023095671, Rush .008900001, Orbit .0086, Glide .008300001 m. Independently measured Blender module heights in that order are .00625, .007, .0057, .0094, .0098, .01 m. Native imported radii and pivots were confirmed by the lead; do not equate visual dimensions with gameplay specs. The binder remaps eleven materials and disables vertex readability after measurement; runtime arena and preview scale by the measured radial metadata while preserving the spin axis. Maximum two-top geometry is 135,816 triangles/32 material slots before other passes, not a measured draw-call count.

Confirmed native content validation: 35 original FBXs, 17 Prestige FBXs, 48 catalog model references (31 original + 17 Prestige; 41 distinct directly referenced FBXs, 24 original + 17 Prestige), zero errors. Optional unbound venue trophy is excluded from these counts. Original FBX byte-set preservation independently rechecked: SHA-256 over the ordinal filename-sorted LF-joined lines of filename, space and lowercase per-file SHA-256 is `d2e2638077c09de272a985323a073d076c284d11221dfe82aecae0eb7b1df06a`, exactly the pre-binding baseline for all 35 originals. Ordered legacy physical subset digest remains `e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8`. Protocol remains 4; actual expanded catalog fingerprint is `21131dbe4f71c6c1441cf8947f6a258c845d249a8d7785a820b9f03039ca6a6f`. Six new blade identities match existing archetype stats without changing the ten legacy entries.

Retained native NUnit evidence: `Documentation/QA/Evidence/Windows9Prestige/EditMode9Initial.xml` passed 190/190 (26.8586358 s), `PlayMode9Initial.xml` passed 36/36 (14.8752577 s), zero failed/skipped/inconclusive in both. These are confirmed results before standalone QA-only adjustments. VisualPrestigeRegression now specifies 32 captures at each of 1920×1080 and 1000×600, including Career and Tournaments at both resolutions. This is the expected capture suite, not a completed run. No graphical standalone, screenshot acceptance, measured player performance or cloud multiplayer success is claimed in this update. See [PrestigeVisualDesign.md](PrestigeVisualDesign.md) for reproduction, presentation and remaining acceptance gates.


## Final accepted Prestige import evidence

Final read-only Unity content recheck succeeded with errors[], 35 retained original FBXs, 17 required Prestige FBXs, 48 references and 41 distinct referenced paths, exact previously recorded original/legacy/expanded digests. Final evidence FinalContentValidation.json and BuildIdentity.json under QA/Evidence/Windows9PrestigeRefined; evaluator-only three CS1701 warnings separate from zero-warning build. Actual refined 190/38 native, dual 691 visual/32 captures and complete 3023 offline/real Photon gates passed. All ten actual assembled blade views reviewed at both resolutions. Optional unbound venue art excluded from required counts. Art remains original stylized geometry, not exact protected reference copies.


## Tenth-pass final Career acceptance

Tenth pass reused original modular models, added no FBX. Final direct recount 35 original and 17 required Prestige FBXs, original aggregate digest matches d2e2638077c09de272a985323a073d076c284d11221dfe82aecae0eb7b1df06a. Optional venue trophy remains unbound. Actual ten assembled previews and published model references tested through both final visual suites; no new content catalog claim. See QA/Evidence/Windows10Career/Acceptance.md.

