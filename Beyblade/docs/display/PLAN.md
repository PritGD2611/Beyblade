# Display release plan

Baseline: b3889a2, branch feature/display-fullscreen-fix. Preserve pre-existing tracked deletions, untracked recovery assets and prior QA evidence. The input specification is docs/AGENTS.md and docs/PROMPT.md. Reference frames are absent from docs/reference/display; use observed player output and source evidence, not invented captures.

1. Recon: inspect runtime display callers, legacy profile settings, PlayerSettings, uGUI layout and camera/RT paths; publish root-cause findings and contracts before production edits.
2. Baseline: agent 8 owns a reusable layout harness with actual screen routes, 15 specified sizes plus 32:9 and minimum 1024x576, and recorded measurements/captures; prime runs the Editor/build. Capture before production changes and retain failures.
3. Manager and resolution logic: agents 2/3 implement versioned persistence, native borderless startup, explicit refresh and monitor choices, verified asynchronous changes, rollback, CLI/QA isolation, window bounds and migration. Prime integrates startup and removes old callers.
4. UI and camera: agents 4/5 own adaptive screen geometry, safe area, preview textures and camera framing; agent 6 owns display controls and hotkeys. Coordinate Settings partial ownership and test existing actions.
5. Player Settings: agent 7 owns build checks and platform notes; prime applies surgical YAML edits. No shared scene, prefab or asmdef edits by workers.
6. QA: agent 8 leads actual matrix, pure tests, existing native suites and standalone evidence; prime runs Unity and standalone, preserves baseline and records every unverified external monitor/DPI case. Fix failures before claiming acceptance.

All eight agents invited. Shared worktree with explicit file ownership avoids duplicating the large Unity Library; prime commits only task-owned paths after each phase. No reset/clean or restoration of unrelated user changes. Report each completed phase with evidence and blockers.
