# Battle physics

`BattleSimulation` is a pure C# simulation that uses Unity's managed vector and math types without Rigidbody, MonoBehaviour, scene or clock dependencies. Each instance simulates two tops and one circular stadium. A caller owns the simulation and advances it by invoking `Step(dt)` with elapsed seconds.

## Model and units

- Positions and velocities are metres and metres/second in the stadium plane. Renderers map the plane to world X/Z and may scale it independently.
- Each top is an effective disc with radius R, mass m and axial inertia I = 0.55 m R². RPM is nonnegative; angular momentum is signed by the assembled top's spin direction. Angular velocity magnitude in radians/second is RPM × π / 30. Energy in joules includes planar and vertical kinetic energy, spin energy and gravity potential relative to the local stadium surface (not absolute bowl elevation).
- Default launches start on opposite sides of the stadium, facing inward. The fifth pass also permits validated custom spawn positions. Aim rotates the inward heading in degrees; angle is the tilt from vertical. Quality controls initial stability, travel speed and release height; RPM comes directly from the sanitized launch signature. The assembled top defines its spin direction.
- A 240 Hz fixed step integrates surface-relative vertical motion, planar motion, tactical control, contact, walls, bearing loss, scrape and gyroscopic stability. Fractional time accumulates between calls. Elapsed is simulated time rather than render time. Inputs are sanitized to bounded gameplay ranges; invalid or negative dt throws.

## Forces and impacts

A banked stadium provides radial restoring acceleration, proportional to sin(bank angle). A tilted top drifts tangentially in the direction of its spin. Tip grip, stability and stadium friction modify velocity decay. Opposing torques from tip friction, air drag and scraping remove spin. Stamina reduces bearing and air loss; balance improves recovery. Falling RPM reduces gyroscopic support, increases wobble and accelerates wear once the blade contacts the floor.

Disc contacts resolve geometric overlap by inverse mass, then apply an approach-dependent normal impulse with restitution and a bounded tangential impulse. Tangential relative velocity includes the signed velocity of each spinning rim. The equal and opposite impulses alter both linear velocities and axial rotation, allowing approximate spin transfer in opposite-spin contacts. A top stops rather than reversing its configured direction. Attack affects restitution and incoming shock; defense, balance and lock resistance reduce damage. The burst metric builds from squared specific impact and decays between impacts; reaching 1 sets the burst flag.

Walls constrain the top centre to stadium radius minus top radius. A wall normal impulse reflects the outward velocity and friction modifies tangential travel and spin. A sufficiently fast outward-moving top clears the wall, with the escape threshold increased by wall height and modified by stability. The simulation freezes ring-outs and bursts in place.

## API and state

- Constructor: `BattleSimulation(TopSpec a, TopSpec b, StadiumSpec stadium, LaunchSignature launchA, LaunchSignature launchB)`.
- `A` and `B` return value snapshots. `Elapsed` reports seconds. `FixedDelta` is the substep interval.
- `Step(float dt)` advances simulation. Callers may subscribe to `Collided`, which fires after contact resolution. Impulse is N·s; point is in the stadium plane. Top-to-top impacts have indices A=0, B=1; wall impacts have A=top index, B=-1. Very small top-to-top impulses below 0.0005 N·s are resolved but not reported.
- Stability is 0–1, wobble is degrees, burst stress is 0–1, rotation is an angle wrapped to 0–360 degrees (left spin decreases the angle), and scraping time is cumulative seconds of floor contact. Zero RPM indicates stopped; flags distinguish burst and ring-out. A top below the 35 RPM stop threshold is snapped to rest.

## Balancing and validation

The constants target the starter catalogue's roughly 40 g tops, 35 mm radii, 650–1250 RPM launch speeds and 0.43–0.56 m arenas. The model is deterministic for identical inputs and tick counts on the same runtime; it does not promise cross-platform bitwise floating-point determinism. Online play should use authoritative state snapshots.

