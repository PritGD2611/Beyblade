using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        CareerEncounterDefinition _encounter,_inspectedEncounter;
        TournamentRoundDefinition FixedRound=>_encounter?.Round??_tournamentRound;
        bool _encounterCommitted,_encounterNewClear,_encounterObjective;

        string EncounterStatus(CareerEncounterDefinition e)=>_profile.HasClearedEncounter(e.Id)?"CLEARED • repeatable":_profile.CareerTier<e.MinimumTier?$"Locked until tier {e.MinimumTier}":"Available";
        StadiumDefinition EncounterArena(CareerEncounterDefinition e)=>_catalog.Stadiums.FirstOrDefault(s=>s&&s.Id==e.Round.StadiumId);
        TopPart[] EncounterParts(CareerEncounterDefinition e)=>new[]{e.Round.OpponentId,e.Round.OpponentRatchetId,e.Round.OpponentTipId}.Select(id=>_catalog.Parts.FirstOrDefault(p=>p&&p.Id==id)).ToArray();
        void Encounters()
        {
            _encounter=null;_inspectedEncounter=null;
            _tournamentRound=null;_tournamentRunId=null;
            _arena.SetVisible(false);_audio.StopTransientEffects();_audio.PlayMusic(false);
            var definitions=CareerEncounterDefinition.Defaults();
            Show(ScreenMode.Career,"Career encounters",
                "Optional fixed rivals. Clear the measured goal once for a bonus; repeat for ordinary career rewards. Cup runs are independent.\n\n"+
                string.Join("\n\n",definitions.Select(e=>$"{e.Name} • {EncounterStatus(e)}\n{EncounterArena(e)?.DisplayName??e.Round.StadiumId} • {e.Round.Difficulty} • {e.ObjectiveDescription}")),
                definitions.Select(e=>"Inspect encounter: "+e.Name).Concat(new[]{"Career","Main menu"}).ToArray());
        }
        void InspectEncounter(CareerEncounterDefinition e)
        {
            _inspectedEncounter=e;
            var arena=EncounterArena(e);var parts=EncounterParts(e);
            bool content=arena&&parts.All(p=>p);
            Show(ScreenMode.Career,e.Name,
                $"{EncounterStatus(e)} • Tier {e.MinimumTier}\n{arena?.DisplayName??e.Round.StadiumId} • {e.Round.Difficulty}\nRival: {string.Join(" / ",parts.Select(p=>p?p.DisplayName:"Unavailable"))} ({e.Round.RivalDirection})\n{e.Round.Brief}\n\n{e.ObjectiveDescription}\nFirst clear: +{e.RewardCoins} SUPI / {e.RewardExperience} XP. Repeat victories earn ordinary rewards only.\n"+(arena?$"Arena bank {arena.Spec.Banking:F0}° • grip {arena.Spec.Friction:F2}":""),
                "Start encounter","Encounters","Career","Main menu");
            _hud.PinPrimaryActions(1);
            if(content){_preview.SetPreviewAspect(1.25f);_hud.ShowPreview(_preview.ShowParts(parts),"RIVAL EQUIPMENT / LIVE 3D");}
            _hud.SetMenuActionAvailability("Start encounter",content&&!_profile.IsReadOnly&&_profile.CareerTier>=e.MinimumTier,!content?"Encounter content unavailable.":_profile.IsReadOnly?"Profile is read-only.":$"Requires career tier {e.MinimumTier}.");
        }
        bool HandleEncounterAction(string action)
        {
            if(action=="Encounters"){Encounters();return true;}
            if(action.StartsWith("Inspect encounter: "))
            {
                var e=CareerEncounterDefinition.Defaults().FirstOrDefault(d=>action=="Inspect encounter: "+d.Name);
                if(e!=null)InspectEncounter(e);
                return true;
            }
            if(action=="Start encounter")
            {
                var e=_inspectedEncounter;
                if(e==null||_profile.IsReadOnly||_profile.CareerTier<e.MinimumTier||!EncounterArena(e)||EncounterParts(e).Any(p=>!p))return true;
                _encounter=e;_tournamentRound=null;_tournamentRunId=null;_mode=MatchMode.Career;_stadium=EncounterArena(e);
                Configuration();return true;
            }
            if(action=="Encounter battle"){if(_encounter!=null&&_screen==ScreenMode.Configuration)Intro();return true;}
            return false;
        }
        void RecordEncounterResult()
        {
            _encounterNewClear=false;
            _encounterObjective=ProfileService.EncounterObjectiveMet(_encounter.Id,_launch.Quality,_match.Report,_stadium.Id);
            _encounterCommitted=_match.Winner>=0&&_profile.RecordEncounterMatch(_encounter.Id,_matchId,_launch.Quality,_match.Report,_stadium.Id,out _encounterNewClear);
        }
        string EncounterResultText()
        {
            var r=_match.Report;
            string status=_match.Winner<0?"Draw — no progression reward.":!_encounterCommitted?"Result could not be saved.":_encounterNewClear?"First clear bonus earned.":_encounterObjective?"Goal met again — ordinary reward only.":_match.Winner==0?"Victory, objective missed — ordinary reward only.":"Defeat — ordinary reward only.";
            return $"{_encounter.Name}: {status}\n{_encounter.ObjectiveDescription}\nMeasured: {r.A.TopContacts} top contacts • {r.Duration:F1}s • launch {_launch.Quality:P0} • {r.A.FinalRpm:F0} RPM • steering {r.A.ControlEnergySpent:F4} J";
        }
    }
}
