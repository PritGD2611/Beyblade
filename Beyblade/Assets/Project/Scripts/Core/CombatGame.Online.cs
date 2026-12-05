using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BeybladeCombat
{
    public sealed partial class CombatGame
    {
        int[] _pendingOnlineParts;
        SpinDirection _pendingOnlineDirection;
        int _pendingOnlineStadium=-1;
        float _pendingOnlineDeadline;
        string _onlineSelectionNotice="";
        OnlineMatchState _onlineImpactMatch;
        int _onlineImpactRound=-1, _onlineImpactSequence;
        string _onlineArchiveStatus="";
        int _onlineCapacity=4;
        TopState[] _onlineStates;
        bool[] _onlineEliminated;
        string[] _onlineNames;
        ModelPreview _onlineArenaPreview;
        OnlineMatchState _onlineLoadoutMatch;
        int _onlineLoadoutRound=-1, _onlineLoadoutSlot=-1, _onlineLoadoutRevision=-1;
        TopSpec? _onlineCurrentSpec, _onlinePreviousSpec;
        float _onlineLoadoutChangedAt;
        string _lastOnlineSelectionAction;
        void ArchiveOnlineMatches()
        {
            if(!_online||_replayLibrary==null)return;
            while(_online.TryConsumeCompletedHostMatch(out var completed))
            {
                var configs=new ReplayTopConfiguration[completed.Loadouts.Count];
                for(int slot=0;slot<configs.Length;slot++)
                {
                    var l=completed.Loadouts[slot];
                    var parts=ResolveOnlineParts(new[]{l.Blade,l.Ratchet,l.Tip});
                    if(parts!=null)configs[slot]=ReplayConfig(parts,l.Direction,slot==0?_profile.EquippedCosmetic:"");
                }
                if(configs.Any(c=>c==null)||completed.StadiumIndex<0||completed.StadiumIndex>=_catalog.Stadiums.Length)
                {_onlineArchiveStatus="Host replay unavailable: catalog reference missing.";continue;}
                var ok=_replayLibrary.SaveAuthoritativeOnlineIndexed(System.Guid.NewGuid().ToString("N"),_catalog.Stadiums[completed.StadiumIndex].Id,configs,completed.Match);
                _onlineArchiveStatus=ok?"Host replay saved. Leave room and open Replays to watch.":"Host replay unavailable: "+_replayLibrary.LastError;
                if(!ok)Debug.LogWarning(_onlineArchiveStatus);
                _lobbyKey="";
            }
        }

        void ResetOnlineImpacts()
        {
            _onlineImpactMatch=null;_onlineImpactRound=-1;_onlineImpactSequence=0;
            _simulationDebug.ClearImpacts();
        }

        // Consume only unseen sequence numbers; old overwritten events are deliberately
        // skipped, not replayed. The simulation is never driven by presentation events.
        void ConsumeOnlineImpacts(OnlineMatchState m)
        {
            if(!m||!m.IsSpawned||(m.Phase!=OnlineMatchPhase.Running&&m.Phase!=OnlineMatchPhase.Finished))return;
            if(_onlineImpactMatch!=m||_onlineImpactRound!=m.Round)
            {
                _onlineImpactMatch=m;_onlineImpactRound=m.Round;_onlineImpactSequence=0;
            }
            int latest=m.ImpactSequence;
            int first=System.Math.Max(_onlineImpactSequence+1,latest-OnlineMatchState.ImpactCapacity+1);
            for(int i=first;i<=latest;i++)
                if(m.TryGetImpact(i,out var impact))OnImpact(impact);
            _onlineImpactSequence=System.Math.Max(_onlineImpactSequence,latest);
        }

        void ClearOnlineSelection()
        {
            _pendingOnlineParts=null;_pendingOnlineStadium=-1;_onlineSelectionNotice="";
        }

        string OnlineOfflineBody()
        {
            string message=$"Room code: {_roomCode}\n{_online.Status}\n"+
                (_editingRoom?"Type region@room or a plain room name; Backspace to delete.":"Host with a plain room name, or join using the host's full region@room code.");
            if(_online.IsRecovering||_online.IsLeaving)message+="\nClosing the previous connection…";
            else if(_online.CanReconnect)message+=$"\nPrevious room: {_online.LastShareCode}. Rejoin starts a fresh round, not a resumed battle.";
            return message+$"\nHost room capacity: {_onlineCapacity} players\nOnline uses equal access to all published parts; no local SUPI rewards.";
        }

        string[] OnlineOfflineActions()
        {
            if(_online.IsRecovering||_online.IsLeaving)return new[]{"Main menu"};
            if(_online.IsStarting)return new[]{"Cancel connection","Main menu"};
            if(_online.IsConnected)return new[]{"Leave room","Main menu"};
            var actions=new List<string>();
            if(_online.CanReconnect)actions.Add("Rejoin previous room");
            actions.AddRange(new[]{"Host room","Join room","Room capacity: "+_onlineCapacity,"Edit room code","New room code","Copy room code","Paste room code","Main menu"});
            return actions.ToArray();
        }

        void ResetOnlinePresentation()
        {
            if(_lastOnlinePhase.HasValue)_audio.StopTransientEffects();
            _lastOnlinePhase=null;_lastOnlineRound=-1;
            _onlineStates=null;_onlineEliminated=null;_onlineNames=null;
            _arena.SetVisible(false);_simulationDebug.SetVisible(false);_audio.StopSpin();
            ResetOnlineImpacts();
            ClearOnlineSelection();
            HideOnlineLoadoutPreview();
            _onlineLoadoutMatch=null;_onlineCurrentSpec=null;_onlinePreviousSpec=null;_lastOnlineSelectionAction=null;
        }

        async Task ReconnectOnlineAsync()
        {
            if(!_online.CanReconnect)return;
            _editingRoom=false;_roomCode=_online.LastShareCode;_lobbyKey="";
            ResetOnlinePresentation();
            await _online.ReconnectAsync();
        }
        int[] OnlineIndices(OnlineMatchState m,int slot)
        {
            var l=m.GetLoadout(slot);return new[]{l.Blade,l.Ratchet,l.Tip};
        }
        TopPart[] OnlineParts(OnlineMatchState m,int slot)
            =>ResolveOnlineParts(OnlineIndices(m,slot));
        TopPart[] ResolveOnlineParts(int[] indices)
        {
            if(indices.Any(i=>i<0||i>=_catalog.Parts.Length))return null;
            var parts=indices.Select(i=>_catalog.Parts[i]).ToArray();
            if(parts.Any(p=>!p)||parts[0].Kind!=PartKind.Blade||parts[1].Kind!=PartKind.Ratchet||parts[2].Kind!=PartKind.Tip)return null;
            return parts;
        }
        string OnlineConfigurationSummary(OnlineMatchState m)
        {
            if(!m.IsSpawned)return "Waiting for room state.";
            var local=m.LocalSlot>=0?OnlineParts(m,m.LocalSlot):null;
            var arena=m.StadiumIndex>=0&&m.StadiumIndex<_catalog.Stadiums.Length?_catalog.Stadiums[m.StadiumIndex]:null;
            string text=$"Arena: {(arena?arena.DisplayName:"Synchronizing")} • {m.RoomCapacity} room slots (supports 2–8 players)";
            if(arena)text+="\n"+arena.Description;
            if(local==null)return "Your loadout: Synchronizing\n"+text+"\n"+_onlineSelectionNotice;
            var spec=Spec(local,m.LocalDirection);
            if(m.Phase==OnlineMatchPhase.Ready||m.Phase==OnlineMatchPhase.WaitingForPlayers)ObserveOnlineLoadout(m,spec);
            var p=BattleTuning.Current.GetProfile(spec);
            var archetype=BattleTuning.GetArchetype(spec);
            return $"Your loadout: {string.Join(" / ",local.Select(part=>part.DisplayName))} • {m.LocalDirection}\n"+
                $"{spec.Mass*1000:F0} g • Attack {spec.Attack:F2} • Defense {spec.Defense:F2}\nStamina {spec.Stamina:F2} • Balance {spec.Balance:F2}\n"+
                $"{archetype} — {OnlineArchetypeDescription(archetype)}\nLaunch range {p.MinRpm:N0}–{p.MaxRpm:N0} RPM\n"+
                string.Join("\n",local.Select(part=>$"{part.Kind}: {part.DisplayName} — {part.Description}"))+"\n"+text+"\n"+_onlineSelectionNotice;
        }

        static string OnlineArchetypeDescription(BattleArchetype archetype)
        {
            switch(archetype)
            {
                case BattleArchetype.Attack:return "Mobile, aggressive strikes.";
                case BattleArchetype.Defense:return "Resists incoming hits and displacement.";
                case BattleArchetype.Stamina:return "Preserves spin for longer battles.";
                default:return "Versatile blend of offense, defense and endurance.";
            }
        }

        void ObserveOnlineLoadout(OnlineMatchState m,TopSpec spec)
        {
            int slot=m.LocalSlot,revision=m.GetLoadoutRevision(slot);
            if(_onlineLoadoutMatch!=m||_onlineLoadoutRound!=m.Round||_onlineLoadoutSlot!=slot||!_onlineCurrentSpec.HasValue)
            {
                _onlineLoadoutMatch=m;_onlineLoadoutRound=m.Round;_onlineLoadoutSlot=slot;
                _onlineLoadoutRevision=revision;_onlineCurrentSpec=spec;_onlinePreviousSpec=null;_onlineLoadoutChangedAt=-1f;
                return;
            }
            if(_onlineLoadoutRevision==revision)return;
            _onlinePreviousSpec=_onlineCurrentSpec;_onlineCurrentSpec=spec;
            _onlineLoadoutRevision=revision;_onlineLoadoutChangedAt=Time.unscaledTime;
        }

        void HideOnlineLoadoutPreview()
        {
            if(_onlineArenaPreview)_onlineArenaPreview.Hide();
            if(_preview)_preview.Hide();
        }

        void ShowOnlineLoadoutPreview(OnlineMatchState m)
        {
            if(!m||!m.IsSpawned||(m.Phase!=OnlineMatchPhase.Ready&&m.Phase!=OnlineMatchPhase.WaitingForPlayers)||m.LocalSlot<0)return;
            var parts=OnlineParts(m,m.LocalSlot);
            if(parts==null||m.StadiumIndex<0||m.StadiumIndex>=_catalog.Stadiums.Length)return;
            var stadium=_catalog.Stadiums[m.StadiumIndex];
            if(!stadium||!stadium.Model)return;
            var spec=Spec(parts,m.LocalDirection);
            ObserveOnlineLoadout(m,spec);
            if(!_onlineArenaPreview)
            {
                var studio=new GameObject("Online arena preview studio");
                studio.transform.SetParent(transform,false);
                _onlineArenaPreview=studio.AddComponent<ModelPreview>();
            }
            _onlineArenaPreview.SetReducedMotion(_profile.Settings.ReducedMotion);
            _onlineArenaPreview.SetHighContrast(_profile.Settings.HighContrast);
            _onlineArenaPreview.SetPreviewAspect(1f);
            _onlineArenaPreview.ShowModel(stadium.Model);
            _preview.SetSpinDirection(m.LocalDirection);
            _preview.ShowParts(parts);
            int selectors=(_pendingOnlineParts==null&&_pendingOnlineStadium<0)?(m.CanSelectLoadout?4:0)+(m.CanSelectStadium?1:0):0;
            _hud.ShowOnlineLoadout(_preview,_onlineArenaPreview,spec,_onlinePreviousSpec,stadium.DisplayName,selectors,
                _onlineLoadoutChangedAt>=0f&&Time.unscaledTime-_onlineLoadoutChangedAt<.45f);
            if(selectors>0&&!string.IsNullOrEmpty(_lastOnlineSelectionAction))_hud.RestoreMenuActionFocus(_lastOnlineSelectionAction);
        }
        bool OnlineSelectionPending(OnlineMatchState m)
        {
            if(_pendingOnlineParts!=null&&m.LocalSlot>=0&&OnlineIndices(m,m.LocalSlot).SequenceEqual(_pendingOnlineParts)&&m.LocalDirection==_pendingOnlineDirection)
                _pendingOnlineParts=null;
            if(_pendingOnlineStadium==m.StadiumIndex)_pendingOnlineStadium=-1;
            bool waiting=_pendingOnlineParts!=null||_pendingOnlineStadium>=0;
            if(waiting&&Time.unscaledTime>_pendingOnlineDeadline)
            {ClearOnlineSelection();_onlineSelectionNotice="Selection was not confirmed. Try again.";return false;}
            if(!waiting&&_onlineSelectionNotice=="Synchronizing selection…")_onlineSelectionNotice="";
            return waiting;
        }
        string[] OnlineLobbyActions(OnlineMatchState m)
        {
            bool pending=OnlineSelectionPending(m);
            var actions=new List<string>();
            if(!pending)
            {
                if(m.CanSelectLoadout)actions.AddRange(new[]{"Online next blade","Online next ratchet","Online next tip","Online spin direction"});
                if(m.CanSelectStadium)actions.Add("Online next arena");
                if(m.Phase==OnlineMatchPhase.Ready&&m.LocalSlot>=0)actions.Add(m.GetReady(m.LocalSlot)?"Not ready":"Ready");
                if(m.LocalSlot==0&&m.Phase==OnlineMatchPhase.Ready)actions.Add("Start match");
            }
            actions.AddRange(new[]{"Copy room code","Leave room","Main menu"});
            return actions.ToArray();
        }
        void ChangeOnlineSelection(string action)
        {
            var m=_online.Match;
            if(!m||!m.IsSpawned||OnlineSelectionPending(m))return;
            if(action=="Online next arena")
            {
                if(!m.CanSelectStadium)return;
                int index=(m.StadiumIndex+1)%_catalog.Stadiums.Length;
                if(_online.SelectStadium(index))_pendingOnlineStadium=index;else return;
            }
            else
            {
                if(!m.CanSelectLoadout)return;
                var indices=OnlineIndices(m,m.LocalSlot);var direction=m.LocalDirection;
                if(action=="Online spin direction")direction=direction==SpinDirection.Right?SpinDirection.Left:SpinDirection.Right;
                else
                {
                    int slot=action=="Online next blade"?0:action=="Online next ratchet"?1:2;
                    var available=Enumerable.Range(0,_catalog.Parts.Length).Where(i=>_catalog.Parts[i].Kind==(PartKind)slot).ToArray();
                    if(available.Length==0)return;
                    indices[slot]=available[(System.Array.IndexOf(available,indices[slot])+1)%available.Length];
                }
                if(!_online.SelectLoadout(indices[0],indices[1],indices[2],direction))return;
                _pendingOnlineParts=indices;_pendingOnlineDirection=direction;
            }
            _pendingOnlineDeadline=Time.unscaledTime+5;
            _onlineSelectionNotice="Synchronizing selection…";
            _lastOnlineSelectionAction=action;
        }
        string OnlineSlotName(OnlineMatchState m,int slot)
        {
            var player=m.GetPlayer(slot);
            return player.IsRealPlayer?"Player "+player.PlayerId:null;
        }

        string OnlineRoster(OnlineMatchState m)
        {
            var names=new string[m.RoomCapacity];var ready=new bool[m.RoomCapacity];
            for(int i=0;i<names.Length;i++)
            {names[i]=OnlineSlotName(m,i);ready[i]=names[i]!=null&&m.GetReady(i);}
            var lines=GameHud.FormatLobbySlots(names,ready,m.RoomCapacity,0,m.LocalSlot).Split('\n');
            for(int i=0;i<lines.Length;i++)
            {
                if(names[i]==null)continue;
                var parts=OnlineParts(m,i);
                string color=ColorUtility.ToHtmlStringRGB(ArenaPresentation.CompetitorTint(i,m.LocalSlot));
                lines[i]+=$"  <color=#{color}>●</color> "+(parts==null?"Synchronizing loadout":string.Join(" / ",parts.Select(p=>p.DisplayName))+" • "+m.GetDirection(i));
            }
            return string.Join("\n",lines);
        }

        bool BuildOnlineArena(OnlineMatchState m)
        {
            _onlineArchiveStatus="";
            ResetOnlineImpacts();
            int count=m.CompetitorCount;
            if(count<2||count>8||m.StadiumIndex<0||m.StadiumIndex>=_catalog.Stadiums.Length)return false;
            var parts=new TopPart[count][];var directions=new SpinDirection[count];
            for(int i=0;i<count;i++)
            {
                parts[i]=OnlineParts(m,i);directions[i]=m.GetDirection(i);
                if(parts[i]==null){Debug.LogWarning("Online content mismatch.");return false;}
            }
            var stadium=_catalog.Stadiums[m.StadiumIndex];
            _onlineA=parts[0];_onlineB=parts[1];
            _onlineStates=new TopState[count];_onlineEliminated=new bool[count];_onlineNames=new string[count];
            for(int i=0;i<count;i++)_onlineNames[i]=(OnlineSlotName(m,i)??"Slot "+(i+1))+" / "+parts[i][0].DisplayName;
            _arena.SetLocalSlot(m.LocalSlot);_arena.SetCosmetic(EquippedCosmetic);
            _arena.Build(stadium,parts);_arena.SetVisible(true);
            _arena.SetSpinDirections(directions);
            _hud.ResetIndexedTelemetry();
            _simulationDebug.Configure(Spec(parts[0],directions[0]),Spec(parts[1],directions[1]),stadium.Spec,10,_arena.DebugSurfaceHeight);
            return true;
        }

        bool RenderOnlineArena(OnlineMatchState m,bool interpolate)
        {
            if(_onlineStates==null||_onlineStates.Length!=m.CompetitorCount||_arena.VisualCount!=m.CompetitorCount)
                if(!BuildOnlineArena(m))return false;
            for(int i=0;i<_onlineStates.Length;i++)
            {
                _onlineStates[i]=interpolate?m.GetRenderState(i):m.GetState(i);
                _onlineEliminated[i]=m.IsEliminated(i);
            }
            _arena.Render(_onlineStates,_onlineEliminated);
            return true;
        }
    }
}