Before the fifth pass, the source was compiled and exercised in a temporary .NET console harness referencing the installed Unity 6000.3.8f1 UnityEngine.CoreModule assembly. With representative starter parameters, identical 1000 RPM launches stopped after 32.17 s; 650/700 RPM launches resolved after 15.52 s; a stamina-versus-attack setup resolved after 26.72 s. Severe outward and fragile-defender scenarios produced ring-out and burst respectively. A ten-second run at 60 Hz and 120 Hz caller rates produced identical sampled positions and RPMs; finite energy and bounded stability were checked throughout. These are historical simulation-level checks, not Unity scene or network integration tests. See the fifth-pass section below for the corresponding updated measurements.

This is a tuned planar-plus-height game model rather than a full rigid-body gyroscope solver: it approximates precession, contact, short vertical hops and floor scraping, and does not simulate individual blade teeth, full 3D orientation dynamics, flexible geometry or lock deformation. Use the existing catalog and launch parameters for further balance tuning.

## Diagnostics

F3 enables a pooled runtime line-renderer overlay: arena boundary, top velocity, nominal tilted center of mass, stability bars and recent contacts. `SimulationDebugView` measures each ordinary match step without changing the state, including analytics and synchronous effect subscribers. `FramePerformanceMeter` retains up to 8192 frame intervals and computes mean FPS, mean and p95 frame time. See TestingReport for earlier measured local figures. Online debug geometry uses replicated state; fourth-pass online presentation also consumes unseen sequence-numbered contacts from an eight-event replicated buffer, resetting on a new match or round. Overwritten events are skipped rather than reconstructed. Host-side profiling is not transmitted to the guest.

## Fourth pass — authoritative impact track and playback

`BattleMatch` subscribes to `BattleSimulation.Collided` and records each callback both in the existing full-match analytics and in `MatchReplay`, using `Simulation.Elapsed` at the authoritative physics tick. The event stores timestamp (seconds), planar point (metres), impulse (N·s) and participant indices, including walls (B = -1). Same-tick events retain callback order. The first 2,048 valid events are kept; subsequent events set `CollisionsTruncated` without stopping the simulation, altering analytics or replacing recorded snapshots. The existing snapshot track remains bounded to 1,024 frames, sampled nominally every 0.1 s (less often for long custom matches), including the initial and exact terminal state.

`MatchReplay.CollisionCount`, `GetCollision(index)`, `ToCollisionArray()` and `GetCollisions(fromExclusive, toInclusive)` expose copies of the time-ordered events. `CreateCollisionCursor(startTime)` creates a per-playback cursor: `AdvanceTo(t)` emits events in (previous time, t], including equal-time events at the upper boundary; repeated time or backward advancement emits nothing. `Seek(t)` silently resets the cursor. The coordinator explicitly clears pooled effects, camera shake, one-shot audio and debug contacts on seeks/restart, sets the replay clock before rendering interpolated states, and sends newly crossed events through the existing impact presentation handler. Replay time is clamped to the snapshot duration; replay never drives the physical simulation.

In the fourth pass, `ReplayLibrary` wrote version 2 with snapshots, ordered collision events, collision count and truncation metadata in its checksummed payload. It accepted version 1 archives with an empty event track and preserved their original snapshots; missing historical contacts were not inferred. Validation checked event bounds, participant indices, ordering, duration and count consistency. Offline archive retention and file-size limits were unchanged. This replay track is separate from the smaller live online impact buffer. At that pass, online matches were not eligible for local replay archival or rewards; later archive behavior is covered by the current match and save documentation.

The authoritative `MatchReport` continues to accumulate distance travelled, time-weighted average stability, scraping time, peak/final RPM and impact counts/peak impulses over simulation ticks. The coordinator's new Match analytics screen also derives initial/final RPM, RPM retention and final energy from initial/terminal states, and counts recorded impacts at or above 0.05 N·s, including wall contacts. That last count is a lower bound when the event track is truncated; the full-match count is independent of the cap. Frame-performance figures are local measurements, not hardware-independent benchmarks.

Camera motion, directional impact effects and the animated burst separation are presentation-only. Replay follows sampled burst flags and uses a playback-clock-driven approximation of part separation; it cannot reproduce precise sub-sample onset or arbitrary fragment trajectories. Continuous snapshot rotation still uses shortest-arc interpolation, so fast rotation can alias at the replay sample rate. Pooled effects use render-frame time and may age while playback is paused; the collision cursor itself emits no repeated events. Reduced motion disables camera shake and transition motion and restrains effects without changing simulation outcomes.

