using Fusion;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>A two-player room's single authoritative battle and replicated result.</summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class OnlineMatchState : NetworkBehaviour
    {
        public const float LaunchTimeoutSeconds = 30f;
        public const int ImpactCapacity = 8;

        [Networked] public OnlineMatchPhase Phase { get; private set; }
        [Networked] public PlayerRef PlayerA { get; private set; }
        [Networked] public PlayerRef PlayerB { get; private set; }
        [Networked] public NetworkBool ReadyA { get; private set; }
        [Networked] public NetworkBool ReadyB { get; private set; }
        [Networked] public NetworkBool LaunchedA { get; private set; }
        [Networked] public NetworkBool LaunchedB { get; private set; }
        [Networked] public NetworkBool RematchA { get; private set; }
        [Networked] public NetworkBool RematchB { get; private set; }
        [Networked] public int Round { get; private set; }
        [Networked] public int Winner { get; private set; }
        [Networked] public FinishReason Reason { get; private set; }
        [Networked] public float Elapsed { get; private set; }
        [Networked] public TickTimer LaunchDeadline { get; private set; }
        [Networked] public SpinDirection DirectionA { get; private set; }
        [Networked] public SpinDirection DirectionB { get; private set; }
        [Networked] public int BladeA { get; private set; }
        [Networked] public int RatchetA { get; private set; }
        [Networked] public int TipA { get; private set; }
        [Networked] public int BladeB { get; private set; }
        [Networked] public int RatchetB { get; private set; }
        [Networked] public int TipB { get; private set; }
        [Networked] public int StadiumIndex { get; private set; }
        [Networked] public int LoadoutRevisionA { get; private set; }
        [Networked] public int LoadoutRevisionB { get; private set; }
        [Networked] public int StadiumRevision { get; private set; }
        [Networked] public NetworkTopSnapshot SnapshotA { get; private set; }
        [Networked] public NetworkTopSnapshot SnapshotB { get; private set; }
        [Networked] public int ImpactSequence { get; private set; }
        [Networked, Capacity(ImpactCapacity)] public NetworkArray<NetworkImpact> RecentImpacts => default;
        [Networked] public int ControlSequenceA { get; private set; }
        [Networked] public int ControlSequenceB { get; private set; }
        [Networked] public Vector2 ControlA { get; private set; }
        [Networked] public Vector2 ControlB { get; private set; }
        public TopState A => SnapshotA.ToState();
        public TopState B => SnapshotB.ToState();
        public TopState RenderA { get; private set; }
        public TopState RenderB { get; private set; }
        public bool IsSpawned { get; private set; }
        /// <summary>Finished host-owned match for local archival only; consume before rematch or leaving.
        /// Never step or modify the returned completed match.</summary>
        public BattleMatch CompletedHostMatch => IsSpawned && HasStateAuthority && Runner.IsServer &&
            Phase == OnlineMatchPhase.Finished && _match != null && _match.Finished ? _match : null;
        public int LocalSlot => IsSpawned ? Slot(Runner.LocalPlayer) : -1;
        public SpinDirection LocalDirection => LocalSlot == 1 ? DirectionB : DirectionA;
        public bool CanSelectLoadout => IsSpawned && Phase == OnlineMatchPhase.Ready &&
            (LocalSlot == 0 ? !ReadyA : LocalSlot == 1 && !ReadyB);
        public bool CanSelectStadium => IsSpawned && LocalSlot == 0 &&
            (Phase == OnlineMatchPhase.Ready || Phase == OnlineMatchPhase.WaitingForPlayers) && !ReadyA && !ReadyB;
        public float RemainingLaunchSeconds => IsSpawned && Phase == OnlineMatchPhase.Launching
            ? LaunchDeadline.RemainingTime(Runner) ?? 0f : 0f;
        public bool LocalLaunchPending => IsSpawned && Phase == OnlineMatchPhase.Launching &&
            LocalSlot >= 0 && _localLaunchRound == Round &&
            !(LocalSlot == 0 ? (bool)LaunchedA : (bool)LaunchedB);
        public bool CanSubmitLaunch => IsSpawned && Phase == OnlineMatchPhase.Launching &&
            LocalSlot >= 0 && _localLaunchRound != Round && !LaunchDeadline.Expired(Runner) &&
            !(LocalSlot == 0 ? (bool)LaunchedA : (bool)LaunchedB);
        public bool CanRequestRematch => IsSpawned && Phase == OnlineMatchPhase.Finished &&
            LocalSlot >= 0 && PlayerB.IsRealPlayer && _localRematchRound != Round &&
            !(LocalSlot == 0 ? (bool)RematchA : (bool)RematchB);
        private readonly OnlineLobbyFeedback _lobbyFeedback = new OnlineLobbyFeedback();
        public string LobbyNotice => IsSpawned
            ? _lobbyFeedback.Observe(Phase, Round, LoadoutRevisionB, PlayerB.IsRealPlayer) : "";

        private TopSpec _specA, _specB;
        private StadiumSpec _stadium;
        private CombatCatalog _catalog;
        private OnlineLoadout _initialA, _initialB;
        private int _initialStadium;
        private OnlineLoadout? _pendingLoadoutA, _pendingLoadoutB;
        private int? _pendingStadium;
        private LaunchSignature _launchA, _launchB;
        private BattleMatch _match;
        private System.Action<OnlineCompletedMatch> _completionSink;
        private bool _configured;
        private int _renderRound = -1;
        private bool? _pendingReadyA, _pendingReadyB;
        private LaunchSignature? _pendingLaunchA, _pendingLaunchB;
        private bool _pendingRematchA, _pendingRematchB;
        private bool _guestDeparted;
        private int _localLaunchRound = -1, _localRematchRound = -1;
        private readonly OnlineReadyDispatch _readyDispatch = new OnlineReadyDispatch();
        private readonly OnlineControlInbox _controlA = new OnlineControlInbox();
        private readonly OnlineControlInbox _controlB = new OnlineControlInbox();
        private int _localControlRound = -1, _localControlSequence, _lastControlX, _lastControlY;
        private float _nextControlSend;
        private int ControlMaxAgeTicks => Mathf.Max(1, Mathf.CeilToInt(OnlineControlRules.StaleSeconds / Runner.DeltaTime));

        // Called by the host before Fusion invokes Spawned. Never called by a client.
        internal void ConfigureAuthority(CombatCatalog catalog, OnlineLoadout a, OnlineLoadout b, int stadium)
        {
            _catalog = catalog;
            _initialA = a;
            _initialB = b;
            _initialStadium = stadium;
            _configured = true;
        }

        // Local host-only callback, installed before spawn; not a networked field or RPC.
        internal void SetCompletionSink(System.Action<OnlineCompletedMatch> sink) => _completionSink = sink;

        public override void Spawned()
        {
            IsSpawned = true;
            if (HasStateAuthority)
            {
                PlayerA = Runner.LocalPlayer;
                PlayerB = PlayerRef.None;
                ApplyLoadout(0, _initialA);
                ApplyLoadout(1, _initialB);
                ApplyStadium(_initialStadium);
                ResetRound(OnlineMatchPhase.WaitingForPlayers);
            }
            else _catalog = CombatCatalog.Load();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            IsSpawned = false;
            _completionSink = null;
            ReleaseMatch();
        }

        internal void ConfigureLocalCatalog(CombatCatalog catalog)
        {
            if (IsSpawned && !HasStateAuthority && catalog) _catalog = catalog;
        }

        // A newly connected guest can reuse a PlayerRef. The leave callback is
        // an additional signal so a replacement never inherits the old round.
        internal void NotifyPlayerLeft(PlayerRef player)
        {
            if (IsSpawned && HasStateAuthority && player.IsRealPlayer && player == PlayerB)
                _guestDeparted = true;
        }

        public override void FixedUpdateNetwork()
        {
            // Only the authoritative forward simulation mutates the plain C# BattleMatch.
            if (!HasStateAuthority || !Runner.IsServer || !Runner.IsForward || !_configured)
                return;

            // A join can reset round-local pending requests. Commit any waiting-room
            // stadium selection first so the host's choice survives guest arrival.
            if (Phase == OnlineMatchPhase.WaitingForPlayers && _pendingStadium.HasValue)
            {
                ApplyStadium(_pendingStadium.Value);
                _pendingStadium = null;
            }
            SyncPlayers();
            ApplyPendingRequests();
            if (Phase == OnlineMatchPhase.Ready && ReadyA && ReadyB)
            {
                Phase = OnlineMatchPhase.Launching;
                LaunchDeadline = TickTimer.CreateFromSeconds(Runner, LaunchTimeoutSeconds);
            }

            if (Phase == OnlineMatchPhase.Launching)
            {
                if (LaunchDeadline.Expired(Runner))
                {
                    ResetRound(OnlineMatchPhase.Ready);
                    _lobbyFeedback.RecordTimeout(Round, LoadoutRevisionB);
                    return;
                }

                if (LaunchedA && LaunchedB)
                {
                    _match = new BattleMatch(_specA, _specB, _stadium, _launchA, _launchB);
                    _match.Simulation.Collided += RecordImpact;
                    Phase = OnlineMatchPhase.Running;
                    LaunchDeadline = default;
                    Publish();
                    return;
                }
            }

            if (Phase == OnlineMatchPhase.Running)
            {
                ApplyControls();
                _match.Step(Runner.DeltaTime);
                Publish();
                if (_match.Finished)
                {
                    Winner = _match.Winner;
                    Reason = _match.Reason;
                    ClearControls();
                    Phase = OnlineMatchPhase.Finished;
                    // Capture while this round's selections are still locked, before the
                    // next forward tick can replace the guest or reset the match.
                    _match.Simulation.Collided -= RecordImpact;
                    _completionSink?.Invoke(new OnlineCompletedMatch(_match, Round,
                        BladeA, RatchetA, TipA, DirectionA, BladeB, RatchetB, TipB, DirectionB, StadiumIndex));
                }
            }
            else if (Phase == OnlineMatchPhase.Finished && RematchA && RematchB)
            {
                ResetRound(OnlineMatchPhase.Ready);
            }
        }

        private void SyncPlayers()
        {
            PlayerRef guest = PlayerRef.None;
            bool guestStillPresent = false;
            // CommittedPlayers excludes connections already pending removal.
            foreach (PlayerRef player in Runner.CommittedPlayers)
            {
                if (!player.IsRealPlayer || player == PlayerA) continue;
                if (player == PlayerB) guestStillPresent = true;
                if (!guest.IsRealPlayer) guest = player;
            }

            if (PlayerB.IsRealPlayer && (!guestStillPresent || _guestDeparted))
            {
                PlayerB = PlayerRef.None;
                if (Phase == OnlineMatchPhase.Running || Phase == OnlineMatchPhase.Launching)
                {
                    Phase = OnlineMatchPhase.Disconnected;
                    Winner = -1;
                    Reason = FinishReason.None;
                    LaunchDeadline = default;
                    ClearRoundRequests();
                    ReleaseMatch();
                    ClearControls();
                    ReadyA = ReadyB = LaunchedA = LaunchedB = RematchA = RematchB = false;
                }
                else if (Phase != OnlineMatchPhase.Finished)
                    ResetRound(OnlineMatchPhase.WaitingForPlayers);
                else
                {
                    RematchA = RematchB = false;
                    _pendingRematchA = _pendingRematchB = false;
                }
            }

            _guestDeparted = false;
            if (!PlayerB.IsRealPlayer && guest.IsRealPlayer)
            {
                PlayerB = guest;
                Runner.SetPlayerAlwaysInterested(guest, Object, true);
                // A new guest must not inherit a previous guest's loadout.
                ApplyLoadout(1, _initialB);
                ResetRound(OnlineMatchPhase.Ready);
            }
        }

        private void ResetRound(OnlineMatchPhase phase)
        {
            Round++;
            ReadyA = ReadyB = LaunchedA = LaunchedB = RematchA = RematchB = false;
            ClearRoundRequests();
            ReleaseMatch();
            Winner = -1;
            Reason = FinishReason.None;
            Elapsed = 0;
            LaunchDeadline = default;
            SnapshotA = SnapshotB = default;
            ImpactSequence = 0;
            ClearControls();
            // Old ring cells are inaccessible until overwritten in the new round.
            Phase = phase;
        }

        private void ClearRoundRequests()
        {
            _launchA = _launchB = default;
            _pendingReadyA = _pendingReadyB = null;
            _pendingLoadoutA = _pendingLoadoutB = null;
            _pendingStadium = null;
            _pendingLaunchA = _pendingLaunchB = null;
            _pendingRematchA = _pendingRematchB = false;
        }

        private void ReleaseMatch()
        {
            if (_match != null) _match.Simulation.Collided -= RecordImpact;
            _match = null;
        }

        private void ClearControls()
        {
            _controlA.Reset(); _controlB.Reset();
            ControlA = ControlB = Vector2.zero;
            ControlSequenceA = ControlSequenceB = 0;
        }

        private void ApplyControls()
        {
            int tick = Runner.Tick;
            int age = ControlMaxAgeTicks;
            ControlA = _controlA.Sample(tick, age);
            ControlB = _controlB.Sample(tick, age);
            ControlSequenceA = _controlA.Sequence;
            ControlSequenceB = _controlB.Sequence;
            _match.Simulation.SetControl(0, ControlA);
            _match.Simulation.SetControl(1, ControlB);
        }

        private void RecordImpact(Impact impact)
        {
            // Only BattleMatch.Step in the authoritative forward tick produces these.
            int sequence = ImpactSequence + 1;
            RecentImpacts.Set((sequence - 1) % ImpactCapacity, NetworkImpact.From(sequence, impact));
            ImpactSequence = sequence;
        }

        /// <summary>Best-effort presentation history: events older than the last eight
        /// impacts may be overwritten if a peer misses snapshots. Never used for gameplay.</summary>
        public bool TryGetImpact(int sequence, out Impact impact)
        {
            impact = default;
            if (!IsSpawned || sequence <= 0 || sequence > ImpactSequence ||
                ImpactSequence - sequence >= ImpactCapacity) return false;
            var entry = RecentImpacts.Get((sequence - 1) % ImpactCapacity);
            if (entry.Sequence != sequence) return false;
            impact = entry.ToImpact();
            return true;
        }

        private void Publish()
        {
            SnapshotA = NetworkTopSnapshot.From(_match.Simulation.A);
            SnapshotB = NetworkTopSnapshot.From(_match.Simulation.B);
            Elapsed = _match.Simulation.Elapsed;
        }

        private int Slot(PlayerRef player)
        {
            if (!player.IsRealPlayer) return -1;
            if (player == PlayerA) return 0;
            if (player == PlayerB) return 1;
            return -1;
        }

        public bool SetReady(bool ready)
        {
            if (!IsSpawned || Phase != OnlineMatchPhase.Ready || LocalSlot < 0) return false;
            int revision = LocalSlot == 0 ? LoadoutRevisionA : LoadoutRevisionB;
            if (HasStateAuthority) return QueueReady(LocalSlot, ready, revision, StadiumRevision);
            bool confirmed = LocalSlot == 0 ? (bool)ReadyA : (bool)ReadyB;
            if (!_readyDispatch.TryDispatch(ready, confirmed, Round, revision, StadiumRevision, Time.unscaledTime))
                return false;
            RPC_Ready(Round, ready, revision, StadiumRevision);
            return true;
        }

        public bool SelectLoadout(int blade, int ratchet, int tip, SpinDirection direction)
        {
            var choice = new OnlineLoadout(blade, ratchet, tip, direction);
            if (!CanSelectLoadout || !choice.TryResolve(_catalog, out _)) return false;
            if (HasStateAuthority) return QueueLoadout(LocalSlot, choice);
            RPC_Loadout(Round, blade, ratchet, tip, direction);
            return true;
        }

        public bool SelectStadium(int index)
        {
            // Stadium is selected only by the host, no remote stadium RPC exists.
            if (!CanSelectStadium || !HasStateAuthority) return false;
            return QueueStadium(index);
        }

        public bool SubmitLaunch(LaunchSignature launch)
        {
            if (!CanSubmitLaunch || launch.Direction != LocalDirection) return false;
            if (!OnlineLaunchRules.TryValidate(launch.Rpm, launch.Angle, launch.Aim, launch.Quality,
                    LocalDirection, out var validated)) return false;
            if (HasStateAuthority)
            {
                if (!QueueLaunch(LocalSlot, validated)) return false;
            }
            else RPC_Launch(Round, validated.Rpm, validated.Angle, validated.Aim, validated.Quality);
            _localLaunchRound = Round;
            return true;
        }

        public bool RequestRematch()
        {
            if (!CanRequestRematch) return false;
            if (HasStateAuthority)
            {
                if (!QueueRematch(LocalSlot)) return false;
            }
            else RPC_Rematch(Round);
            _localRematchRound = Round;
            return true;
        }

        /// <summary>Call each rendered frame while running, including neutral when no direction is held.
        /// Sends bounded intent at most every 100 ms except an immediate release to neutral.</summary>
        public bool SubmitControl(Vector2 direction)
        {
            if (!IsSpawned || Phase != OnlineMatchPhase.Running || LocalSlot < 0 ||
                !OnlineControlRules.TryQuantize(direction, out int x, out int y)) return false;
            if (_localControlRound != Round)
            {
                _localControlRound = Round;
                _localControlSequence = _lastControlX = _lastControlY = 0;
                _nextControlSend = 0f;
            }
            float now = Time.unscaledTime;
            bool neutralRelease = x == 0 && y == 0 && (_lastControlX != 0 || _lastControlY != 0);
            if (now < _nextControlSend && !neutralRelease) return false;
            if (_localControlSequence == int.MaxValue) return false;
            int sequence = ++_localControlSequence;
            bool accepted;
            if (HasStateAuthority)
                accepted = QueueControl(LocalSlot, sequence, x, y, Runner.Tick);
            else
            {
                RPC_Control(Round, sequence, x, y);
                accepted = true;
            }
            if (accepted)
            {
                _lastControlX = x; _lastControlY = y;
                _nextControlSend = now + OnlineControlRules.SendIntervalSeconds;
            }
            return accepted;
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Unreliable,
            HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Control(int round, int sequence, int x, int y, RpcInfo info = default)
        {
            if (!IsSpawned || !HasStateAuthority || !Runner.IsServer || !Runner.IsPlayerCommitted(info.Source) ||
                round != Round || Phase != OnlineMatchPhase.Running) return;
            QueueControl(Slot(info.Source), sequence, x, y, info.Tick);
        }

        private bool QueueControl(int slot, int sequence, int x, int y, int sentTick)
        {
            if (Phase != OnlineMatchPhase.Running || slot < 0 || slot > 1) return false;
            return (slot == 0 ? _controlA : _controlB)
                .TryQueue(sequence, x, y, sentTick, Runner.Tick, ControlMaxAgeTicks);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Ready(int round, NetworkBool ready, int loadoutRevision, int stadiumRevision, RpcInfo info = default)
        {
            if (!IsSpawned || !HasStateAuthority || !Runner.IsServer || !Runner.IsPlayerCommitted(info.Source) ||
                round != Round || Phase != OnlineMatchPhase.Ready) return;
            QueueReady(Slot(info.Source), ready, loadoutRevision, stadiumRevision);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Loadout(int round, int blade, int ratchet, int tip, SpinDirection direction, RpcInfo info = default)
        {
            if (!IsSpawned || !HasStateAuthority || !Runner.IsServer || !Runner.IsPlayerCommitted(info.Source) ||
                round != Round || Phase != OnlineMatchPhase.Ready) return;
            QueueLoadout(Slot(info.Source), new OnlineLoadout(blade, ratchet, tip, direction));
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Launch(int round, float rpm, float angle, float aim, float quality, RpcInfo info = default)
        {
            if (!IsSpawned || !HasStateAuthority || !Runner.IsServer || !Runner.IsPlayerCommitted(info.Source) ||
                round != Round || Phase != OnlineMatchPhase.Launching ||
                LaunchDeadline.Expired(Runner)) return;
            int slot = Slot(info.Source);
            if (slot < 0 || (slot == 0 ? (bool)LaunchedA : (bool)LaunchedB)) return;
            SpinDirection direction = slot == 0 ? DirectionA : DirectionB;
            if (!OnlineLaunchRules.TryValidate(rpm, angle, aim, quality, direction, out var launch)) return;
            QueueLaunch(slot, launch);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
        public void RPC_Rematch(int round, RpcInfo info = default)
        {
            if (!IsSpawned || !HasStateAuthority || !Runner.IsServer || !Runner.IsPlayerCommitted(info.Source) ||
                round != Round || Phase != OnlineMatchPhase.Finished ||
                !PlayerB.IsRealPlayer) return;
            QueueRematch(Slot(info.Source));
        }

        private bool QueueReady(int slot, bool ready, int loadoutRevision, int stadiumRevision)
        {
            if (Phase != OnlineMatchPhase.Ready || slot < 0 || slot > 1) return false;
            // A ready request confirms the exact loadout and stadium seen by the peer.
            // A simultaneous selection wins over a stale ready request.
            if (!OnlineLobbyRules.CanQueueReady(ready, loadoutRevision, stadiumRevision,
                slot == 0 ? LoadoutRevisionA : LoadoutRevisionB, StadiumRevision,
                slot == 0 ? _pendingLoadoutA.HasValue : _pendingLoadoutB.HasValue,
                _pendingStadium.HasValue)) return false;
            bool current = slot == 0 ? (_pendingReadyA ?? (bool)ReadyA) : (_pendingReadyB ?? (bool)ReadyB);
            if (current == ready) return false;
            if (slot == 0) _pendingReadyA = ready;
            else _pendingReadyB = ready;
            return true;
        }

        private bool QueueLoadout(int slot, OnlineLoadout choice)
        {
            if (Phase != OnlineMatchPhase.Ready || !choice.TryResolve(_catalog, out _)) return false;
            if (slot == 0 && !ReadyA && _pendingReadyA != true) _pendingLoadoutA = choice;
            else if (slot == 1 && !ReadyB && _pendingReadyB != true) _pendingLoadoutB = choice;
            else return false;
            return true;
        }

        private bool QueueStadium(int index)
        {
            if (!CanSelectStadium || _pendingReadyA == true || _pendingReadyB == true ||
                !OnlineLoadout.TryStadium(_catalog, index, out _)) return false;
            _pendingStadium = index;
            return true;
        }

        private void ApplyLoadout(int slot, OnlineLoadout choice)
        {
            if (!choice.TryResolve(_catalog, out var spec)) return;
            if (slot == 0)
            {
                _specA = spec;
                BladeA = choice.Blade; RatchetA = choice.Ratchet; TipA = choice.Tip;
                DirectionA = choice.Direction;
                LoadoutRevisionA++;
            }
            else
            {
                _specB = spec;
                BladeB = choice.Blade; RatchetB = choice.Ratchet; TipB = choice.Tip;
                DirectionB = choice.Direction;
                LoadoutRevisionB++;
            }
        }

        private void ApplyStadium(int index)
        {
            if (!OnlineLoadout.TryStadium(_catalog, index, out var spec)) return;
            _stadium = spec;
            StadiumIndex = index;
            StadiumRevision++;
        }

        private bool QueueLaunch(int slot, LaunchSignature launch)
        {
            if (Phase != OnlineMatchPhase.Launching || LaunchDeadline.Expired(Runner)) return false;
            if (slot == 0 && OnlineLobbyRules.CanQueueOnce(LaunchedA, _pendingLaunchA.HasValue)) _pendingLaunchA = launch;
            else if (slot == 1 && OnlineLobbyRules.CanQueueOnce(LaunchedB, _pendingLaunchB.HasValue)) _pendingLaunchB = launch;
            else return false;
            return true;
        }

        private bool QueueRematch(int slot)
        {
            if (Phase != OnlineMatchPhase.Finished || !PlayerB.IsRealPlayer) return false;
            if (slot == 0 && OnlineLobbyRules.CanQueueOnce(RematchA, _pendingRematchA)) _pendingRematchA = true;
            else if (slot == 1 && OnlineLobbyRules.CanQueueOnce(RematchB, _pendingRematchB)) _pendingRematchB = true;
            else return false;
            return true;
        }

        // UI calls and locally invoked RPCs may arrive outside Fusion's simulation tick.
        // Consume intent only in the authoritative forward tick.
        private void ApplyPendingRequests()
        {
            if ((Phase == OnlineMatchPhase.Ready || Phase == OnlineMatchPhase.WaitingForPlayers) &&
                _pendingStadium.HasValue && !ReadyA && !ReadyB)
                ApplyStadium(_pendingStadium.Value);
            if (Phase == OnlineMatchPhase.Ready)
            {
                if (_pendingLoadoutA.HasValue && !ReadyA) ApplyLoadout(0, _pendingLoadoutA.Value);
                if (_pendingLoadoutB.HasValue && !ReadyB) ApplyLoadout(1, _pendingLoadoutB.Value);
                if (_pendingReadyA.HasValue) ReadyA = _pendingReadyA.Value;
                if (_pendingReadyB.HasValue) ReadyB = _pendingReadyB.Value;
            }
            if (Phase == OnlineMatchPhase.Launching && !LaunchDeadline.Expired(Runner))
            {
                if (_pendingLaunchA.HasValue && !LaunchedA) { _launchA = _pendingLaunchA.Value; LaunchedA = true; }
                if (_pendingLaunchB.HasValue && !LaunchedB) { _launchB = _pendingLaunchB.Value; LaunchedB = true; }
            }
            if (Phase == OnlineMatchPhase.Finished && PlayerB.IsRealPlayer)
            {
                if (_pendingRematchA) RematchA = true;
                if (_pendingRematchB) RematchB = true;
            }
            _pendingReadyA = _pendingReadyB = null;
            _pendingLoadoutA = _pendingLoadoutB = null;
            _pendingStadium = null;
            _pendingLaunchA = _pendingLaunchB = null;
            _pendingRematchA = _pendingRematchB = false;
        }

        public override void Render()
        {
            _lobbyFeedback.Observe(Phase, Round, LoadoutRevisionB, PlayerB.IsRealPlayer);
            RenderA = A;
            RenderB = B;
            if (HasStateAuthority || Phase != OnlineMatchPhase.Running ||
                _renderRound != Round)
            {
                _renderRound = Round;
                return;
            }

            if (!TryGetSnapshotsBuffers(out var from, out var to, out float alpha)) return;
            var roundReader = GetPropertyReader<int>(nameof(Round));
            if (roundReader.Read(from) != Round || roundReader.Read(to) != Round) return;
            var phaseReader = GetPropertyReader<OnlineMatchPhase>(nameof(Phase));
            if (phaseReader.Read(from) != OnlineMatchPhase.Running ||
                phaseReader.Read(to) != OnlineMatchPhase.Running) return;
            var aReader = GetPropertyReader<NetworkTopSnapshot>(nameof(SnapshotA));
            var bReader = GetPropertyReader<NetworkTopSnapshot>(nameof(SnapshotB));
            RenderA = NetworkTopSnapshot.Interpolate(aReader.Read(from), aReader.Read(to), alpha);
            RenderB = NetworkTopSnapshot.Interpolate(bReader.Read(from), bReader.Read(to), alpha);
        }
    }
}
