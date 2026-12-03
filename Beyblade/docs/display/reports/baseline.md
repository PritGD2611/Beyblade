# Phase 1 — immutable pre-fix standalone baseline

Built `Builds/WindowsDisplayBaseline/BeybladeCombatSimulator.exe` with Unity 6000.3.8f1 (build `build_bb64dc6220dd`, zero build errors/warnings). Executable SHA-256 `3D2B0639CCC2E3BF326257F74AFCF6832808836A9BDB66B01473FE4D4D093889`; Assembly-CSharp SHA-256 `62A57319C454587656419774FE58B4167F90B8926B6A8A2485B00FFC96096D4F`. Only QA instrumentation was added before this build; production display changes began after the artifact was fixed.

| Requested | Actual | Captures | Findings |
|---|---|---:|---:|
| 1280×720 | same | 39 | 257 |
| 1366×768 | same | 39 | 222 |
| 1600×900 | same | 39 | 8 |
| 1680×1050 | same | 39 | 8 |
| 1920×1080 | same | 39 | 12 |
| 1920×1200 | same | 39 | 14 |
| 1280×1024 | same | 39 | 24 |
| 1440×1080 | same | 39 | 0 |
| 2560×1080 | same | 39 | 20 |
| 2560×1440 | 2560×1207 | 0 | unverified |
| 3440×1440 | 3440×1207 | 0 | unverified |
| 3840×2160 | 3840×1207 | 0 | unverified |
| 1024×768 | same | 39 | 545 |
| 800×600 | same | 39 | 766 |
| 900×1200 | same | 39 | 131 |
| 3840×1080 | same | 39 | 215 |
| 1024×576 | same | 39 | 678 |

14 exact-size runs, 546 screenshots, 13 cells with layout findings and one clean. Three requested sizes exceeded the actual window-height capability of this host and were rejected rather than counted as passes. Each completed cell records two explicit unverified checks (actual network-hosted lobby and absent dedicated live pause screen).

Findings include small physical text, wrapped/clipped settings and home captions at 125% HUD scale, small 2-player stability/burst meters and 8-slot replay legends. The 1280×1024 screenshot at 100% HUD scale did not reproduce the reported clipped Settings controls. The native display-mode defect requires separate real-window testing; layout-only CLI runs deliberately preserve launch settings.

Reproduction: `Documentation/QA/Invoke-DisplayLayoutMatrix.ps1`, pointing to the immutable baseline player, with `-Stage Baseline`. Per-cell TSV reports, PNG screenshots, logs and matrix CSVs are locally preserved in `baseline-priority/` and `baseline-remaining/` under this reports directory. The raw screenshots and full logs (approximately 382 MB) are intentionally not committed; the build and local evidence remain available. Do not interpret engine-size mismatches as layout successes.
