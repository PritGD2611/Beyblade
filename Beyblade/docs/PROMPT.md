# PROMPT.md — Smarter AI, Insane Contact VFX, Fair Movement Balance, Launch Feedback, Online Loadout Preview, Tutorial Page

> Read `AGENTS.md` first and obey it, especially **§2 SPEED RULE (keep testing minimal)** and **§8 (use all 8 sub-agents)**. Then look at the images in `docs/reference/`. Then do the work in the waves at the bottom.

---

## 0. Role

You are the **orchestrator** of 8 sub-agents on an existing Unity spinning-top combat game (2–8 tops, free-for-all). Deliver the changes below **fast**: implement, compile, tune once, hand over. Do **not** build big test suites (the previous task took 12–14 hours because of that).

## 1. What I observed in my recordings (you can't watch video, so here it is)

Frames are in `docs/reference/`.

**1.1 My game, 4-top match (`4p_battle_ai_idle_and_sticking.jpg`, `4p_battle_late_sticking_no_vfx.jpg`)**
- HUD shows 4 tops ("YOU", "Zephyr Halo", "Aegis Ring", "Zephyr Halo"). RPM is ~7,000 at launch now, which is good.
- **AI #2 just spins in place** almost the whole match. It doesn't travel, doesn't approach anyone, doesn't try to hit.
- **AI #3 sticks to me** from the start to the end of the match. It stays in contact the whole time.
- Later in the match **AI #3 sticks to AI #4** in the same way. Two tops stay glued together for many seconds.
- When tops touch (even when their colored team-rings overlap), there is **no sparking and basically no VFX**. Only a small "IMPACT" tag sometimes appears. Contact looks dead.
- When **I** move around to hit someone, I lose RPM/stability fast; players who **stand still and stay stable win most matches**. Movement is punished too much, especially for Attack types.
- Physics feel: when tops hit each other they **don't bounce** or get thrown away. They just stick or bump.

**1.2 Target VFX #1 (`target_vfx_burst_neon_trails_sparks.jpg`)** — an anime Beyblade Burst clip. Ignore character/background; look only at the tops and effects:
- **Long glowing neon ribbon trails** (orange, blue, red, cyan) that follow each top's curved path across the floor, tapering and fading.
- A **bright jet-streak / speed-line** behind a fast top (cyan-white).
- **Spin rings and motion blur** around the blade: it looks like a spinning disc with white/blue streaks.
- On clash: a **huge radial white starburst**, flare, heavy motion blur, saturated colors, sparks flying, and a blown-out bloom flash.
- Everything is HDR-bright, saturated, high-contrast.

**1.3 Target VFX #2 (`target_retro_shockwave_special.jpg`)** — an old console Beyblade game (low fidelity; copy the *ideas*, not the look):
- Curved swirling light streaks following the tops.
- A **circular shockwave ring with sparkle particles** at the clash point.
- Constant bright sparks when tops stay in contact.
- Energy pillars/bursts/lightning on special moments (already handled by earlier VFX work; reuse for critical hits).

**1.4 Launch (`match_intro_launch_text.jpg`)**
- Match intro text: "Space launch • Left/Right aim • Up/Down tilt. Aim for the highlighted timing target to launch. Strong timing increases initial RPM and stability."
- During launch a horizontal bar moves; there is a **target (e.g. 80%)** and the player presses Space/Launch. The HUD shows "LAUNCH POWER / TARGET 80%", a live percentage (e.g. 53%), "AIM ANGLE", "TILT". After pressing, the player gets **no clear feedback** about how good the timing was.

**1.5 Online room vs Single-player setup (`online_loadout_vs_singleplayer_setup.jpg`)**
- **Online room screen** only has a text list: "Your loadout: Nova Prism / Feather 70 / Orbit Ball • Right", and buttons "Online next blade / ratchet / tip / spin direction / arena". **No 3D preview, no stats, no arena preview.** Players get confused.
- **Single-player setup** (the good one) shows an **"Assembled top" 3D preview**, and text with **stats** (e.g. "48 g • Attack 0.79 • Defense 1.51; Stamina 1.15 • Balance 1.05 • Spin Right", archetype description like "Dense defensive perimeter."), arena name and competitors, difficulty. Changing blade/ratchet/tip updates the preview and stats.

## 2. Targets (in plain words)

