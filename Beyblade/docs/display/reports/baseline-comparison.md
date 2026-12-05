# Display layout baseline comparison — provisional

**NOT ACCEPTED.** This derived report compares the immutable Phase 1 baseline and Candidate 5 only. Candidate 6 uses revised measurement and presentation code; its layout matrix has not yet been recorded. The original `baseline.md`, CSVs, logs, screenshots and TSV findings remain unchanged.

## Artifact identity and comparison method

| Artifact | Build | Managed assembly SHA-256 |
|---|---|---|
| WindowsDisplayBaseline | `build_bb64dc6220dd` | `62A57319C454587656419774FE58B4167F90B8926B6A8A2485B00FFC96096D4F` |
| WindowsDisplayCandidate5 (`d547d6c`) | `build_65212c0f870f` | `7AE374B5E908512972AF4E592417C5AEAA9D7045B931090A99521ED8066FFA12` |
| WindowsDisplayCandidate6 (`6977f62`) | `build_ebf469a88729` | `AEDEA898850BFF314C48DC8B3D7F5C05F65D62B841BCD2C7655F27B22940A16A` |

Baseline and Candidate 5 managed DLL hashes were independently recomputed from the preserved binaries and match their recorded identities. Both older matrix identity files record the same launcher EXE SHA-256 (`3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`); the EXE alone does not distinguish these artifacts. Candidate 6 identity is separately verified in the ledger; its new matrix runner binds the DLL as well as EXE.

Source rows: `baseline-priority/matrix.csv` + `baseline-remaining/matrix.csv`, and `Matrix-Candidate5/matrix.csv`. Use only exact requested/actual size matches; baseline has 39 capture labels per exact cell, Candidate 5 has 39 comparable and eight supplemental per exact cell, no missing labels on exact cells. The native comparison denominator is **546 versus 546** comparable captures (14 × 39); **658** is Candidate 5 expanded coverage (546 + 112), not a like-for-like baseline denominator. Counts are reported harness findings, not counts of distinct defects or failing screenshots; historical metric calibration limitations must not be erased.

## Exact-size results

| Requested / actual | Baseline comparable captures / findings | Candidate 5 comparable captures / findings | Candidate 5 supplemental captures / findings | Candidate 6 comparable / supplemental |
|---|---:|---:|---:|---|
| 1280×720 | 39 / 257 | 39 / 0 | 8 / 0 | Pending |
| 1366×768 | 39 / 222 | 39 / 0 | 8 / 0 | Pending |
| 1600×900 | 39 / 8 | 39 / 0 | 8 / 0 | Pending |
| 1680×1050 | 39 / 8 | 39 / 0 | 8 / 0 | Pending |
| 1920×1080 | 39 / 12 | 39 / 0 | 8 / 0 | Pending |
| 1920×1200 | 39 / 14 | 39 / 0 | 8 / 0 | Pending |
| 1280×1024 | 39 / 24 | 39 / 0 | 8 / 0 | Pending |
| 1440×1080 | 39 / 0 | 39 / 0 | 8 / 0 | Pending |
| 2560×1080 | 39 / 20 | 39 / 0 | 8 / 0 | Pending |
| 1024×768 | 39 / 545 | 39 / 0 | 8 / 0 | Pending |
| 800×600 | 39 / 766 | 39 / 0 | 8 / 0 | Pending |
| 900×1200 | 39 / 131 | 39 / 0 | 8 / 0 | Pending |
| 3840×1080 | 39 / 215 | 39 / 0 | 8 / 0 | Pending |
| 1024×576 | 39 / 678 | 39 / 0 | 8 / 0 | Pending |
| **Total** | **546 / 2900** | **546 / 0** | **112 / 0** | **Pending** |

Baseline: 1/14 exact cells pass, 13 with findings. Candidate 5: 14/14 exact cells pass, 0 with findings, 658 total captures. All 17 requested rows exist for each artifact. The decrease of 2900 reported comparable findings to zero is an observed harness result, not proof of universal visual correctness. For example, the baseline 1280×1024 at 100% HUD scale did not reproduce the original reported cut-off Settings controls; actual findings included physical text size and overflow at other states/scales. The 1440×1080 baseline was already clean by automated checks.

## Excluded native cells (both baseline and Candidate 5)

| Requested | Actual | Result | Captures |
|---|---|---|---:|
| 2560×1440 | 2560×1207 | ENGINE_SIZE_UNVERIFIED, exit 1 | 0 |
| 3440×1440 | 3440×1207 | ENGINE_SIZE_UNVERIFIED, exit 1 | 0 |
| 3840×2160 | 3840×1207 | ENGINE_SIZE_UNVERIFIED, exit 1 | 0 |

Each matrix has 31 unverified markers: two per exact cell (connected graphical roster and absent dedicated live Pause screen) plus the three size mismatches. No findings value is imputed to an unexecuted cell. Candidate 5 exact virtual rerun is separate: 0/3, 135 captures, 659 raw overflow findings (87/101/471); nine unverified markers. This is not native window evidence and is not included in either native denominator. Preserve the failed XML and raw measurements. Worker measurements suggested a scale-space discrepancy; Candidate 6 calibrated audit and focused tests require actual verification.

Residual visual review also identified GO banner occlusion at 900×1200 and 3840×1080, and faint duplicate text during Astral Wings at 1024×576. Candidate 6 source fixes are not a verified visual result. Headless connected-room regression does not close the graphical roster gap.

## Candidate 6 evidence placeholder — pending, not zero

