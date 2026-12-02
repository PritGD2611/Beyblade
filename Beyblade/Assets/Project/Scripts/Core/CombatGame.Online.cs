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
        void ArchiveOnlineMatches()
        {
            if(!_online||_replayLibrary==null)return;
            while(_online.TryConsumeCompletedHostMatch(out var completed))
            {
                var a=ResolveOnlineParts(new[]{completed.BladeA,completed.RatchetA,completed.TipA});
                var b=ResolveOnlineParts(new[]{completed.BladeB,completed.RatchetB,completed.TipB});
                if(a==null||b==null||completed.StadiumIndex<0||completed.StadiumIndex>=_catalog.Stadiums.Length)
                {_onlineArchiveStatus="Host replay unavailable: catalog reference missing.";continue;}
                var ok=_replayLibrary.SaveAuthoritativeOnline(System.Guid.NewGuid().ToString("N"),_catalog.Stadiums[completed.StadiumIndex].Id,
                    ReplayConfig(a,completed.DirectionA,_profile.EquippedCosmetic),ReplayConfig(b,completed.DirectionB),completed.Match);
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
            return message+"\nOnline uses equal access to all published parts; no local SUPI rewards.";
        }

        string[] OnlineOfflineActions()
        {
            if(_online.IsRecovering||_online.IsLeaving)return new[]{"Main menu"};
            if(_online.IsStarting)return new[]{"Cancel connection","Main menu"};
            if(_online.IsConnected)return new[]{"Leave room","Main menu"};
            var actions=new List<string>();
            if(_online.CanReconnect)actions.Add("Rejoin previous room");
            actions.AddRange(new[]{"Host room","Join room","Edit room code","New room code","Copy room code","Paste room code","Main menu"});
            return actions.ToArray();
        }

        void ResetOnlinePresentation()
        {
            if(_lastOnlinePhase.HasValue)_audio.StopTransientEffects();
            _lastOnlinePhase=null;_lastOnlineRound=-1;
            _arena.SetVisible(false);_simulationDebug.SetVisible(false);_audio.StopSpin();
            ResetOnlineImpacts();
            ClearOnlineSelection();
        }

        async Task ReconnectOnlineAsync()
        {
            if(!_online.CanReconnect)return;
            _editingRoom=false;_roomCode=_online.LastShareCode;_lobbyKey="";
            ResetOnlinePresentation();
            await _online.ReconnectAsync();
        }
        int[] OnlineIndices(OnlineMatchState m,int slot)=>slot==0
            ?new[]{m.BladeA,m.RatchetA,m.TipA}:new[]{m.BladeB,m.RatchetB,m.TipB};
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
            var a=OnlineParts(m,0);var b=OnlineParts(m,1);
            string name(TopPart[] parts)=>parts==null?"Synchronizing":string.Join(" / ",parts.Select(p=>p.DisplayName));
            string arena=m.StadiumIndex>=0&&m.StadiumIndex<_catalog.Stadiums.Length?_catalog.Stadiums[m.StadiumIndex].DisplayName:"Synchronizing";
            return $"A: {name(a)} • {m.DirectionA}\nB: {name(b)} • {m.DirectionB}\nArena: {arena}\n"+_onlineSelectionNotice;
        }
        bool OnlineSelectionPending(OnlineMatchState m)
        {
            if(_pendingOnlineParts!=null&&OnlineIndices(m,m.LocalSlot).SequenceEqual(_pendingOnlineParts)&&m.LocalDirection==_pendingOnlineDirection)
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
                if(m.Phase==OnlineMatchPhase.Ready)actions.Add((m.LocalSlot==0?m.ReadyA:m.ReadyB)?"Not ready":"Ready");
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
        }
        void BuildOnlineArena(OnlineMatchState m)
        {
            _onlineArchiveStatus="";
            ResetOnlineImpacts();
            var a=OnlineParts(m,0);var b=OnlineParts(m,1);
            if(a==null||b==null||m.StadiumIndex<0||m.StadiumIndex>=_catalog.Stadiums.Length)
            {Debug.LogWarning("Online content mismatch.");return;}
            var stadium=_catalog.Stadiums[m.StadiumIndex];
            _onlineA=a;_onlineB=b;
            _arena.SetLocalSlot(m.LocalSlot);_arena.SetCosmetic(EquippedCosmetic);
            _arena.Build(stadium,a,b);_arena.SetVisible(true);
            _arena.SetSpinDirections(m.DirectionA,m.DirectionB);
            _simulationDebug.Configure(Spec(a,m.DirectionA),Spec(b,m.DirectionB),stadium.Spec,10,_arena.DebugSurfaceHeight);
        }
    }
}
