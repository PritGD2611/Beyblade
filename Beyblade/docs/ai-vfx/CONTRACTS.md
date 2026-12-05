# Wave 0 shared contracts

Contracts for additions to the existing `BeybladeCombat` namespace, agreed in Wave 0 and implemented in Waves 1–2. Existing types, call sites and serialization stay compatible where practical. Owners implement their own files; prime coordinates shared file changes.

## Contact and hit (simulation owner → AI, balance, presentation)

```csharp
public readonly struct ContactSample
{
    public readonly int A, B;
    public readonly Vector2 Point, Normal, RelativeVelocity;
    public readonly float Pressure, Duration;
    public ContactSample(int a, int b, Vector2 point, Vector2 normal,
        Vector2 relativeVelocity, float pressure, float duration);
}
// On BattleSimulation:
public event Action<ContactSample> OnContactStart;
public event Action<ContactSample> OnContactStay;
public event Action<ContactSample> OnContactEnd;
public event Action<Impact> OnHit;
public float GetContactDuration(int a, int b);
public int GetLastAttacker(int slot);
public float GetSecondsSinceLastHit(int slot);
```

* Global stable slot indices, `A < B` for top pairs; `B = -1` denotes a wall. The normal points from A toward B (outward at wall); point and relative velocity are planar simulation metres and m/s, relative velocity is B minus A (wall velocity zero). Pressure is a bounded, dimensionless contact-strength proxy (not Pascals); duration is simulation seconds. Sample before overlap correction so real sustained contact is not lost when penetration is resolved. End carries last contact sample and its final duration. Pair duration is symmetric and zero when inactive; last attacker is global slot or -1 (none/contested/wall); no-hit age should be documented by owner (positive infinity is suitable). Contact lifecycle is independent of the existing hit damage cooldown/threshold. Use bounded pair arrays, no allocations per tick. Clear on elimination, separation and match reset. Consumers must not recursively step or change the simulation in callbacks.
* `Impact` retains `A, B, Point, Impulse, AttackerSlot, NormalImpulse, RpmLossA, RpmLossB`; adds `Vector2 Normal` and `bool Critical`. `Impulse` is physical strength in N·s, not a normalized tier. `AttackerSlot` is global (not pair-local); derive defender as the other slot for attributable hits. -1 means contested or wall; walls cannot be critical, while equal charged head-on hits can be critical without individual attacker credit. `BattleContactSolver.Result` has `Critical` and retains its pair-relative `Attacker` mapping to global slot in `ResolveContact`.
* Preserve `Collided` exactly once per resolved legacy hit (including wall hits) for report/replay/online/audio; `OnHit` fires the same occurrence with the same payload. Existing consumers should not subscribe to both for duplicate effects. New contact events are independent of `Collided`; no damage or analytics credit merely from visible contact.
* Presentation ring contact threshold is `1.28f * (radiusA + radiusB)` from `ArenaPresentation.PoseMarker`. The real solver radius remains `radiusA + radiusB`, with existing height checks. Use snapshot geometry for presentation-only near-contact/grind (especially online clients and replay), and authority contact events for physical contact/AI. Never enlarge physics colliders to match decoration. Prefer one canonical ring-radius factor shared with marker drawing; use separation hysteresis to avoid flicker. Sample all living pairs, not just slots 0/1. Convert world position once through `WorldScale=10` and floor sampler. Pool bounded emitters, prioritize stronger contacts, clear when leaving battle/replay seek/pause/elimination/rebuild. Honor quality/accessibility; no simulation time changes.
* `NetworkImpact` adds normal/critical fields and round-trips them under protocol 6. Snapshot-derived contact lifecycle remains presentation-only and does not require replicating 240 Hz stay events. Older archived impacts without those fields default to zero normal and false critical.

## Momentum and combat balance

Canonical serialized charge is existing `TopState.HitMomentum` in [0,1], already round-tripped/interpolated by replay and network. `MomentumState` may be a read-only value view (`Charge => state.HitMomentum`, `IsCharged => Charge >= 1f`) or simulation-private tracking of movement history; do not add a second authoritative charge. Store heading/orbit tracking per slot in the simulation, reset per match/elimination, update at `FixedDelta` only. AI/HUD/trails read the canonical charge through existing `GetState(slot)` / render snapshots. No `Time.deltaTime`, visual RNG or render-dependent decisions in math.