| Required artifact/evidence | Current disposition |
|---|---|
| Build identity | Verified in `Build-Candidate6/build-identity.json` and `build-status.txt`; zero warnings/errors |
| Native matrix, exact sizes | PENDING: record actual requested/actual dimensions, EXE/DLL identity, matching 39-label comparison and separately supplemental coverage, per-cell exit/markers and findings |
| Explicit virtual matrix | PENDING: focused calibration tests plus three exact GameView runs, preserve raw results separately |
| Connected graphical roster | PENDING: actual full/partial PNGs, authority/round/visible-bounds checks, decoded dimensions/hash |
| Residual GO/testbed visuals | PENDING: actual new captures and focused/full PlayMode |
| Final disposition | PENDING: `../acceptance-report.md`, `../RELEASE_CHECKLIST.md` |

Do not reuse Candidate 5 counts as Candidate 6 results or rewrite the immutable baseline. Record an additional measurement-method qualification when comparing Candidate 6 because the calibrated audit changed metric interpretation. See the acceptance ledger for native state, build, regression and hardware scope; this report covers layout comparison only.

## Candidate 7 exact virtual comparison — separate from native denominator

| Resolution | C5 captures | C5 raw findings | C7 captures | C7 findings | C7 UNVERIFIED |
|---|---:|---:|---:|---:|---:|
| 2560×1440 | 45 | 87 | 45 | 0 | 3 |
| 3440×1440 | 45 | 101 | 45 | 0 | 3 |
| 3840×2160 | 45 | 471 | 45 | 0 | 3 |
| Total | 135 | 659 | 135 | 0 | 9 |

C7 explicit virtual 3/3 Passed (61.3694681s): 135 exact PNGs (45 each at 2560×1440, 3440×1440, 3840×2160), zero findings versus C5 raw 87/101/471, nine explicit UNVERIFIED (connected roster, native lock Apply, absent live Pause per cell). All 153 archive manifest entries independently verified, all 135 sampled metrics cachedFit=regeneratedFit/pixelFit=True. Worker4 reports unchanged old/new pixel RPM bounds 220×38,235×41,332×59 and clock111×32,119×34,168×49; calibrated measurement correction, not retroactive C5 pass or native proof. C7 build completed during recheck: build_9bbbb22b2f81, source48ad898, GUID e97994422f1a4c0b950297b188ecbee9, 129065027 bytes/94846ms, zero errors/warnings, EXE/DLL hashes and boot GUID independently match identity. Ordinary495/495 + explicit virtual3/3 =498/498; focused subsets not added. New standalone matrix/native/graphical/offline/online and hardware checks pending, release NOT ACCEPTED.

C7 archive mapping: 2560×1440 `Virtual-Candidate7-871330a48b44453ab9a3d71b6a35e869`, 3440×1440 `Virtual-Candidate7-f7ab48c31645486fbb2621934dc17ca0`, 3840×2160 `Virtual-Candidate7-4902c8ba7cc04486a5fd0534d7b6a3cc`. Raw XML at `Native-Candidate7-Tests/Virtual.xml`. The measurement method changed; compare actual pixel evidence and preserve all original C5 TSV/XML. C7 native comparable/supplemental counts remain pending, not zero; immutable baseline and C5 native comparison above unchanged.

## Final Candidate 7 native comparison (supersedes pending native counts)

`Matrix-Candidate7/identity.json` binds source artifact C7 EXE/DLL; matrix.csv complete 17 rows. Every one of the same 14 exact cells in the immutable baseline table has 39 comparable captures/0 findings and 8 supplemental captures/0 findings. Totals: baseline 546 comparable/2900 findings (2631 text-small, 269 text-overflow); C5 546/0 +112 supplemental/0; C7 546/0 +112 supplemental/0 = **658 captures/zero findings**, 14 exact cells PASS, exit0. All 658 PNG dimensions and filenames independently match exact cell dimensions/47 completed screen labels; distinct QA roots, same C5 labels and original baseline coverage. All 658 sampled diagnostic rows agree cached/regenerated fit and visible glyphs, minimum sampled physical font approximately 15px (not a whole-screen minimum), 5,698 successful control-reachability checks. C7 calibrated metrics differ from historical C5 raw virtual metric; no retrospective rewrite or claim every visible defect was fixed. Native 2560×1440→2560×1207, 3440×1440→3440×1207, 3840×2160→3840×1207 all ENGINE_SIZE_UNVERIFIED, exit1, zero captures. 31 native UNVERIFIED markers (28 per-cell connected roster/absent live Pause plus 3 clamps). Three explicit virtual C7 cells 135 captures/0 findings/9 unverified remain separate, not added to 658. Actual 1280×1024 and 1440×1080 Settings images show complete four-section layout at 100%; 125% uses intentional scroll. Representative residual visuals: 800×600 home-125 densely wrapped profile/loadout; 1024×576 telemetry-8 lower tactical/status panels partly obscure arena/competitors despite compact GO banner clearing central competitors. Connected graphical C7 full 2/4/8/departure terminal exit0, four decoded/hash-matching 1920×1080 PNGs, pre-departure 4/4 only; separate partial graphical terminal exit0 with actual 1920×1080 two READY/six EMPTY and matching result/round3 reset/484-frame host replay. These five connected captures are separate from matrix denominators and do not extrapolate to all aspects. Still-frame evidence cannot certify all continuous VFX frames or actual terminal offline inspection. Active 1000×600 MultiBey regression not terminal; release NOT ACCEPTED.
