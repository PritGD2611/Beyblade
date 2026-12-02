# Prestige visual design — ninth pass

## Intent and status

Prestige moves the existing combat simulator toward a dark, metallic sci-fi esports presentation: a central live equipment showcase, contrasting cyan/amber stage lighting, sculpted modular tops, readable match information and energy effects keyed to actual combat. The supplied reference screens and tops guide the visual language and composition. The meshes, crest shapes, materials and procedural sound are original project work; no branded logos, copied character crests, externally sourced meshes or exact commercial top replicas are required. This is a presentation and catalog expansion within the existing Unity project.

This document describes the final authored Blender collection, the confirmed native Unity import and native test results before the standalone QA-only adjustments. Blender contact sheets demonstrate authored geometry and studio lighting, not Unity player screenshots or release acceptance. Graphical standalone acceptance, runtime frame time, audio balance and cloud multiplayer verification remain separate release gates.

## Original modular collection

The catalog defines ten blades, three ratchets and three tips (90 blade/ratchet/tip assemblies before spin direction). The four original blade identities are retained with new visual meshes. Six new purchasable identities are appended **after all ten legacy part entries**. All six require level 1; they use exactly the same physical values as a legacy archetype and do not introduce a stronger paid part. Offline ownership and SUPI purchases retain the existing profile rules; online selection remains equal-access under the existing compatibility and host-authority contract.

| Blade display name | Catalog ID | Original FBX | Combat archetype | SUPI |
| --- | --- | --- | --- | ---: |
| Ember Talon | blade_ember | Blade_Ember | Attack; original | 0 |
| Aegis Ring | blade_aegis | Blade_Aegis | Defense; original | 0 |
| Zephyr Halo | blade_zephyr | Blade_Zephyr | Endurance; original | 0 |
| Nova Prism | blade_nova | Blade_Nova | Balanced; original | 320 |
| Inferno Vex | blade_inferno | Blade_Inferno | Exact Ember parity | 220 |
| Tempest Fang | blade_tempest | Blade_Tempest | Exact Nova parity | 250 |
| Obsidian Bastion | blade_obsidian | Blade_Obsidian | Exact Aegis parity | 260 |
| Solaris Crest | blade_solaris | Blade_Solaris | Exact Nova parity | 300 |
| Frostbite Alloy | blade_frostbite | Blade_Frostbite | Exact Aegis parity | 240 |
| Venom Coil | blade_venom | Blade_Venom | Exact Zephyr parity | 230 |

The ten blades share a 37 mm authored maximum radial envelope and 9 mm authored height. Ember uses sweeping red/gold attack plates and an angular center crest; Aegis has a dense blue/silver perimeter and icy center; Zephyr uses lighter repeating sculpted petals; Nova has prismatic panels; Inferno has a warm angular flame motif. Set B uses storm-blue fins (Tempest), dark machined armor (Obsidian), a gold crest (Solaris), icy facets (Frostbite) and sweeping teal/green coils (Venom). Relief medallions and material separation are modeled geometry rather than borrowed decals. The gameplay radius can differ from the authored envelope: Ember/Inferno 37 mm, Aegis/Obsidian/Frostbite 35 mm, and Zephyr/Nova/Tempest/Solaris/Venom 36 mm. Height remains 9 mm for all blades.

The identical physical fields are Mass, Radius, Height, Grip, Attack, Defense, Stamina, Balance and BurstResistance. In the existing catalog units the four source archetypes are:

| Archetype | Mass kg | Radius m | Height m | Grip | Attack | Defense | Stamina | Balance | Burst resistance |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Ember | .022 | .037 | .009 | 1 | 1.35 | .85 | .9 | .9 | 1 |
| Aegis | .026 | .035 | .009 | 1 | .83 | 1.35 | .98 | 1.05 | 1 |
| Zephyr | .020 | .036 | .009 | 1 | .83 | .92 | 1.25 | 1.14 | 1 |
| Nova | .024 | .036 | .009 | 1 | 1.12 | 1.08 | 1.02 | 1.02 | 1 |

Assemble each with every ratchet and tip in both spin directions to verify exact assembled-spec parity. The solver, fixed step, collisions and networking wire format are outside the visual change. Existing IDs, prices and legacy save ownership remain the compatibility anchors.

