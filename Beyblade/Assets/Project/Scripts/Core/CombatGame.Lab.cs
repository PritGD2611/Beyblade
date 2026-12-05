using System;
using System.Linq;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        // The laboratory has its own match and loadouts. It never grants rewards,
        // equips inventory, changes career state, or records a competitive replay.
        BattleMatch _labMatch;
        TopPart[] _labA, _labB;
        StadiumDefinition _labStadium;
        SpinDirection _labDirection=SpinDirection.Right;
        SpinDirection _labRivalDirection=SpinDirection.Right;
        float _labRpm=7000f,_labRivalRpm=7000f,_labTilt=8f,_labAim;
        float _labRivalTilt=8f,_labRivalAim;
        float _labQuality=.85f,_labRivalQuality=.85f;
        int _labSpawn,_labPresetSlot;
        string _labPresetNotice="";
        bool _labPaused;
        float _labAccumulator;
        LabExperiment _labExperiment;
        LabObservation _labObservation,_labBaseline;
        LabComparison _labComparison;
        static readonly string[] LabRunningActions={"Lab pause","Lab restart","Lab setup","Main menu"};
        static readonly string[] LabPausedActions={"Lab resume","Lab step","Lab +1s","Lab report","Lab restart","Lab setup","Main menu"};
        static readonly string[] LabFinishedActions={"Lab report","Lab restart","Lab setup","Main menu"};
        static readonly string[] LabSpawnNames={"Opposite lanes","Close contact","Offset approach"};

        void OpenLab()
        {
            if(_labA==null)ResetLabInputs();
            LabSetup();
        }

        void ResetLabInputs()
        {
            _labA=(TopPart[])_selected.Clone();_labB=(TopPart[])_opponent.Clone();
            _labStadium=_stadium;_labDirection=SpinDirection.Right;_labRivalDirection=SpinDirection.Right;
            _labRpm=_labRivalRpm=BattleTuning.Current.ReferenceRpm;_labTilt=_labRivalTilt=8f;_labAim=_labRivalAim=0f;
            _labQuality=_labRivalQuality=.85f;_labSpawn=0;
        }

        LabPreset CaptureLabPreset()=>new LabPreset
        {
            BladeA=_labA[0].Id,RatchetA=_labA[1].Id,TipA=_labA[2].Id,
            BladeB=_labB[0].Id,RatchetB=_labB[1].Id,TipB=_labB[2].Id,StadiumId=_labStadium.Id,
            DirectionA=_labDirection,DirectionB=_labRivalDirection,RpmA=_labRpm,RpmB=_labRivalRpm,
            TiltA=_labTilt,TiltB=_labRivalTilt,AimA=_labAim,AimB=_labRivalAim,
            QualityA=_labQuality,QualityB=_labRivalQuality,Spawn=_labSpawn
        };

        void ApplyLabPreset(LabPreset preset)
        {
            TopPart[] parts(string blade,string ratchet,string tip)=>new[]{blade,ratchet,tip}.Select(id=>_catalog.Parts.First(p=>p&&p.Id==id)).ToArray();
            _labA=parts(preset.BladeA,preset.RatchetA,preset.TipA);_labB=parts(preset.BladeB,preset.RatchetB,preset.TipB);
            _labStadium=_catalog.Stadiums.First(s=>s&&s.Id==preset.StadiumId);
            _labDirection=preset.DirectionA;_labRivalDirection=preset.DirectionB;
            _labRpm=preset.RpmA;_labRivalRpm=preset.RpmB;_labTilt=preset.TiltA;_labRivalTilt=preset.TiltB;
            _labAim=preset.AimA;_labRivalAim=preset.AimB;_labQuality=preset.QualityA;_labRivalQuality=preset.QualityB;
            _labSpawn=preset.Spawn;
        }

        void StopLab()
        {
            if(_labMatch!=null)_labMatch.Simulation.Collided-=OnImpact;
            _labMatch=null;_labAccumulator=0;_labExperiment=null;_labObservation=null;_labComparison=null;
        }

        void LabSetup()
        {
            StopLab();_arena.SetVisible(false);_audio.StopSpin();
            _audio.StopTransientEffects();_audio.PlayMusic(false);_simulationDebug.SetVisible(false);
            var a=Spec(_labA,_labDirection);var b=Spec(_labB,_labRivalDirection);
            var saved=_profile.GetLabPreset(_labPresetSlot,_catalog);
            Show(ScreenMode.LabSetup,"Simulation laboratory",
                $"Experiment with the published catalog without purchasing or equipping parts. No rewards or career changes.\n"+
                $"Preset slot {_labPresetSlot+1}/3: {(saved==null?"Empty":"Saved")} • Save replaces this slot; Load restores it.\n{_labPresetNotice}\n"+
                $"A: {string.Join(" / ",_labA.Select(p=>p.DisplayName))} ({_labDirection})\n"+
                $"B: {string.Join(" / ",_labB.Select(p=>p.DisplayName))} ({_labRivalDirection})\n"+
                $"Arena: {_labStadium.DisplayName} | Spawn: {LabSpawnNames[_labSpawn]}\n"+
                $"A launch: {_labRpm:F0} RPM | quality {_labQuality:P0} | tilt {_labTilt:F0}° | aim {_labAim:F0}°\n"+
                $"B launch: {_labRivalRpm:F0} RPM | quality {_labRivalQuality:P0} | tilt {_labRivalTilt:F0}° | aim {_labRivalAim:F0}°\n"+
                $"Mass A/B: {a.Mass*1000:F1}/{b.Mass*1000:F1} g • grip {a.Grip:F2}/{b.Grip:F2}\n"+
                "Launch values are explicit lab inputs; pause and advance a single physics tick to inspect causes. Pin a lab report for session-only comparison with a new experiment."+
                (_labBaseline==null?"":$"\nPinned baseline: {_labBaseline.Elapsed:F4}s, tick {_labBaseline.Tick}."),
                "Run lab","Inspect initial pose","Cycle preset slot","Save lab preset","Load lab preset","Reset lab inputs",
                "Cycle lab arena","Cycle lab blade","Cycle lab ratchet","Cycle lab tip",
                "Cycle lab opponent","Cycle rival ratchet","Cycle rival tip","Toggle lab spin","Toggle rival spin",
                "Lab RPM +","Lab RPM -","Rival RPM +","Rival RPM -","Lab tilt +","Lab tilt -",
                "Rival tilt +","Rival tilt -","Lab aim +","Lab aim -","Rival aim +","Rival aim -",
                "Cycle lab quality","Cycle rival quality","Cycle lab spawns","Main menu");
            _hud.ShowPreview(_preview.ShowParts(_labA),"LAB TOP A");
            _hud.PinPrimaryActions(2);
            _hud.SetMenuActionAvailability("Load lab preset",saved!=null,"Save a preset in this slot first.");
            _hud.SetMenuActionAvailability("Save lab preset",!_profile.IsReadOnly,"Profile is read-only.");
            LabRangeActions("Lab RPM",_labRpm,650,BattleTuning.Current.MaxLaunchRpm);
            LabRangeActions("Rival RPM",_labRivalRpm,650,BattleTuning.Current.MaxLaunchRpm);
            LabRangeActions("Lab tilt",_labTilt,0,25);
            LabRangeActions("Rival tilt",_labRivalTilt,0,25);
            LabRangeActions("Lab aim",_labAim,-45,45);
            LabRangeActions("Rival aim",_labRivalAim,-45,45);
            _hud.EnableLabNavigation();
        }

        void LabRangeActions(string label,float value,float minimum,float maximum)
        {
            _hud.SetMenuActionAvailability(label+" +",value<maximum,"Maximum reached.");
            _hud.SetMenuActionAvailability(label+" -",value>minimum,"Minimum reached.");
        }

        void CycleLabPart(TopPart[] parts,int index)
        {
            var choices=_catalog.PartsOf((PartKind)index);
            parts[index]=choices[(Array.IndexOf(choices,parts[index])+1)%choices.Length];
        }

        bool HandleLabAction(string action)
        {
            switch(action)
            {
                case "Simulation lab":OpenLab();return true;
                case "Lab setup":if(_labA!=null)LabSetup();return true;
                case "Run lab":case "Lab restart":if(_labA!=null)RunLab();return true;
                case "Inspect initial pose":if(_labA!=null)RunLab(true);return true;
                case "Lab pause":if(_labMatch!=null){_labPaused=true;_labAccumulator=0;_arena.SetPresentationPaused(true);_audio.SetLabPaused(true,_labMatch.Simulation.A,_labMatch.Simulation.B);}return true;
                case "Lab resume":if(_labMatch!=null&&!_labMatch.Finished){_labPaused=false;_labAccumulator=0;_arena.SetPresentationPaused(false);_audio.SetLabPaused(false,_labMatch.Simulation.A,_labMatch.Simulation.B);}return true;
                case "Lab step":
                    if(_labMatch!=null&&_labPaused&&!_labMatch.Finished)
                    {
                        _labMatch.Simulation.SetControl(0,_input.BattleDirection);
                        _simulationDebug.MeasureStep(_labMatch,BattleSimulation.FixedDelta);
                    }
                    return true;
                case "Lab +1s":
                    if(_screen==ScreenMode.LabRunning&&_labMatch!=null&&_labPaused&&!_labMatch.Finished)
                    {
                        _labMatch.Simulation.SetControl(0,Vector2.zero);
                        for(int i=0;i<240&&!_labMatch.Finished;i++)_simulationDebug.MeasureStep(_labMatch,BattleSimulation.FixedDelta);
                        UpdateLab(false);
                    }
                    return true;
                case "Lab report":
                    if(_labMatch!=null&&(_labPaused||_labMatch.Finished)){_labPaused=true;_labAccumulator=0;_audio.SetLabPaused(true,_labMatch.Simulation.A,_labMatch.Simulation.B);ShowLabReport();}
                    return true;
                case "Pin baseline":
                    if(_screen==ScreenMode.LabReport&&_labObservation!=null){_labBaseline=_labObservation;ShowLabReport();_hud.RestoreMenuActionFocus(action);}return true;
                case "Clear baseline":
                    if(_screen==ScreenMode.LabReport){_labBaseline=null;ShowLabReport();_hud.RestoreMenuActionFocus("Pin baseline");}return true;
                case "Return to lab":
                    if(_screen==ScreenMode.LabReport&&_labMatch!=null){_screen=ScreenMode.LabRunning;_labPaused=true;_labAccumulator=0;_arena.SetVisible(true);_simulationDebug.SetVisible(true);UpdateLab(false);}return true;
            }
            if(_screen!=ScreenMode.LabSetup)return false;
            _labPresetNotice="";
            switch(action)
            {
                case "Cycle preset slot":_labPresetSlot=(_labPresetSlot+1)%3;break;
                case "Save lab preset":
                    _labPresetNotice=_profile.SaveLabPreset(_labPresetSlot,CaptureLabPreset(),_catalog)?"Preset saved.":_profile.LastError??"Preset could not be saved.";
                    break;
                case "Load lab preset":
                    var saved=_profile.GetLabPreset(_labPresetSlot,_catalog);
                    if(saved!=null){ApplyLabPreset(saved);_labPresetNotice="Preset restored.";}
                    else _labPresetNotice="No valid saved preset in this slot.";
                    break;
                case "Reset lab inputs":ResetLabInputs();_labPresetNotice="Inputs reset; saved presets unchanged.";break;
                case "Cycle lab arena":_labStadium=_catalog.Stadiums[(Array.IndexOf(_catalog.Stadiums,_labStadium)+1)%_catalog.Stadiums.Length];break;
                case "Cycle lab blade":CycleLabPart(_labA,0);break;
                case "Cycle lab ratchet":CycleLabPart(_labA,1);break;
                case "Cycle lab tip":CycleLabPart(_labA,2);break;
                case "Cycle lab opponent":CycleLabPart(_labB,0);break;
                case "Cycle rival ratchet":CycleLabPart(_labB,1);break;
                case "Cycle rival tip":CycleLabPart(_labB,2);break;
                case "Toggle lab spin":_labDirection=_labDirection==SpinDirection.Right?SpinDirection.Left:SpinDirection.Right;break;
                case "Toggle rival spin":_labRivalDirection=_labRivalDirection==SpinDirection.Right?SpinDirection.Left:SpinDirection.Right;break;
                case "Lab RPM +":_labRpm=Mathf.Min(BattleTuning.Current.MaxLaunchRpm,_labRpm+50);break;
                case "Lab RPM -":_labRpm=Mathf.Max(650,_labRpm-50);break;
                case "Rival RPM +":_labRivalRpm=Mathf.Min(BattleTuning.Current.MaxLaunchRpm,_labRivalRpm+50);break;
                case "Rival RPM -":_labRivalRpm=Mathf.Max(650,_labRivalRpm-50);break;
                case "Lab tilt +":_labTilt=Mathf.Min(25,_labTilt+2);break;
                case "Lab tilt -":_labTilt=Mathf.Max(0,_labTilt-2);break;
                case "Rival tilt +":_labRivalTilt=Mathf.Min(25,_labRivalTilt+2);break;
                case "Rival tilt -":_labRivalTilt=Mathf.Max(0,_labRivalTilt-2);break;
                case "Lab aim +":_labAim=Mathf.Min(45,_labAim+5);break;
                case "Lab aim -":_labAim=Mathf.Max(-45,_labAim-5);break;
                case "Rival aim +":_labRivalAim=Mathf.Min(45,_labRivalAim+5);break;
                case "Rival aim -":_labRivalAim=Mathf.Max(-45,_labRivalAim-5);break;
                case "Cycle lab quality":_labQuality=_labQuality>=.99f?.5f:_labQuality<.8f?.85f:1f;break;
                case "Cycle rival quality":_labRivalQuality=_labRivalQuality>=.99f?.5f:_labRivalQuality<.8f?.85f:1f;break;
                case "Cycle lab spawns":_labSpawn=(_labSpawn+1)%LabSpawnNames.Length;break;
                default:return false;
            }
            LabSetup();_hud.RestoreMenuActionFocus(action);return true;
        }

        void RunLab(bool inspect=false)
        {
            StopLab();_preview.Hide();_audio.StopTransientEffects();
            var a=Spec(_labA,_labDirection);var b=Spec(_labB,_labRivalDirection);
            var sa=new LaunchSignature{Rpm=_labRpm,Angle=_labTilt,Aim=_labAim,Quality=_labQuality,Direction=_labDirection};
            var sb=new LaunchSignature{Rpm=_labRivalRpm,Angle=_labRivalTilt,Aim=_labRivalAim,Quality=_labRivalQuality,Direction=_labRivalDirection};
            float separation=_labSpawn==1?(a.Radius+b.Radius)*.65f:_labStadium.Spec.Radius*.55f;
            Vector2 pa=new Vector2(-separation,_labSpawn==2?_labStadium.Spec.Radius*.22f:0);
            Vector2 pb=new Vector2(separation,_labSpawn==2?_labStadium.Spec.Radius*.22f:0);
            _labMatch=new BattleMatch(a,b,_labStadium.Spec,sa,sb,pa,pb);
            _labExperiment=LabExperiment.Start(CaptureLabPreset(),_labMatch);
            _labMatch.Simulation.Collided+=OnImpact;
            _arena.SetLocalSlot(0);_arena.SetCosmetic(null);_arena.Build(_labStadium,_labA,_labB);_arena.SetVisible(true);
            _arena.SetSpinDirections(sa.Direction,sb.Direction);
            _arena.SetCameraPhase(ArenaCameraPhase.Battle);
            _arena.BindContactSimulation(_labMatch.Simulation);
            _simulationDebug.Configure(a,b,_labStadium.Spec,10,_arena.DebugSurfaceHeight);
            _simulationDebug.ResetTiming();_simulationDebug.SetVisible(true);
            _labPaused=inspect;_labAccumulator=0;_screen=ScreenMode.LabRunning;
            _arena.SetPresentationPaused(inspect);
            if(!inspect){_audio.Launch();_arena.LaunchEffects();}
            _audio.SetLabPaused(inspect,_labMatch.Simulation.A,_labMatch.Simulation.B);
            UpdateLab(false);
        }

        void UpdateLab(bool advance=true)
        {
            if(_labMatch==null){LabSetup();return;}
            if(advance&&!_labPaused&&!_labMatch.Finished)
            {
                _labMatch.Simulation.SetControl(0,_input.BattleDirection);
                _labAccumulator+=Mathf.Min(Time.unscaledDeltaTime,.15f);
                while(_labAccumulator>=Tick&&!_labMatch.Finished)
                {
                    _simulationDebug.MeasureStep(_labMatch,Tick);_labAccumulator-=Tick;
                }
            }
            var a=_labMatch.Simulation.A;var b=_labMatch.Simulation.B;
            _arena.SetPresentationPaused(_labPaused);
            _arena.SetLabTerminal(_labMatch.Finished);
            _arena.Render(a,b);_simulationDebug.Render(a,b);
            if(!_labMatch.Finished||_labPaused)_audio.UpdateMotion(a,b);
            if(_labMatch.Finished)_audio.StopSpin();
            var report=_labMatch.Report;
            string state=_labMatch.Finished?$"{_labMatch.Reason} / {(_labMatch.Winner<0?"draw":_labMatch.Winner==0?"A wins":"B wins")}":_labPaused?"PAUSED • single step = 1/240 s":"RUNNING";
            _hud.ShowBattle(a,b,_labMatch.Simulation.Elapsed,
                $"LAB {state} • no rewards\nEnergy {a.Energy:F3}/{b.Energy:F3} J | stability {a.Stability:P0}/{b.Stability:P0} | wobble {a.Wobble:F1}/{b.Wobble:F1}°\n"+
                $"Contacts top/wall {report.TopContacts}/{report.WallContacts} | peak {report.PeakImpulse:F3} N·s | height {a.Height*1000:F1}/{b.Height*1000:F1} mm | gyro {a.GyroSupport:P0}/{b.GyroSupport:P0} | landings {a.LandingCount}/{b.LandingCount}\n"+
                $"Energy retained {report.A.EnergyRetention:P0}/{report.B.EnergyRetention:P0} | control-adjusted retention {report.A.Efficiency:P0}/{report.B.Efficiency:P0}");
            _hud.ShowTacticalFeedbackWithMomentum(_labPaused||_labMatch.Finished?Vector2.zero:_labMatch.Simulation.ControlA,a.ControlEnergySpent,BattleControls(),a.HitMomentum);
            _hud.ShowBattleActions(_labMatch.Finished?LabFinishedActions:_labPaused?LabPausedActions:LabRunningActions);
        }

        string LabInputSummary(LabObservation observation)
        {
            var p=observation.Inputs;
            string parts(params string[] ids)=>string.Join(" / ",ids.Select(id=>_catalog.Parts.FirstOrDefault(part=>part&&part.Id==id)?.DisplayName??id));
            return $"{observation.Elapsed:F4}s • tick {observation.Tick} • {(_catalog.Stadiums.FirstOrDefault(s=>s&&s.Id==p.StadiumId)?.DisplayName??p.StadiumId)} • {LabSpawnNames[p.Spawn]}\n"+
                $"A: {parts(p.BladeA,p.RatchetA,p.TipA)} ({p.DirectionA})\n{p.RpmA:F0} RPM | tilt {p.TiltA:F0}° | aim {p.AimA:F0}° | quality {p.QualityA:P0}\n"+
                $"B: {parts(p.BladeB,p.RatchetB,p.TipB)} ({p.DirectionB})\n{p.RpmB:F0} RPM | tilt {p.TiltB:F0}° | aim {p.AimB:F0}° | quality {p.QualityB:P0}";
        }
        string LabObservedTop(string label,TopMatchAnalytics r,TopState state)
        {
            return $"{label}: RPM {r.FinalRpm:F0} • energy {r.InitialEnergy:F4} → {r.FinalEnergy:F4} J • retained {r.EnergyRetention:P1}\n"+
                $"Steering {r.ControlEnergySpent:F4} J • adjusted retention {r.Efficiency:P1} • stability {r.AverageStability:P1} • wobble {state.Wobble:F1}°\n"+
                $"Top/wall {r.TopContacts}/{r.WallContacts} • landings {r.LandingCount} • height {state.Height*1000:F1} mm • gyro {state.GyroSupport:P1}";
        }
        string LabDeltaText(string label,LabTopDelta d)
        {
            return $"{label}: RPM {d.FinalRpm:+0;-0;0} • energy {d.FinalEnergy:+0.0000;-0.0000;0} J • retention {d.EnergyRetention*100:+0.0;-0.0;0} pp\n"+
                $"Steering {d.ControlEnergySpent:+0.0000;-0.0000;0} J • adjusted retention {d.Efficiency*100:+0.0;-0.0;0} pp • avg stability {d.AverageStability*100:+0.0;-0.0;0} pp\n"+
                $"Top/wall {d.TopContacts:+0;-0;0}/{d.WallContacts:+0;-0;0} • landings {d.LandingCount:+0;-0;0} • height {d.Height*1000:+0.0;-0.0;0} mm • gyro {d.GyroSupport*100:+0.0;-0.0;0} pp";
        }
        void ShowLabReport()
        {
            _labObservation=_labExperiment.Capture(_labMatch);
            _labComparison=_labBaseline==null?null:LabComparison.Compare(_labObservation,_labBaseline);
            var c=_labComparison;var r=_labObservation.Report;
            string body="Exact paused observation • no rewards or archive writes.\n";
            if(c!=null)body+=(c.MatchedElapsed?"Matched elapsed time.":c.DurationWarning)+
                $"\nInputs: {(c.SameInputs?"same":"different")} • initial physics: {(c.SamePhysics?"same":"different")} • {(c.BothUnsteered?"zero measured steering expenditure":"steering expenditure present")}\n"+
                "Current minus pinned (pp = percentage points). Different inputs or steering history can affect results.\n"+
                LabDeltaText("A Δ",c.A)+"\n"+LabDeltaText("B Δ",c.B)+
                $"\nTotal contacts Δ {c.CollisionCountDelta:+0;-0;0} • peak impulse Δ {c.PeakImpulseDelta:+0.000;-0.000;0} N·s\n\n";
            else body+="Pin this observation, start another experiment and compare at the same elapsed time.\n\n";
            body+="CURRENT INPUTS\n"+LabInputSummary(_labObservation)+"\n\n"+LabObservedTop("A",r.A,_labObservation.StateA)+"\n"+LabObservedTop("B",r.B,_labObservation.StateB);
            if(c!=null)body+="\n\nPINNED INPUTS\n"+LabInputSummary(_labBaseline)+"\n"+LabObservedTop("A",_labBaseline.Report.A,_labBaseline.StateA)+"\n"+LabObservedTop("B",_labBaseline.Report.B,_labBaseline.StateB);
            body+="\n\nBaseline is session-only, not a saved preset. Adjusted retention is not thermodynamic efficiency.";
            _arena.SetVisible(false);_simulationDebug.SetVisible(false);
            Show(ScreenMode.LabReport,"Laboratory comparison",body,"Return to lab","Pin baseline","Clear baseline","Lab setup","Main menu");
            _hud.PinPrimaryActions(1);
            _hud.SetMenuActionAvailability("Clear baseline",_labBaseline!=null,"No pinned observation.");
        }
    }
}
