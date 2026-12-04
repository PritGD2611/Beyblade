using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace BeybladeCombat
{
    public struct OnlineCompetitorSlot : INetworkStruct
    {
        public PlayerRef Player;
        public NetworkBool Ready, Launched, Rematch;
        public float LaunchCharge, LaunchQuality, LaunchRpm, LaunchTilt;
        public int Blade, Ratchet, Tip, Revision;
        public SpinDirection Direction;
        public Vector2 Control;
        public int ControlSequence, Placement, Knockouts;
        public FinishReason Elimination;
    }

    /// <summary>One host-owned authoritative battle. Slot indices never change in a locked round.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class OnlineMatchState : NetworkBehaviour
    {
        public const int MinCapacity = 2, MaxCapacity = 8, DefaultCapacity = 4;
        public const float LaunchTimeoutSeconds = 30f;
        public const int ImpactCapacity = 32;
        [Networked] public OnlineMatchPhase Phase { get; private set; }
        [Networked] public int RoomCapacity { get; private set; }
        [Networked] public int CompetitorCount { get; private set; }
        [Networked, Capacity(MaxCapacity)] public NetworkArray<OnlineCompetitorSlot> Slots => default;
        [Networked, Capacity(MaxCapacity)] public NetworkArray<NetworkTopSnapshot> Snapshots => default;
        [Networked] public int Round { get; private set; }
        [Networked] public int Winner { get; private set; }
        [Networked] public FinishReason Reason { get; private set; }
        [Networked] public float Elapsed { get; private set; }
        [Networked] public TickTimer LaunchDeadline { get; private set; }
        [Networked] public int StadiumIndex { get; private set; }
        [Networked] public int StadiumRevision { get; private set; }
        [Networked] public int ImpactSequence { get; private set; }
        [Networked] public NetworkBool LaunchTimedOut { get; private set; }
        [Networked, Capacity(ImpactCapacity)] public NetworkArray<NetworkImpact> RecentImpacts => default;

        private readonly TopState[] _render = new TopState[MaxCapacity];
        private readonly TopSpec[] _specs = new TopSpec[MaxCapacity];
        private readonly LaunchSignature[] _launches = new LaunchSignature[MaxCapacity];
        private readonly OnlineLoadout?[] _pendingLoadout = new OnlineLoadout?[MaxCapacity];
        private readonly bool?[] _pendingReady = new bool?[MaxCapacity];
        private readonly LaunchSignature?[] _pendingLaunch = new LaunchSignature?[MaxCapacity];
        private readonly float[] _pendingLaunchCharge = new float[MaxCapacity];
        private readonly bool[] _pendingRematch = new bool[MaxCapacity];
        private readonly OnlineControlInbox[] _controls = new OnlineControlInbox[MaxCapacity];
        private readonly HashSet<PlayerRef> _departed = new HashSet<PlayerRef>();
        private readonly List<PlayerRef> _committed = new List<PlayerRef>(MaxCapacity);
        private readonly List<int> _disconnectedSlots = new List<int>(MaxCapacity);
        private readonly OnlineReadyDispatch _readyDispatch = new OnlineReadyDispatch();
        private CombatCatalog _catalog;
        private OnlineLoadout _initialA, _initialB;
        private int _initialStadium, _initialCapacity;
        private int? _pendingStadium;
        private bool _pendingStart, _configured;
        private StadiumSpec _stadium;
        private BattleMatch _match;
        private Action<OnlineCompletedMatch> _completionSink;
        private int _renderRound = -1;
        private int _localLaunchRound = -1, _localRematchRound = -1;
        private int _localControlRound = -1, _localControlSequence, _lastControlX, _lastControlY;
        private float _nextControlSend;
        private int ControlMaxAgeTicks => Mathf.Max(1, Mathf.CeilToInt(OnlineControlRules.StaleSeconds / Runner.DeltaTime));

        public bool IsSpawned { get; private set; }
        public static bool ValidCapacity(int capacity) => capacity >= MinCapacity && capacity <= MaxCapacity;
        private bool ValidSlot(int slot) => (uint)slot < MaxCapacity;
        private OnlineCompetitorSlot Cell(int slot) => ValidSlot(slot) ? Slots.Get(slot) : default;
        public PlayerRef GetPlayer(int slot) => Cell(slot).Player;
        public bool GetReady(int slot) => Cell(slot).Ready;
        public bool GetLaunched(int slot) => Cell(slot).Launched;
        /// <summary>Returns the accepted timing marker; legacy callers may only supply quality.</summary>
        public bool TryGetLaunchTiming(int slot, out float charge, out float quality)
        {
            var s = Cell(slot);
            charge = s.LaunchCharge; quality = s.LaunchQuality;
            return s.Launched && charge >= 0f;
        }
        public float GetLaunchQuality(int slot) => Cell(slot).LaunchQuality;
        public float GetLaunchRpm(int slot) => Cell(slot).LaunchRpm;
        public float GetLaunchTilt(int slot) => Cell(slot).LaunchTilt;
        public bool GetRematch(int slot) => Cell(slot).Rematch;
        public int GetLoadoutRevision(int slot) => Cell(slot).Revision;
        public OnlineLoadout GetLoadout(int slot)
        {
            var s = Cell(slot);
            return new OnlineLoadout(s.Blade, s.Ratchet, s.Tip, s.Direction);
        }
        public SpinDirection GetDirection(int slot) => Cell(slot).Direction;
        public Vector2 GetControl(int slot) => Cell(slot).Control;
        public int GetControlSequence(int slot) => Cell(slot).ControlSequence;
        public FinishReason GetEliminationReason(int slot) => Cell(slot).Elimination;
        public bool IsEliminated(int slot) => GetEliminationReason(slot) != FinishReason.None;
        public int GetPlacement(int slot) => Cell(slot).Placement;
        public int GetKnockouts(int slot) => Cell(slot).Knockouts;
        public TopState GetState(int slot) => ValidSlot(slot) ? Snapshots.Get(slot).ToState() : default;
        public TopState GetRenderState(int slot) => ValidSlot(slot) ? _render[slot] : default;
        public int PlayerCount
        {
            get { int n = 0; for (int i = 0; i < CompetitorCount; i++) if (GetPlayer(i).IsRealPlayer) n++; return n; }
        }
        public int RemainingCount
        {
            get { int n = 0; for (int i = 0; i < CompetitorCount; i++) if (!IsEliminated(i)) n++; return n; }
        }
        public int LocalSlot => IsSpawned ? Slot(Runner.LocalPlayer) : -1;
        public SpinDirection LocalDirection => GetDirection(LocalSlot);
        private bool Lobby => Phase == OnlineMatchPhase.Ready || Phase == OnlineMatchPhase.WaitingForPlayers;
        public bool CanSelectLoadout => IsSpawned && Lobby && LocalSlot >= 0 && !GetReady(LocalSlot);
        public bool CanSelectStadium => IsSpawned && LocalSlot == 0 && Lobby && !AnyReady();
        public bool CanStart => IsSpawned && HasStateAuthority && Phase == OnlineMatchPhase.Ready &&
            PlayerCount >= MinCapacity && AllPresentReady();
        public bool CanStartMatch => CanStart;
        public float RemainingLaunchSeconds => IsSpawned && Phase == OnlineMatchPhase.Launching
            ? LaunchDeadline.RemainingTime(Runner) ?? 0f : 0f;
        public bool LocalLaunchPending => IsSpawned && Phase == OnlineMatchPhase.Launching &&
            LocalSlot >= 0 && _localLaunchRound == Round && !GetLaunched(LocalSlot);
        public bool CanSubmitLaunch => IsSpawned && Phase == OnlineMatchPhase.Launching &&
            LocalSlot >= 0 && _localLaunchRound != Round && !LaunchDeadline.Expired(Runner) && !GetLaunched(LocalSlot);
        public bool CanRequestRematch => IsSpawned && Phase == OnlineMatchPhase.Finished && LocalSlot >= 0 &&
            PlayerCount >= MinCapacity && _localRematchRound != Round && !GetRematch(LocalSlot);
        public string LobbyNotice => IsSpawned && LaunchTimedOut ? OnlineLobbyFeedback.TimeoutNotice : "";
        public BattleMatch CompletedHostMatch => IsSpawned && HasStateAuthority && Runner.IsServer &&
            Phase == OnlineMatchPhase.Finished && _match != null && _match.Finished ? _match : null;

        // Compatibility views for existing duel clients and QA. The wire has only indexed fields.
        public PlayerRef PlayerA => GetPlayer(0); public PlayerRef PlayerB => GetPlayer(1);
        public NetworkBool ReadyA => GetReady(0); public NetworkBool ReadyB => GetReady(1);
        public NetworkBool LaunchedA => GetLaunched(0); public NetworkBool LaunchedB => GetLaunched(1);
        public NetworkBool RematchA => GetRematch(0); public NetworkBool RematchB => GetRematch(1);
        public int BladeA => GetLoadout(0).Blade; public int BladeB => GetLoadout(1).Blade;
        public int RatchetA => GetLoadout(0).Ratchet; public int RatchetB => GetLoadout(1).Ratchet;
        public int TipA => GetLoadout(0).Tip; public int TipB => GetLoadout(1).Tip;
        public SpinDirection DirectionA => GetDirection(0); public SpinDirection DirectionB => GetDirection(1);
        public int LoadoutRevisionA => GetLoadoutRevision(0); public int LoadoutRevisionB => GetLoadoutRevision(1);
        public int ControlSequenceA => GetControlSequence(0); public int ControlSequenceB => GetControlSequence(1);
        public Vector2 ControlA => GetControl(0); public Vector2 ControlB => GetControl(1);
        public NetworkTopSnapshot SnapshotA => Snapshots.Get(0); public NetworkTopSnapshot SnapshotB => Snapshots.Get(1);
        public TopState A => GetState(0); public TopState B => GetState(1);
        public TopState RenderA => GetRenderState(0); public TopState RenderB => GetRenderState(1);

        internal void ConfigureAuthority(CombatCatalog catalog, OnlineLoadout a, OnlineLoadout b, int stadium, int capacity)
        {
            if (!ValidCapacity(capacity)) throw new ArgumentOutOfRangeException(nameof(capacity));
            _catalog = catalog; _initialA = a; _initialB = b; _initialStadium = stadium;
            _initialCapacity = capacity; _configured = true;
        }
        internal void SetCompletionSink(Action<OnlineCompletedMatch> sink) => _completionSink = sink;
        internal void ConfigureLocalCatalog(CombatCatalog catalog)
        { if (IsSpawned && !HasStateAuthority && catalog) _catalog = catalog; }

        public override void Spawned()
        {
            IsSpawned = true;
            for (int i = 0; i < MaxCapacity; i++) _controls[i] = new OnlineControlInbox();
            if (!HasStateAuthority) { _catalog = CombatCatalog.Load(); return; }
            RoomCapacity = _initialCapacity;
            CompetitorCount = 1;
            Slots.Set(0, new OnlineCompetitorSlot { Player = Runner.LocalPlayer });
            ApplyLoadout(0, _initialA);
            ApplyStadium(_initialStadium);
            ResetRound();
        }
        public override void Despawned(NetworkRunner runner, bool hasState)
        { IsSpawned = false; _completionSink = null; ReleaseMatch(); }
        internal void NotifyPlayerLeft(PlayerRef player)
        { if (IsSpawned && HasStateAuthority && player.IsRealPlayer) _departed.Add(player); }
        internal bool AdmissionOpen => Lobby || Phase == OnlineMatchPhase.Finished;

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.IsServer || !Runner.IsForward || !_configured) return;
            // Preserve a host choice when roster changes invalidate other pending intents.
            if (Lobby && _pendingStadium.HasValue && !AnyReady())
            { ApplyStadium(_pendingStadium.Value); _pendingStadium = null; }
            SyncPlayers();
            ApplyPendingRequests();
            if (_pendingStart)
            {
                _pendingStart = false;
                if (CanStart)
                {
                    Phase = OnlineMatchPhase.Launching;
                    LaunchDeadline = TickTimer.CreateFromSeconds(Runner, LaunchTimeoutSeconds);
                    LaunchTimedOut = false;
                }
            }
            if (Phase == OnlineMatchPhase.Launching)
            {
                if (LaunchDeadline.Expired(Runner))
                {
                    ResetRound(); LaunchTimedOut = true;
                    return;
                }
                if (AllLaunched())
                {
                    var specs = new TopSpec[CompetitorCount];
                    var launches = new LaunchSignature[CompetitorCount];
                    Array.Copy(_specs, specs, CompetitorCount);
                    Array.Copy(_launches, launches, CompetitorCount);
                    _match = new BattleMatch(specs, _stadium, launches);
                    _match.Simulation.Collided += RecordImpact;
                    Phase = OnlineMatchPhase.Running;
                    LaunchDeadline = default;
                    Publish();
                    if (_match.Finished) FinishMatch();
                    return;
                }
            }
            if (Phase == OnlineMatchPhase.Running)
            {
                if (!_match.Finished)
                {
                    ApplyControls();
                    _match.Step(Runner.DeltaTime);
                }
                Publish();
                if (_match.Finished) FinishMatch();
            }
            else if (Phase == OnlineMatchPhase.Finished && PlayerCount >= MinCapacity && AllRematched())
                ResetRound();
        }

        private void SyncPlayers()
        {
            _committed.Clear();
            foreach (PlayerRef p in Runner.CommittedPlayers)
                if (p.IsRealPlayer) _committed.Add(p);
            bool changed = false;
            bool wasLaunching = Phase == OnlineMatchPhase.Launching;
            _disconnectedSlots.Clear();
            for (int i = 1; i < CompetitorCount; i++)
            {
                var s = Cell(i);
                if (!s.Player.IsRealPlayer || (_committed.Contains(s.Player) && !_departed.Contains(s.Player))) continue;
                s.Player = PlayerRef.None; s.Ready = s.Rematch = false;
                s.Control = Vector2.zero; s.ControlSequence = 0;
                Slots.Set(i, s); _controls[i].Reset();
                changed = true;
                if (Phase == OnlineMatchPhase.Running && _match != null && !_match.Finished)
                    _disconnectedSlots.Add(i);
            }
            _departed.Clear();
            if (Phase == OnlineMatchPhase.Running)
            {
                if (_disconnectedSlots.Count > 0) _match.DisconnectMany(_disconnectedSlots.ToArray());
                return;
            }
            if (wasLaunching && !changed) return;
            bool newcomer = false;
            foreach (PlayerRef p in _committed)
                if (Slot(p) < 0) { newcomer = true; break; }
            // Keep result indices frozen unless an actual replacement joins or everyone rematches.
            if (Phase == OnlineMatchPhase.Finished && !newcomer) return;
            if (changed || newcomer)
            {
                CompactRoster();
                foreach (PlayerRef p in _committed)
                {
                    if (Slot(p) >= 0 || CompetitorCount >= RoomCapacity) continue;
                    int i = CompetitorCount++;
                    Slots.Set(i, new OnlineCompetitorSlot { Player = p });
                    ApplyLoadout(i, _initialB);
                    Runner.SetPlayerAlwaysInterested(p, Object, true);
                }
                ResetRound();
            }
        }
        private void CompactRoster()
        {
            int count = 0;
            int old = CompetitorCount;
            for (int i = 0; i < old; i++)
            {
                var cell = Cell(i);
                if (!cell.Player.IsRealPlayer) continue;
                if (i != count) { Slots.Set(count, cell); _specs[count] = _specs[i]; }
                count++;
            }
            for (int i = count; i < MaxCapacity; i++)
            { Slots.Set(i, default); _specs[i] = default; }
            CompetitorCount = count;
        }
        private void ResetRound()
        {
            CompactRoster();
            Round++;
            ClearRoundRequests();
            ReleaseMatch();
            Winner = -1; Reason = FinishReason.None; Elapsed = 0;
            LaunchDeadline = default; LaunchTimedOut = false; ImpactSequence = 0;
            ClearControls();
            for (int i = 0; i < MaxCapacity; i++)
            {
                var s = Cell(i);
                s.Ready = s.Launched = s.Rematch = false;
                s.LaunchCharge = -1f; s.LaunchQuality = s.LaunchRpm = s.LaunchTilt = 0f;
                s.Elimination = FinishReason.None; s.Placement = s.Knockouts = 0;
                Slots.Set(i, s); Snapshots.Set(i, default);
            }
            Phase = CompetitorCount >= MinCapacity ? OnlineMatchPhase.Ready : OnlineMatchPhase.WaitingForPlayers;
        }
        private void ClearRoundRequests()
        {
            Array.Clear(_launches, 0, MaxCapacity);
            Array.Clear(_pendingLoadout, 0, MaxCapacity);
            Array.Clear(_pendingReady, 0, MaxCapacity);
            Array.Clear(_pendingLaunch, 0, MaxCapacity);
            Array.Clear(_pendingRematch, 0, MaxCapacity);
            _pendingStadium = null; _pendingStart = false;
        }
        private void ReleaseMatch()
        {
            if (_match != null) _match.Simulation.Collided -= RecordImpact;
            _match = null;
        }
        private void ClearControls()
        {
            for (int i = 0; i < MaxCapacity; i++)
            {
                _controls[i]?.Reset();
                var s = Cell(i); s.Control = Vector2.zero; s.ControlSequence = 0; Slots.Set(i, s);
            }
        }
        private void ApplyControls()
        {
            int tick = Runner.Tick, age = ControlMaxAgeTicks;
            for (int i = 0; i < CompetitorCount; i++)
            {
                var s = Cell(i);
                s.Control = !s.Player.IsRealPlayer || _match.IsEliminated(i) ? Vector2.zero : _controls[i].Sample(tick, age);
                s.ControlSequence = _controls[i].Sequence;
                Slots.Set(i, s);
                _match.Simulation.SetControl(i, s.Control);
            }
        }
        private void Publish()
        {
            for (int i = 0; i < CompetitorCount; i++)
            {
                Snapshots.Set(i, NetworkTopSnapshot.From(_match.Simulation.GetState(i)));
                var s = Cell(i);
                s.Elimination = _match.GetEliminationReason(i);
                s.Placement = _match.GetPlacement(i);
                s.Knockouts = _match.GetKnockouts(i);
                Slots.Set(i, s);
            }
            Elapsed = _match.Simulation.Elapsed;
        }
        private void FinishMatch()
        {
            Winner = _match.Winner; Reason = _match.Reason;
            ClearControls(); Phase = OnlineMatchPhase.Finished;
            _match.Simulation.Collided -= RecordImpact;
            var loadouts = new OnlineLoadout[CompetitorCount];
            for (int i = 0; i < loadouts.Length; i++) loadouts[i] = GetLoadout(i);
            _completionSink?.Invoke(new OnlineCompletedMatch(_match, Round, loadouts, StadiumIndex));
        }
        private void RecordImpact(Impact impact)
        {
            int sequence = ImpactSequence + 1;
            RecentImpacts.Set((sequence - 1) % ImpactCapacity, NetworkImpact.From(sequence, impact));
            ImpactSequence = sequence;
        }
        public bool TryGetImpact(int sequence, out Impact impact)
        {
            impact = default;
            if (!IsSpawned || sequence <= 0 || sequence > ImpactSequence ||
                ImpactSequence - sequence >= ImpactCapacity) return false;
            var entry = RecentImpacts.Get((sequence - 1) % ImpactCapacity);
            if (entry.Sequence != sequence) return false;
            impact = entry.ToImpact(); return true;
        }
        private int Slot(PlayerRef player)
        {
            if (!player.IsRealPlayer) return -1;
            for (int i = 0; i < CompetitorCount; i++) if (GetPlayer(i) == player) return i;
            return -1;
        }
        private bool AnyReady()
        { for (int i = 0; i < CompetitorCount; i++) if (GetReady(i)) return true; return false; }
        private bool AllPresentReady()
        { for (int i = 0; i < CompetitorCount; i++) if (GetPlayer(i).IsRealPlayer && !GetReady(i)) return false; return true; }
        private bool AllLaunched()
        { for (int i = 0; i < CompetitorCount; i++) if (!GetLaunched(i)) return false; return true; }
        private bool AllRematched()
        { for (int i = 0; i < CompetitorCount; i++) if (GetPlayer(i).IsRealPlayer && !GetRematch(i)) return false; return true; }

        public bool StartRound()
        { if (!CanStart || _pendingStart) return false; _pendingStart = true; return true; }
        public bool StartMatch() => StartRound();
        public bool SetReady(bool ready)
        {
            if (!IsSpawned || Phase != OnlineMatchPhase.Ready || LocalSlot < 0) return false;
            int revision = GetLoadoutRevision(LocalSlot);
            if (HasStateAuthority) return QueueReady(LocalSlot, ready, revision, StadiumRevision);
            if (!_readyDispatch.TryDispatch(ready, GetReady(LocalSlot), Round, revision, StadiumRevision, Time.unscaledTime)) return false;
            RPC_Ready(Round, ready, revision, StadiumRevision); return true;
        }
        public bool SelectLoadout(int blade, int ratchet, int tip, SpinDirection direction)
        {
            var choice = new OnlineLoadout(blade, ratchet, tip, direction);
            if (!CanSelectLoadout || !choice.TryResolve(_catalog, out _)) return false;
            if (HasStateAuthority) return QueueLoadout(LocalSlot, choice);
            RPC_Loadout(Round, blade, ratchet, tip, direction); return true;
        }
        public bool SelectStadium(int index)
        {
            if (!CanSelectStadium || !HasStateAuthority || !OnlineLoadout.TryStadium(_catalog, index, out _)) return false;
            for (int i = 0; i < CompetitorCount; i++) if (_pendingReady[i] == true) return false;
            _pendingStadium = index; return true;
        }
        public bool SubmitLaunch(LaunchSignature launch) => SubmitLaunch(launch, -1f);

        /// <summary>Submits the actual marker position alongside the existing launch signature.</summary>
        public bool SubmitLaunch(LaunchSignature launch, float charge)
        {
            if (!CanSubmitLaunch || launch.Direction != LocalDirection ||
                !GetLoadout(LocalSlot).TryResolve(_catalog, out var spec) ||
                !OnlineLaunchRules.TryValidateForSpec(launch.Rpm, launch.Angle, launch.Aim, launch.Quality, spec, out var validated) ||
                !OnlineLaunchRules.ValidTiming(charge, validated.Quality)) return false;
            if (HasStateAuthority) { if (!QueueLaunch(LocalSlot, validated, charge)) return false; }
            else RPC_Launch(Round, validated.Rpm, validated.Angle, validated.Aim, validated.Quality, charge);
            _localLaunchRound = Round; return true;
        }
        public bool RequestRematch()
        {
            if (!CanRequestRematch) return false;
            if (HasStateAuthority) { if (!QueueRematch(LocalSlot)) return false; }
            else RPC_Rematch(Round);
            _localRematchRound = Round; return true;
        }
        public bool SubmitControl(Vector2 direction)
        {
            if (!IsSpawned || Phase != OnlineMatchPhase.Running || LocalSlot < 0 || IsEliminated(LocalSlot) ||
                !OnlineControlRules.TryQuantize(direction, out int x, out int y)) return false;
            if (_localControlRound != Round)
            {
                _localControlRound = Round; _localControlSequence = _lastControlX = _lastControlY = 0; _nextControlSend = 0f;
            }
            float now = Time.unscaledTime;
            bool neutralRelease = x == 0 && y == 0 && (_lastControlX != 0 || _lastControlY != 0);
            if ((now < _nextControlSend && !neutralRelease) || _localControlSequence == int.MaxValue) return false;
            int sequence = ++_localControlSequence;
            bool accepted;
            if (HasStateAuthority) accepted = QueueControl(LocalSlot, sequence, x, y, Runner.Tick);
            else { RPC_Control(Round, sequence, x, y); accepted = true; }
            if (accepted) { _lastControlX = x; _lastControlY = y; _nextControlSend = now + OnlineControlRules.SendIntervalSeconds; }
            return accepted;
        }
        private bool ValidRpc(int round, RpcInfo info, OnlineMatchPhase phase) =>
            IsSpawned && HasStateAuthority && Runner.IsServer && Runner.IsPlayerCommitted(info.Source) &&
            !_departed.Contains(info.Source) && round == Round && Phase == phase;
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Unreliable, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Control(int round, int sequence, int x, int y, RpcInfo info = default)
        {
            if (ValidRpc(round, info, OnlineMatchPhase.Running)) QueueControl(Slot(info.Source), sequence, x, y, info.Tick);
        }
        private bool QueueControl(int slot, int sequence, int x, int y, int sentTick) =>
            Phase == OnlineMatchPhase.Running && slot >= 0 && slot < CompetitorCount && !IsEliminated(slot) &&
            _controls[slot].TryQueue(sequence, x, y, sentTick, Runner.Tick, ControlMaxAgeTicks);
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Ready(int round, NetworkBool ready, int loadoutRevision, int stadiumRevision, RpcInfo info = default)
        {
            if (ValidRpc(round, info, OnlineMatchPhase.Ready)) QueueReady(Slot(info.Source), ready, loadoutRevision, stadiumRevision);
        }
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Loadout(int round, int blade, int ratchet, int tip, SpinDirection direction, RpcInfo info = default)
        {
            if (ValidRpc(round, info, OnlineMatchPhase.Ready) || ValidRpc(round, info, OnlineMatchPhase.WaitingForPlayers))
                QueueLoadout(Slot(info.Source), new OnlineLoadout(blade, ratchet, tip, direction));
        }
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Launch(int round, float rpm, float angle, float aim, float quality, float charge = -1f, RpcInfo info = default)
        {
            if (!ValidRpc(round, info, OnlineMatchPhase.Launching) || LaunchDeadline.Expired(Runner)) return;
            int slot = Slot(info.Source);
            if (slot < 0 || GetLaunched(slot)) return;
            if (OnlineLaunchRules.TryValidateForSpec(rpm, angle, aim, quality, _specs[slot], out var launch) &&
                OnlineLaunchRules.ValidTiming(charge, launch.Quality)) QueueLaunch(slot, launch, charge);
        }
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Rematch(int round, RpcInfo info = default)
        {
            if (ValidRpc(round, info, OnlineMatchPhase.Finished)) QueueRematch(Slot(info.Source));
        }
        private bool QueueReady(int slot, bool ready, int loadoutRevision, int stadiumRevision)
        {
            if (Phase != OnlineMatchPhase.Ready || slot < 0 || slot >= CompetitorCount ||
                !OnlineLobbyRules.CanQueueReady(ready, loadoutRevision, stadiumRevision, GetLoadoutRevision(slot),
                    StadiumRevision, _pendingLoadout[slot].HasValue, _pendingStadium.HasValue) ||
                (_pendingReady[slot] ?? GetReady(slot)) == ready) return false;
            _pendingReady[slot] = ready; return true;
        }
        private bool QueueLoadout(int slot, OnlineLoadout choice)
        {
            if (!Lobby || slot < 0 || slot >= CompetitorCount || GetReady(slot) ||
                _pendingReady[slot] == true || !choice.TryResolve(_catalog, out _)) return false;
            _pendingLoadout[slot] = choice; return true;
        }
        private void ApplyLoadout(int slot, OnlineLoadout choice)
        {
            if (!choice.TryResolve(_catalog, out var spec)) return;
            _specs[slot] = spec;
            var s = Cell(slot);
            s.Blade = choice.Blade; s.Ratchet = choice.Ratchet; s.Tip = choice.Tip;
            s.Direction = choice.Direction; s.Revision++;
            Slots.Set(slot, s);
        }
        private void ApplyStadium(int index)
        {
            if (!OnlineLoadout.TryStadium(_catalog, index, out var spec)) return;
            _stadium = spec; StadiumIndex = index; StadiumRevision++;
        }
        private bool QueueLaunch(int slot, LaunchSignature launch, float charge)
        {
            if (Phase != OnlineMatchPhase.Launching || LaunchDeadline.Expired(Runner) || slot < 0 ||
                slot >= CompetitorCount || !OnlineLobbyRules.CanQueueOnce(GetLaunched(slot), _pendingLaunch[slot].HasValue)) return false;
            _pendingLaunch[slot] = launch; _pendingLaunchCharge[slot] = charge; return true;
        }
        private bool QueueRematch(int slot)
        {
            if (Phase != OnlineMatchPhase.Finished || PlayerCount < MinCapacity || slot < 0 ||
                slot >= CompetitorCount || !OnlineLobbyRules.CanQueueOnce(GetRematch(slot), _pendingRematch[slot])) return false;
            _pendingRematch[slot] = true; return true;
        }
        private void ApplyPendingRequests()
        {
            for (int i = 0; i < CompetitorCount; i++)
            {
                if (!GetPlayer(i).IsRealPlayer) continue;
                if (Lobby)
                {
                    if (_pendingLoadout[i].HasValue && !GetReady(i)) ApplyLoadout(i, _pendingLoadout[i].Value);
                    if (_pendingReady[i].HasValue)
                    { var s = Cell(i); s.Ready = _pendingReady[i].Value; Slots.Set(i, s); }
                }
                else if (Phase == OnlineMatchPhase.Launching && !LaunchDeadline.Expired(Runner) && _pendingLaunch[i].HasValue)
                {
                    var accepted = _pendingLaunch[i].Value;
                    var s = Cell(i); s.Launched = true;
                    s.LaunchCharge = _pendingLaunchCharge[i]; s.LaunchQuality = accepted.Quality;
                    s.LaunchRpm = accepted.Rpm; s.LaunchTilt = accepted.Angle;
                    Slots.Set(i, s); _launches[i] = accepted;
                }
                else if (Phase == OnlineMatchPhase.Finished && _pendingRematch[i])
                { var s = Cell(i); s.Rematch = true; Slots.Set(i, s); }
            }
            Array.Clear(_pendingLoadout, 0, MaxCapacity);
            Array.Clear(_pendingReady, 0, MaxCapacity);
            Array.Clear(_pendingLaunch, 0, MaxCapacity);
            Array.Clear(_pendingRematch, 0, MaxCapacity);
            _pendingStadium = null;
        }
        public override void Render()
        {
            for (int i = 0; i < CompetitorCount; i++) _render[i] = GetState(i);
            if (HasStateAuthority || Phase != OnlineMatchPhase.Running || _renderRound != Round)
            { _renderRound = Round; return; }
            if (!TryGetSnapshotsBuffers(out var from, out var to, out float alpha)) return;
            var rounds = GetPropertyReader<int>(nameof(Round));
            var phases = GetPropertyReader<OnlineMatchPhase>(nameof(Phase));
            if (rounds.Read(from) != Round || rounds.Read(to) != Round ||
                phases.Read(from) != OnlineMatchPhase.Running || phases.Read(to) != OnlineMatchPhase.Running) return;
            var reader = GetArrayReader<NetworkTopSnapshot>(nameof(Snapshots));
            var a = reader.Read(from); var b = reader.Read(to);
            for (int i = 0; i < CompetitorCount; i++) _render[i] = NetworkTopSnapshot.Interpolate(a[i], b[i], alpha);
        }
    }
}