Fourth-pass native Unity EditMode regression: **69/69 passed**, including authoritative callback/event matching, equal-time ordering and bounded capacity, seek/restart cursor behavior, and v2 archive roundtrip/v1 snapshot compatibility. The earlier console-harness measurements in Balancing and validation above remain historical simulation-level evidence. Windows4Polished completed five standalone offline matches; measured mean substep time was 4.633–5.650 us on the test laptop at 1000x600, with build-specific details in TestingReport.md. This does not establish broad hardware performance or cross-platform determinism.

## Fifth pass — shared tactical control and vertical state

### Fixed-step API

The existing five-argument `BattleSimulation` constructor is preserved. The seven-argument overload appends `Vector2 spawnA, Vector2 spawnB`; finite positions must satisfy |pᵢ| ≤ arena radius − top radius and |pB − pA| ≥ RA + RB after spec sanitization. Invalid spawns throw `ArgumentException`. Launch direction is toward the origin, or toward the other top for a centre spawn, then rotated by launch aim. Default spawn separation from the origin is min(0.63 × arena radius, arena radius − max(RA, RB) − 0.005 m).

`SpecA`, `SpecB` and `Arena` return sanitized value copies; `ControlA` and `ControlB` expose the current intents. `SetControl(int slot, Vector2 direction)` accepts slots 0 and 1, preserves analog input below unit magnitude and clamps larger finite vectors to unit magnitude (with overflow-safe normalization); nonfinite vectors become zero, and invalid slots throw `ArgumentOutOfRangeException`. Control is in stadium-plane coordinates and persists until replaced, including across calls to `Step`. Zero is neutral. Input producers must explicitly clear released/expired intents; the physics layer does not handle input devices or networking. The local player, fixed-tick AI policy and authoritative online controller use the same interface. Identical inputs at identical ticks are required for deterministic comparisons; equal render-frame timing is not a substitute.

### Steering, braking and rotational-energy cost

Let Δt = 1/240 s, u = bounded control vector, S = stability, G = gyro support, gᵣ = grip and Eₛ = Iω²/2. For a grounded active top, the solver first applies existing bowl acceleration and planar drag, then requests:

```text
Δv₀ = u × 1.15 × sqrt(gᵣ) × lerp(0.25, 1, G) × lerp(0.35, 1, S) × Δt
D   = m × 0.12 × |u| × Δt
U   = m (|v| |Δv₀| + |Δv₀|²/2) + D
f   = clamp01(Eₛ / U)                 (0 if U = 0)
Δv  = f Δv₀
W   = m (|v + Δv|² − |v|²)/2
C   = min(Eₛ, max(0, W) + f D)
ω'  = sqrt(max(0, 2(Eₛ − C)/I))
S'  = clamp01(S − 0.045 × |u| × f × Δt / balance)
```

Positive planar work is paid from rotational energy; D is an additional calibrated slip loss. Opposing input brakes rather than refunds energy; continuing to hold it may reverse travel. `ControlEnergySpent` accumulates C in joules, including transferred work and slip. Neutral input does not pay this cost; tiny inputs with squared magnitude ≤ 10⁻⁸ are ignored. Airborne, stopped, burst and ring-out tops cannot steer. The upper-bound scaling prevents spending more spin energy than remains. These are effective gameplay forces, not an actuator model or an independent acceleration allowance.

### Gyroscopic stability and losses

With hCOM = centre-of-mass height and g = 9.81 m/s², the calibrated support uses the inverse gravity-driven precession rate:

```text
L = Iω (signed according to spin direction)
τg ≈ m g hCOM
T = |L| / (m g hCOM)                   seconds
G = clamp01((T − 0.028) / 0.152)
recovery = (0.12 + 0.16 × balance) × G
instability = (1 − G) × 0.45 / balance
S' = clamp01(S + [recovery × (1 − S) − instability] × Δt)
wobble target = 42(1 − S') + 24(1 − G) degrees
```

