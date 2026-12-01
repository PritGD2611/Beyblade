# Opponent AI

The pre-match opponent policy runs entirely on public `TopSpec` and `StadiumSpec` data. It has no random state, frame dependencies, simulation access or difficulty-dependent changes to physical properties.

- `OpponentAI.ChooseConfiguration(candidates, opponent, stadium, difficulty)` selects an index into the caller's legal assembled builds, or -1 for no valid build. It skips invalid physical specifications and resolves equal scores by input order. Keep the candidate ordering stable for repeatable decisions.
- `OpponentAI.ChooseLaunch(self, opponent, stadium, difficulty)` returns launch input (RPM, tilt, signed inward-relative aim, quality and matching spin direction) within the player input envelope: 650–1250 RPM, 0–25 degrees tilt, −45 to 45 degrees aim, quality 0–1.
- `OpponentAI.ScoreConfiguration(candidate, opponent, stadium, difficulty)` exposes the decision heuristic for debugging; invalid builds score negative infinity.

Easy uses general-purpose configuration scoring and a less accurate launch; Normal considers matchup and arena with moderate precision; Hard gives matchup and arena more weight and launches with higher precision. Attack builds use more lateral aim and tilt, while stamina builds favor upright launches. Low walls, low escape speed and narrow stadiums reduce launch aggression; high friction favors endurance in configuration scoring.

Pass the resulting launch into the same BattleMatch constructor as player input. The launch envelope matches the current coordinator input design; revisit these constants if player input ranges change.

For adaptive offline steering, install `match.SetOpponentPolicy(OpponentAI.CreateAdaptivePolicy(self, opponent, stadium, difficulty), OpponentAI.DecisionIntervalTicks(difficulty))`, where self is the slot-B top. The optional policy reads only public state, uses a deterministic 48/24/8-tick cadence (Easy/Normal/Hard at 240 Hz), and issues ordinary bounded `BattleSimulation.SetControl(1, direction)` intents. Without a policy, external controls remain untouched. Clearing the policy restores neutral slot-B input. Policy evaluations happen before authoritative physics ticks, not on rendering frames.

The strategy prioritizes arena-edge recovery, avoids incoming contacts when unstable or vulnerable, pressures weaker endurance opponents and leads moving targets on harder difficulties. Endurance builds generally conserve spin by issuing neutral input in the safe interior. Steering uses the same grounded, energy-consuming physics mechanism as player input; difficulty does not modify stats, bypass losses or directly change state. The heuristics are initial balancing values, not a proven optimal match strategy.
