using System.Linq;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        void AddCareerSetupBrief()
        {
            var round = FixedRound;
            string title = _encounter != null ? _encounter.Name : round != null ? round.Name : "Circuit loadout";
            string rival = round == null ? "Adaptive rival selection" : _catalog.Parts.FirstOrDefault(p => p && p.Id == round.OpponentId)?.DisplayName ?? round.OpponentId;
            _hud.ShowCareerBrief(title, $"TIER {_profile.CareerTier}  /  {CurrentDifficulty()}  •  {rival}\n{_stadium.DisplayName}  •  {_profile.Balance:N0} SUPI available");
        }

        void AddCareerIntroShowcase()
        {
            _preview.SetPreviewAspect(.85f);
            _hud.ShowPreview(_preview.ShowParts(_opponent), "RIVAL REVEAL / LIVE 3D");
            string encounter = _encounter != null ? _encounter.Name : FixedRound != null ? FixedRound.Name : "Circuit battle";
            _hud.ShowCareerRivalIntro(_opponent[0].DisplayName, $"{encounter}  /  {CurrentDifficulty()}",
                $"{_opponent[1].DisplayName} / {_opponent[2].DisplayName}", $"{_opponentDirection} spin / {_stadium.DisplayName}");
            _audio.CareerCue(false);
        }
    }
}
