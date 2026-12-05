# Opponent AI

The pre-match opponent policy runs entirely on public `TopSpec` and `StadiumSpec` data. It has no random state, frame dependencies, simulation access or difficulty-dependent changes to physical properties.

- `OpponentAI.ChooseConfiguration(candidates, opponent, stadium, difficulty)` selects an index into the caller's legal assembled builds, or -1 for no valid build. It skips invalid physical specifications and resolves equal scores by input order. Keep the candidate ordering stable for repeatable decisions.
- `OpponentAI.ChooseLaunch(self, opponent, stadium, difficulty)` returns launch input (RPM, tilt, signed inward-relative aim, quality and matching spin direction) within the player input envelope: 650–1250 RPM, 0–25 degrees tilt, −45 to 45 degrees aim, quality 0–1.
- `OpponentAI.ScoreConfiguration(candidate, opponent, stadium, difficulty)` exposes the decision heuristic for debugging; invalid builds score negative infinity.

Easy uses general-purpose configuration scoring and a less accurate launch; Normal considers matchup and arena with moderate precision; Hard gives matchup and arena more weight and launches with higher precision. Attack builds use more lateral aim and tilt, while stamina builds favor upright launches. Low walls, low escape speed and narrow stadiums reduce launch aggression; high friction favors endurance in configuration scoring.

Pass the resulting launch into the same BattleMatch constructor as player input. The launch envelope matches the current coordinator input design; revisit these constants if player input ranges change.

For adaptive offline steering, install `match.SetOpponentPolicy(OpponentAI.CreateAdaptivePolicy(self, opponent, stadium, difficulty), OpponentAI.DecisionIntervalTicks(difficulty))`, where self is the slot-B top. Indexed opponents use `CreateMultiPolicy(slot, stadium, difficulty)`. Both factories install the same match-local engagement policy with deterministic 48/24/8-tick cadence (Easy/Normal/Hard at 240 Hz), using ordinary bounded steering inputs. Without a policy, external controls remain untouched. Clearing the policy restores neutral slot-B input. Policy evaluations happen before authoritative physics ticks, not on rendering frames.

The engagement policy patrols during rest, picks and leads a target, strikes, retreats after contact, and observes a shared per-pair cooldown. Archetype and difficulty affect timing and pursuit; low reserves inhibit new strikes. Tune the cycle through `Resources/AiBehaviorConfig.asset`. Steering uses the same grounded, energy-consuming physics mechanism as player input. The stateless `ChooseControl` helper remains for legacy callers; it does not drive these match policies.
