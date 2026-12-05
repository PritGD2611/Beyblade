using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        static readonly string[] AiVfxPreviewActions =
        {
            "Critical hit preview", "Grinding contact preview", "AI engagement preview"
        };

        BattleMatch _previewAiMatch;
        float _previewGrindRemaining, _previewGrindNext, _previewAiNextStatus;

        bool HandleAiVfxPreviewAction(string action)
        {
            if (!_vfxTestbedActive || !IsVfxTestbedAvailable) return false;
            switch (action)
            {
                case "Critical hit preview":
                    ResetVfxTestbedPose();
                    PlacePreviewContact();
                    _arena.PreviewImpact(Vector2.zero, .140f, false, true);
                    VfxTestbedNotice("Critical hit — isolated presentation sample.");
                    return true;
                case "Grinding contact preview":
                    ResetVfxTestbedPose();
                    PlacePreviewContact();
                    _previewGrindRemaining = 3f;
                    _previewGrindNext = 0f;
                    VfxTestbedNotice("Grinding contact — 3 second presentation sample.");
                    return true;
                case "AI engagement preview":
                    ResetVfxTestbedPose();
                    StartAiEngagementPreview();
                    return true;
                default:
                    // Leaving a preview for any of the legacy controls must stop
                    // its independent match and any ongoing contact samples.
                    if (_previewGrindRemaining > 0f || _previewAiMatch != null)
                        ResetVfxTestbedPose();
                    else ResetAiVfxPreview();
                    return false;
            }
        }

        void PlacePreviewContact()
        {
            _vfxTestbedA.Position = Vector2.left * _vfxTestbedSpecA.Radius;
            _vfxTestbedB.Position = Vector2.right * _vfxTestbedSpecB.Radius;
            _arena.Render(_vfxTestbedA, _vfxTestbedB);
        }

        void StartAiEngagementPreview()
        {
            var stadium = _vfxTestbedStadium.Spec;
            var a = OpponentAI.ChooseLaunch(_vfxTestbedSpecA, _vfxTestbedSpecB, stadium, Difficulty.Normal);
            var b = OpponentAI.ChooseLaunch(_vfxTestbedSpecB, _vfxTestbedSpecA, stadium, Difficulty.Normal);
            // Standalone in-memory match; never assign to the game's live match,
            // save a replay, grant rewards, or send network input.
            _previewAiMatch = new BattleMatch(_vfxTestbedSpecA, _vfxTestbedSpecB, stadium, a, b);
            int interval = OpponentAI.DecisionIntervalTicks(Difficulty.Normal);
            _previewAiMatch.SetSlotPolicy(0, OpponentAI.CreateMultiPolicy(0, stadium, Difficulty.Normal), interval);
            _previewAiMatch.SetSlotPolicy(1, OpponentAI.CreateMultiPolicy(1, stadium, Difficulty.Normal), interval);
            _previewAiNextStatus = 0f;
            VfxTestbedNotice("AI engagement — observing two actual Normal policies. Select another effect to stop.");
        }

        void UpdateAiVfxPreview(float dt)
        {
            if (!_vfxTestbedActive || !IsVfxTestbedAvailable) return;
            if (_previewGrindRemaining > 0f)
            {
                _previewGrindRemaining -= dt;
                _previewGrindNext -= dt;
                if (_previewGrindNext <= 0f)
                {
                    _arena.PreviewContact(Vector2.zero, .7f);
                    _previewGrindNext = 1f / 15f;
                }
                if (_previewGrindRemaining <= 0f)
                {
                    // Snapshot proximity also drives contact effects; separate the
                    // tops after the timed sample so the emitter can actually fade.
                    ResetVfxTestbedPose();
                    var tuning = BattleTuning.Current;
                    float separation = ((_vfxTestbedSpecA.Radius + _vfxTestbedSpecB.Radius) *
                        tuning.ContactVisualRadiusMultiplier + tuning.ContactReleaseMargin + .01f) * .5f;
                    _vfxTestbedA.Position = Vector2.left * separation;
                    _vfxTestbedB.Position = Vector2.right * separation;
                    VfxTestbedNotice("Grinding contact preview complete.");
                }
            }

            if (_previewAiMatch == null) return;
            var match = _previewAiMatch;
            match.Step(dt);
            _vfxTestbedA = match.Simulation.GetState(0);
            _vfxTestbedB = match.Simulation.GetState(1);
            bool previewComplete = match.Finished || match.Simulation.Elapsed >= 30f;
            _previewAiNextStatus -= dt;
            if (_previewAiNextStatus <= 0f || previewComplete)
            {
                _previewAiNextStatus = .2f;
                VfxTestbedNotice($"AI A: {PreviewAiState(match.Simulation, 0)} • AI B: {PreviewAiState(match.Simulation, 1)}" +
                    $"\n{match.Simulation.Elapsed:F1}s • {(_vfxTestbedA.Rpm):F0} / {(_vfxTestbedB.Rpm):F0} RPM" +
                    (match.Finished ? "\nPreview ended: " + match.Reason :
                        previewComplete ? "\n30-second preview complete." : ""));
            }
            if (previewComplete) _previewAiMatch = null;
        }

        static string PreviewAiState(BattleSimulation simulation, int slot)
        {
            if (!OpponentAI.TryGetEngagementState(simulation, slot, out var state, out int target))
                return "Waiting for policy";
            return target >= 0 ? $"{state} → {target + 1}" : state.ToString();
        }

        void ResetAiVfxPreview()
        {
            _previewAiMatch = null;
            _previewGrindRemaining = _previewGrindNext = _previewAiNextStatus = 0f;
        }
    }
}
