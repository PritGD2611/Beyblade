# AGENTS.md — Beyblade Combat Simulator (Unity) · AI Behavior, Contact VFX, Balance, Online Loadout, Tutorial

Codex reads this automatically every session. The task is in `PROMPT.md`.
If older task files exist, rename them (e.g. `AGENTS_RESOLUTION.md`, `PROMPT_RESOLUTION.md`) so only this pair is active.

---

## 1. Project summary

Unity game: physics-driven spinning-top combat simulator with a neon sci-fi UI. Already built in earlier tasks (keep working): 2–8 top free-for-all (Single-player default 4, Career ≥ 4, Online rooms 2–8), ~6–8k RPM launch with long matches, rebalanced collisions, a VFX system, display/fullscreen fixes, launch timing bar, analytics/result screens, Fusion-based online rooms. **Build on them; do not rewrite them.**

## 2. SPEED RULE (important)

The last task took 12–14 hours mostly because of heavy testing. **This task must be fast.**

- **Implement first, verify lightly.** Do not build baseline harnesses, screenshot matrices, resolution matrices, or large test suites.
- **Test budget (hard cap):** compile clean + at most **~10 small EditMode tests** for pure math (damage/RPM formulas, cooldown/state-machine timing, stat-delta calc) + **one** quick headless balance sim, capped at **~10 minutes of runtime**, and **only if** a runner already exists in the project. No PlayMode suites, no multiplayer test farms, no per-resolution tests.
- Anything not verified is simply listed under **UNVERIFIED** in the final report with a short manual checklist for the user. That is acceptable.
- Add an in-game **debug panel / hotkeys** (dev builds) so the user can preview each VFX and AI state in seconds: this replaces most automated testing.
- Don't run the Unity editor repeatedly for tiny changes; batch changes, compile once per wave.
- Don't write long docs. One `docs/ai-vfx/NOTES.md` (what changed, where to tune) is enough.

## 3. Hard rules