Wobble approaches its target with exponential blend 1 − exp(−2.1 Δt). This retains the former RPM-based recovery curve approximately for a 35 mm top while allowing radius and COM to affect support. It is a calibrated inverse-precession proxy, not a vector solution of Euler's rigid-body equations; for otherwise equal geometry the mass cancels in T. The existing radial bowl acceleration is −p / max(arena radius, |p|) × g sin(bank), with spin-direction tangential drift and exponential tip/stability-dependent drag. These ground forces are disabled while airborne, when planar drag is exp(−0.04 Δt).

Ground bearing torque is m g × 0.000055 × (0.45 + friction) × sqrt(grip) / stamina; air torque is 1.8 × 10⁻¹⁰ ω² (R / 0.035)³ / stamina. The scrape fraction is clamp01((wobble − atan2(0.85 hCOM, R) in degrees) / 22); grounded scraping adds m g R × 0.032 × scrape × (0.5 + friction) to bearing torque and exp(−2.5 × scrape × Δt) planar damping. Scraping and bearing loss are disabled while airborne, but air torque and the calibrated stability evolution continue. After control, ω decreases by (bearing + air + scrape torque) Δt / I, clamped to zero.

### Release, landing and contact

At launch the active tip starts at height H = 0.003 + 0.006 × tilt/65 + 0.003 × (1 − quality) metres above the local surface (3–12 mm), with vertical speed V = 0. A vertical substep applies H' = H + V Δt − g Δt²/2 and V' = V − g Δt. If H' ≤ 0, the top becomes grounded, H and V become zero, and the landing impulse is m × max(0, −V') in N·s. LandingCount increases by one; stability loses 0.025 × landing speed / balance, wobble gains 1.2 × landing speed / balance (capped at 85°), and planar velocity is multiplied by clamp01(1 − 0.025 × landing speed × grip). Landing is inelastic and is not a `Collided` event. The last landing impulse remains in the snapshot until another landing; use the count to detect a new one. A stopped top is snapped to zero RPM, velocity, stability, height and vertical speed and marked grounded, without manufacturing a landing event.

The existing inverse-mass overlap correction and normal/tangent impulses remain. Contacts between active tops are skipped when |HA − HB| > 0.012 m. For approaching relative normal speed vₙ < 0, inverse mass sum q = 1/mA + 1/mB and restitution e, Jₙ = −(1 + e)vₙ/q and dissipated normal energy is (1 − e²)vₙ²/(2q). Each eligible surviving grounded top may convert 4% of that loss to a short hop (at most 8% total); a wall bounce similarly offers 4% of m vout² (1 − ewall²)/2. Eligibility requires Jₙ/m ≥ 1.25 m/s and a resulting vertical launch speed of at least 0.12 m/s. Speed is min(0.6, sqrt(2 × allotted energy / m)) m/s, so the maximum ballistic rise is about 18 mm. A hop starts airborne at H = 0 with positive V. The ring-out threshold uses effective wall height max(0, wall height − 0.35 hCOM − H) in the existing escape-speed formula; terminal ring-outs remain frozen. A small hop therefore redistributes lost collision energy rather than creating additional collision energy.

The reported energy is E = Iω²/2 + m(|v|² + V²)/2 + mgH. It excludes bowl-elevation potential and the calibrated drift/overlap forces are not a conservative full-3D system; total reported energy is not guaranteed to decrease for all arenas or individual tops. Contact transfer can raise one top's energy, and retention or the control-adjusted ratio Efinal/(Einitial + cumulative control expenditure) are descriptive gameplay metrics, not thermodynamic efficiency (control spending is internal, not external energy supplied). The solver still uses discrete disc contacts, a constant height-overlap gate rather than actual blade geometry, and surface-relative gravity without continuous collision detection or full 3D contact normals. No cross-platform bitwise determinism is claimed.

### Snapshot and laboratory integration

New `TopState` fields are `Height` (metres above surface), `VerticalVelocity` (m/s), `Grounded` (bool), `GyroSupport` (0–1), `ControlEnergySpent` (cumulative J), `LandingImpulse` (most recent N·s) and `LandingCount` (cumulative int). These supplement rather than replace the existing planar state and impact indices. Replay and live network presentation interpolate continuous fields and take discrete landing data from a recorded/network sample; they may temporarily disagree about grounded status versus interpolated height, and a 0.1 s replay sample can miss part or all of a short hop. Such display snapshots must not drive authoritative physics. Imported top roots map to world X/Z × 10 and world Y = visual surface height + 0.025 + 10 × Height. Ownership rings intentionally remain on the stadium surface; debug COM and velocity visuals are lifted with the top.

