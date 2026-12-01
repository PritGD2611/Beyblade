using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>A recorded authoritative state; no simulation is required to play it back.</summary>
    [Serializable]
    public struct MatchSnapshot
    {
        public float Time;
        public TopState A, B;
        public FinishReason Reason;
        public int Winner;
    }

    /// <summary>Authoritative collision at the simulation tick, including wall contacts (B = -1).</summary>
    [Serializable]
    public struct ReplayCollisionEvent
    {
        public float Time, Impulse;
        public Vector2 Point;
        public int A, B;

        public Impact Impact => new Impact { Point = Point, Impulse = Impulse, A = A, B = B };

        internal bool IsValid(float duration) =>
            Time > 0f && Time <= duration &&
            Impulse >= 0f && Impulse <= 10000f &&
            Point.x >= -1000f && Point.x <= 1000f &&
            Point.y >= -1000f && Point.y <= 1000f &&
            (A == 0 || A == 1) && (B == -1 || B == 1 - A);
    }

    /// <summary>Read-only inspection of recorded evidence, not a rerun of the physics.
    /// Counts and peak cover the recorded prefix through Snapshot.Time.</summary>
    public struct ReplayInspection
    {
        public MatchSnapshot Snapshot;
        public float SampleBeforeTime, SampleAfterTime;
        public bool IsExactSample, HasVerticalState, HasCollisionTrack, ContactsLowerBound, HasLastImpact;
        public int TopContacts, WallContacts;
        public float PeakImpulse;
        // Last RECORDED contact; after truncation this may not be the most recent actual contact.
        public ReplayCollisionEvent LastImpact;
    }

    /// <summary>Bounded, time-ordered snapshots and collision events; returned values are copies.</summary>
    public sealed class MatchReplay
    {
        public const int Capacity = 1024;
        public const int CollisionCapacity = 2048;
        public const float DefaultSampleInterval = 0.1f;

        private readonly List<MatchSnapshot> frames = new List<MatchSnapshot>(Capacity);
        private readonly List<ReplayCollisionEvent> collisions = new List<ReplayCollisionEvent>();
        private readonly double sampleInterval;
        private double nextSample;
        private MatchReport? measuredReport;

        public int Count => frames.Count;
        public float Duration => frames.Count == 0 ? 0f : frames[frames.Count - 1].Time;
        public MatchSnapshot this[int index] => frames[index];
        public int CollisionCount => collisions.Count;
        public bool CollisionsTruncated { get; private set; }
        /// <summary>False for legacy recordings that predate vertical state and control expenditure.</summary>
        public bool HasVerticalState { get; }
        /// <summary>False when contact history is absent or its legacy provenance is unknown.</summary>
        public bool HasCollisionTrack { get; }
        public bool HasMeasuredReport => measuredReport.HasValue;

        internal MatchReplay(MatchSnapshot[] recorded) : this(recorded, null, false) { }

        internal MatchReplay(MatchSnapshot[] recorded, ReplayCollisionEvent[] recordedCollisions, bool truncated)
            : this(recorded, recordedCollisions, truncated, true) { }

        internal MatchReplay(MatchSnapshot[] recorded, ReplayCollisionEvent[] recordedCollisions, bool truncated,
            bool hasVerticalState)
            : this(recorded, recordedCollisions, truncated, hasVerticalState, true) { }

        internal MatchReplay(MatchSnapshot[] recorded, ReplayCollisionEvent[] recordedCollisions, bool truncated,
            bool hasVerticalState, bool hasCollisionTrack)
        {
            if (recorded == null || recorded.Length == 0 || recorded.Length > Capacity)
                throw new ArgumentException("Invalid recorded frames.", nameof(recorded));
            frames.AddRange(recorded);
            if (recordedCollisions != null)
            {
                if (recordedCollisions.Length > CollisionCapacity)
                    throw new ArgumentException("Too many collision events.", nameof(recordedCollisions));
                float previous = 0f;
                foreach (var collision in recordedCollisions)
                {
                    if (!collision.IsValid(Duration) || collision.Time < previous)
                        throw new ArgumentException("Invalid collision event.", nameof(recordedCollisions));
                    collisions.Add(collision);
                    previous = collision.Time;
                }
            }
            if (truncated && collisions.Count != CollisionCapacity)
                throw new ArgumentException("Invalid collision truncation flag.", nameof(truncated));
            if (!hasCollisionTrack && (collisions.Count != 0 || truncated))
                throw new ArgumentException("Unavailable collision track cannot contain events.", nameof(hasCollisionTrack));
            CollisionsTruncated = truncated;
            HasVerticalState = hasVerticalState;
            HasCollisionTrack = hasCollisionTrack;
            sampleInterval = DefaultSampleInterval;
            nextSample = double.PositiveInfinity;
        }

        public MatchSnapshot[] ToArray() => frames.ToArray();

        public ReplayCollisionEvent GetCollision(int index) => collisions[index];
        public ReplayCollisionEvent[] ToCollisionArray() => collisions.ToArray();

        /// <summary>Only completed authoritative match measurements, never estimates from sampled frames.</summary>
        public bool TryGetMeasuredReport(out MatchReport report)
        {
            report = measuredReport.GetValueOrDefault();
            return measuredReport.HasValue;
        }

        internal void AttachMeasuredReport(MatchReport report)
        {
            if (measuredReport.HasValue) throw new InvalidOperationException("Measured report is already attached.");
            var terminal = frames[frames.Count - 1];
            if (terminal.Reason == FinishReason.None || report.Reason != terminal.Reason ||
                report.Winner != terminal.Winner || report.Duration != terminal.Time)
                throw new ArgumentException("Measured report does not match the terminal frame.", nameof(report));
            measuredReport = report;
        }

        /// <summary>Clamps to recorded time. Interpolated state is not an exact physics tick.
        /// Contact statistics are unavailable for absent legacy tracks, and lower bounds after truncation.</summary>
        public ReplayInspection InspectAt(float seconds)
        {
            if (float.IsNaN(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            float time = Mathf.Clamp(seconds, 0f, Duration);
            int index = FloorIndex(time);
            bool exact = frames[index].Time == time;
            var result = new ReplayInspection
            {
                Snapshot = SampleAt(time),
                SampleBeforeTime = frames[index].Time,
                SampleAfterTime = exact ? frames[index].Time : frames[Math.Min(index + 1, frames.Count - 1)].Time,
                IsExactSample = exact, HasVerticalState = HasVerticalState, HasCollisionTrack = HasCollisionTrack
            };
            if (!HasCollisionTrack) return result;
            int end = UpperCollisionIndex(time);
            for (int i = 0; i < end; i++)
            {
                var contact = collisions[i];
                if (contact.B == -1) result.WallContacts++; else result.TopContacts++;
                result.PeakImpulse = Mathf.Max(result.PeakImpulse, contact.Impulse);
            }
            result.HasLastImpact = end > 0;
            if (result.HasLastImpact) result.LastImpact = collisions[end - 1];
            // Dropped events may share the last retained timestamp.
            result.ContactsLowerBound = CollisionsTruncated && collisions.Count > 0 &&
                time >= collisions[collisions.Count - 1].Time;
            return result;
        }

        /// <summary>Explains the recorded terminal rule, not an inferred collision or energy-loss cause.</summary>
        public string ExplainFinish()
        {
            var terminal = frames[frames.Count - 1];
            if (terminal.Reason == FinishReason.None) return "No terminal outcome is recorded.";
            if (terminal.Reason == FinishReason.Draw)
            {
                if (Eliminated(terminal.A) && Eliminated(terminal.B))
                    return "Both tops were eliminated on the terminal tick; the result is a draw.";
                return FormattableString.Invariant($"Time limit: remaining RPM differs by {Mathf.Abs(terminal.A.Rpm - terminal.B.Rpm):F1}, within the {BattleMatch.TimeoutTieRpm:F0} RPM draw margin.");
            }
            if (terminal.Reason == FinishReason.Timeout)
                return FormattableString.Invariant($"Time limit: top {(terminal.Winner == 0 ? "A" : "B")} has greater remaining RPM (A {terminal.A.Rpm:F1}, B {terminal.B.Rpm:F1}).");
            string loser = terminal.Winner == 0 ? "B" : "A";
            TopState losingState = terminal.Winner == 0 ? terminal.B : terminal.A;
            switch (terminal.Reason)
            {
                case FinishReason.Burst: return FormattableString.Invariant($"Top {loser} has the recorded burst flag (terminal burst stress {losingState.BurstStress:P0}); burst elimination.");
                case FinishReason.RingOut: return FormattableString.Invariant($"Top {loser} has the recorded out-of-arena flag (terminal distance from centre {losingState.Position.magnitude:F3} m); ring-out elimination.");
                case FinishReason.SpinOut: return FormattableString.Invariant($"Top {loser} reached the stopping threshold ({BattleMatch.SpinOutRpm:F0} RPM or less); terminal RPM {losingState.Rpm:F1}, spin-out elimination.");
                default: return "Recorded terminal outcome.";
            }
        }

        private static bool Eliminated(TopState state) =>
            state.Burst || state.Out || state.Rpm <= BattleMatch.SpinOutRpm;

        /// <summary>Returns events in (fromExclusive, toInclusive], in recorded order including equal-time events.</summary>
        public ReplayCollisionEvent[] GetCollisions(float fromExclusive, float toInclusive)
        {
            if (float.IsNaN(fromExclusive) || float.IsNaN(toInclusive))
                throw new ArgumentOutOfRangeException(nameof(toInclusive));
            if (toInclusive <= fromExclusive) return Array.Empty<ReplayCollisionEvent>();
            int start = UpperCollisionIndex(fromExclusive);
            int end = UpperCollisionIndex(toInclusive);
            if (start == end) return Array.Empty<ReplayCollisionEvent>();
            var result = new ReplayCollisionEvent[end - start];
            collisions.CopyTo(start, result, 0, result.Length);
            return result;
        }

        public ReplayCollisionCursor CreateCollisionCursor(float startTime = 0f) =>
            new ReplayCollisionCursor(this, startTime);

        internal void RecordCollision(float time, Impact impact)
        {
            if (!HasCollisionTrack) return;
            var collision = new ReplayCollisionEvent
            {
                Time = time, Point = impact.Point, Impulse = impact.Impulse, A = impact.A, B = impact.B
            };
            if (!collision.IsValid(float.MaxValue) ||
                (collisions.Count > 0 && time < collisions[collisions.Count - 1].Time)) return;
            if (collisions.Count == CollisionCapacity)
            {
                CollisionsTruncated = true;
                return;
            }
            collisions.Add(collision);
        }

        private int UpperCollisionIndex(float seconds)
        {
            int low = 0, high = collisions.Count;
            while (low < high)
            {
                int mid = low + (high - low) / 2;
                if (collisions[mid].Time <= seconds) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        internal MatchReplay(float maxDuration, MatchSnapshot initial)
        {
            // Reserve room for the initial frame and an exact final frame, even for longer custom matches.
            sampleInterval = Math.Max(DefaultSampleInterval, (double)maxDuration / (Capacity - 2));
            nextSample = sampleInterval;
            frames.Add(initial);
            HasVerticalState = true;
            HasCollisionTrack = true;
        }

        internal void Record(MatchSnapshot frame, bool force)
        {
            if (!force && frame.Time < nextSample) return;
            int last = frames.Count - 1;
            if (frame.Time <= frames[last].Time)
            {
                if (force) frames[last] = frame;
                return;
            }

            if (frames.Count < Capacity) frames.Add(frame);
            else frames[last] = frame;

            // Keep a consistent sampling schedule, including when a step crosses a sample boundary.
            nextSample = (Math.Floor(frame.Time / sampleInterval) + 1) * sampleInterval;
        }

        /// <summary>Returns the last recorded state at or before time; clamps to the replay endpoints.</summary>
        public MatchSnapshot SampleRecordedAt(float seconds) => frames[FloorIndex(seconds)];

        /// <summary>Interpolates continuous fields; discrete flags and results change only at recorded timestamps.
        /// Rotation uses the shortest arc; spins faster than the sample rate can alias visually.</summary>
        public MatchSnapshot SampleAt(float seconds)
        {
            int index = FloorIndex(seconds);
            MatchSnapshot from = frames[index];
            if (seconds <= from.Time || index == frames.Count - 1) return from;
            MatchSnapshot to = frames[index + 1];
            float alpha = Mathf.Clamp01((seconds - from.Time) / (to.Time - from.Time));
            from.Time = seconds;
            from.A = Interpolate(from.A, to.A, alpha);
            from.B = Interpolate(from.B, to.B, alpha);
            return from;
        }

        private static TopState Interpolate(TopState a, TopState b, float alpha)
        {
            a.Position = Vector2.Lerp(a.Position, b.Position, alpha);
            a.Velocity = Vector2.Lerp(a.Velocity, b.Velocity, alpha);
            a.Rpm = Mathf.Lerp(a.Rpm, b.Rpm, alpha);
            a.AngularMomentum = Mathf.Lerp(a.AngularMomentum, b.AngularMomentum, alpha);
            a.Energy = Mathf.Lerp(a.Energy, b.Energy, alpha);
            a.Stability = Mathf.Lerp(a.Stability, b.Stability, alpha);
            a.Wobble = Mathf.Lerp(a.Wobble, b.Wobble, alpha);
            a.BurstStress = Mathf.Lerp(a.BurstStress, b.BurstStress, alpha);
            a.Rotation = Mathf.Repeat(Mathf.LerpAngle(a.Rotation, b.Rotation, alpha), 360f);
            a.ScrapingTime = Mathf.Lerp(a.ScrapingTime, b.ScrapingTime, alpha);
            a.Height = Mathf.Lerp(a.Height, b.Height, alpha);
            a.VerticalVelocity = Mathf.Lerp(a.VerticalVelocity, b.VerticalVelocity, alpha);
            a.GyroSupport = Mathf.Lerp(a.GyroSupport, b.GyroSupport, alpha);
            a.ControlEnergySpent = Mathf.Lerp(a.ControlEnergySpent, b.ControlEnergySpent, alpha);
            // Grounded, LandingCount and most-recent LandingImpulse are discrete observations.
            // Keep the lower sample until the next recorded timestamp, like Burst/Out.
            return a;
        }

        private int FloorIndex(float seconds)
        {
            if (float.IsNaN(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (seconds <= 0f) return 0;
            int low = 0, high = frames.Count - 1;
            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (frames[middle].Time <= seconds) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }

    /// <summary>Per-playback event cursor. Seek is silent; advancing only emits newly crossed events.
    /// Clear transient presentation effects when seeking or restarting.</summary>
    public sealed class ReplayCollisionCursor
    {
        private readonly MatchReplay replay;
        public float Time { get; private set; }

        internal ReplayCollisionCursor(MatchReplay replay, float startTime)
        {
            this.replay = replay;
            Seek(startTime);
        }

        public void Seek(float seconds)
        {
            if (float.IsNaN(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            Time = Mathf.Clamp(seconds, 0f, replay.Duration);
        }

        public ReplayCollisionEvent[] AdvanceTo(float seconds)
        {
            float previous = Time;
            Seek(seconds);
            return replay.GetCollisions(previous, Time);
        }
    }
}
