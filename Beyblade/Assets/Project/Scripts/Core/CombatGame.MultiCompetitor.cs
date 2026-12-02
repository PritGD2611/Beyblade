using System;
using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        int _normalCompetitorCount = 4;
        TopPart[][] _offlineParts;
        SpinDirection[] _offlineDirections;
        TopSpec[] _offlineSpecs;
        Difficulty[] _offlineDifficulties;
        LaunchSignature[] _offlineLaunches;

        int OfflineCompetitorCount => _mode == MatchMode.SinglePlayer ? _normalCompetitorCount :
            _mode == MatchMode.Career ? (FixedRound != null ? FixedRound.EffectiveCompetitorCount :
                Mathf.Clamp(3 + _profile.CareerTier, 4, 8)) : 2;

        void CycleNormalCompetitorCount()
        {
            _normalCompetitorCount = _normalCompetitorCount >= 8 ? 2 : _normalCompetitorCount + 1;
        }

        // The existing fixed rival is always slot one. Other entrants use actual
        // starter catalog parts, so they receive no privileged physical stats.
        void PrepareOfflineCompetitors()
        {
            int count = OfflineCompetitorCount;
            _offlineParts = new TopPart[count][];
            _offlineDirections = new SpinDirection[count];
            _offlineSpecs = new TopSpec[count];
            _offlineDifficulties = new Difficulty[count];
            _offlineParts[0] = _selected;
            _offlineParts[1] = _opponent;
            _offlineDirections[0] = _direction;
            _offlineDirections[1] = _opponentDirection;
            Difficulty difficulty = CurrentDifficulty();
            _offlineDifficulties[0] = _offlineDifficulties[1] = difficulty;
            var blades = _catalog.PartsOf(PartKind.Blade).Where(p => p.Price == 0).ToArray();
            var cores = _catalog.PartsOf(PartKind.Ratchet).Where(p => p.Price == 0).ToArray();
            var tips = _catalog.PartsOf(PartKind.Tip).Where(p => p.Price == 0).ToArray();
            for (int slot = 2; slot < count; slot++)
            {
                // Cycle distinct physical archetypes and tip styles; deterministic
                // for a fixed catalog/round. Earlier rounds include weaker entrants.
                _offlineParts[slot] = blades.Length == 0 || cores.Length == 0 || tips.Length == 0
                    ? (TopPart[])_opponent.Clone()
                    : new[] { blades[(slot - 1) % blades.Length], cores[(slot - 2) % cores.Length],
                        tips[(slot - 2 + (slot - 2) / Mathf.Max(1, blades.Length)) % tips.Length] };
                _offlineDirections[slot] = slot % 2 == 0 ? SpinDirection.Left : SpinDirection.Right;
                _offlineDifficulties[slot] = (Difficulty)Mathf.Max((int)Difficulty.Easy,
                    (int)difficulty - (slot % 3 == 0 ? 1 : 0));
            }
            for (int slot = 0; slot < count; slot++)
                _offlineSpecs[slot] = Spec(_offlineParts[slot], _offlineDirections[slot]);
        }

        BattleMatch CreateOfflineMatch(LaunchSignature playerLaunch)
        {
            PrepareOfflineCompetitors();
            int count = _offlineSpecs.Length;
            _offlineLaunches = new LaunchSignature[count];
            _offlineLaunches[0] = playerLaunch;
            for (int slot = 1; slot < count; slot++)
            {
                int rival = count == 2 ? 0 : (slot + 1) % count;
                _offlineLaunches[slot] = OpponentAI.ChooseLaunch(_offlineSpecs[slot], _offlineSpecs[rival],
                    _stadium.Spec, _offlineDifficulties[slot]);
            }
            _launchB = _offlineLaunches[1];
            BattleMatch match;
            if (count == 2)
            {
                match = new BattleMatch(_offlineSpecs[0], _offlineSpecs[1], _stadium.Spec, playerLaunch, _launchB);
                match.SetOpponentPolicy(OpponentAI.CreateAdaptivePolicy(_offlineSpecs[1], _offlineSpecs[0],
                    _stadium.Spec, _offlineDifficulties[1]), OpponentAI.DecisionIntervalTicks(_offlineDifficulties[1]));
                return match;
            }
            match = new BattleMatch(_offlineSpecs, _stadium.Spec, _offlineLaunches);
            for (int slot = 1; slot < count; slot++)
                match.SetSlotPolicy(slot, OpponentAI.CreateMultiPolicy(slot, _stadium.Spec, _offlineDifficulties[slot]),
                    OpponentAI.DecisionIntervalTicks(_offlineDifficulties[slot]));
            return match;
        }
    }
}