1. **AI behaves like a real opponent**: it moves around, comes at you and **hits** (about **5 s of attacking, then 5–10 s of rest**, then again), then **backs off** after a hit ("tap, hit, go far"). It never sits still spinning in place for long, and **never stays glued** to someone.
2. **VFX are "very, very, very awesome"**: sparks on every contact, **constant grinding sparks** while tops stay in contact, big starburst on hard hits, neon ribbon trails, spin-blur rings, glow. Looks like the Burst clip in 1.2.
3. **Launch result feedback**: after launching, show exactly **where the bar stopped (percentage)** and how far from the target, so players can improve. Important in multiplayer.
4. **Online loadout screen** shows the **3D top preview, full stats, how each change affects stats**, and the arena.
5. **Tutorial page** (read-only, not playable) explaining every stat, tilt angle, the launch bar, hits, and movement rules.
6. **Fair balance**: movement shouldn't be punishing for Attack types; standing still must not be the winning strategy; **both types have benefits on an equal level**. Add a **momentum / critical-hit** system. Tops should **bounce a little and be thrown a little** when they hit, with RPM losses calculated by type and situation.

## 3. Detailed requirements

### A. AI behavior (Sub-agent 2, uses contact data from 4 and balance rules from 3)

Replace "idle or glue" with a readable per-AI **engagement cycle** (all numbers in `AiBehaviorConfig`, jittered ±25 % so AIs don't sync):

`ROAM (rest) → PICK TARGET → APPROACH → STRIKE → DISENGAGE → (second strike if window remains) → ROAM`

- **Attack window ≈ 5 s** (up to 2–3 strikes), then **Rest ≈ 5–10 s** (default). During rest the AI **keeps moving** in wide patrol/orbit arcs, so it is never stationary. It can still defend/avoid if hit.
- **Strike**: pick a path that intercepts the target (lead the target), accelerate (spend steering energy within budget), hit, then **disengage immediately**: steer away along an arc for ~1–2 s and put a **per-pair re-engage cooldown** (~2–4 s) so the same two tops can't re-glue.
- **Anti-stick**: if two tops have been in continuous contact longer than `maxContactTime` (~0.5–0.8 s), force both AIs into DISENGAGE (and add a small separation steering); this applies to AI-vs-AI too (tops #3 and #4 in my video). Also check physics: sticking is partly caused by low bounce/high friction (see §3.E).
- **Anti-idle**: if an AI's speed stays under a threshold for > ~1.5 s while alive, force ROAM/APPROACH.
- **Target selection** (every ~1–2 s, not every frame, to avoid jitter): score by proximity, weakness (low RPM/stability), personality, "who hit me recently" (grudge), and randomness. **Not everyone targets the human**: cap the share of AI strikes aimed at the human to ~50 % in 4+ top matches; cap simultaneous attackers on one target at 2; **stagger attack windows** across AIs so the match has ebb and flow.
- **Personality by archetype** (derived from part stats, not new stats): Attack = shorter rest (4–7 s), longer attack window; Defense = longer rest (8–12 s), **counter-strikes** soon after being hit; Stamina = long rest (10–15 s), avoids contact, opportunistic hits on weak targets; Balance = middle.
- **Difficulty** scales rest length, accuracy, reaction delay, and strike frequency (Easy rest 10–14 s, Hard rest 5–7 s). Hard must still feel fair (no perfect aim).
- The AI respects the **steering energy** rules like the player and avoids striking when its RPM is very low.
- **Online**: AI bots (if any) use the same behavior, running only on the authority.

### B. Contact & hit VFX (Sub-agent 5, based on contact events from 4)

First, **find out why contact currently shows nothing** (events not raised for N-player? VFX only on "big" hits? triggered by a collider smaller than the visible team ring? camera too far?) and fix the root cause. The user expects feedback **when the colored team rings of two tops overlap/touch**; make the contact trigger distance consistent with what is visible.

Build/extend a `ContactVfxController` driven by `OnContactStart / OnContactStay / OnContactEnd / OnHit(strength, attacker, defender, point, normal)`:
- **Contact start (every touch)**: bright flash, **radial spark burst** (stretched, heat-gradient white→yellow→orange sparks, gravity, floor bounce), small **shockwave ring** on the floor (blend of both team colors), tiny dust puff, subtle chromatic/distortion pulse. Three tiers (light/medium/heavy) by strength.
- **Contact stay (grinding)**: a **continuous spark emitter** at the contact point, directed along the relative tangential motion, rate ∝ relative speed × contact pressure; a glowing **contact seam** between the two rings that brightens where they overlap; a small flickering pooled point light on the floor; faint floor scorch glow. When the tops separate, the effect fades in ~0.2 s.
- **Heavy / critical hit**: **white-hot starburst** (radial spike mesh/sprite, like the Burst clip), bigger ring plus a vertical energy ring, short **lightning arcs** in the attacker's color, brief bloom flash, **camera punch** (visual child transform only), tiny visual hit-stop (≤ 50 ms, visual only, never touches the match timer or online sync).
- **Wall hits**: sparks along the wall + ring glow flare at that segment.
- **Budget/perf**: pool everything; **max N simultaneous grind emitters** (e.g., 6 with 8 tops) chosen by contact strength; Low/Medium/High tiers via the existing VFX quality setting; no per-frame allocations. Never obscure the tops for more than a few frames.
- Provide an **in-game debug panel/hotkeys** to trigger: light/medium/heavy hit, grind, critical hit, wall hit, so I can preview quickly.

### C. Top-level VFX: "Burst anime" look (Sub-agent 6)

- **Neon ribbon trails** on every top: long (≈1.5–3 s), tapering, HDR-emissive, team-color gradient, curved and smooth following the actual path; brighter/wider with speed; **trail intensity grows with momentum charge** (see §3.D) so charge is visible.
- **Spin-blur ring**: additive rotating disc/streak ring around the blade whose speed follows RPM; fades at low RPM (low RPM = visible wobble and dimmer ring).
- **Jet-streak/speed lines** behind a top during a fast dash (cyan-white), plus tiny **tip sparks** when the tip scrapes the floor at speed.
- **Aura/glow**: HDR emissive accents and fresnel rim in team color; brighter at high RPM, red-shifts with low stability (existing fatigue effect can be reused).
- **Overlapping team rings** glow brighter at the intersection (this doubles as a "contact imminent" cue).
- Tune Bloom/Volume so it looks punchy but the HUD stays clean. Keep all 8 team colors distinct. **Don't reduce gameplay readability.** Reuse earlier VFX assets/prefabs where they exist instead of recreating them.

### D. Balance: movement costs, momentum/critical system, RPM loss (Sub-agent 3)

All values in `CombatBalanceConfig`. Keep the model **simple, readable and documented in one table** in `NOTES.md`.

1. **Movement (steering) cost depends on archetype.** `moveCost = baseCost × speedFactor × archetypeMoveMult`. Derive `archetypeMoveMult` continuously from the existing stats: **Attack-leaning tops ≈ 0.5–0.7× (cheap to move)**, Balance ≈ 1.0×, Stamina ≈ 1.1–1.2×, **Defense-leaning ≈ 1.3–1.5× (moving costs more; it's okay to punish them)**. Never change displayed stat values.
2. **Momentum / Charge (the "circling" reward).** Each top builds `Momentum 0..1` while it **moves continuously along a curved/orbiting path** (e.g., accumulates ≥ ~270° of heading change or sweeps around the arena at speed above a threshold within ~3–4 s). Gain rate scales with Attack (Attack builds fastest, Defense slowest but non-zero). It **decays** when the top is slow/stationary and drops when the top is hit. At full momentum the **next hit is a Critical**: ×1.3–1.6 RPM/stability damage to the receiver, ×1.25 knockback, and the attacker's own recoil loss ×0.6; then momentum is consumed. Optional small **RPM rebate** while charging (capped, never net-positive overall). Show momentum with trail glow (§3.C) and a small HUD pip/bar on the player's panel.
3. **Hit resolution (both tops lose, fairly).** For each hit compute strength from **relative speed along the contact normal**, masses, hit angle, and spin directions. Attribute an **aggressor** (the top with the larger approach speed along the normal). Then:
   - Receiver RPM loss ∝ `strength × attackerOffense / (1 + k × receiverDefense)` × situational (critical, spin-direction interplay).
   - Attacker recoil loss = a **smaller share** of that (≈ 0.4–0.7× at equal stats), shrinking further for Attack types; **head-on equal-speed hits cost both about equally**.
   - Stability loss is computed separately with the same logic (Balance resists it).
   - Defense-type receivers lose less RPM and are thrown less; Stamina types lose little on hits but deal weak hits; Attack types deal the most.
4. **Stillness is not a strategy.** Stationary tops get no bonus. The AI behavior (§3.A) forces hits to happen, and cheap movement/momentum for attackers makes attacking profitable. Don't make camping *worse* artificially either; just make sure hits reliably reach campers.
5. **Fair across types**: keep Attack/Defense/Stamina/Balance close to even from the movement rules. **Targets (check with one quick sim, see §5):** in mirrored 1v1 sims with equal-skill AI, no archetype wins more than **~55–58 %** against any other; a "never moves" camper loses or draws against an active equal-stat opponent more often than it wins (≤ ~45 %). If a target can't be met in the time-box, report the numbers and leave it tunable.
6. Everything must work for **2–8 tops** and online (authority resolves it).

### E. Collision physics feel (Sub-agent 4)

- **Small, readable bounce**: restitution ≈ 0.35–0.55 (config). **Both** tops get pushed apart after a hit; no pinball, no sticky.
- Throw-off is modest: attacker rebounds ≈ 3–8 % of arena radius; receiver is thrown ≈ 8–20 % on a normal hit and up to ≈ 30 % on a critical; heavy hits near the wall can ring out.
- Reduce contact friction/sticking so tops can't remain glued; an "unstick" nudge is allowed after `maxContactTime`.
- Emit stable events for everything else: `OnContactStart/Stay/End(pair, point, normal, relativeVelocity, pressure)`, `OnHit(...)`. These feed VFX (B), AI (A) and balance (D). Publish them in `CONTRACTS.md` first.
- Use continuous detection/sub-stepping only if fast hits tunnel. Don't rewrite the physics model.

### F. Launch result feedback (Sub-agent 7)

- On launch press, **freeze the bar marker** and show a clear readout for ~3 s (and keep a compact version on the HUD/intro roster): `LAUNCH 76% • TARGET 80% • −4% (LATE/EARLY arrow) • GOOD`, plus the resulting bonus (e.g. "+X RPM, +Y stability") using real values.
- Rating tiers in config (example: Perfect ±2 %, Great ±5 %, Good ±10 %, Poor ±20 %, Miss beyond), color-coded with a short animation and sound hook.
- **Multiplayer**: every player sees their own result immediately; the intro roster and the **result screen** show each player's launch % and rating (so people can compare and improve). Add "Launch quality" to the match analytics line (it already prints "Launch 76%").
- Optional: show "Average of last 5 launches" in the player profile.

### G. Online loadout screen with preview and stats (Sub-agent 7)

Make the online room screen match the quality of the single-player setup:
- **3D "Assembled top" preview** (reuse the same component), updating live as blade/ratchet/tip/spin direction change; plays the same part-swap flash/animation.
- **Stats panel** using the **same stat code as single-player** (no duplicated logic): Attack, Defense, Stamina, Balance, mass (g), spin direction, archetype tag + description, estimated launch RPM range. Show **bars with ▲/▼ deltas** versus the previous selection, with a short flash on change, and a short description for each selected part.
- **Arena panel**: stadium name, thumbnail/preview, description, and player capacity supported.
- **Roster panel** for up to 8 slots: slot color, name, host marker, ready state, and loadout summary (your own is detailed; others show a compact summary and optional mini preview).
- Keep the existing flow (room code, host/join, capacity 2–8, "equal access to all published parts, no SUPI rewards"). Use ◀ ▶ selectors or keep the buttons, but the preview/stats must be visible while choosing. Layout must work with the display/resolution scaling already built.

### H. Tutorial page (Sub-agent 8)

A **read-only "How to play" page** (not a playable tutorial) reachable from the **Main menu** and from **Settings**. Scrollable, with a section jump list, keyboard/mouse/gamepad navigation, in the existing neon style. Text must be **accurate to the code**: read the real formulas/constants (and where possible generate numbers from the configs so the page can't go stale). Sections:
1. **Quick start & controls** (Space launch, Left/Right aim, Up/Down tilt, steering keys, pause, F3 telemetry).
2. **Launch**: how the moving bar works, the target %, what "launch power" does, how ratings change initial RPM and stability, aim angle, **tilt angle** (explain exactly what it changes in the game, based on the code), and tips for timing.
3. **Every stat**: Attack, Defense, Stamina, Balance, Mass, Spin direction; and in-match values: RPM, Stability, Burst Stress, Steering energy; what raises/lowers each.
4. **Parts**: blade, ratchet, tip: what each contributes, with 1–2 line examples.
5. **Movement**: steering spends spin energy; different cost per type; **Momentum/Charge and Critical hits** (how to build it by circling, what a critical does).
6. **Hits**: what makes a hit strong (speed, mass, angle, spin direction), bounce and knockback, why both tops lose RPM and how the split works.
7. **How you win/lose**: Spin-out, Burst, Ring-out; free-for-all placement and KO credit.
8. **Types and matchups** and a short **strategy tips** list; **online** notes (equal parts access, room capacity 2–8).
Keep it concise, clear, with small tables for stats.

## 4. Constraints (full list in AGENTS.md)

- Don't break: 2–8 player flow, online rooms, display/resolution settings, saves, existing VFX hooks, replays.
- Don't change displayed part stats. Everything tunable in ScriptableObjects. Pool all VFX. 60 FPS target with 8 tops.
- Original effects only; the reference clips are for feel, not for copying assets.
- **Keep testing minimal** (AGENTS.md §2). No harness-first phases, no screenshot/resolution/multiplayer test matrices.

## 5. Verification (light, as per the speed rule)

- Project compiles clean.
- ≤ ~10 small EditMode tests for pure math only (momentum gain/decay, aggressor attribution and loss split, cooldown/state timing, stat-delta calc).
- **One** quick headless sim **only if a runner already exists** (≤ ~10 min): archetype mirror matches + camper-vs-active, to report the §3.D numbers. If no runner exists, skip it and mark UNVERIFIED.
- Everything else → **UNVERIFIED** list + short manual checklist for me (below). The debug panel makes this fast.

**Manual checklist for me (include it in the final report):**
1. 4-top match: AIs roam, strike in bursts, retreat; none sits idle; none stays glued.
2. Touch two tops: sparks on contact, constant sparks while grinding, starburst on hard/critical hits, shockwave ring.
3. Neon trails and spin-blur ring look like the Burst clip; trails glow brighter with momentum.
4. Circle with an Attack top → momentum fills → next hit is a critical; Defense moves are costlier.
5. Hits bounce a little, throw both tops, both lose RPM according to type.
6. Launch → result readout with % and rating; shown for all players in online.
7. Online room → 3D preview + stats + deltas + arena preview + roster.
8. Tutorial page from Main menu and Settings, readable and accurate.

## 6. Acceptance criteria

1. No AI stays idle in place or glued to anyone for long; strike/rest rhythm is clearly visible (~5 s attack, 5–10 s rest by default).
2. Every contact produces visible VFX; sustained contact produces constant sparks; hard/critical hits look spectacular; trails and spin rings look close to the Burst reference.
3. Attack-type movement is no longer a losing strategy; Defense moving costs more; momentum→critical works; campers don't dominate; archetypes are within the target balance (or numbers reported with tuning knobs).
4. Tops bounce slightly and are thrown a bit on hits, with type-aware RPM loss for both.
5. Launch result (% and rating) is shown after launch and in the roster/results (online included).
6. Online loadout screen shows 3D preview, stats with deltas, arena preview, and roster.
7. Tutorial page exists, is accurate, and is reachable from Main menu and Settings.
8. Compiles clean, ≤ ~10 small tests, final report with files list, tuning cheat-sheet, **UNVERIFIED** items, and the manual checklist.

## 7. How to start (waves, timeboxed)

1. Create branch `feature/ai-vfx-balance`; read `AGENTS.md` and the reference images.
2. **Wave 0 (≈15–20 min)**: Sub-agent 1 writes `NOTES.md` + `CONTRACTS.md` (events, `MomentumState`, `LaunchResult`, `PartStatsProvider`); in parallel, Sub-agent 8 starts the tutorial page skeleton and the debug panel.
3. **Wave 1**: Sub-agents 2–8 work in parallel on their owned files (separate branches/worktrees if possible).
4. **Wave 2**: merge in order 4 → 3 → 2 → 5 → 6 → 7 → 8, compile once, do **one** tuning pass (and the optional single sim), write the final report. No extra polish loops.
5. Ask me a question **only when blocked**; otherwise decide, note it, and continue.

If something here doesn't match how the project is built, say exactly what you found, pick the closest equivalent, and continue.