The simulation laboratory uses independent loadouts and a separate `BattleMatch`, with no opponent policy, rewards, equipping or saved competitive replay. It supplies both launch signatures and validated spawn presets, supports slot-A steering, and while paused advances one 1/240 s physics tick per step action. Running uses a capped render-delta accumulator with 1/120 s match-step calls; the match resolves at individual 240 Hz substeps. Both launch qualities are independently configurable (0.5/0.85/1) rather than derived from RPM. The offset preset places both tops at the same lateral offset; inward aim still does not guarantee a glancing contact. Inspect initial pose starts paused at t=0 with no advance on the setup click. Pause stops simulation ticks, not necessarily camera, effect expiry or burst animation clocks.

### Fifth-pass isolated measurements

The temporary .NET console harness compiled and executed the actual physics source against the installed Unity CoreModule and Unity NUnit assemblies. The neutral free-spin fixture used a 40 g top, 35 mm radius, 17 mm COM, unit gameplay multipliers, 1000 RPM upright release at quality 1, a flat 2 m-radius arena with friction 1 and inactive second top.

| Scenario | Prior isolated result | Fifth-pass isolated result |
|---|---:|---:|
| Free spin RPM at 20 s | 767.26 | 767.48 |
| Free spin RPM at 50 s | 426.9 | 427.2 |
| Free spin stop (s) | 62.604 | 62.925 |
| Equal 1000 RPM battle resolution (s) | 32.17 | 32.75 |
| 650/700 RPM battle resolution (s) | 15.52 | 16.10 |
| Stamina vs attack resolution (s) | 26.72 | 23.87 |

The isolated free-spin curve remains close to the earlier one; encounter trajectories and outcomes need not be identical. The representative severe ring-out and burst cases still resolved at about 0.05 s and 0.10 s. The weak/strong lock test received the same first top-to-top impulse (0.17894 N·s); the weak lock burst while the strong lock retained 722.40 RPM. After one second in the free-spin fixture, neutral spin retained 988.5 RPM versus 900.1 RPM with full lateral input, which spent 0.02477 J and moved 0.45 m laterally. Sustained opposite-direction input changed longitudinal velocity to −0.470 m/s versus +0.342 m/s neutral.

All five existing `PhysicsBalanceTests` and eight new `PhysicsTacticsTests` methods passed in that isolated harness (13/13): finite/bounded controls, steering/braking energy and stability cost, zero-input cessation, exact fixed-step partition equality and mirrored symmetry, release and landing, contact hop and re-landing, gyro geometry, validated spawns and terminal freeze. All 13 subsequently passed within the 100/100 native EditMode run; vertical presentation was also covered by the 9/9 native PlayMode suite. Windows5UIVerified retained the same solver and passed the 100/100 and 10/10 suites, the 657 offline assertions and live protocol-4 smoke. The final measured mean simulation substep costs were 4.926–6.102 microseconds across the seven recorded matches; comparison to earlier releases is not a controlled benchmark. The later setup navigation test does not change the solver or player. These results do not prove general energy conservation or every laboratory configuration. See TestingReport.md.

Windows5FlowVerified retains the same 240 Hz solver, native 100/100 EditMode and 12/12 PlayMode suites passed, and the 899-assertion offline run additionally exercised an alternate stadium and completed rematch with real matching simulation/presentation spec and archive identity. The lab now pins run/inspect actions and retains focus after parameter edits, without changing its isolated physics or timing. Nine actual match measurements span mean substep costs 4.792–6.925 microseconds and mean frame intervals 0.686–0.784 ms at the tested resolution/hardware. These are not controlled cross-build or cross-platform benchmarks. See TestingReport.md.

## Sixth-pass measured laboratory coverage