| Module | Existing ID | FBX basename | Authored radius / height (mm) | SUPI |
| --- | --- | --- | --- | ---: |
| Core 60 | ratchet_standard | Ratchet_Core | 23.3694 / 6.25 | 0 |
| Anchor 55 | ratchet_anchor | Ratchet_Anchor | 23.8537 / 7 | 180 |
| Feather 70 | ratchet_feather | Ratchet_Feather | 23.0957 / 5.7 | 160 |
| Rush Flat | tip_flat | Tip_Rush | 8.9 / 9.4 | 0 |
| Orbit Ball | tip_ball | Tip_Orbit | 8.6 / 9.8 | 0 |
| Glide Needle | tip_needle | Tip_Glide | 8.3 / 10 | 0 |

The successful Unity binder measured all 17 imported models in Unity XZ horizontal / Y up units, checked radial scale and ground pivot, and logged height. The serialized measured AuthoredVisualRadius values are .036999997–.037000004 m for the ten blades, .023369424/.023853721/.023095671 m for Core/Anchor/Feather, and .008900001/.0086/.008300001 m for Rush/Orbit/Glide. The table records independently audited Blender heights; the separate Showcase_Pedestal (58 mm radius, 15 mm authored height) is a display prop, not an equipable part or collider. Legacy gameplay dimensions remain authoritative, irrespective of authored model size.

## Editable art and repeatable import

The 17 collection FBXs are in `Assets/Project/Models/Prestige/`; all 35 legacy original FBXs remain byte-identical on disk in `Assets/Project/Models/Original/`. The new collection replaces the old model bindings for ten legacy parts, appends six new part bindings and adds the pedestal. Native validation confirmed 48 catalog model-reference entries (17 Prestige, 31 retained original; 41 distinct referenced FBXs, 24 original and 17 Prestige), zero validation errors; stadiums, launchers, arena dressing and legacy cosmetics retain their original bindings. The independently recomputed SHA-256 of the sorted original filename/per-file-hash manifest is `d2e2638077c09de272a985323a073d076c284d11221dfe82aecae0eb7b1df06a`, exactly the pre-binding baseline. An optional trophy has a separate source/export folder `Assets/Project/Models/PrestigeVenue/Venue_Trophy.fbx` and is not part of the 17 or the catalog counts. Its 45 mm width and 65 mm height are authored for display; no runtime binding was found during inspection.

| Set | Editable Blender source and generator in ArtSource | Authored evidence |
| --- | --- | --- |
| A: Ember, Aegis, Zephyr, Nova, Inferno | PrestigeBladesA.blend / PrestigeBladesA.py | QA/Evidence/VisualArtA/BladeContactSheet.png, BladeGeometry.json, BladeRoundTrip.json |
| B: Tempest, Obsidian, Solaris, Frostbite, Venom | PrestigeBladesB.blend / PrestigeBladesB.py | QA/Evidence/VisualArtB/Prestige_Blades_B_Contact.png; generator writes Prestige_Blades_B_Validation.json |
| Six modules and pedestal | Prestige_Underbody.blend / Prestige_Underbody.py | ArtSource/Prestige_Underbody_Contact.png, Prestige_Underbody_validation.json |
| Optional venue trophy | PrestigeVenueTrophy.blend / PrestigeVenueTrophy.py | QA/Evidence/VisualArtVenue/Venue_Trophy.png, TrophyGeometry.json, TrophyRoundTrip.json |