1. **Never edit** `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, generated `*.csproj`/`*.sln`.
2. **Keep every `.meta` with its asset;** never change existing GUIDs.
3. **Work on branch** `feature/ai-vfx-balance`; small commits; never force-push.
4. **Don't break** save data (add migration only if you change a schema), room codes, 2–8 player flow, display/resolution settings, replays, existing VFX hooks.
5. **Scene/prefab YAML:** prefer new prefabs + C# wiring over hand-editing big YAML. `ProjectSettings` edits only by the orchestrator.
6. **Gameplay changes are in scope** for: AI behavior, collision/RPM/stability math, movement cost, momentum/critical-hit system, bounce. Everything else gameplay-wise stays as is. **Do not change displayed part stat values.**
7. **No copied copyrighted art/audio/characters/logos.** The reference videos are for *feel and VFX language only*; create original effects.
8. **Performance:** pool all repeated effects; no per-frame allocations in hot paths; target 60 FPS with 8 tops (mid-range PC); provide Low/Medium/High scaling through the existing VFX quality setting.
9. **Everything tunable lives in ScriptableObjects** (e.g. `AiBehaviorConfig`, `CombatBalanceConfig`, `ContactVfxProfile`), not magic numbers in code.
10. **No new packages** unless unavoidable (list them in the report).

## 4. Discover first (short)

Write `docs/ai-vfx/NOTES.md` quickly (≤ 1 page): Unity version, render pipeline, where the AI controller / target selection / steering live; where collisions, RPM loss, stability loss, steering energy cost are computed; where impact/contact events are raised and who listens; where the existing VFX system, trails, team rings, launch bar, setup screen, online lobby, and tutorial-able constants live.

## 5. Code conventions

C#, Unity style (`PascalCase`, `_camelCase`, `[SerializeField] private`). Namespaces/folders per feature (`Game.Ai`, `Game.Combat`, `Game.Vfx`, `Game.UI`). XML summaries on public APIs. Pure math in static/pure classes (so the few tests are trivial). No `Find*` per frame; cache. No LINQ/alloc in `Update`/`FixedUpdate`.

## 6. Quality bar

- **AI** must look alive: never idle in place for long, never glued to a target, attacks come in readable **bursts followed by rests**.
- **VFX** must look *extremely* impressive in a single screenshot of normal play and on every contact, but never hide the tops or reduce gameplay readability. HDR emission + Bloom, not flat colors.
- **Balance** must be fair across archetypes: no type (Attack/Defense/Stamina/Balance) has a systematic advantage from the *movement rules*, and "stand still and wait" must not be the dominant strategy.

## 7. Reporting

Short report after each wave: files changed, behavior change, how to see it, what's next. Ask the user a question only when blocked; otherwise decide, note it in `NOTES.md`, continue. Final report: summary, files, tuning cheat-sheet, **UNVERIFIED** list + manual checklist.

## 8. Sub-agents (use all 8)

The user wants **all 8 sub-agents** used to finish faster. The main agent is the **orchestrator**. If your setup caps parallel agents below 8, run in waves of the maximum; if sub-agents are unavailable, run roles sequentially and say so.

| # | Sub-agent | Owns (exclusive write) | Output |
|---|-----------|------------------------|--------|
| 1 | **Recon & Contracts** | `docs/ai-vfx/NOTES.md`, `docs/ai-vfx/CONTRACTS.md` | Code map + shared interfaces/events (15–20 min max) |
| 2 | **AI Behavior** | AI controller, targeting, `AiBehaviorConfig` | Attack/rest cycles, no idling, no sticking |
| 3 | **Combat Math & Balance** | RPM/stability/steering-cost math, momentum/critical system, `CombatBalanceConfig` | Fair movement rules, archetype balance |
| 4 | **Collision Physics Feel** | contact detection, bounce/knockback, contact events (start/stay/end) | Small bounce + throw-off; contact data for VFX/AI |
| 5 | **Contact VFX** | contact/impact/grind sparks, rings, camera punch, `ContactVfxProfile` | Sparks on every contact, constant grind sparks |
| 6 | **Trails & Top VFX** | neon ribbon trails, spin-blur rings, glow, jet streaks, post tweaks | "Burst-anime" look on the tops |
| 7 | **Launch Result + Online Loadout UI** | launch result readout, online loadout screen (preview + stats + deltas) | See PROMPT §3.C and §3.D |
| 8 | **Tutorial Page + Integration** | tutorial page UI/content, debug panel, final integration check, `NOTES.md` polish | Text tutorial, preview tools, one balance sim run |

**Rules:** contracts first (#1 + orchestrator publish `CONTRACTS.md`: contact events `OnContactStart/Stay/End`, `OnHit(strength, attacker, defender, point, normal)`, `MomentumState`, `LaunchResult`, `PartStatsProvider` interface) → #2–#8 work in parallel against them. Each sub-agent edits **only files it owns**; shared files (scenes, prefabs, asmdefs, ProjectSettings) only by the orchestrator; cross-owner needs go in `docs/ai-vfx/REQUESTS.md`. Use separate branches/worktrees per sub-agent if possible and merge in this order: 4 → 3 → 2 → 5 → 6 → 7 → 8. Each sub-agent ends with a 5-line handoff note (files, API, unverified).

**Timeboxes:** Wave 0 recon ≈ 15–20 min · Wave 1 parallel build · Wave 2 merge + one tuning pass + one quick sim · done. Don't start extra "polish loops".

## 9. Common mistakes to avoid

- VFX hooked to events that never fire for N-player matches, or triggered only by "big hits" so sustained contact shows nothing. VFX must use the **contact** (stay) state too.
- Contact detection using physics bounds smaller/larger than the visible **team ring** circles: when the colored rings overlap, the user expects contact feedback. Check what actually collides.
- AI that re-targets every frame (jitter) or all AIs targeting the human (gang-up).
- Fixing "movement is punishing" by simply lowering all movement costs: that makes camping worse. Costs must depend on archetype and be paired with momentum/critical rewards.
- Bounce that is too bouncy (pinball) or zero (sticky). Target a small, readable rebound.
- Heavy per-contact spawning without pooling; additive overdraw with 8 tops.
- Hit-stop that freezes the match timer or desyncs online. Keep any hit-stop visual-only and tiny.
- Online screens that read **local-only** data; online loadout preview must use the same stat code as single-player.