The deterministic 240 Hz solver is unchanged. Native tests compare identical preset runs advanced as 720 individual ticks versus 24 batched calls, with the same steering inputs, and verify current reports, replay samples and ordered events. Current energy is derived from the simulation state; energy retention is current/initial, and control-adjusted retention is current/(initial + steering energy spent). These are comparative measures, not thermodynamic efficiency or conservation proofs; energy transfer can make per-top retention exceed 100%. Top contact counts count reported impulses once globally, wall contacts and landings are separate; peak landing impulse is a measured tick maximum. Replay sampling time is not the continuous live clock. The vertical/gyroscopic model remains a bounded surface-relative approximation, not full six-degree-of-freedom rigid-body dynamics.

## Seventh-pass recorded physical evidence

The existing 240 Hz solver and match outcomes are unchanged. At the terminal tick BattleMatch attaches its actual MatchReport to MatchReplay; the additive checksummed v3 archive persists that value including energy, contacts, stability, distance, steering and landing measurements. InspectAt returns exact sample versus interpolation brackets, sampled state, recorded contact-prefix counts, peak and last recorded event. Missing legacy tracks are labelled unavailable; after the cap, counts/peak are lower bounds, not complete observations. ExplainFinish identifies the recorded elimination or timeout/draw rule from the terminal state; it is not a causal reconstruction of energy loss. The measured full-match report is not a current-time replay report. Interpolation, shortest-arc rotation and legacy vertical limitations remain. Control-adjusted retention is comparative, not thermodynamic efficiency or full 6DOF physics.


## Eighth integrated pass - implementation and initial native evidence

No solver or fixed step changes. LabExperiment captures sanitized specs/arena and actual initial states plus preset values. LabObservation captures actual MatchReport and states at completed ticks; LabComparison computes current-minus-pinned deltas for both tops (energy, control-adjusted retention, steering, stability, RPM, distance, scraping, impulses, height, gyro support, contact and landing counts) and global contacts/peak impulse. Match duration is matched within half a fixed tick; otherwise explicit unequal-duration warning. Fraction deltas are percentage points, not relative percentages. BothUnsteered means zero measured expenditure only, not proof of identical input history. Lab +1s executes 240 neutral fixed steps unless terminal, not accelerated frame simulation. Native comparison tests verify repeated neutral experiments for all three spawns, partition invariance, detached baseline, unequal tick and changed setup/steering deltas. Optional local replay launch metadata records supplied launch signatures rather than back-calculating them from state. Control-adjusted retention is not thermodynamic efficiency.


## Eighth-pass actual offline evidence

Windows8 graphical comparison tests passed at both HUD scales: exact 240 neutral steps to tick 240, pinned observation unchanged at tick 480 with explicit unequal-time warning, fresh identical neutral rerun reproducing actual report and states, different saved inputs compared at tick 240, signed deltas verified against actual report/state values. Actual screenshots 18/21: current-minus-pinned A RPM +58, energy +.0195 J, retention -3.6 percentage points; B RPM -103, energy -.0150 J, retention -19.9 pp; actual global contact delta -1, peak impulse +.048 N s. This is a multi-input comparison, not causal attribution. Across all 30 recorded matches mean substep 4.375–6.369 us, mean frame .529–.650 ms, p95 .658–.966 ms on same tested hardware, not a controlled benchmark; no demonstrated need to alter solver.


## Eighth integrated pass - final accepted release

Final eighth acceptance: no solver/stat changes; native and full actual standalone/cloud checks passed on the same Windows8 assembly. Round4/5 cloud outcomes and host replay endpoint/report measurements agree independently. New laboratory comparison is descriptive evidence for observed experiments, not causal proof or cross-device determinism.

## Ninth integrated pass - physical solver and presentation boundary

The prestige art and feedback work does not rebalance the solver. `BattleSimulation.FixedDelta` remains 1/240 s; the existing effective disc radius, inertia, steering expenditure, planar/vertical integration, contact and terminal rules remain the physical model. In `CombatCatalog.Assemble`, physical mass is the sum of the three module masses, collision radius is `blade.Radius`, centre-of-mass height uses the authored physical part heights and masses, and the other `TopSpec` values derive from the existing part attributes and selected spin direction. Neither a renderer bound nor a mesh vertex nor an effect enters this assembly calculation.

### Measured visual envelope and parity variants

