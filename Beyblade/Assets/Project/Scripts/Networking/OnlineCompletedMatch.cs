using System;
using System.Collections.Generic;

namespace BeybladeCombat
{
    /// <summary>Local host completion captured before any rematch or replacement can change the selections.
    /// Treat Match as read-only; it is the finished authoritative simulator and recorded replay.</summary>
    public sealed class OnlineCompletedMatch
    {
        public BattleMatch Match { get; }
        public int Round { get; }
        public IReadOnlyList<OnlineLoadout> Loadouts { get; }
        public int BladeA => Loadouts[0].Blade;
        public int RatchetA => Loadouts[0].Ratchet;
        public int TipA => Loadouts[0].Tip;
        public int BladeB => Loadouts[1].Blade;
        public int RatchetB => Loadouts[1].Ratchet;
        public int TipB => Loadouts[1].Tip;
        public SpinDirection DirectionA => Loadouts[0].Direction;
        public SpinDirection DirectionB => Loadouts[1].Direction;
        public int StadiumIndex { get; }

        internal OnlineCompletedMatch(BattleMatch match, int round, int bladeA, int ratchetA, int tipA,
            SpinDirection directionA, int bladeB, int ratchetB, int tipB, SpinDirection directionB,
            int stadiumIndex)
            : this(match, round, new[] { new OnlineLoadout(bladeA, ratchetA, tipA, directionA),
                new OnlineLoadout(bladeB, ratchetB, tipB, directionB) }, stadiumIndex) { }

        internal OnlineCompletedMatch(BattleMatch match, int round, OnlineLoadout[] loadouts, int stadiumIndex)
        {
            if (match == null || !match.Finished) throw new ArgumentException("A finished host match is required.", nameof(match));
            if (loadouts == null || loadouts.Length != match.Count) throw new ArgumentException("Loadouts must match the completed roster.", nameof(loadouts));
            Match = match; Round = round;
            Loadouts = Array.AsReadOnly((OnlineLoadout[])loadouts.Clone());
            StadiumIndex = stadiumIndex;
        }
    }

    /// <summary>Bounded local handoff. A slow consumer can miss the oldest pending archive,
    /// never an authoritative result or a live simulation tick.</summary>
    internal sealed class OnlineCompletionBuffer
    {
        public const int Capacity = 4;
        private readonly Queue<OnlineCompletedMatch> _pending = new Queue<OnlineCompletedMatch>(Capacity);
        private WeakReference<BattleMatch> _lastMatch;
        public int Count => _pending.Count;
        public int Dropped { get; private set; }

        public bool Retain(OnlineCompletedMatch completed)
        {
            if (completed == null || !completed.Match.Finished) return false;
            if (_lastMatch != null && _lastMatch.TryGetTarget(out var last) &&
                ReferenceEquals(last, completed.Match)) return false;
            _lastMatch = new WeakReference<BattleMatch>(completed.Match);
            if (_pending.Count == Capacity)
            {
                _pending.Dequeue();
                if (Dropped < int.MaxValue) Dropped++;
            }
            _pending.Enqueue(completed);
            return true;
        }

        public bool TryConsume(out OnlineCompletedMatch completed)
        {
            completed = _pending.Count == 0 ? null : _pending.Dequeue();
            return completed != null;
        }
    }
}
