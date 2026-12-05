using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        ReplayLibrary _replayLibrary;
        MatchReplay _playback;
        ReplayCollisionCursor _replayCollisionCursor;
        bool _archivePlayback;
        bool _replayInspect;
        TopState[] _replayStates;
        string[] _replayNames;
        string _selectedReplayId;
        readonly Dictionary<string,string> _replayActions=new();

        ReplayTopConfiguration ReplayConfig(TopPart[] parts,SpinDirection direction,string cosmeticId="")
            =>new ReplayTopConfiguration{BladeId=parts[0].Id,RatchetId=parts[1].Id,TipId=parts[2].Id,Direction=direction,CosmeticId=cosmeticId};

        void SaveCompletedReplay()
        {
            if(_match==null||!_match.Finished||_mode==MatchMode.Online)return;
            var configurations=_offlineParts.Select((parts,i)=>ReplayConfig(parts,_offlineDirections[i],i==0?_profile.EquippedCosmetic:"")).ToArray();
            if(!_replayLibrary.SaveLocalIndexed(_matchId,_mode,_stadium.Id,configurations,_match.Replay,_offlineLaunches,_encounter?.Id))
                _notice="Replay archive unavailable: "+_replayLibrary.LastError;
        }

        void ShowReplayLibrary()
        {
            ClearPlayback();
            _arena.SetVisible(false);_audio.StopSpin();_audio.PlayMusic(false);
            _replayActions.Clear();
            var entries=_replayLibrary.List();
            var lines=new List<string>();
            for(int i=0;i<entries.Length;i++)
            {
                var e=entries[i];string result=e.Winner==0?"Victory":e.Winner>=0?"Defeat":"Draw";
                var stadium=_catalog.Stadiums.FirstOrDefault(s=>s.Id==e.StadiumId);
                string action=$"Saved replay: {i+1}. {e.Mode} • {result} • {e.Duration:F1}s";
                _replayActions[action]=e.Id;
                lines.Add($"{i+1}. {stadium?.DisplayName??e.StadiumId} | {e.CompetitorCount} competitors | {e.Reason} | {e.CreatedUtc}"+(string.IsNullOrEmpty(e.EncounterId)?"":" | "+EncounterReplayName(e.EncounterId)));
            }
            var body=entries.Length==0?"Complete an offline match or host a completed online round to save a replay automatically.":$"{entries.Length} saved matches. Choose a recording to watch or delete.\n\n"+string.Join("\n",lines);
            Show(ScreenMode.ReplayLibrary,"Replay archive",body+"\n"+(_replayLibrary.LastError??""),_replayActions.Keys.Concat(new[]{"Main menu"}).ToArray());
        }
        void SelectReplay(string action)
        {
            if(!_replayActions.TryGetValue(action,out _selectedReplayId)||!_replayLibrary.TryLoad(_selectedReplayId,out var saved))
            {ShowReplayLibrary();return;}
            var m=saved.Metadata;
            string details=saved.Replay.ExplainFinish()+"\n";
            if(saved.Replay.TryGetMeasuredReport(out var report))
            {
                details+=$"Measured full-match report: top/wall contacts {report.TopContacts}/{report.WallContacts} • peak impulse {report.PeakImpulse:F3} N·s";
                if(report.Count>2)
                    details+="\n"+string.Join("\n",Enumerable.Range(0,report.Count).Select(i=>
                    {var r=report.GetAnalytics(i);return $"Slot {i+1}: #{report.GetPlacement(i)} • {report.GetKnockouts(i)} KO • {r.TimeAlive:F1}s alive • RPM {r.PeakRpm:N0} → {r.FinalRpm:N0}";}));
                else details+=$"\nEnergy A/B {report.A.InitialEnergy:F3} → {report.A.FinalEnergy:F3} / {report.B.InitialEnergy:F3} → {report.B.FinalEnergy:F3} J\nSteering spent {report.A.ControlEnergySpent:F3}/{report.B.ControlEnergySpent:F3} J • landings {report.A.LandingCount}/{report.B.LandingCount}\nDistance {report.A.DistanceTravelled:F2}/{report.B.DistanceTravelled:F2} m • average stability {report.A.AverageStability:P0}/{report.B.AverageStability:P0}";
            }
            else
            {
                var inspection=saved.Replay.InspectAt(saved.Replay.Duration);
                details+="Full measured report unavailable in this recording. "+(inspection.HasCollisionTrack?$"Recorded top/wall contacts {inspection.TopContacts}/{inspection.WallContacts}{(inspection.ContactsLowerBound?" (lower bounds)":"")}":"Contact track unavailable.");
            }
            string context=string.IsNullOrEmpty(m.EncounterId)?"":"\nEncounter: "+EncounterReplayName(m.EncounterId);
            context+=$"\nA: {m.A.BladeId} / {m.A.RatchetId} / {m.A.TipId} ({m.A.Direction})\nB: {m.B.BladeId} / {m.B.RatchetId} / {m.B.TipId} ({m.B.Direction})";
            if(m.ExtraCompetitors!=null)
                for(int i=0;i<m.ExtraCompetitors.Length;i++)
                {
                    var c=m.ExtraCompetitors[i];
                    context+=$"\nSlot {i+3}: {c.BladeId} / {c.RatchetId} / {c.TipId} ({c.Direction})";
                }
            context+=m.HasLaunchInputs?"\nRecorded launch inputs A/B: "+LaunchInputText(m.LaunchA)+" / "+LaunchInputText(m.LaunchB):"\nExact launch inputs unavailable in this recording.";
            Show(ScreenMode.ReplayLibrary,"Saved match",$"{m.Mode} • {m.Reason} • {m.Duration:F1}s\n{m.CreatedUtc}{context}\n{m.FrameCount} recorded states\n{details}",
                "Play saved replay","Delete saved replay","Replays","Main menu");
            _hud.ShowResultsGraph(saved.Replay);
        }
        string EncounterReplayName(string id)=>CareerEncounterDefinition.Defaults().FirstOrDefault(e=>e.Id==id)?.Name??id;
        static string LaunchInputText(LaunchSignature s)=>$"{s.Rpm:F0} RPM, tilt {s.Angle:F0}°, aim {s.Aim:F0}°, quality {s.Quality:P0}";
        void PlaySavedReplay()
        {
            if(!_replayLibrary.TryLoad(_selectedReplayId,out var saved)){ShowReplayLibrary();return;}
            var m=saved.Metadata;
            var configs=new[]{m.A,m.B}.Concat(m.ExtraCompetitors??Array.Empty<ReplayTopConfiguration>()).ToArray();
            var parts=configs.Select(ResolveReplayParts).ToArray();
            var stadium=_catalog.Stadiums.FirstOrDefault(s=>s.Id==m.StadiumId);
            if(parts.Any(p=>p.Any(part=>!part))||!stadium){ShowReplayLibrary();return;}
            var cosmetic=_catalog.Cosmetics.FirstOrDefault(c=>c&&c.Id==m.A.CosmeticId);
            StartIndexedPlayback(saved.Replay,stadium,parts,cosmetic,true,configs.Select(c=>c.Direction).ToArray());
        }
        TopPart[] ResolveReplayParts(ReplayTopConfiguration c)=>new[]{c.BladeId,c.RatchetId,c.TipId}.Select(id=>_catalog.Parts.FirstOrDefault(p=>p.Id==id)).ToArray();
        void StartPlayback(MatchReplay replay,StadiumDefinition stadium,TopPart[] a,TopPart[] b,CosmeticDefinition cosmetic,bool archive,SpinDirection directionA,SpinDirection directionB)
            =>StartIndexedPlayback(replay,stadium,new[]{a,b},cosmetic,archive,new[]{directionA,directionB});

        void StartIndexedPlayback(MatchReplay replay,StadiumDefinition stadium,TopPart[][] parts,CosmeticDefinition cosmetic,bool archive,SpinDirection[] directions)
        {
            _preview.Hide();_arena.SetLocalSlot(0);_arena.SetCosmetic(cosmetic);_arena.Build(stadium,parts);_arena.SetVisible(true);
            _arena.SetSpinDirections(directions);
            _replayStates=new TopState[parts.Length];_replayNames=parts.Select(p=>p[0].DisplayName).ToArray();
            _hud.ResetIndexedTelemetry();
            _simulationDebug.Configure(Spec(parts[0],directions[0]),Spec(parts[1],directions[1]),stadium.Spec,10,_arena.DebugSurfaceHeight);
            _playback=replay;_archivePlayback=archive;_replaySpeed=1;_replayPaused=false;_replayInspect=false;_screen=ScreenMode.Replay;
            _audio.EnterReplay();
            _replayCollisionCursor=replay.CreateCollisionCursor(0f);
            RestartPlayback();
        }

        // SetVisible(false) clears the pooled effects and camera shake through the
        // existing presentation API; keep the stage available for seeks and results.
        void ClearReplayTransientEffects(bool keepArenaVisible)
        {
            _arena.SetVisible(false);
            if(keepArenaVisible)_arena.SetVisible(true);
            _audio.StopSpin();
            _audio.StopTransientEffects();
            _simulationDebug.ClearImpacts();
        }

        void SeekPlayback(float seconds)
        {
            if(_playback==null)return;
            ClearReplayTransientEffects(true);
            _replayCollisionCursor??=_playback.CreateCollisionCursor(0f);
            _replayCollisionCursor.Seek(seconds);
            _replayTime=_replayCollisionCursor.Time;
            _arena.SetCameraPhase(ArenaCameraPhase.Replay);
            _arena.SetReplayTime(_replayTime);
            var frame=_playback.SampleAt(_replayTime);
            RenderReplayFrame(frame);
        }

        void RestartPlayback()=>SeekPlayback(0f);

        // Called once per replay Update, including while paused. Render the current
        // snapshot before dispatching events so presentation uses current top positions.
        MatchSnapshot AdvancePlayback(float unscaledDeltaTime)
        {
            _audio.SetReplayPaused(_replayPaused);
            _arena.SetReplayPaused(_replayPaused);
            _replayCollisionCursor??=_playback.CreateCollisionCursor(_replayTime);
            if(_replayCollisionCursor.Time!=_replayTime)SeekPlayback(_replayTime);
            float next=_replayPaused?_replayTime:
                Mathf.Min(_playback.Duration,_replayTime+Mathf.Max(0f,unscaledDeltaTime)*_replaySpeed);
            var events=_replayCollisionCursor.AdvanceTo(next);
            _replayTime=_replayCollisionCursor.Time;
            _arena.SetReplayTime(_replayTime);
            var frame=_playback.SampleAt(_replayTime);
            RenderReplayFrame(frame);
            foreach(var collision in events)OnImpact(collision.Impact);
            return frame;
        }

        void RenderReplayFrame(MatchSnapshot frame)
        {
            for(int i=0;i<frame.Count;i++)_replayStates[i]=frame.GetState(i);
            _arena.Render(_replayStates);
        }

        string ReplayStatus(MatchSnapshot frame)
        {
            string head=$"REPLAY {_replaySpeed:F2}× {(_replayPaused?"PAUSED":"")} • {_replayTime:F2}/{_playback.Duration:F2}s";
            if(!_replayInspect)return head+"  •  "+ReplayControls();
            var data=_playback.InspectAt(_replayTime);
            var a=frame.A;var b=frame.B;
            string sampling=data.IsExactSample?"Recorded state":$"Interpolated {data.SampleBeforeTime:F2}–{data.SampleAfterTime:F2}s";
            string vertical=data.HasVerticalState?$"height {a.Height*1000:F1}/{b.Height*1000:F1} mm • gyro {a.GyroSupport:P0}/{b.GyroSupport:P0} • landings {a.LandingCount}/{b.LandingCount}":"Vertical/steering history unavailable";
            string contacts=data.HasCollisionTrack?$"Recorded top/wall {data.TopContacts}/{data.WallContacts}{(data.ContactsLowerBound?" (lower bounds)":"")} • peak {data.PeakImpulse:F3} N·s":"Contact track unavailable";
            return $"{head} • {sampling}\nEnergy {a.Energy:F3}/{b.Energy:F3} J • wobble {a.Wobble:F1}/{b.Wobble:F1}°\n{vertical}\n{contacts}";
        }

        void ClearPlayback(bool keepArenaVisible=false)
        {
            if(_playback!=null||_replayCollisionCursor!=null){ClearReplayTransientEffects(keepArenaVisible);_audio.ExitReplay();}
            _playback=null;_replayCollisionCursor=null;_archivePlayback=false;_replayInspect=false;_replayTime=0f;
        }

        void EndReplay()
        {
            _simulationDebug.SetVisible(false);
            if(_archivePlayback)ShowReplayLibrary();
            else
            {
                // Returning early to Results should show the actual terminal pose,
                // without playing every collision between the current and final times.
                if(_playback!=null)SeekPlayback(_playback.Duration);
                ClearPlayback(true);
                Results();
            }
        }
        void ConfirmDeleteReplay()=>Show(ScreenMode.ReplayLibrary,"Delete this recording?","This removes only the selected saved replay. Match history and rewards are unaffected.","Confirm replay deletion","Replays","Main menu");
        void DeleteReplay(){if(!string.IsNullOrEmpty(_selectedReplayId))_replayLibrary.Delete(_selectedReplayId);ShowReplayLibrary();}
    }
}