`PrestigeContentBuilder` measures imported vertices in metres using their transformed X/Z coordinates: the maximum `sqrt(x*x + z*z)` gives the radial envelope around the authored origin. It checks the expected envelope and ground pivot (0.0001 m tolerance) and positive height, then stores the measured value in `TopPart.AuthoredVisualRadius` alongside the model reference. `ArenaPresentation.CreateTop` fits the visual horizontal scale to `part.Radius * WorldScale / AuthoredVisualRadius` when the measured radius is available, otherwise retaining the legacy bound-based fit. Vertical fitting uses the authored physical part height and imported renderer height, with the visual ground aligned to the module base. `ModelPreview` likewise uses the visual envelope for fitting. This avoids diagonal blade shapes appearing too large merely because their axis-aligned extents are smaller than their true radial reach. The visual envelope is not a new collision radius or inertia input, and imported teeth do not create individual contact surfaces.

The original ten part indices and gameplay values are preserved by the catalog authoring design; six new blade definitions append visual/economy variants of the existing physical archetypes:

| Existing archetype | Additional blade IDs |
| --- | --- |
| Ember Talon | `blade_inferno` |
| Aegis Ring | `blade_obsidian`, `blade_frostbite` |
| Zephyr Halo | `blade_venom` |
| Nova Prism | `blade_tempest`, `blade_solaris` |

Each variant copies its archetype's physical part attributes in `CombatCatalog.CreateStarter`; the content builder binds the new visual assets without replacing the gameplay attributes of existing serialized parts. With the same ratchet, tip and direction, a variant therefore specifies the same physical assembly as its archetype. Different IDs, appearance, shop prices and catalog identity do not imply stronger combat stats. This is a statement of the source definitions and assembly path, not a claim that all possible match trajectories or builds have been independently tested in this documentation pass.

### Authoritative event feedback and display roles

`ArenaPresentation.RenderTop` maps the supplied snapshot position to world X/Z with `WorldScale = 10`; Y is the visual bowl surface plus 0.025 world units plus `max(0, Height) * WorldScale`. Rotation and wobble use the supplied state. Launch ignition is armed by `LaunchEffects` and emitted once on the first actual eligible battle render at each surviving top's rendered position, rather than inventing a launch location or force. Spin ribbons use the sampled position, physical radius expressed in visual world units, rotation, RPM and stability. The wake follows bounded position differences, not an independent physical trajectory.

`ArenaPresentation.Impact` consumes the supplied contact point, impulse and participant indices, maps the point onto the visual bowl and derives a display direction from the contact context. `ArenaEffects` uses `clamp01(impulse / 0.14)` to scale presentation strength; sufficiently strong contacts replace lingering launch ignition ribbons. The baseline launch rings have short 0.12/0.16 s display lifetimes, with spark tails up to 0.20 s. The ring and spark pools, display thresholds and expiry clocks do not change the solver's contact threshold, restitution, burst stress or energy. `ObserveLanding` uses increases in the authoritative `LandingCount` with a positive finite `LandingImpulse`; duplicate or older counts cannot manufacture another live landing cue. Burst feedback follows the transition into the sampled `Burst` state, with detached visual part poses only. Replay consumes recorded contact events and uses a settled burst pose for sampled burst flags because exact onset is not recoverable from those flags. It does not simulate new contacts or landings.

Palette identity is relative to the viewing player, not a physical spin direction, part type or fixed network participant index. `ArenaPresentation.SetLocalSlot` forwards the authoritative local slot to `ArenaEffects`; `TintForSlot` maps that slot to icy cyan and its rival to amber. A local-slot change clears prior pooled effects; slot-specific baseline spin, ignition, burst and winner celebration use the same display mapping, with contact accents using the relevant participant colours. Equipped cosmetic definitions retain their own visual tint. These palette choices are not gameplay inputs.

### Laboratory terminal state versus explicit pause

