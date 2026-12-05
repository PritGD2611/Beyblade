using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using BeybladeCombat.Vfx;

namespace BeybladeCombat
{
    /// <summary>Application flow; simulation, presentation, and progression remain independent services.</summary>
    public sealed partial class CombatGame : MonoBehaviour
    {
        enum ScreenMode { Menu, Configuration, Stadium, Intro, Launch, Battle, Results, Replay, Shop, Inventory, Career, Statistics, Settings, Online, ReplayLibrary, InputSettings, LabSetup, LabRunning, LabReport, VfxTestbed, Tutorial }
        ScreenMode _screen;
        CombatCatalog _catalog;
        ProfileService _profile;
        GameHud _hud;
        ArenaPresentation _arena;
        BattleAudio _audio;
        ModelPreview _preview;
        ImpactHudFeedback _impactFeedback;
        bool _impactFeedbackEnabled=true;
        string _tournamentRunId;
        int _tournamentRoundIndex;
        TournamentRoundDefinition _tournamentRound;
        string _pendingPurchase;
        readonly Dictionary<string,string> _challengeActions=new();
        string _challengeNotice="";
        CosmeticDefinition EquippedCosmetic => _catalog.Cosmetics.FirstOrDefault(c=>c&&c.Id==_profile.EquippedCosmetic);
        OnlineSession _online;
        TopPart[] _onlineA,_onlineB;
        string _roomCode="",_lobbyKey="";
        Keyboard _textKeyboard;
        CombatInput _input;
        SimulationDebugView _simulationDebug;
        readonly FramePerformanceMeter _framePerformance=new();
        string _performanceSummary="";
        float _nextPerformanceRefresh;
        OnlineMatchPhase? _lastOnlinePhase;
        int _lastOnlineRound=-1;
        bool _editingRoom;
        TopPart[] _selected, _opponent;
        SpinDirection _opponentDirection=SpinDirection.Right;
        StadiumDefinition _stadium;
        MatchMode _mode;
        Difficulty _difficulty;
        SpinDirection _direction=SpinDirection.Right;
        BattleMatch _match;
        TopState[] _liveStates;
        bool[] _liveEliminated;
        string[] _liveNames;
        LaunchSignature _launch,_launchB;
        string _matchId, _notice="";
        float _launchTime,_aim,_tilt=8,_charge,_accumulator,_replayTime,_replaySpeed=1;
        bool _replayPaused,_debug;
        int _balanceBefore;
        int _careerXpBefore;
        bool _careerResultCommitted;
        const float Tick=1f/120f;