`CombatBalanceConfig.Current` owns new tunables; existing `BattleTuning.Current` and `GetArchetype`/`GetProfile` continue to supply spin profiles and classification. Retain steering energy conservation: cost cannot be below actual positive linear work, cannot create spin energy; apply archetype weighting to dissipative cost/control model while preserving bound and actual spent joules. Compute aggressor from approach along normal; head-on contested hits balanced; cap spin-funded rebound, consume full charge on a qualifying critical, reduce charge when hit, remove obsolete hit-only charge gain. Use real resolved RPM losses, not estimated VFX tiers. No changes to part stats. New simulation config participates in `OnlineCompatibility` fingerprint; protocol bumped 5→6 for semantic/wire changes while retaining historical protocol-4 digest logic.

## AI policy integration

Keep `OpponentAI.CreateMultiPolicy(int slot, StadiumSpec stadium, Difficulty difficulty)` and `CreateAdaptivePolicy(TopSpec self, TopSpec opponent, StadiumSpec stadium, Difficulty difficulty)` returning `Func<BattleSimulation, Vector2>`. `BattleMatch.SetSlotPolicy` / `SetOpponentPolicy` retain cadence and authoritative application of bounded steering. Use per-policy persistent state plus per-match coordination if needed; no cross-match/global state leak. Use simulation elapsed time, seeded deterministic variation, `GetContactDuration`, `GetLastAttacker`, `GetSecondsSinceLastHit`; preserve low-RPM/edge safety. No direct state mutation or input bypass. `AiBehaviorConfig` owns timing, retarget cadence, steering and difficulty tuning. Apply to both 2-player and indexed routes; no new network bots unless existing authority supports them.

## Launch result (UI/online owner)

Proposed value contract (owner may choose equivalent naming; confirm through prime before cross-owner use): `LaunchResult` with normalized `Charge`, `Target`, signed `Delta = Charge - Target`, `Quality`, actual `Rpm`, actual initial `Stability`, `RpmBonus`, `StabilityBonus`, `Rating` (Perfect/Great/Good/Poor/Miss), and an explicit indication of whether raw charge is known. Signed percentage-point difference is distinct from timing direction: ping-pong marker can be rising/falling, so don't label EARLY/LATE without recording that direction; below/above target is always truthful. Rating bands are absolute marker error (2/5/10/20 percentage points), config-driven. Existing target .8, `quality = Clamp01(1 - Abs(charge - .8)/.8)`. Compute RPM through `BattleTuning.LaunchRpm` and stability through actual launch formula; if showing a bonus, define baseline as the same top/tilt at quality 0 and label it. Freeze committed marker and retain per-round results; do not read a later frame's moving marker.

`LaunchSignature.Quality` is lossy (e.g. .7 and .9 marker positions both yield .875 quality). Never infer a raw marker percentage from quality. Raw charge must be included in local accepted submission and host validation/replication for online all-player roster/results; validate finite 0..1, derive/check quality and RPM using existing `OnlineLaunchRules` and catalog spec. Reset round fields and reject duplicate/stale launches as before. Keep legacy callers (AI/lab/smoke/replays) usable; if charge is unavailable display quality-only, and keep old archive readers valid. For old replays, don't fabricate data or invalidate snapshots. Owner controls exact wire API; prime coordinates protocol bump and fingerprint.

## Part stats provider (setup and online UI)

```csharp
public interface PartStatsProvider
{
    TopSpec Assemble(TopPart blade, TopPart ratchet, TopPart tip, SpinDirection direction);
}
```

`CombatCatalog.Assemble` already has exactly this signature and is the canonical provider (implement interface on catalog if required; no duplicate calculation). `BattleTuning.GetArchetype(spec)` and `BattleTuning.Current.GetProfile(spec)` provide archetype and launch RPM range. Use `TopSpec` for stats and previous/new acknowledged spec delta (mass converted to g at presentation); only highlight actual changes. Online `OnlineLoadout.TryResolve(catalog, out spec)` delegates to the same catalog and validates published indices; `CombatGame.Online` pending selections are not committed until authority acknowledges them. Use `ModelPreview.ShowParts`/`ShowModel` and responsive `GameHud` display paths, include stadium capacity and roster, avoid rebuilding previews on unchanged lobby state. Preserve equal access, no rewards, part selection confirmation, room codes and capacity. No new schema for loadout data.