`CombatGame.Lab.UpdateLab` advances fixed steps only while the lab is running and the match is not finished. It passes explicit `_labPaused` to `SetPresentationPaused` and actual `_labMatch.Finished` separately to `SetLabTerminal` before rendering the snapshot. Natural completion cancels pending launch cues and stops continuous spin/wake and cosmetic trail emission, but allows an actual final contact transient and first burst transition to finish their bounded presentation lifetime without advancing physics. The coordinator stops spin audio at finish. Explicit pause instead clears the effect pools, pending ignition, cues and camera shake; paused renders suppress live VFX and use a deterministic separated burst pose, including when a single step reaches a burst. Explicit single-step audio can still observe fresh landing/contact data through the separate lab audio lifecycle without resuming continuous spin. The simulation's terminal report, state, tick count and no-reward laboratory contract are unchanged by either display path. Replay, result inspection and reduced-motion controls similarly gate or clear presentation feedback rather than alter the physical result.

**Verification boundary:** these ninth-pass details describe the current source paths in `TopPart`, `CombatCatalog`, `PrestigeContentBuilder`, `ArenaPresentation`, `ArenaEffects`, `ArenaEnergyVfx`, `BattleAudio` and `CombatGame.Lab`. They preserve the earlier measured and accepted release evidence above. No new native test, standalone/cloud acceptance, performance measurement or listening verification is established by this documentation update; the effects and art must be assessed against the lead's actual ninth-pass evidence.

### Ninth-pass refined two-resolution visual evidence

The actual `Windows9PrestigeRefined` visual QA runs at 1000×600 and 1920×1080 each exited 0 with 691 assertions passed and 32 PNGs; both independent disk/completion-log validations report PASS. Evidence is retained under `QA/Evidence/Windows9PrestigeRefined/` in `Visual1000x600.log`, `Visual1920x1080.log`, their exit/validation files and corresponding capture directories. Both runs verified the keyboard launch commits the displayed charge and pose, an actual recent live contact, arena inspection, paused replay rendering recorded states, a genuinely nonterminal lab contact and a separate real terminal burst. The lab contact/burst actions left profile and archived replay identities unchanged.

| Actual event (capture) | 1000×600 | 1920×1080 |
| --- | --- | --- |
| Battle contact (13) | t=0.3041667 s; 0.05431385 N·s; age 0.03750002 s | t=0.3041667 s; 0.05430928 N·s; age 0.03750002 s |
| Nonterminal lab contact (18) | t=0.1708333 s; 0.08510824 N·s; age 0.03749999 s | t=0.1708333 s; 0.08510824 N·s; age 0.03749999 s |
| Dual burst / Draw (19) | terminal t=0.004166667 s; one collision; visual burst age 0.0365529 s | terminal t=0.004166667 s; one collision; visual burst age 0.0351693 s |

The logged contact ages are simulation elapsed minus recorded event time immediately before the capture request; the burst ages are presentation animation ages at the capture request, not additional physics time. `VisualPrestigeRegression` explicitly checks that the natural terminal burst animation has advanced into the 0.035–0.18 s range while the authoritative terminal tick stays fixed. These are not measured screenshot render latencies.

Direct review of captures 11–13, 15–16 and 18–19 at both sizes shows the corrected local cyan/rival amber effects, brighter bowl and visible contact star/fan and arc without the initial distant ignition circles in ordinary battle contact. Whole-arena inspection preserves both final tops and the complete playable rim; paused replay at 5.03 s shows identity outlines rather than live spin ribbons. Lab capture 18 now displays a running match (831/796 RPM, 16%/44% burst stress, one top contact, one landing each), unlike the initial candidate's terminal lab image. Capture 19 displays both burst flags, zero RPM, 100% stress, draw and visible dual-colour transients (HUD peak 0.203 N·s). Remaining limitations: distant empty circles persist in the lab impact still (cause not established by the image); early burst fragments overlap; the bottom HUD obscures roughly one-third of the view, and LED edges remain hard. Still images cannot establish full animation timing, eventual effect expiry, listening quality or general visual acceptance. These are scoped visual-mode results, not final strict offline or cloud acceptance, and not new solver balance evidence.


## Final ninth-pass scoped verification

The exact refined binary passed full 3023-assertion/30-match offline regression, including deterministic lab comparisons, all tournament and encounter outcomes, and actual two-result host-authoritative Photon recovery. Both native suites (190/38) and both 691 visual suites passed. Physics and progression continue to use measured authoritative inputs; the new variants preserve legacy archetype stats. The art/presentation corrections do not alter solver outcomes. See TestingReport.md.