All listed source/evidence paths are under Documentation unless otherwise stated. Open the .blend files to edit the component geometry. The generators rebuild their own assets and overwrite the corresponding outputs; preserve current hand-edited work before intentionally regenerating. From the existing project root, run the selected script in Blender 5.3:

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
& $blender -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeBladesA.py
& $blender -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeBladesB.py
& $blender -b -t 2 --python-exit-code 1 --python Documentation/ArtSource/Prestige_Underbody.py
# Optional separate trophy:
& $blender -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeVenueTrophy.py
# Independent collection round-trip audit:
& $blender -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeAudit.py
```

A, underbody and trophy support `-- --no-render` when only geometry is needed; B renders its own contact sheet. Source geometry uses Blender XY horizontal / Z up, metres after authoring conversion, and a centered base pivot. Selection-only FBX export excludes the studio cameras, lights and staging; -Z forward / Y up is the exporter axis convention. A/underbody use FBX_SCALE_UNITS and B uses FBX_SCALE_ALL. Confirm actual import units rather than assuming those settings produce the same Unity scale.

The final independent Blender audit ([ArtSource/PrestigeAuditFinal.md](ArtSource/PrestigeAuditFinal.md), [ArtSource/PrestigeAuditFinal.json](ArtSource/PrestigeAuditFinal.json)) completed with `PRESTIGE_AUDIT_PASS 17`, 17/17 current SHA-256 hashes verified, final A roundtrip evidence matched, 5/5 refined B validation records matched and 7/7 underbody hashes unchanged. The earlier [ArtSource/PrestigeAudit.md](ArtSource/PrestigeAudit.md) is historical. Final collection totals: 41 meshes, 197,968 vertices, 390,180 triangles, 86 used material slots across 11 unique named materials, 6,147,788 FBX bytes. A contributes 29 meshes/98,012 triangles, B 5/200,960 and underbody including pedestal 7/91,208. A exports material-consolidated meshes; B and underbody combine into one mesh per part with material submeshes. Final A near-zero-area triangle count is 285, down from 529; B and underbody have none at the 1e-15 m² threshold. Check imported shading visually. Nominal assembled-top budget is 34,816–67,908 triangles and 12–16 material slots; two tops at most 135,816 triangles/32 slots (independent maxima), excluding other passes and scenery. These are geometry counts, not measured GPU draw calls or frame timings.

The lead can import in the current Unity project via **Beyblade Combat > Apply Prestige Blender Collection** (`PrestigeContentBuilder.Apply`, in `Assets/Project/Scripts/Editor/PrestigeContentBuilder.cs`). The binder requires the existing CombatCatalog and all 17 FBXs. It creates/remaps eleven named URP Lit materials in `Assets/Project/Art/PrestigeMaterials/`: Steel, DarkSteel, Gold, Titanium, Red, Blue, Cyan, Violet, Teal, Orange and White, each with the Prestige_ prefix. Steel/gold use high metallic and smoothness; Cyan, Teal and Orange have controlled emission. It rejects missing meshes or unknown material names, measures the true Unity-imported radial envelope and Y bounds using temporarily readable meshes, rejects meter/axis/pivot errors (0.1 mm tolerance), saves the measured AuthoredVisualRadius on each part, then disables mesh readability. It updates the existing part assets and appends missing defaults, preserving the legacy ordered prefix and assigning the pedestal. Do not regenerate the full content project or replace the startup scene to apply this collection.

ArenaPresentation and ModelPreview use authored radial metadata to scale the mesh horizontally to the catalog radius and retain the authored XZ spin origin. This avoids diagonal/asymmetric AABB radius inflation and off-axis wobble caused by recentering the AABB. Height and stacking follow catalog values; preview framing considers the full assembly. Runtime does not need readable vertex arrays.

## Live presentation

- **Home and customization:** GameHud.Showcase presents a mode selection column, a center equipment stage with a live render texture, profile/garage summary and footer actions. CombatGame supplies the real equipped assembly and profile data. ModelPreview is reused for customization, shop and stadium/cosmetic inspection; it uses a dedicated render layer, lit pedestal and rings for complete assemblies, three studio lights, an isolated custom reflection cubemap, aspect-aware texture/framing and rotation/hover. Reduced motion freezes showcase movement and high contrast changes the display palette. The preview must stay isolated from gameplay cameras and arena lights; hiding or replacing it releases its stage appropriately. Inspect dark-metal reflections and contrast in the actual player.
- **Settings and HUD:** GameHud.Settings groups actual graphics, audio, accessibility and controls values in a dashboard, retaining dispatch actions for volume, AI difficulty, quality, display, resolution, shake, accessibility and keyboard controls. The live launch and battle views show measured charge/aim, elapsed time, player/rival state, tactical steering feedback and existing actions, with compact layout for multi-action replay docks. Results graphs and arena/replay inspection remain available. The 100–125% scaling, high contrast, reduced motion, keyboard focus and action availability must remain functional; the design has no fabricated physics sliders or decorative combat numbers.
- **Arena:** ArenaVenue builds batched dark alloy plinths, layered cyan/amber LED circuits, white micro accents, static crowd-light panels and rear stands/fascia outside the playable bowl. Blue, amber and neutral spot lights plus a custom reflection environment enhance metallic parts. Bloom is conditional on an HDR/post-enabled URP gameplay camera, uses its reserved volume layer, and is restrained. No moving crowd actors or physics colliders are added. Authored stadium shape and solver position remain authoritative. Preserve unobstructed battle, ring-out, replay and terminal inspection views; verify lighting does not bleed into the preview or persist after returning to menu.
- **Energy effects:** ArenaEnergyVfx and ArenaEffects render bounded reusable spin ribbons/arcs, launch pulses, contact sparks/rings, burst and victory cues from actual presentation state/events. Spin follows RPM, rotation, stability and world position rather than driving the solver. The transient ribbon pool has capacity 40; reduced motion, pause, replay and lifecycle cleanup need actual player checks. These are visual cues, not hit detection or extra energy.
- **Audio:** BattleAudio uses original generated clips/tones, separate music, launch/impact/landing/finish cues and dynamic spin gain, pitch and stereo motion informed by top state. It uses bounded reusable sources and honors master/music/effects settings. Replay and lab pause/exit paths suppress or stop transient sound as applicable. Listen to launch/contact separation, landing audibility, sustained spin, burst and result cues in the build; source inspection cannot establish subjective mix quality.

## QA and acceptance

From the existing project root after the lead completes the bind, the read-only Unity CLI validator is:

```powershell
unity command script eval --file Documentation/QA/Validate-PrestigeContent.cs --json
```

Native import/reference validation passed with zero errors and the counts above. It checks every imported binding and URP material, retained original byte-set baseline, six exact archetype matches, preserved ordered legacy subset digest, startup scene and Fusion prefab. Protocol remains 4. The ordered legacy subset digest is unchanged from Windows8: `e697ae782ba3d541e508b8315051bbc366d541c1d95e2566e84a2b0af421ecf8`. The actual expanded catalog fingerprint is `21131dbe4f71c6c1441cf8947f6a258c845d249a8d7785a820b9f03039ca6a6f`. Old and new catalogs are intentionally incompatible in matchmaking; the normal compatibility check must reject mismatches. Full native EditMode 190/190 passed (26.8586358 s) and PlayMode 36/36 passed (14.8752577 s), both with zero failures, skips or inconclusive cases. The retained NUnit XML files are `QA/Evidence/Windows9Prestige/EditMode9Initial.xml` and `PlayMode9Initial.xml`; these results precede the subsequent standalone QA-only adjustments. They are not evidence of graphical or cloud acceptance.

The independent visual driver uses `-visual-qa` on a Windows standalone; it must not be combined with `-offline-qa` or `--bcs-online-qa`. It uses the actual UI/input helpers and isolated profile, replay and preference paths under VisualQA/<run ID>, not a normal player profile. Run each supported resolution against the lead's exact built executable and fresh log paths. For example, from the project root (replace the executable placeholder with the verified build path):

```powershell
$exe = (Resolve-Path '<ninth-build>/BeybladeCombatSimulator.exe').Path
$log = Join-Path (Get-Location) 'Temp/PrestigeVisual1920-fresh.log'
if (Test-Path $log) { throw 'Choose a fresh log path' }
$p = Start-Process -FilePath $exe -ArgumentList @('-visual-qa','-screen-fullscreen','0','-screen-width','1920','-screen-height','1080','-logFile',('"'+$log+'"')) -PassThru
$p.WaitForExit()
$p.ExitCode
```

Repeat at 1000×600 with separate log and run directory; avoid overlapping graphical players. The authored VisualPrestigeRegression scenario now expects 32 distinct PNG captures per run (64 across the two requested resolutions), including Career and Tournaments at both resolutions, home, original and purchased customization, shop inspection, all ten assembled blades through lab UI, settings/accessibility, 125% high contrast, launch, live collision, results, arena and replay inspection, and legitimate lab burst. It verifies the screenshot files and dimensions, isolated data and actual part models; the terminal log should report VISUAL_QA SUCCESS with exit 0. Manual screenshot review is still required: look for clipping/overlap/focus at 100/125%, aspect distortion, metal reflections, coherent colors, readable labels, actual top visibility, non-obstructive arena and effects. The standard offline regression remains separately available via `-offline-qa` (OFFLINE_QA SUCCESS plus exit 0); the existing online recovery smoke and its evidence validators remain separate compatibility and authority checks. Use fresh logs and retain evidence; see [QA/OfflineRegression.md](QA/OfflineRegression.md) and [QA/RecoverySmoke.md](QA/RecoverySmoke.md).

This documentation update records existing confirmed native import and test evidence only; no Editor/build or standalone run was initiated for it. Graphical/offline standalone success, screenshot acceptance, performance measurements and cloud recovery success are not claimed here.

## First graphical candidate — observed defects and targeted correction

The initial Windows9 Prestige candidate completed actual `-visual-qa` at 1000×600: **603/603 assertions, 32 PNG captures, exit 0**. Retained evidence under `QA/Evidence/Windows9Prestige/` is `Visual1000x600.log` (line 713, `VISUAL_QA SUCCESS assertions=603`), `Visual1000x600.exit.txt`, `Visual1000x600.validation.json`, and the 32 images in `Visual1000x600/`. Independent disk/completion-log validation reports PASS, including two actual matches, one practice replay, purchases of Inferno (220 SUPI) and Anchor (180 SUPI), balance 500→280→100, and no progression grants or processed reward matches. This establishes successful execution and persisted evidence for the initial candidate, not visual acceptance.

Direct review of the retained screenshots identified specific remaining defects. In `01-home-100.png`, the assembled top is small and too dark to appreciate its sculpted crest, while the bright cyan pedestal rings dominate the equipment view. The individual blade and customization views also require readable metallic detail. In `10-shop-125-hc.png`, the long price-only text consumes the visible viewport: the first Inspect action and Main menu are not visible without scrolling. In `13-live-impact-125-hc.png`, the two old launch-location rings compete with a very small actual contact accent; local/rival effect identity is not consistently aligned with cyan Player 01 and amber Opponent 02. In `19-authoritative-burst-100.png`, both actual burst states and terminal lab controls are present, but the separated parts are tiny and the immediate burst transient is not prominent. Natural terminal completion had been treated as presentation pause, prematurely clearing the one-shot effects. These are genuine visual/lifecycle deficiencies despite the initial successful assertion run.

Current implemented corrections (source inspected, corrected native/build verification underway):

- **Equipment studio:** `ModelPreview` increases showcase normalization from 2.4 to 3.0 units, scales only pedestal/reticle siblings by .68, closes the hover gap and fits separate yaw-swept envelopes with aspect-dependent pitch rather than one oversized combined box. Brighter, more neutral key/fill, a 1.45-intensity local custom reflection probe and synchronized URP additional-light rendering layers improve metal readability. Preview-only per-submesh property blocks cap metallic at .70 and emission at .85 for equipment / .30 for imported decoration; procedural ring colors/emission are also restrained. Shared imported materials, physical part holders and the isolated render scope remain intact.
- **Shop:** `GameHud.Settings` recognizes the existing exact Inspect captions and coordinator price lines, puts matched prices on their real action rows, keeps balance/notice above them and the full original body below, and pins Inventory/Main menu in the footer dock. Explicit navigation skips disabled actions and links the list to the dock. The revised visual regression checks actual visible pointer interaction with the first unowned part and Main menu, verifying that inspection does not purchase, equip or modify persisted profile data.
- **Combat effects:** `ArenaEffects` maps local slot to cyan and rival to amber for spin, launch, contact and burst cues. `ArenaEnergyVfx` shortens launch rings to .12–.16 s and launch fans to .20 s, retires remaining ignition ribbons on meaningful contact (normalized strength ≥ .085), and uses stronger impulse-scaled contact rings and outward-offset directed streaks. Reduced-motion behavior and bounded pools are retained; no new collision or solver effect is introduced.
- **Terminal lab:** `CombatGame.Lab` passes explicit pause and natural completion separately through `SetPresentationPaused` and `SetLabTerminal`. Natural completion suppresses new spin wakes, trail, landing/launch cues and camera shake while allowing actual one-shot burst/impact animation to finish; explicit pause still clears transients and uses deterministic separated poses. Finished simulation remains stopped and spin audio is stopped. No change to authoritative results, rewards or physics balance.

The corrected candidate must still complete native/build verification and the fresh graphical checks at both 1000×600 and 1920×1080 (32 captures each), including visual review of these exact failure modes. The initial 603-assertion run must not be attributed to the corrected binary. No corrected-build acceptance, graphical completion at the larger resolution, offline release acceptance or cloud multiplayer success is asserted here.

## Refined candidate — measured graphical acceptance

The new, separate `Builds/Windows9PrestigeRefined/BeybladeCombatSimulator.exe` build succeeded with zero build errors/warnings (128,500,399 bytes; build ID `build_8c78b35da849`; managed assembly SHA-256 `20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519`). Corrected native results: 190/190 EditMode and 38/38 PlayMode. The two actual graphical runs each exited 0 with 691/691 assertions and all 32 complete PNGs at their requested pixel dimensions, for 64 captures total. Independent read-only disk validation passed for both isolated GUID roots, with the two legitimate purchases, 100 SUPI, no progression grants, and a real practice archive in each. Logs, exits, validation JSON and images are retained in `QA/Evidence/Windows9PrestigeRefined/Visual1000x600*` and `Visual1920x1080*`.

Actual capture inspection at 1000×600 confirms the larger, brighter equipped model, visibly distinct central faceplates and silhouettes for all ten blades, subordinate pedestal, action-first priced shop rows and pinned Inventory/Main menu at 125% high contrast. The live impact capture uses an actual .05431385 N·s contact at .3041667 simulation seconds and .03750002 s capture age; a separate nonterminal lab impact and actual first-tick double burst are observed. The 1920×1080 capture has .05430928 N·s contact and actual double burst at .004166667 s. Cyan/amber cues and terminal one-shots are visible in the revised rendering. Metal highlights and emissive accents remain deliberately stylized rather than photorealistic; small lab previews limit fine engraving legibility. The former candidate, original assets and historical releases remain intact. Full offline and live cloud acceptance are independent gates tracked in TestingReport.md.


## Final ninth-pass visual release

The refined build is now accepted for the documented scope: 228 native tests; 691 visual assertions and 32 correct PNGs at each exact target resolution; full 3023-assertion/30-match offline run with 25 further PNGs; actual expanded-catalog Photon retry and independent archive validation PASS. No subsequent production changes after the verified build. Final assembly 20227BEC77E5BC839242F6F0D272D54B836295995118859A6CE6319AADD21519; see TestingReport.md, KnownIssues.md and QA/Evidence/Windows9PrestigeRefined/BuildIdentity.json. The initial 603-assertion candidate and visible defects remain retained as history. Original asset geometry and physics preserved; stylized art, small lab engraving detail and simpler secondary layouts remain explicit limitations.


## Tenth-pass final Career acceptance

Tenth-pass actual final player 913 assertions/43 PNGs per resolution, independently validated. Direct pixel review confirms readable gold title/committed rewards, cyan navigation, live imported rival and actual contact/burst, high contrast and reduced-motion pose. At compact scale secondary reports require scroll; actual keyboard PageDown/PageUp works and primary actions stay visible. Full HD title/reveal and graph inspected, compact Elite/defeat/draw inspected. Stylized live reveal, not a full scripted cinematic. See QA/Evidence/Windows10Career/Acceptance.md.


## Tenth-pass supplemental Full HD outcome acceptance

Unchanged Windows10Career exact binary: additional complete 1920x1080 offline PASS 3145 assertions / 30 actual matches / exit 0 / 29 correct PNGs; independent disk, outcome and archive integrity PASS, 58 archived files hash-matched. Actual Elite champion, terminal bracket, defeat/first clear, zero-reward draw and achievements inspected at Full HD; previous compact-only limitation superseded. Aggregate exact-final-binary graphical executions 8116 assertions / 68 matches / 144 captures, native and Photon gates retained. No production rebuild. Standalone Elite elimination and voluntary abandonment remain unexercised separately (native measured loss/atomic-write/retry/elimination/abandonment PASS); documented scope acceptance unchanged, not unconditional all-branch certification. See QA/Evidence/Windows10Career/FullHDOutcomeAcceptance.md and SupplementalOutcomeIdentity.json.

