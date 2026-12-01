namespace BeybladeCombat
{
    /// <summary>Local presentation only. No extra wire field or guessed timeout when a snapshot was missed.</summary>
    internal sealed class OnlineLobbyFeedback
    {
        public const string TimeoutNotice = "Launch timed out. Ready up again for a fresh round.";
        private bool _observed;
        private int _round, _guestRevision;
        private OnlineMatchPhase _phase;
        private string _notice = "";

        public string Observe(OnlineMatchPhase phase, int round, int guestRevision, bool guestPresent)
        {
            if (!_observed || _round != round || _phase != phase)
            {
                // Only a directly observed adjacent reset with the same guest selection revision
                // is evidence of timeout. A replacement guest always increments that revision.
                bool timeout = _observed && _phase == OnlineMatchPhase.Launching &&
                    phase == OnlineMatchPhase.Ready && unchecked(round - _round) == 1 &&
                    guestPresent && guestRevision == _guestRevision;
                _notice = timeout ? TimeoutNotice : "";
            }
            _observed = true;
            _phase = phase;
            _round = round;
            _guestRevision = guestRevision;
            return _notice;
        }

        public void RecordTimeout(int round, int guestRevision)
        {
            _observed = true;
            _phase = OnlineMatchPhase.Ready;
            _round = round;
            _guestRevision = guestRevision;
            _notice = TimeoutNotice;
        }
    }

    /// <summary>Pure checks shared by host request queues and their regression tests.</summary>
    internal static class OnlineLobbyRules
    {
        public static bool CanQueueReady(bool ready, int loadoutRevision, int stadiumRevision,
            int actualLoadoutRevision, int actualStadiumRevision, bool pendingSelection, bool pendingStadium)
        {
            if (loadoutRevision != actualLoadoutRevision || stadiumRevision != actualStadiumRevision) return false;
            return !ready || (!pendingSelection && !pendingStadium);
        }

        public static bool CanQueueOnce(bool alreadyAccepted, bool alreadyPending) =>
            !alreadyAccepted && !alreadyPending;
    }

    /// <summary>Local guest-side duplicate suppression, not an authoritative acknowledgement.
    /// A rejected request can be retried; round/revision changes invalidate the old intent.</summary>
    internal sealed class OnlineReadyDispatch
    {
        public const float RetrySeconds = .75f;
        private bool _pending, _requested;
        private int _round, _loadoutRevision, _stadiumRevision;
        private float _sentAt;

        public bool TryDispatch(bool requested, bool confirmed, int round, int loadoutRevision,
            int stadiumRevision, float now)
        {
            if (_pending && (_round != round || _loadoutRevision != loadoutRevision ||
                _stadiumRevision != stadiumRevision || confirmed == _requested ||
                now - _sentAt >= RetrySeconds))
                _pending = false;

            if (_pending ? requested == _requested : requested == confirmed) return false;
            _pending = true;
            _requested = requested;
            _round = round;
            _loadoutRevision = loadoutRevision;
            _stadiumRevision = stadiumRevision;
            _sentAt = now;
            return true;
        }
    }
}