        System.Collections.IEnumerator Start()
        {
            _catalog=CombatCatalog.Load();
            bool qa=OfflineRegression.IsRequested&&(!Application.isEditor||OfflineRegression.IsEditorLayoutRequested);
            bool onlineQa=OnlineSmokeDriver.IsRequested&&!Application.isEditor;
            bool nativeDisplayQa=!Application.isEditor&&Environment.GetCommandLineArgs().Any(arg=>arg.Equals("-display-native-qa",StringComparison.OrdinalIgnoreCase));
            var commandLine=Environment.GetCommandLineArgs();
            int displayQaIndex=Array.FindIndex(commandLine,arg=>arg.Equals("-display-native-qa-id",StringComparison.OrdinalIgnoreCase));
            string displayQaId=nativeDisplayQa&&displayQaIndex>=0&&displayQaIndex+1<commandLine.Length&&Guid.TryParseExact(commandLine[displayQaIndex+1],"N",out var qaGuid)?qaGuid.ToString("N"):nativeDisplayQa?Guid.NewGuid().ToString("N"):null;
            string displayQaRoot=nativeDisplayQa?System.IO.Path.Combine(Application.persistentDataPath,"DisplayNativeQA",displayQaId):null;
            _profile=qa?new ProfileService(OfflineRegression.ProfilePath,Resources.Load<RewardRules>("RewardRules")):onlineQa?new ProfileService(OnlineSmokeDriver.ProfilePath,Resources.Load<RewardRules>("RewardRules")):nativeDisplayQa?new ProfileService(System.IO.Path.Combine(displayQaRoot,"profile.json"),Resources.Load<RewardRules>("RewardRules")):new ProfileService();
            _replayLibrary=qa?new ReplayLibrary(OfflineRegression.ReplayPath,_catalog):onlineQa?new ReplayLibrary(OnlineSmokeDriver.ReplayPath,_catalog):nativeDisplayQa?new ReplayLibrary(System.IO.Path.Combine(displayQaRoot,"replays"),_catalog):new ReplayLibrary(_catalog);
            _input=qa?new CombatInput(OfflineRegression.InputPreferenceKey):onlineQa?new CombatInput(OnlineSmokeDriver.InputPreferenceKey):nativeDisplayQa?new CombatInput("display.native.qa."+displayQaId):new CombatInput();
            var display=gameObject.AddComponent<DisplaySettingsManager>();
            display.Initialize(_profile.Settings,qa||onlineQa,nativeDisplayQa&&displayQaIndex>=0&&displayQaIndex+1<commandLine.Length&&Guid.TryParseExact(commandLine[displayQaIndex+1],"N",out _)?"display.v2.qa."+displayQaId:null);
            while(display.IsApplying)yield return null;
            _simulationDebug=gameObject.AddComponent<SimulationDebugView>();
            _difficulty=_profile.Settings.Difficulty; _stadium=_catalog.Stadiums[0];
            _selected=new[]{FirstOwned(PartKind.Blade),FirstOwned(PartKind.Ratchet),FirstOwned(PartKind.Tip)};
            var equipped=_profile.Equipped;
            for(int i=0;i<3;i++)
            {
                var part=_catalog.PartsOf(_selected[i].Kind).FirstOrDefault(p=>p.Id==equipped[i]&&_profile.Owns(p.Id));
                if(part)_selected[i]=part;
            }
            _direction=_profile.EquippedDirection;
            _opponent=(TopPart[])_selected.Clone();
            _arena=gameObject.AddComponent<ArenaPresentation>(); _arena.Initialize(_catalog);
            _preview=gameObject.AddComponent<ModelPreview>();
            _preview.SetShowcase(_catalog.ShowcasePedestal,_profile.Settings.HighContrast);
            _audio=gameObject.AddComponent<BattleAudio>(); _audio.Initialize();
            _arena.SetCosmetic(EquippedCosmetic);
            _hud=gameObject.AddComponent<GameHud>(); _hud.Initialize(HandleAction);
            _impactFeedback=gameObject.AddComponent<ImpactHudFeedback>();_impactFeedback.Initialize();
            ApplySettings(_profile.Settings);
            _online=gameObject.AddComponent<OnlineSession>();
            Menu();
        }
        TopPart FirstOwned(PartKind kind)=>_catalog.PartsOf(kind).FirstOrDefault(p=>_profile.Owns(p.Id))??_catalog.PartsOf(kind)[0];
        TopSpec Spec(TopPart[] parts,SpinDirection direction)=>_catalog.Assemble(parts[0],parts[1],parts[2],direction);
        void Show(ScreenMode screen,string title,string body,params string[] actions)
        {
            if(_impactFeedback)_impactFeedback.Clear();
            HideOnlineLoadoutPreview();
            _hud.SetOnlineRosterColors(false);
            _hud.SetBattleLaunchRating(LaunchRating.Unknown);
            _preview.Hide();
            _preview.SetSpinDirection(screen==ScreenMode.Configuration?_direction:SpinDirection.Right);
            _preview.SetPreviewAspect(screen==ScreenMode.Menu?1.65f:
                screen==ScreenMode.LabSetup?2.4f:
                screen==ScreenMode.Configuration||screen==ScreenMode.Shop?.72f:4f/3f);
            _screen=screen; _hud.Show(title,body,actions);
        }
        void Menu()
        {
            if(_screen==ScreenMode.VfxTestbed)CloseVfxTestbed();
            if(OfflineRegression.IsRequested && _screen==ScreenMode.Battle)
                Debug.Log("QA TRANSITION Battle->Menu frame="+Time.frameCount+" focus="+Application.isFocused+" keyboard="+(Keyboard.current?.deviceId.ToString()??"none")+" stack="+System.Environment.StackTrace);
            if(_screen==ScreenMode.Online){ArchiveOnlineMatches();_ = _online.LeaveAsync();}
            StopLab();
            _editingRoom=false;
            _arena.SetVisible(false); _audio.StopSpin();_audio.StopTransientEffects();_audio.PlayMusic(false);
            _tournamentRunId=null;_tournamentRound=null;_encounter=null;
            ClearPlayback();
            _simulationDebug.SetVisible(false);
            Show(ScreenMode.Menu,"BEYBLADE  /  COMBAT SIMULATOR",
                $"Physics-driven competitive spinning-top battles\nLevel {_profile.Level}  •  {_profile.Balance:N0} SUPI\n{_notice}",
                "Play","Practice","Simulation lab","Career","Multiplayer","Configure","Shop","Inventory","Statistics","Replays","Settings","How to play","Exit");
            // The showcase is a real assembled preview, not an illustration or a simulated result.
            // Keep the exact existing action contract and the underlying profile as the source of truth.
            var loadout=Spec(_selected,_direction);
            int ownedParts=_catalog.Parts.Count(p=>p&&_profile.Owns(p.Id));
            _hud.ShowHomeShowcase(_preview.ShowParts(_selected),_selected[0].DisplayName,
                $"LEVEL {_profile.Level}   •   {_profile.Balance:N0} SUPI\n{_profile.Wins} wins / {_profile.Losses} losses  •  {_profile.Experience:N0} XP",
                $"{_selected[0].DisplayName}\n{_selected[1].DisplayName} / {_selected[2].DisplayName}\n{_direction} spin  •  {loadout.Mass*1000:F0} g\nAttack {loadout.Attack:F2}  •  Defense {loadout.Defense:F2}\nStamina {loadout.Stamina:F2}  •  Balance {loadout.Balance:F2}\n{ownedParts}/{_catalog.Parts.Length} parts owned");
            _notice="";
        }
        void Configuration()
        {
            var s=Spec(_selected,_direction);
            var actions=new List<string>();
            if(FixedRound==null){actions.Add("Start battle");actions.Add("Select stadium");}
            else actions.Add(_encounter!=null?"Encounter battle":"Tournament battle");
            actions.AddRange(new[]{"Next blade","Next ratchet","Next tip","Toggle spin direction","Save configuration"});
            if(_mode!=MatchMode.Career)actions.Add("Change difficulty");
            if(_mode==MatchMode.SinglePlayer)actions.Add("Competitors: "+OfflineCompetitorCount);
            if(_encounter!=null)actions.Add("Encounters");
            actions.Add("Main menu");
            Show(ScreenMode.Configuration,_encounter!=null?"Encounter setup":_tournamentRound!=null?"Tournament setup":_mode==MatchMode.Practice?"Practice setup":_mode==MatchMode.Career?"Career battle setup":"Single-player setup",
                (FixedRound==null?"Start battle uses the current arena. Customize below or choose Select stadium.\n":_encounter!=null?$"{_encounter.Name} — {_encounter.ObjectiveDescription}\n":"Choose Tournament battle when ready.\n")+
                $"{_selected[0].DisplayName} / {_selected[1].DisplayName} / {_selected[2].DisplayName}\nArena: {_stadium.DisplayName} • {OfflineCompetitorCount} competitors\n{_selected[0].Description}\n{s.Mass*1000:F0} g  •  Attack {s.Attack:F2}  •  Defense {s.Defense:F2}\nStamina {s.Stamina:F2}  •  Balance {s.Balance:F2}  •  Spin {_direction}\nDifficulty: {CurrentDifficulty()}"+(_mode==MatchMode.Career?" (set by "+(FixedRound==null?"career tier":_encounter!=null?"encounter":"tournament round")+")":"")+(FixedRound==null?"":"\n"+FixedRound.Brief),actions.ToArray());
            _hud.ShowPreview(_preview.ShowParts(_selected),"ASSEMBLED TOP");
            _hud.PinPrimaryActions(FixedRound==null?2:1);
            if(_mode==MatchMode.Career) AddCareerSetupBrief();
            foreach(PartKind kind in new[]{PartKind.Blade,PartKind.Ratchet,PartKind.Tip})
            {
                string label=kind==PartKind.Blade?"Next blade":kind==PartKind.Ratchet?"Next ratchet":"Next tip";
                _hud.SetMenuActionAvailability(label,_catalog.PartsOf(kind).Count(p=>_profile.Owns(p.Id))>1,"Only one owned choice. Earn or buy more in Shop.");
            }
        }
        void CyclePart(int slot,PartKind kind)
        {
            var available=_catalog.PartsOf(kind).Where(p=>_profile.Owns(p.Id)).ToArray();
            if(available.Length<=1)return;
            int next=(Array.IndexOf(available,_selected[slot])+1)%available.Length;
            _selected[slot]=available[next]; Configuration();
            _hud.RestoreMenuActionFocus(slot==0?"Next blade":slot==1?"Next ratchet":"Next tip");
        }
        void Stadium()
        {
            var actions=new[]{"Confirm arena"}.Concat(_catalog.Stadiums.Select(s=>"Preview arena: "+s.DisplayName)).Concat(new[]{"Back to configuration","Main menu"}).ToArray();
            Show(ScreenMode.Stadium,"Select your stadium","Selected: "+_stadium.DisplayName+"\n\n"+string.Join("\n\n",_catalog.Stadiums.Select(s=>$"{s.DisplayName} — {s.Description}\nRadius {s.Spec.Radius:F2} m | Bank {s.Spec.Banking:F0}° | Grip {s.Spec.Friction:F2}")),actions);
            _hud.ShowPreview(_preview.ShowModel(_stadium.Model),_stadium.DisplayName.ToUpperInvariant());
            _hud.PinPrimaryActions(1);
        }
        Difficulty CurrentDifficulty()=>FixedRound!=null?FixedRound.Difficulty:_mode==MatchMode.Career?(Difficulty)Mathf.Clamp(_profile.CareerTier-1,0,2):_difficulty;
        void Intro()
        {
            _audio.StopTransientEffects();
            var fixedRound=FixedRound;
            _opponentDirection=fixedRound==null?SpinDirection.Right:fixedRound.RivalDirection;
            var options=new List<TopPart[]>(); var specs=new List<TopSpec>();
            foreach(var blade in _catalog.PartsOf(PartKind.Blade))
            foreach(var ratchet in _catalog.PartsOf(PartKind.Ratchet))
            foreach(var tip in _catalog.PartsOf(PartKind.Tip))
            {
                if(fixedRound!=null)
                {
                    if(blade.Id!=fixedRound.OpponentId)continue;
                    if(string.IsNullOrEmpty(fixedRound.OpponentRatchetId)?ratchet.Price!=0:ratchet.Id!=fixedRound.OpponentRatchetId)continue;
                    if(string.IsNullOrEmpty(fixedRound.OpponentTipId)?tip.Price!=0:tip.Id!=fixedRound.OpponentTipId)continue;
                }
                else if(blade.Price!=0||ratchet.Price!=0||tip.Price!=0)continue;
                var parts=new[]{blade,ratchet,tip}; options.Add(parts); specs.Add(Spec(parts,_opponentDirection));
            }
            if(options.Count==0){_notice="Fixed opponent content is unavailable.";Menu();return;}
            var difficulty=CurrentDifficulty();
            int index=OpponentAI.ChooseConfiguration(specs.ToArray(),Spec(_selected,_direction),_stadium.Spec,difficulty);
            _opponent=options[Mathf.Clamp(index,0,options.Count-1)];
            PrepareOfflineCompetitors();
            _liveNames=_offlineParts.Select(p=>p[0].DisplayName).ToArray();
            _arena.SetCosmetic(EquippedCosmetic);
            _arena.SetLocalSlot(0);
            _arena.Build(_stadium,_offlineParts); _arena.SetVisible(true);
            _arena.SetSpinDirections(_offlineDirections);
            _arena.PresentMatchIntro();
            _simulationDebug.Configure(Spec(_selected,_direction),Spec(_opponent,_opponentDirection),_stadium.Spec,10,_arena.DebugSurfaceHeight);
            Show(ScreenMode.Intro,_stadium.DisplayName.ToUpperInvariant()+"  /  "+_mode,
                $"YOU: {_selected[0].DisplayName}\n{OfflineCompetitorCount} competitors • {difficulty}\nRIVALS: {string.Join(", ",_liveNames.Skip(1))}\n\n{LaunchControls()}. Aim for the highlighted timing target to launch. Strong timing increases initial RPM and stability. {BattleControls()}"+(fixedRound==null?"":"\n"+fixedRound.Brief)+(_encounter==null?"":$"\n{_encounter.Name}: {_encounter.ObjectiveDescription}"),
                "Prepare launch",fixedRound==null?"Select another stadium":"Back to configuration","Main menu");
            _hud.PinPrimaryActions(1);
            if(_mode==MatchMode.Career)AddCareerIntroShowcase();
        }
        void PrepareLaunch()
        {
            ResetLaunchFeedback();
            _preview.Hide();_match=null; _launchTime=0;_aim=0;_tilt=8;_charge=0;_screen=ScreenMode.Launch;
            _arena.SetCameraPhase(ArenaCameraPhase.Launch);
            _hud.ShowLaunch(0,0,LaunchControls());
        }
        void StartMatch()
        {
            float quality=OnlineLaunchRules.QualityFromCharge(_charge);
            var a=Spec(_selected,_direction);
            _launch=new LaunchSignature{Rpm=BattleTuning.LaunchRpm(a,quality),Angle=_tilt,Aim=_aim,Quality=quality,Direction=_direction};
            CaptureLaunchFeedback(a,_launch);
            _match=CreateOfflineMatch(_launch);
            _arena.SetSpinDirections(_offlineDirections);
            _hud.ResetIndexedTelemetry();
            _match.Simulation.Collided+=OnImpact;
            _arena.BindContactSimulation(_match.Simulation);
            _matchId=Guid.NewGuid().ToString("N"); _balanceBefore=_profile.Balance;
            _careerXpBefore=_profile.Experience; _careerResultCommitted=false;
            _accumulator=0;_simulationDebug.ResetTiming();_simulationDebug.ClearImpacts();_framePerformance.Reset();_performanceSummary="";_nextPerformanceRefresh=0;_screen=ScreenMode.Battle;_audio.Launch();_arena.LaunchEffects();
        }
        void OnImpact(Impact impact)
        {
            _audio.Impact(impact.Impulse);_arena.Impact(impact);_simulationDebug.RecordImpact(impact);
            _hud.RecordImpact(impact);
            if(!_impactFeedback||!LiveImpactHud(out int localSlot))return;
            _impactFeedback.Observe(impact.Impulse,impact.B<0,impact.A==localSlot?0:1);
        }
        bool LiveImpactHud(out int localSlot)
        {
            localSlot=0;
            if(_screen==ScreenMode.Battle&&_match!=null&&!_match.Finished)return true;
            if(_screen!=ScreenMode.Online||!_online)return false;
            var match=_online.Match;
            if(!match||match.Phase!=OnlineMatchPhase.Running)return false;
            localSlot=match.LocalSlot;return true;
        }
        void LateUpdate()
        {
            if(!_impactFeedback||!_hud)return;
            if(!LiveImpactHud(out _)){if(_impactFeedback.Active)_impactFeedback.Clear();return;}
            _impactFeedback.Tick(Time.unscaledDeltaTime,_hud.PresentationReducedMotion,_hud.PresentationHighContrast);
        }
        bool ActualIndexedLiveBattle()
        {
            if(!_arena||_arena.VisualCount<=2)return false;
            if(_screen==ScreenMode.Battle)return _match!=null&&!_match.Finished;
            if(_screen!=ScreenMode.Online||!_online)return false;
            var match=_online.Match;
            return match&&match.IsSpawned&&match.Phase==OnlineMatchPhase.Running&&match.CompetitorCount>2;
        }
        void PublishIndexedLivePlayfield()
        {
            if(!_arena||!_hud)return;
            _arena.SetIndexedLivePlayfield(ActualIndexedLiveBattle()&&
                _hud.TryGetIndexedLivePlayfield(out Rect pixels)?pixels:default);
        }
        void Update()
        {
            if(_hud==null)return;
            // Indexed HUD is also used by replay and debug duels. Opt out
            // explicitly whenever this is not an actual indexed live match.
            if(!ActualIndexedLiveBattle())
            {
                _hud.SetIndexedLiveLayout(false);
                if(_arena)_arena.SetIndexedLivePlayfield(default);
            }
            ArchiveOnlineMatches();
            var keyboard=Keyboard.current;
            if(UpdateInputCapture()){UpdateDisplayUi(null);PublishIndexedLivePlayfield();return;}
            if(UpdateDisplayUi(keyboard)){PublishIndexedLivePlayfield();return;}
            if(_hud.DisplayConfirmationVisible)keyboard=null;
            if(_screen==ScreenMode.VfxTestbed){UpdateVfxTestbed();return;}
            if(_screen==ScreenMode.Tutorial){UpdateTutorialNavigation(keyboard);return;}
            if(keyboard!=null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if(OfflineRegression.IsRequested)Debug.Log("QA INPUT Escape device="+keyboard.deviceId+" screen="+_screen+" frame="+Time.frameCount);
                Menu();return;
            }
            if(keyboard!=null && keyboard.f3Key.wasPressedThisFrame)_debug=!_debug;
            if(_screen==ScreenMode.Online){UpdateOnline(keyboard);return;}
            if(_screen==ScreenMode.LabRunning){UpdateLab();return;}
            _simulationDebug.SetVisible(_debug&&(_screen==ScreenMode.Battle||_screen==ScreenMode.Replay));
            if(_screen==ScreenMode.Launch)
            {
                // Commit the charge and pose actually shown to the player, just
                // like the clickable LAUNCH action. A slow frame must not move
                // the timing marker before an already-delivered key is judged.
                if(keyboard!=null&&_input.Pressed(CombatAction.Launch)){StartMatch();return;}
                _launchTime+=Time.unscaledDeltaTime;
                _charge=Mathf.PingPong(_launchTime*.85f,1);
                if(keyboard!=null)
                {
                    float dt=Time.unscaledDeltaTime;
                    _aim=Mathf.Clamp(_aim+_input.AimAxis*55*dt,-45,45);
                    _tilt=Mathf.Clamp(_tilt+_input.TiltAxis*20*dt,0,25);
                }
                _hud.ShowLaunch(_charge,_aim,$"Target 80%  |  Tilt {_tilt:F0}°  |  "+LaunchControls());
            }
            else if(_screen==ScreenMode.Battle && _match!=null)
            {
                _framePerformance.Record(Time.unscaledDeltaTime);
                if(_debug&&Time.unscaledTime>=_nextPerformanceRefresh){_performanceSummary=_framePerformance.Summary;_nextPerformanceRefresh=Time.unscaledTime+.5f;}
                _match.Simulation.SetControl(0,_hud.DisplayConfirmationVisible?Vector2.zero:_input.BattleDirection);
                _accumulator+=Mathf.Min(Time.unscaledDeltaTime,.15f);
                while(_accumulator>=Tick&&!_match.Finished){_simulationDebug.MeasureStep(_match,Tick);_accumulator-=Tick;}
                var a=_match.Simulation.A;var b=_match.Simulation.B;
                RenderOfflineMatch();
                _audio.UpdateIndexedMotion(_liveStates);
                if(_debug)_simulationDebug.Render(a,b);
                _hud.SetIndexedLiveLayout(ActualIndexedLiveBattle());
                if(_match.Simulation.Count>2||_debug)
                    _hud.ShowBattle(_liveStates,_liveEliminated,_liveNames,0,_match.Simulation.Elapsed,LaunchBattleStatus(_debug?_simulationDebug.TimingSummary+"\n"+_performanceSummary:"LIVE  •  F3 telemetry  •  ESC menu"),_debug);
                else _hud.ShowBattle(a,b,_match.Simulation.Elapsed,LaunchBattleStatus(_debug?
                    $"A L {a.AngularMomentum:F5} J·s | E {a.Energy:F3} J | wobble {a.Wobble:F1}° | burst {a.BurstStress:P0}\nB L {b.AngularMomentum:F5} | E {b.Energy:F3} | {_simulationDebug.TimingSummary}\n{_performanceSummary}":
                    "LIVE  •  F3 telemetry  •  ESC menu"));
                _hud.ShowTacticalFeedbackWithMomentum(_match.Simulation.ControlA,a.ControlEnergySpent,BattleControls(),a.HitMomentum);
                _hud.ShowBattleActions(new[]{"Toggle telemetry","Toggle follow camera","Main menu"});
                PublishIndexedLivePlayfield();
                if(_match.Finished)CompleteMatch();
            }
            else if(_screen==ScreenMode.Replay && _playback!=null)
            {
                if(keyboard!=null)
                {
                    if(_input.Pressed(CombatAction.Pause))_replayPaused=!_replayPaused;
                    if(_input.Pressed(CombatAction.Restart))RestartPlayback();
                    if(_input.Pressed(CombatAction.SpeedUp))_replaySpeed=Mathf.Min(4,_replaySpeed*2);
                    if(_input.Pressed(CombatAction.SpeedDown))_replaySpeed=Mathf.Max(.25f,_replaySpeed*.5f);
                    if(_input.Pressed(CombatAction.Return)){EndReplay();return;}
                }
                var frame=AdvancePlayback(Time.unscaledDeltaTime);
                if(_debug)_simulationDebug.Render(frame.A,frame.B);
                if(frame.Count>2)_hud.ShowBattle(_replayStates,null,_replayNames,0,_replayTime,ReplayStatus(frame),_debug);
                else _hud.ShowBattle(frame.A,frame.B,_replayTime,ReplayStatus(frame));
                _hud.ClearTacticalFeedback();
                _hud.ShowBattleActions(new[]{_replayPaused?"Replay resume":"Replay pause","Replay restart","Replay slower","Replay faster","Replay previous 5s","Replay next 5s","Replay inspection",_archivePlayback?"Return to archive":"Return to results"});
            }
        }
        void RenderOfflineMatch()
        {
            var sim=_match.Simulation;
            int count=sim.Count;
            if(_liveStates==null||_liveStates.Length!=count){_liveStates=new TopState[count];_liveEliminated=new bool[count];}
            for(int i=0;i<count;i++)
            {
                _liveStates[i]=sim.GetState(i);
                _liveEliminated[i]=_match.IsEliminated(i);
            }
            _arena.Render(_liveStates,_liveEliminated);
        }
        void CompleteMatch()
        {
            _simulationDebug.SetVisible(false);
            _performanceSummary=_framePerformance.Summary;
            _audio.Finish(_match.Winner,0,_match.Reason==FinishReason.Burst);
            _arena.PresentMatchResult(_match.Winner,_match.Reason);
            if(_match.Winner==0)_arena.VictoryEffects();
            if(_encounter!=null){RecordEncounterResult();_careerResultCommitted=_encounterCommitted;}
            else if(_tournamentRound!=null)
            {
                _careerResultCommitted=CommitTournamentResult();
                if(!_careerResultCommitted)
                    _notice="Tournament result could not be saved.";
            }
            else if(_match.Winner>=0 && (_mode==MatchMode.SinglePlayer||_mode==MatchMode.Career))
                _careerResultCommitted=_profile.RecordMatch(_matchId,_launch.Quality,_mode,_match.Report,_stadium.Id);
            if(_mode==MatchMode.Career&&_careerResultCommitted&&(_encounterNewClear&&_encounter!=null||_tournamentRound!=null&&_profile.ActiveTournament?.Status==TournamentStatus.Champion))
                _audio.CareerCue(true);
            SaveCompletedReplay();
            Results();
            if(_mode==MatchMode.Career&&_careerResultCommitted&&_match.Winner==0&&_tournamentRound!=null&&
                _profile.ActiveTournament?.Status==TournamentStatus.Champion&&_profile.ActiveTournament.RunId==_tournamentRunId)
                _arena.ChampionshipEffects();
        }
        bool CommitTournamentResult()
        {
            if(_mode!=MatchMode.Career||_tournamentRound==null||_match==null||!_match.Finished)return false;
            var run=_profile.ActiveTournament;
            if(run==null||run.Status!=TournamentStatus.Active||run.RunId!=_tournamentRunId||run.RoundIndex!=_tournamentRoundIndex)return false;
            return _profile.RecordTournamentRound(_tournamentRunId,_tournamentRoundIndex,_matchId,_launch.Quality,_match.Report,_stadium.Id);
        }
        void RetryTournamentResult()
        {
            // Retry only the current measured, completed result. Never step the
            // simulation, allocate a match ID or re-save/reward its replay.
            if(_screen!=ScreenMode.Results||_careerResultCommitted||_tournamentRound==null||_match==null||!_match.Finished)return;
            _careerResultCommitted=CommitTournamentResult();
            _notice=_careerResultCommitted?"":"Tournament result could not be saved.";
            bool crowned=_careerResultCommitted&&_match.Winner==0&&_profile.ActiveTournament?.Status==TournamentStatus.Champion&&
                _profile.ActiveTournament.RunId==_tournamentRunId;
            if(crowned)_audio.CareerCue(true);
            Results();
            if(crowned)_arena.ChampionshipEffects();
        }
        void Results()
        {
            RenderOfflineMatch();
            _arena.SetCameraPhase(ArenaCameraPhase.Results,_match.Winner);
            var report=_match.Report;
            string title=_match.Winner==0?"VICTORY":_match.Winner>=0?"DEFEAT":"DRAW";
            var tournament=_tournamentRound!=null?_profile.ActiveTournament:null;
            var context=_encounter!=null?"\n"+EncounterResultText():tournament==null?"":$"\n{tournament.Name}: {tournament.Status} ({tournament.RoundIndex}/{tournament.Rounds.Length})";
            if(_match.Simulation.Count>2)context+="\n"+string.Join("  •  ",Enumerable.Range(0,_match.Simulation.Count).Select(i=>$"{_liveNames[i]}: #{_match.GetPlacement(i)} ({_match.GetKnockouts(i)} KO)"));
            context+="\n"+OfflineLaunchRoster();
            bool pendingTournament=_mode==MatchMode.Career&&!_careerResultCommitted&&_tournamentRound!=null&&
                tournament?.Status==TournamentStatus.Active&&tournament.RunId==_tournamentRunId&&tournament.RoundIndex==_tournamentRoundIndex;
            if(_mode==MatchMode.Career&&!_careerResultCommitted&&_tournamentRound!=null)context+="\nTournament result could not be saved."+
                (pendingTournament?" Retry saves this completed match without replaying it.":"");
            Show(ScreenMode.Results,title,
                $"{_match.Reason}  •  {report.Duration:F1}s\n{OfflineLaunchLine(0)}\nCollisions {report.CollisionCount}  •  Peak impulse {report.PeakImpulse:F3} N·s\nYour final RPM {report.A.FinalRpm:F0} / rival {report.B.FinalRpm:F0}\nAverage stability {report.A.AverageStability:P0} / {report.B.AverageStability:P0}\nScraping {report.A.ScrapingTime:F1}s / {report.B.ScrapingTime:F1}s\nReward +{_profile.Balance-_balanceBefore} SUPI"+context,
                (_encounter!=null?new[]{"Rematch","Replay","Match analytics","Configure","Encounters","Main menu"}:
                _mode==MatchMode.SinglePlayer&&FixedRound==null?new[]{"Rematch","Replay","Match analytics","Next arena","Configure","Main menu"}:
                new[]{tournament==null?"Rematch":pendingTournament?"Retry tournament save":tournament.Status==TournamentStatus.Active?"Next tournament round":"Tournaments","Replay","Match analytics",tournament==null?"Configure":"Career","Main menu"}));
            _hud.ShowResultsGraph(_match.Replay);
            if(_mode==MatchMode.Career)
                _hud.ShowCareerResults(report,_launch.Quality,_launch.Rpm,_profile.Balance-_balanceBefore,_profile.Experience-_careerXpBefore,_profile.Level,_profile.CareerTier,_profile.CareerWins,_profile.CareerLosses,_profile.Balance,_opponent[0].DisplayName,_stadium.DisplayName,context,_careerResultCommitted,
                    tournament?.Status==TournamentStatus.Champion&&tournament.RunId==_tournamentRunId?tournament.Name:null);
            _hud.EnableArenaInspection(enabled=>_arena.SetResultInspection(enabled));
            _hud.EnableResultShowcase(_arena.SetResultViewport,title,$"{_match.Reason}  /  {report.Duration:F1}s");
        }
        void MatchAnalytics()
        {
            if(_match==null||!_match.Finished)return;
            var report=_match.Report;
            if(report.Count>2)
            {
                var lines=Enumerable.Range(0,report.Count).Select(i=>
                {
                    var a=report.GetAnalytics(i);
                    return $"#{report.GetPlacement(i)}  {_liveNames[i]} • {report.GetKnockouts(i)} KO • {a.TimeAlive:F1}s alive\nRPM {a.PeakRpm:N0} → {a.FinalRpm:N0} | stability {a.AverageStability:P0} | {a.TopContacts} contacts | {a.ControlEnergySpent:F3} J steering\n{OfflineLaunchLine(i)}";
                });
                Show(ScreenMode.Results,"Match analytics",_match.Replay.ExplainFinish()+"\n\n"+string.Join("\n\n",lines)+"\n"+_performanceSummary,"Results overview","Replay","Main menu");
                return;
            }
            var initial=_match.Replay[0];var final=_match.Replay[_match.Replay.Count-1];
            float retention(TopState start,TopState end)=>start.Rpm>0?end.Rpm/start.Rpm:0;
            int significant=0;
            for(int i=0;i<_match.Replay.CollisionCount;i++)
                if(Mathf.Abs(_match.Replay.GetCollision(i).Impact.Impulse)>=.05f)significant++;
            string explanation=_match.Replay.ExplainFinish()+(_encounter==null?"":"\n"+EncounterResultText())+"\n"+OfflineLaunchRoster();
            Show(ScreenMode.Results,"Match analytics",$"{explanation}\n\nYOU / RIVAL\nInitial RPM {initial.A.Rpm:F0} / {initial.B.Rpm:F0} • retained {retention(initial.A,final.A):P0} / {retention(initial.B,final.B):P0}\nEnergy {report.A.InitialEnergy:F3} → {report.A.FinalEnergy:F3} J / {report.B.InitialEnergy:F3} → {report.B.FinalEnergy:F3} J\nEnergy retained {report.A.EnergyRetention:P0}/{report.B.EnergyRetention:P0} • steering spent {report.A.ControlEnergySpent:F3}/{report.B.ControlEnergySpent:F3} J\nControl-adjusted retention {report.A.Efficiency:P0}/{report.B.Efficiency:P0} (final / [initial + steering spent])\nTop contacts {report.TopContacts} • wall contacts {report.WallContacts}\nLandings {report.A.LandingCount}/{report.B.LandingCount} • peak landing impulse {report.A.PeakLandingImpulse:F3}/{report.B.PeakLandingImpulse:F3} N·s\nAverage stability {report.A.AverageStability:P0}/{report.B.AverageStability:P0} • distance {report.A.DistanceTravelled:F2}/{report.B.DistanceTravelled:F2} m\nImpacts ≥0.05 N·s: {significant}{(_match.Replay.CollisionsTruncated?"+ (track capped)":"")}\n{_performanceSummary}","Results overview","Replay","Main menu");
        }
        void Shop()
        {
            var purchasable=_catalog.Parts.Where(p=>!_profile.Owns(p.Id)).ToArray();
            var cosmetics=_catalog.Cosmetics.Where(c=>c&&!_profile.Owns(c.Id)).ToArray();
            var actions=purchasable.Select(p=>"Inspect: "+p.DisplayName).Concat(cosmetics.Select(c=>"Inspect: "+c.DisplayName)).Concat(new[]{"Inventory","Main menu"}).ToArray();
            Show(ScreenMode.Shop,"SUPI exchange",$"Balance: {_profile.Balance:N0} SUPI (gameplay only)\n{_notice}\n"+string.Join("\n",purchasable.Select(p=>$"{p.DisplayName} — {p.Price} SUPI").Concat(cosmetics.Select(c=>$"{c.DisplayName} — {c.Price} SUPI (cosmetic only)"))),actions);
            _notice="";
        }
        void InspectShop(string name)
        {
            var part=_catalog.Parts.FirstOrDefault(p=>p.DisplayName==name);
            var cosmetic=_catalog.Cosmetics.FirstOrDefault(c=>c&&c.DisplayName==name);
            if(!part&&!cosmetic){Shop();return;}
            _pendingPurchase=part?part.Id:cosmetic.Id;
            var price=part?part.Price:cosmetic.Price;
            var level=part?part.RequiredLevel:cosmetic.RequiredLevel;
            var description=part?part.Description:cosmetic.Description;
            bool owned=_profile.Owns(_pendingPurchase);
            bool affordable=_profile.Balance>=price, unlocked=_profile.Level>=level;
            var actions=affordable&&unlocked&&!owned?new[]{"Confirm purchase","Shop","Main menu"}:new[]{"Shop","Main menu"};
            string unavailable=owned?"\nAlready owned.":(!unlocked?$"\nLocked: reach level {level} (current {_profile.Level}).":"")+(!affordable?$"\nInsufficient SUPI: need {price-_profile.Balance} more.":"");
            Show(ScreenMode.Shop,name,$"{description}\nPrice {price} SUPI | Balance {_profile.Balance} | Required level {level}"+unavailable,actions);
            if(part)
            {
                // Show the actual modular candidate with the player's other selected parts.
                // This is a temporary display, never an equip or purchase.
                var sample=(TopPart[])_selected.Clone();sample[(int)part.Kind]=part;
                _hud.ShowPreview(_preview.ShowParts(sample),name.ToUpperInvariant());
            }
            else _hud.ShowPreview(_preview.ShowModel(cosmetic.Model),name.ToUpperInvariant());
        }
        void ConfirmPurchase()
        {
            var part=_catalog.Parts.FirstOrDefault(p=>p.Id==_pendingPurchase);
            var cosmetic=_catalog.Cosmetics.FirstOrDefault(c=>c&&c.Id==_pendingPurchase);
            bool ok=(part||cosmetic)&&_profile.Level>=(part?part.RequiredLevel:cosmetic.RequiredLevel)&&_profile.Purchase(_pendingPurchase,part?part.Price:cosmetic.Price);
            _pendingPurchase=null;_notice=ok?"Purchase successful.":"Purchase unavailable.";Shop();
        }
        void Inventory()
        {
            var owned=_catalog.Cosmetics.Where(c=>c&&_profile.Owns(c.Id)).ToArray();
            Show(ScreenMode.Inventory,"Inventory",string.Join("\n",_catalog.Parts.Where(p=>_profile.Owns(p.Id)).Select(p=>$"{p.Kind} • {p.DisplayName}"))+
                "\n\nCOSMETICS\n"+string.Join("\n",owned.Select(c=>c.DisplayName+(c.Id==_profile.EquippedCosmetic?" • equipped":""))),
                owned.Select(c=>"Equip cosmetic: "+c.DisplayName).Concat(new[]{"Clear cosmetic","Configure","Shop","Main menu"}).ToArray());
        }
        void Career()
        {
            Show(ScreenMode.Career,"Career circuit",$"Level {_profile.Level} • {_profile.Experience} XP\nCircuit tier {_profile.CareerTier}\nCareer wins {_profile.CareerWins} / losses {_profile.CareerLosses}\nSUPI {_profile.Balance}\nWin career matches to advance through the circuit.",
                "Start career match","Tournaments","Encounters","Challenges","Achievements","Statistics","Main menu");
            _hud.ShowCareerDashboard(_profile,_catalog);
        }
        void Tournaments()
        {
            var run=_profile.ActiveTournament;
            bool active=run!=null&&run.Status==TournamentStatus.Active;
            var actions=active?new[]{"Next tournament round","Abandon tournament","Career","Main menu"}:
                _profile.TournamentDefinitions.Where(d=>d.MinimumTier<=_profile.CareerTier).Select(d=>"Enter cup: "+d.Name).Concat(new[]{"Career","Main menu"}).ToArray();
            var body=$"Championships won: {_profile.CompletedTournaments}\n"+(run==null?"":$"Last run: {run.Name} • {run.Status} • {run.RoundIndex}/{run.Rounds.Length}\n")+
                string.Join("\n",_profile.TournamentDefinitions.Select(d=>$"{d.Name} • Tier {d.MinimumTier} • +{d.RewardCoins} SUPI / {d.RewardExperience} XP • Titles {_profile.ChampionshipCount(d.Id)}"+(d.MinimumTier>_profile.CareerTier?$" • Locked until tier {d.MinimumTier}":" • Available")));
            if(_profile.UnattributedChampionshipCount>0)body+=$"\nOlder championships without a recorded cup ID: {_profile.UnattributedChampionshipCount}.";
            if(active)body+="\n\n"+string.Join("\n",run.Rounds.Select((r,i)=>$"{(i<run.RoundIndex?"✓":i==run.RoundIndex?"→":"○")} {r.Name} • {r.Difficulty}\n{r.Brief}"));
            Show(ScreenMode.Career,"Tournament circuit",body,actions);
            _hud.ShowTournamentDashboard(_profile,_catalog);
        }
        void NextTournamentRound()
        {
            var run=_profile.ActiveTournament;
            if(run?.CurrentRound==null){Tournaments();return;}
            _encounter=null;_tournamentRunId=run.RunId;_tournamentRoundIndex=run.RoundIndex;_tournamentRound=run.CurrentRound;_mode=MatchMode.Career;
            _stadium=_catalog.Stadiums.FirstOrDefault(s=>s.Id==_tournamentRound.StadiumId);
            if(!_stadium){_notice="Tournament stadium content is unavailable.";Menu();return;}
            Configuration();
        }
        void Challenges()
        {
            var challenges=_profile.ChallengeProgress;
            _challengeActions.Clear();
            foreach(var c in challenges.Where(c=>c.Complete&&!c.Claimed))
            {
                string label="Claim: "+c.Name+(challenges.Count(other=>other.Name==c.Name)>1?" ["+c.Id+"]":"");
                _challengeActions[label]=c.Id;
            }
            var ordered=challenges.OrderBy(c=>c.Claimed?2:c.Complete?0:1);
            Show(ScreenMode.Career,"Challenges",$"{challenges.Count(c=>c.Claimed)}/{challenges.Length} claimed • {_challengeActions.Count} ready\n{_challengeNotice}\n"+string.Join("\n\n",ordered.Select(c=>$"{c.Name} • {c.Progress}/{c.Target} {(c.Claimed?"CLAIMED":c.Complete?"READY":"")}\n{c.Description}\n+{c.RewardCoins} SUPI / {c.RewardExperience} XP")),
                _challengeActions.Keys.Concat(new[]{"Career","Main menu"}).ToArray());
            _challengeNotice="";
            if(_profile.IsReadOnly)foreach(var action in _challengeActions.Keys)_hud.SetMenuActionAvailability(action,false,"Profile is read-only.");
        }
        void Statistics()
        {
            Show(ScreenMode.Statistics,"Combat record",$"Wins {_profile.Wins}  •  Losses {_profile.Losses}\n"+string.Join("\n",_profile.History.AsEnumerable().Reverse().Take(12).Select(m=>$"{m.Mode} | {(m.Win?"Win":"Loss")} | launch {m.Quality:P0} | +{m.Coins} SUPI")),"Achievements","Transaction history","Main menu");
        }
        void Settings()
        {
            var s=_profile.Settings;
            string cameraMode=_arena.DynamicCamera?"Dynamic":"Classic top-down";
            Show(ScreenMode.Settings,"Settings",$"Master {s.MasterVolume:P0} | Music {s.MusicVolume:P0} | SFX {s.EffectsVolume:P0}\nAI difficulty {_difficulty}\nQuality {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n{DisplayStatusSummary()}\nCamera shake: {(s.CameraShake?"On":"Off")}\nCamera: {cameraMode} (session only)\nKeyboard: arrows, SPACE, ESC, F3, F11",
                "Volume +","Volume -","Music +","Music -","SFX +","SFX -","Change difficulty","Cycle graphics quality","Display settings","Toggle camera shake","Toggle camera mode","VFX quality","Accessibility","Keyboard controls","How to play","Main menu");
            _hud.ShowSettingsShowcase(
                $"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]} • VFX {VfxQualitySettings.Tier}\n{DisplayStatusSummary()}\nCamera shake: {(s.CameraShake?"On":"Off")} • AI: {_difficulty}\nCamera: {cameraMode} (session only)",
                $"Master {s.MasterVolume:P0}  •  Music {s.MusicVolume:P0}\nEffects {s.EffectsVolume:P0}",
                $"HUD {s.HudScale:P0}  •  High contrast {(s.HighContrast?"On":"Off")}\nReduced motion {(s.ReducedMotion?"On":"Off")}",
                $"{LaunchControls()}\n{BattleControls()}\n{ReplayControls()}");
        }
        void ApplySettings(ProfileSettings s)
        {
            _audio.ApplyVolumes(s);_arena.CameraShake=s.CameraShake;
            _arena.SetReducedMotion(s.ReducedMotion);_preview.SetReducedMotion(s.ReducedMotion);_preview.SetHighContrast(s.HighContrast);_hud.SetAccessibility(s.HudScale,s.HighContrast);
            _hud.SetPresentationReducedMotion(s.ReducedMotion);
            if(_impactFeedback){_impactFeedback.Clear();_impactFeedback.Tick(0,s.ReducedMotion,s.HighContrast);}
            if(!Application.isEditor&&(OfflineRegression.IsRequested||OnlineSmokeDriver.IsRequested))return;
            if(s.QualityLevel>=0&&s.QualityLevel<QualitySettings.names.Length)DisplaySettingsManager.Instance?.ApplyGraphicsQuality(s.QualityLevel);
        }
        void VfxQualityMenu()
        {
            var actions=new List<string>{"VFX Low","VFX Medium","VFX High","VFX Ultra","Toggle VFX post FX"};
            if(IsVfxTestbedAvailable)actions.Add("VFX testbed");
            actions.Add("Settings");actions.Add("Main menu");
            Show(ScreenMode.Settings,"VFX quality",$"Current tier: {VfxQualitySettings.Tier}\nPost FX: {(VfxQualitySettings.PostFxEnabled?"On":"Off")}\nLow uses fewer effects; High is the verified visual baseline.\nSession only • no effect on physics or save data.",actions.ToArray());
        }
        void AccessibilitySettings()
        {
            var s=_profile.Settings;
            Show(ScreenMode.Settings,"Accessibility",$"HUD scale {s.HudScale:P0}\nHigh contrast: {(s.HighContrast?"On":"Off")}\nReduced motion: {(s.ReducedMotion?"On":"Off")}\nImpact feedback: {(_impactFeedbackEnabled?"On":"Off")} (session only)",
                "HUD scale +","HUD scale -","Toggle high contrast","Toggle reduced motion","Toggle impact feedback","Settings","Main menu");
            _hud.SetMenuActionAvailability("HUD scale +",s.HudScale<1.25f-.0001f,"Maximum 125%.");
            _hud.SetMenuActionAvailability("HUD scale -",s.HudScale>1f+.0001f,"Minimum 100%.");
        }
        void EditAccessibility(string action)
        {
            var s=_profile.Settings;
            switch(action)
            {
                case "HUD scale +":s.HudScale=Mathf.Min(1.25f,s.HudScale+.05f);break;
                case "HUD scale -":s.HudScale=Mathf.Max(1,s.HudScale-.05f);break;
                case "Toggle high contrast":s.HighContrast=!s.HighContrast;break;
                case "Toggle reduced motion":s.ReducedMotion=!s.ReducedMotion;break;
            }
            if(_profile.UpdateSettings(s))ApplySettings(s);
            AccessibilitySettings();_hud.RestoreMenuActionFocus(action);
        }
        void EditSettings(string action)
        {
            var s=_profile.Settings;
            switch(action)
            {
                case "Volume +":case "Volume -":s.MasterVolume=Mathf.Clamp01(s.MasterVolume+(action.EndsWith("+")?.1f:-.1f));break;
                case "Music +":case "Music -":s.MusicVolume=Mathf.Clamp01(s.MusicVolume+(action.EndsWith("+")?.1f:-.1f));break;
                case "SFX +":case "SFX -":s.EffectsVolume=Mathf.Clamp01(s.EffectsVolume+(action.EndsWith("+")?.1f:-.1f));break;
                case "Cycle graphics quality":s.QualityLevel=(QualitySettings.GetQualityLevel()+1)%QualitySettings.names.Length;break;
                case "Toggle camera shake":s.CameraShake=!s.CameraShake;break;
            }
            if(_profile.UpdateSettings(s))ApplySettings(s);
            Settings();_hud.RestoreMenuActionFocus(action);
        }
        void HandleAction(string action)
        {
            if(HandleDisplayAction(action))return;
            if(HandleVfxTestbedAction(action))return;
            if(OfflineRegression.IsRequested && (_screen==ScreenMode.Battle||action=="Exit"))
                Debug.Log("QA HUD action="+action+" screen="+_screen+" frame="+Time.frameCount+" focus="+Application.isFocused+" keyboard="+(Keyboard.current?.deviceId.ToString()??"none"));
            _audio.UiClick();
            if(HandleTutorialAction(action))return;
            if(HandleLabAction(action))return;
            if(action=="Execute launch"&&_screen==ScreenMode.Launch){StartMatch();return;}
            if(_screen==ScreenMode.Online && action!="Main menu")
            {
                HandleOnlineAction(action);return;
            }
            if(HandleEncounterAction(action))return;
            switch(action)
            {
                case "Play":_mode=MatchMode.SinglePlayer;Configuration();break;
                case "Practice":_mode=MatchMode.Practice;Configuration();break;
                case "Career":Career();break;
                case "Start career match":_encounter=null;_tournamentRunId=null;_tournamentRound=null;_mode=MatchMode.Career;Configuration();break;
                case "Tournaments":Tournaments();break;
                case "Next tournament round":NextTournamentRound();break;
                case "Retry tournament save":RetryTournamentResult();break;
                case "Tournament battle":Intro();break;
                case "Abandon tournament":
                    var run=_profile.ActiveTournament;if(run!=null)_profile.AbandonTournament(run.RunId);_tournamentRound=null;_tournamentRunId=null;Tournaments();break;
                case "Challenges":Challenges();break;
                case "Configure":if(_screen!=ScreenMode.Results)_mode=MatchMode.SinglePlayer;Configuration();break;
                case "Next blade":CyclePart(0,PartKind.Blade);break;
                case "Next ratchet":CyclePart(1,PartKind.Ratchet);break;
                case "Next tip":CyclePart(2,PartKind.Tip);break;
                case "Toggle spin direction":_direction=_direction==SpinDirection.Right?SpinDirection.Left:SpinDirection.Right;Configuration();_hud.RestoreMenuActionFocus(action);break;
                case "Save configuration":
                    bool saved=_profile.Equip(_selected[0].Id,_selected[1].Id,_selected[2].Id,_direction);
                    Show(ScreenMode.Configuration,saved?"Configuration saved":"Save unavailable",saved?"Your equipped parts and spin direction will be restored on startup.":_profile.LastError??"Only owned parts can be saved.","Back to configuration","Main menu");break;
                case "Change difficulty":
                    if(_screen==ScreenMode.Configuration&&_mode==MatchMode.Career)break;
                    _difficulty=(Difficulty)(((int)_difficulty+1)%3);var settings=_profile.Settings;settings.Difficulty=_difficulty;_profile.UpdateSettings(settings);
                    if(_screen==ScreenMode.Settings)Settings();else Configuration();_hud.RestoreMenuActionFocus(action);break;
                case "Select stadium":case "Select another stadium":if(FixedRound==null)Stadium();break;
                case "Start battle":
                    if(_screen==ScreenMode.Configuration&&FixedRound==null){Intro();if(_screen==ScreenMode.Intro)PrepareLaunch();}
                    break;
                case "Confirm arena":Intro();break;
                case "Back to configuration":Configuration();break;
                case "Prepare launch":PrepareLaunch();break;
                case "Rematch":Intro();break;
                case "Next arena":if(_screen==ScreenMode.Results&&_mode==MatchMode.SinglePlayer&&FixedRound==null)Stadium();break;
                case "Replay":StartIndexedPlayback(_match.Replay,_stadium,_offlineParts,EquippedCosmetic,false,_offlineDirections);break;
                case "Match analytics":MatchAnalytics();break;
                case "Results overview":Results();break;
                case "Replays":ShowReplayLibrary();break;
                case "Play saved replay":PlaySavedReplay();break;
                case "Delete saved replay":ConfirmDeleteReplay();break;
                case "Confirm replay deletion":DeleteReplay();break;
                case "Shop":Shop();break;
                case "Confirm purchase":ConfirmPurchase();break;
                case "Inventory":Inventory();break;
                case "Clear cosmetic":_profile.EquipCosmetic("");_arena.SetCosmetic(null);Inventory();break;
                case "Statistics":Statistics();break;
                case "Achievements":
                    Show(ScreenMode.Statistics,"Achievements",string.Join("\n",new[]{"First victory","Perfect launch","Ten-win streak","Circuit contender","Burst specialist","Stability master"}.Select(a=>a+" — "+(_profile.Achievements.Contains(a)?"Unlocked":"Locked")))+"\nTournament champion — "+(_profile.CompletedTournaments>0?"Unlocked":"Locked"),"Statistics","Career","Main menu");break;
                case "Transaction history":
                    Show(ScreenMode.Statistics,"SUPI ledger",string.Join("\n",_profile.Transactions.AsEnumerable().Reverse().Take(30).Select(t=>$"{t.Type} | {t.Reason} | {t.Amount:+#;-#;0} SUPI → {t.NewBalance}")),"Statistics","Main menu");break;
                case "Settings":Settings();break;
                case "VFX quality":if(_screen==ScreenMode.Settings)VfxQualityMenu();break;
                case "VFX Low":case "VFX Medium":case "VFX High":case "VFX Ultra":
                    if(_screen==ScreenMode.Settings&&Enum.TryParse(action.Substring(4),out VfxQualityTier tier))
                    {VfxQualitySettings.SetTier(tier);VfxQualityMenu();_hud.RestoreMenuActionFocus(action);}break;
                case "Toggle VFX post FX":
                    if(_screen==ScreenMode.Settings){VfxQualitySettings.SetPostFx(!VfxQualitySettings.PostFxEnabled);VfxQualityMenu();_hud.RestoreMenuActionFocus(action);}break;
                case "Accessibility":AccessibilitySettings();break;
                case "HUD scale +":case "HUD scale -":case "Toggle high contrast":case "Toggle reduced motion":EditAccessibility(action);break;
                case "Toggle impact feedback":
                    if(_screen==ScreenMode.Settings)
                    {
                        _impactFeedbackEnabled=!_impactFeedbackEnabled;
                        if(_impactFeedback)_impactFeedback.SetEnabled(_impactFeedbackEnabled);
                        AccessibilitySettings();_hud.RestoreMenuActionFocus(action);
                    }
                    break;
                case "Toggle telemetry":_debug=!_debug;break;
                case "Toggle follow camera":_arena.SetFollowLocal(!_arena.FollowLocal);break;
                case "Replay pause":case "Replay resume":if(_screen==ScreenMode.Replay)_replayPaused=action=="Replay pause";break;
                case "Replay restart":if(_screen==ScreenMode.Replay)RestartPlayback();break;
                case "Replay slower":if(_screen==ScreenMode.Replay)_replaySpeed=Mathf.Max(.25f,_replaySpeed*.5f);break;
                case "Replay faster":if(_screen==ScreenMode.Replay)_replaySpeed=Mathf.Min(4,_replaySpeed*2);break;
                case "Replay previous 5s":case "Replay next 5s":if(_screen==ScreenMode.Replay){_replayPaused=true;SeekPlayback(_replayTime+(action=="Replay next 5s"?5f:-5f));}break;
                case "Replay inspection":if(_screen==ScreenMode.Replay){_replayInspect=!_replayInspect;if(_replayInspect)_replayPaused=true;}break;
                case "Return to results":case "Return to archive":if(_screen==ScreenMode.Replay)EndReplay();break;
                case "Keyboard controls":ShowInputSettings();break;
                case "Reset keyboard defaults":_input.ResetDefaults();ShowInputSettings();break;
                case "Toggle camera mode":
                    if(_screen==ScreenMode.Settings)
                    {
                        // This preference belongs to the current arena session, not the save profile.
                        _arena.SetDynamicCamera(!_arena.DynamicCamera);
                        Settings();_hud.RestoreMenuActionFocus(action);
                    }
                    break;
                case "Volume +":case "Volume -":case "Music +":case "Music -":case "SFX +":case "SFX -":case "Cycle graphics quality":case "Toggle camera shake":EditSettings(action);break;
                case "Multiplayer":OpenOnline();break;
                case "Main menu":Menu();break;
                case "Exit":Application.Quit();break;
                default:
                    if(action.StartsWith("Competitors: ")&&_screen==ScreenMode.Configuration&&_mode==MatchMode.SinglePlayer)
                    {CycleNormalCompetitorCount();Configuration();_hud.RestoreMenuActionFocus("Competitors: "+OfflineCompetitorCount);}
                    else if(action.StartsWith("Rebind: "))BeginInputRebind(action);
                    else if(action.StartsWith("Saved replay: "))SelectReplay(action);
                    else if(action.StartsWith("Preview arena: ")){_stadium=_catalog.Stadiums.First(s=>action=="Preview arena: "+s.DisplayName);Stadium();_hud.RestoreMenuActionFocus(action);}
                    else if(action.StartsWith("Inspect: "))InspectShop(action.Substring("Inspect: ".Length));
                    else if(action.StartsWith("Equip cosmetic: ")){
                        var c=_catalog.Cosmetics.FirstOrDefault(x=>x&&action=="Equip cosmetic: "+x.DisplayName);
                        if(c&&_profile.EquipCosmetic(c.Id))_arena.SetCosmetic(c);Inventory();
                    }
                    else if(action.StartsWith("Enter cup: ")){
                        var cup=_profile.TournamentDefinitions.FirstOrDefault(x=>action=="Enter cup: "+x.Name);
                        if(cup!=null&&_profile.StartTournament(cup.Id))NextTournamentRound();else Tournaments();
                    }
                    else if(action.StartsWith("Claim: ")){
                        if(_challengeActions.TryGetValue(action,out var challengeId))
                            _challengeNotice=_profile.ClaimChallenge(challengeId)?"Reward claimed.":_profile.LastError??"Reward unavailable.";
                        Challenges();_hud.RestoreMenuActionFocus(action);
                    }
                    break;
            }
        }
        void OpenOnline()
        {
            _screen=ScreenMode.Online;_lobbyKey="";_lastOnlinePhase=null;_lastOnlineRound=-1;
            _editingRoom=false;
            if(string.IsNullOrEmpty(_roomCode))_roomCode=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();
            // Both peers resolve replicated choices against the same published catalog.
            _onlineA=new[]{_catalog.Parts.First(p=>p.Id=="blade_ember"),_catalog.Parts.First(p=>p.Id=="ratchet_standard"),_catalog.Parts.First(p=>p.Id=="tip_ball")};
            _onlineB=(TopPart[])_onlineA.Clone();
            if(!_online.IsStarting&&!_online.IsConnected&&!_online.IsRecovering&&!_online.IsLeaving)_online.Configure(_catalog);
            ClearOnlineSelection();
            BindTextKeyboard();
            RefreshOnline();
        }
        void BindTextKeyboard()
        {
            if(_textKeyboard==Keyboard.current)return;
            if(_textKeyboard!=null)_textKeyboard.onTextInput-=OnRoomText;
            _textKeyboard=Keyboard.current;
            if(_textKeyboard!=null)_textKeyboard.onTextInput+=OnRoomText;
        }
        void OnRoomText(char c)
        {
            if(_screen!=ScreenMode.Online||!_editingRoom||_roomCode.Length>=OnlineRoomCode.MaxLength)return;
            if(OnlineRoomCode.IsInputCharacter(c)){_roomCode+=c;_lobbyKey="";}
        }
        void RefreshOnline()
        {
            var match=_online.Match;
            string status=_online.Status, body;
            string[] actions;
            if(match==null||!match.IsSpawned)
            {
                body=OnlineOfflineBody();actions=OnlineOfflineActions();
            }
            else
            {
                body=$"Room: {_online.ShareCode} • Round {match.Round} • {match.PlayerCount}/{match.RoomCapacity} players\n{match.Phase} — {status}\n"+OnlineRoster(match)+"\n"+OnlineConfigurationSummary(match);
                if(!string.IsNullOrEmpty(_online.LobbyNotice))body+="\n"+_online.LobbyNotice;
                if(match.Phase==OnlineMatchPhase.Finished)
                {
                    body+=$"\n{(match.Winner<0?"Draw":match.Winner==match.LocalSlot?"VICTORY":"DEFEAT")} • {match.Reason} • {match.Elapsed:F1}s\n"+
                        string.Join("\n",Enumerable.Range(0,match.CompetitorCount).Select(i=>$"Slot {i+1}: #{match.GetPlacement(i)} • {match.GetKnockouts(i)} KO • {OnlineLaunchLine(match,i)} • {(match.GetRematch(i)?"Rematch ready":"Waiting")}"))+
                        "\nNo local SUPI awarded for online matches.\n"+(match.LocalSlot==0?_onlineArchiveStatus:"Full replay is recorded by host only.");
                    if(!match.CanRequestRematch)body+="\nRematch unavailable or already requested; waiting for other players.";
                    actions=new[]{"Request rematch","Copy room code","Leave room","Main menu"};
                }
                else if(match.Phase==OnlineMatchPhase.Disconnected){body+="\nRoom interrupted. Waiting for a fresh round.";actions=new[]{"Copy room code","Leave room","Main menu"};}
                else actions=OnlineLobbyActions(match);
            }
            string key=body+string.Join("|",actions);
            if(key==_lobbyKey)return;
            _lobbyKey=key;
            Show(ScreenMode.Online,"ONLINE  /  FUSION",body,actions);
            if(match&&match.IsSpawned){_hud.SetOnlineRosterColors(true);ShowOnlineLoadoutPreview(match);}
            if(match&&match.IsSpawned&&match.LocalSlot==0&&match.Phase==OnlineMatchPhase.Ready)
                _hud.SetMenuActionAvailability("Start match",match.CanStartMatch,"At least two players must be ready.");
            if(match&&match.Phase==OnlineMatchPhase.Finished)
            {
                _hud.SetMenuActionAvailability("Request rematch",match.CanRequestRematch,"Waiting for eligible players.");
                _hud.EnableArenaInspection(enabled=>_arena.SetResultInspection(enabled));
                _hud.EnableResultShowcase(_arena.SetResultViewport,match.Winner<0?"DRAW":match.Winner==match.LocalSlot?"VICTORY":"DEFEAT",$"{match.Reason}  /  {match.Elapsed:F1}s");
            }
        }
        async void HandleOnlineAction(string action)
        {
            try
            {
                if(action.StartsWith("Room capacity: ")&&!_online.IsConnected&&!_online.IsStarting)
                    _onlineCapacity=_onlineCapacity>=8?2:_onlineCapacity+1;
                else switch(action)
                {
                    case "Execute launch":SubmitMeasuredOnlineLaunch(_online.Match);return;
                    case "Host room":_editingRoom=false;_lobbyKey="";await _online.HostAsync(_roomCode,_onlineCapacity);break;
                    case "Join room":_editingRoom=false;_lobbyKey="";await _online.JoinAsync(_roomCode);break;
                    case "Rejoin previous room":await ReconnectOnlineAsync();break;
                    case "Edit room code":_editingRoom=!_editingRoom;break;
                    case "New room code":_roomCode=Guid.NewGuid().ToString("N").Substring(0,8).ToUpperInvariant();break;
                    case "Copy room code":GUIUtility.systemCopyBuffer=_online.IsConnected?_online.ShareCode:_roomCode;break;
                    case "Paste room code":_roomCode=(GUIUtility.systemCopyBuffer??"").Trim(' ','\t','\r','\n');break;
                    case "Ready":_online.SetReady(true);break;
                    case "Not ready":_online.SetReady(false);break;
                    case "Start match":_online.StartMatch();break;
                    case "Toggle follow camera":_arena.SetFollowLocal(!_arena.FollowLocal);return;
                    case "Toggle telemetry":_debug=!_debug;return;
                    case "Request rematch":_online.RequestRematch();break;
                    case "Leave room":case "Cancel connection":ArchiveOnlineMatches();await _online.LeaveAsync();if(this&&_screen==ScreenMode.Online)ResetOnlinePresentation();break;
                    case "Online next blade":case "Online next ratchet":case "Online next tip":case "Online spin direction":case "Online next arena":ChangeOnlineSelection(action);break;
                }
                _lobbyKey="";
                if(this&&_screen==ScreenMode.Online)RefreshOnline();
            }
            catch(Exception ex){Debug.LogWarning("Online session: "+ex.Message);if(this&&_screen==ScreenMode.Online)RefreshOnline();}
        }
        void UpdateOnline(Keyboard keyboard)
        {
            BindTextKeyboard();
            if(_editingRoom&&keyboard!=null&&keyboard.backspaceKey.wasPressedThisFrame&&_roomCode.Length>0)
                _roomCode=_roomCode.Substring(0,_roomCode.Length-1);
            var match=_online.Match;
            if(!match||!match.IsSpawned){ResetOnlinePresentation();RefreshOnline();return;}
            bool changed=match.Phase!=_lastOnlinePhase||match.Round!=_lastOnlineRound;
            if(changed)
            {
                _lastOnlinePhase=match.Phase;_lastOnlineRound=match.Round;_lobbyKey="";
                if(match.Phase==OnlineMatchPhase.Launching)
                {
                    ResetLaunchFeedback();
                    HideOnlineLoadoutPreview();
                    _launchTime=0;_charge=0;_aim=0;_tilt=8;
                    ClearOnlineSelection();
                    BuildOnlineArena(match);
                    _arena.SetCameraPhase(ArenaCameraPhase.Launch);
                }
                if(match.Phase==OnlineMatchPhase.Running){if(_arena.VisualCount!=match.CompetitorCount||_onlineStates==null)BuildOnlineArena(match);_audio.Launch();_arena.LaunchEffects();}
                if(match.Phase==OnlineMatchPhase.Finished&&RenderOnlineArena(match,false)){ConsumeOnlineImpacts(match);_arena.PresentMatchResult(match.Winner,match.Reason);_arena.SetCameraPhase(ArenaCameraPhase.Results,match.Winner);_audio.Finish(match.Winner,match.LocalSlot,match.Reason==FinishReason.Burst);if(match.Winner==match.LocalSlot)_arena.VictoryEffects();}
                if(match.Phase==OnlineMatchPhase.Disconnected||match.Phase==OnlineMatchPhase.WaitingForPlayers||match.Phase==OnlineMatchPhase.Ready){_arena.SetVisible(false);_audio.StopSpin();_audio.StopTransientEffects();_simulationDebug.SetVisible(false);ClearOnlineSelection();ResetOnlineImpacts();}
            }
            if(match.Phase==OnlineMatchPhase.Launching)
            {
                bool canSubmit=match.CanSubmitLaunch;
                if(canSubmit&&!changed&&keyboard!=null&&_input.Pressed(CombatAction.Launch))
                {
                    // Commit the same displayed launch signature as the pointer path.
                    HandleOnlineAction("Execute launch");
                }
                if(match.CanSubmitLaunch)
                {
                    _launchTime+=Time.unscaledDeltaTime;_charge=Mathf.PingPong(_launchTime*.85f,1);
                    if(keyboard!=null)
                    {
                        float dt=Time.unscaledDeltaTime;
                        _aim=Mathf.Clamp(_aim+_input.AimAxis*55*dt,-45,45);
                        _tilt=Mathf.Clamp(_tilt+_input.TiltAxis*20*dt,0,25);
                    }
                }
                PresentOnlineLaunch(match);
                return;
            }
            if(match.Phase==OnlineMatchPhase.Running)
            {
                // Consume authoritative contact events before presenting their pose.
                if(_onlineStates==null||_onlineStates.Length!=match.CompetitorCount||_arena.VisualCount!=match.CompetitorCount)
                    if(!BuildOnlineArena(match))return;
                ConsumeOnlineImpacts(match);
                if(!RenderOnlineArena(match,true))return;
                _simulationDebug.SetVisible(_debug);
                if(_debug)_simulationDebug.Render(match.RenderA,match.RenderB);
                _audio.UpdateIndexedMotion(_onlineStates);
                _hud.SetIndexedLiveLayout(ActualIndexedLiveBattle());
                _hud.ShowBattle(_onlineStates,_onlineEliminated,_onlineNames,match.LocalSlot,match.Elapsed,
                    LaunchBattleStatus(_debug?$"Fusion tick {_online.Runner.Tick} • local slot {match.LocalSlot}":"HOST-AUTHORITATIVE MATCH  •  ESC leave"),_debug);
                if(match.LocalSlot>=0&&!match.IsEliminated(match.LocalSlot))_online.SubmitControl(_hud.DisplayConfirmationVisible?Vector2.zero:_input.BattleDirection);
                if(match.LocalSlot>=0)_hud.ShowTacticalFeedbackWithMomentum(match.GetControl(match.LocalSlot),match.GetState(match.LocalSlot).ControlEnergySpent,BattleControls(),match.GetState(match.LocalSlot).HitMomentum);
                _hud.ShowBattleActions(new[]{"Toggle telemetry","Toggle follow camera","Main menu"});
                PublishIndexedLivePlayfield();
                return;
            }
            if(match.Phase==OnlineMatchPhase.Finished)ConsumeOnlineImpacts(match);
            RefreshOnline();
        }
        void OnDestroy()
        {
            CloseDisplayUi();
            if(_screen==ScreenMode.VfxTestbed)CloseVfxTestbed();
            StopLab();
            if(_match!=null)_match.Simulation.Collided-=OnImpact;
            if(_textKeyboard!=null)_textKeyboard.onTextInput-=OnRoomText;
        }
    }
}
