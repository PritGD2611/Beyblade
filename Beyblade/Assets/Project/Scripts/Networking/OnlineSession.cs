using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

namespace BeybladeCombat
{
    /// <summary>Owns one disposable Fusion host/client runner and the room's match object.</summary>
    [DisallowMultipleComponent]
    public sealed class OnlineSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        public const string MatchResourcePath = "OnlineMatchState";
        private NetworkRunner _runner;
        private OnlineMatchState _match;
        private CancellationTokenSource _startCancellation;
        private Task<bool> _startTask;
        private Task _leaveTask;
        private readonly OnlineCompletionBuffer _completedHostMatches = new OnlineCompletionBuffer();
        private bool _leaving;
        private bool _configured;
        private bool _admitted;
        private bool _guest;
        private bool _recoveryRequested;
        private bool _shutdownObserved;
        private Task _recoveryTask;
        private byte[] _connectionToken;
        private string _lastRegion = "";
        private CombatCatalog _catalog;
        private OnlineLoadout _a, _b;
        private int _stadium;
        private int _hostCapacity = OnlineMatchState.DefaultCapacity;

        public NetworkRunner Runner => _runner;
        public bool IsStarting => _startCancellation != null || (_startTask != null && !_startTask.IsCompleted);
        public bool IsLeaving => _leaving;
        public bool IsConnected => _admitted && !IsRecovering && _runner && _runner.IsRunning;
        public bool IsRecovering => _recoveryRequested || (_recoveryTask != null && !_recoveryTask.IsCompleted);
        public bool CanReconnect => !string.IsNullOrEmpty(LastRoomName) && !_runner &&
            !IsStarting && !IsRecovering && !_leaving;
        public string RoomName { get; private set; } = "";
        public string ShareCode { get; private set; } = "";
        public string LastRoomName { get; private set; } = "";
        public string LastShareCode => OnlineRoomCode.TryFormat(_lastRegion, LastRoomName, out var code) ? code : LastRoomName;
        public string CatalogFingerprint { get; private set; } = "";
        public string Status { get; private set; } = "Offline";
        public string LobbyNotice => Match?.LobbyNotice ?? "";
        public int PendingCompletedHostMatches => _completedHostMatches.Count;
        public int DroppedCompletedHostMatches => _completedHostMatches.Dropped;
        /// <summary>Drain local authoritative completions even after a rematch, leave or runner recovery.
        /// The session lifetime bounds retention; no guest or abandoned result is enqueued.</summary>
        public bool TryConsumeCompletedHostMatch(out OnlineCompletedMatch completed) =>
            _completedHostMatches.TryConsume(out completed);

        private void RetainCompletedHostMatch(OnlineCompletedMatch completed)
        {
            if (!_admitted || _guest || _leaving) return;
            int dropped = _completedHostMatches.Dropped;
            _completedHostMatches.Retain(completed);
            if (_completedHostMatches.Dropped != dropped)
                Debug.LogWarning("Online host archive queue full; oldest unconsumed completion was dropped.");
        }
        public OnlineMatchState Match
        {
            get
            {
                if (!IsConnected) return null;
                if (_match && _match.IsSpawned) return _match;
                foreach (var candidate in FindObjectsByType<OnlineMatchState>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.Runner == _runner)
                    {
                        candidate.ConfigureLocalCatalog(_catalog);
                        return _match = candidate;
                    }
                }
                return null;
            }
        }

        public void Configure(TopSpec a, TopSpec b, StadiumSpec stadium)
        {
            if (IsStarting || _runner || IsRecovering || _leaving) throw new InvalidOperationException("Configure before joining a room.");
            var catalog = CombatCatalog.Load();
            if (!OnlineLoadout.TryFind(catalog, a, out var loadoutA) ||
                !OnlineLoadout.TryFind(catalog, b, out var loadoutB))
                throw new ArgumentException("Online loadouts must match published catalog parts.");
            int stadiumIndex = Array.FindIndex(catalog.Stadiums, s => s && s.Spec.Equals(stadium));
            Configure(catalog, loadoutA, loadoutB, stadiumIndex);
        }

        public void Configure(CombatCatalog catalog)
        {
            var stock = OnlineLoadout.Stock(catalog);
            Configure(catalog, stock, stock, 0);
        }

        private void Configure(CombatCatalog catalog, OnlineLoadout a, OnlineLoadout b, int stadium)
        {
            if (IsStarting || _runner || IsRecovering || _leaving) throw new InvalidOperationException("Configure before joining a room.");
            if (!a.TryResolve(catalog, out _) || !b.TryResolve(catalog, out _) ||
                !OnlineLoadout.TryStadium(catalog, stadium, out _))
                throw new ArgumentException("Online catalog configuration is invalid.");
            string fingerprint = OnlineCompatibility.ComputeFingerprint(catalog);
            _catalog = catalog;
            _a = a;
            _b = b;
            _stadium = stadium;
            CatalogFingerprint = fingerprint;
            _configured = true;
        }

        public Task<bool> HostAsync(string room, int capacity = OnlineMatchState.DefaultCapacity)
        {
            if (_leaving || IsStarting || IsRecovering || _runner) return Task.FromResult(false);
            if (!OnlineMatchState.ValidCapacity(capacity))
                return FailBegin("Room capacity must be between 2 and 8 players.", false);
            _hostCapacity = capacity;
            return BeginAsync(room, GameMode.Host);
        }
        public Task<bool> JoinAsync(string room) => BeginAsync(room, GameMode.Client);
        /// <summary>Join the previous guest room with a new runner and fresh round, not a state resume.</summary>
        public Task<bool> ReconnectAsync()
        {
            if (!CanReconnect) return Task.FromResult(false);
            return BeginAsync(LastRoomName, GameMode.Client, true);
        }

        private Task<bool> BeginAsync(string code, GameMode mode, bool reconnecting = false)
        {
            if (_leaving || IsStarting || IsRecovering || _runner) return Task.FromResult(false);
            if (!OnlineRoomCode.TryParse(code, out string region, out string room))
            {
                return FailBegin("Invalid room code. Use 1–40 ASCII letters, digits, dashes or underscores, or region@room (e.g. in@ROOM123).", reconnecting);
            }
            if (mode == GameMode.Host && region.Length != 0)
            {
                return FailBegin("Host with a plain room name. Use region@room to join an existing room.", reconnecting);
            }
            if (reconnecting && !OnlineRoomCode.TryNormalizeRegion(_lastRegion, out region))
                return FailBegin("Previous room region is unavailable. Enter the host's full region@room code.", true);

            if (mode == GameMode.Host && !_configured)
            {
                return FailBegin("Configure the host's stadium and loadouts first.", reconnecting);
            }

            try
            {
                if (!_configured) Configure(CombatCatalog.Load());
                // Recompute for every connection, including rejoin, in case catalog data changed.
                _connectionToken = OnlineCompatibility.ComputeDigest(_catalog);
                CatalogFingerprint = OnlineCompatibility.ComputeFingerprint(_catalog);
            }
            catch (Exception exception)
            {
                return FailBegin($"Online catalog compatibility error: {exception.Message}", reconnecting);
            }

            var resource = Resources.Load<GameObject>(MatchResourcePath);
            var prefab = resource ? resource.GetComponent<OnlineMatchState>() : null;
            if (!prefab)
            {
                return FailBegin("Online match prefab missing. Run the Network Content Builder in Unity.", reconnecting);
            }

            _startTask = StartAsync(room, region, mode, prefab, reconnecting);
            return _startTask;
        }

        private Task<bool> FailBegin(string status, bool reconnecting)
        {
            Status = status;
            if (reconnecting && !_leaving && !string.IsNullOrEmpty(LastRoomName))
                Status += " You can retry rejoining or choose another room.";
            return Task.FromResult(false);
        }

        private async Task<bool> StartAsync(string room, string region, GameMode mode, OnlineMatchState prefab, bool reconnecting)
        {
            var cancellation = new CancellationTokenSource();
            _startCancellation = cancellation;
            NetworkRunner runner = null;
            try
            {
                RoomName = room;
                ShareCode = "";
                _guest = mode == GameMode.Client;
                _admitted = false;
                _shutdownObserved = false;
                Status = reconnecting ? "Rejoining room for a fresh round…" :
                    mode == GameMode.Host ? "Creating room…" :
                    region.Length != 0 ? $"Joining room in region {region}…" : "Joining room…";
                var runnerObject = new GameObject("Beyblade Online Runner");
                DontDestroyOnLoad(runnerObject);
                runner = runnerObject.AddComponent<NetworkRunner>();
                _runner = runner;
                runner.ProvideInput = false;
                runner.AddCallbacks(this);
                var manager = runnerObject.AddComponent<NetworkSceneManagerDefault>();
                var provider = runnerObject.AddComponent<NetworkObjectProviderDefault>();

                // A named room is regional. Pin qualified joins and rejoins to the
                // intended region without mutating the global Photon settings.
                FusionAppSettings regionSettings = null;
                if (!string.IsNullOrEmpty(region))
                {
                    regionSettings = PhotonAppSettings.Global.AppSettings.GetCopy();
                    regionSettings.FixedRegion = region;
                }
                var args = new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = room,
                    PlayerCount = mode == GameMode.Host ? _hostCapacity : (int?)null,
                    IsVisible = false,
                    IsOpen = true,
                    EnableClientSessionCreation = false,
                    ConnectionToken = _connectionToken,
                    SessionProperties = mode == GameMode.Host ? OnlineCompatibility.Properties(CatalogFingerprint) : null,
                    CustomPhotonAppSettings = regionSettings,
                    SceneManager = manager,
                    ObjectProvider = provider,
                    StartGameCancellationToken = cancellation.Token
                };
                var result = await runner.StartGame(args);
                if (cancellation.IsCancellationRequested)
                {
                    await StopRunner(runner);
                    return false;
                }
                if (!result.Ok)
                {
                    Status = result.ShutdownReason == ShutdownReason.ConnectionRefused ||
                        result.ShutdownReason == ShutdownReason.IncompatibleConfiguration
                        ? "Room connection refused: incompatible catalog or protocol, or host rejected admission. Use the same game build."
                        : result.ShutdownReason == ShutdownReason.GameNotFound
                        ? $"Room not found ({(region.Length == 0 ? "default/best region" : region)}). Check the host's full region@room share code."
                        : $"Room failed: {result.ShutdownReason} {result.ErrorMessage}";
                    await StopRunner(runner);
                    return false;
                }
                if (!runner || !runner.IsRunning)
                {
                    Status = "Room closed during connection.";
                    await StopRunner(runner);
                    return false;
                }

                // Named-room joins are not guaranteed to apply matchmaking filters.
                // Verify the advertised values independently; never expose an unverified match.
                if (!OnlineCompatibility.MatchesSession(runner.SessionInfo, CatalogFingerprint))
                {
                    Status = "Room compatibility mismatch: catalog or protocol differs or is missing. Use the same game build.";
                    await StopRunner(runner);
                    return false;
                }

                string actualRoom = runner.SessionInfo.Name;
                if (!string.Equals(actualRoom, room, StringComparison.Ordinal) ||
                    !OnlineRoomCode.TryNormalizeRegion(runner.SessionInfo.Region, out var actualRegion) ||
                    (region.Length != 0 && !string.Equals(region, actualRegion, StringComparison.Ordinal)) ||
                    !OnlineRoomCode.TryFormat(actualRegion, actualRoom, out var shareCode))
                {
                    Status = "Room or region could not be verified. Use the host's full region@room share code.";
                    await StopRunner(runner);
                    return false;
                }

                if (mode == GameMode.Host)
                {
                    // BeforeSpawned runs before the authoritative NetworkBehaviour.Spawned.
                    _match = runner.Spawn(prefab, onBeforeSpawned: (_, obj) =>
                    {
                        var state = obj.GetComponent<OnlineMatchState>();
                        state.ConfigureAuthority(_catalog, _a, _b, _stadium, _hostCapacity);
                        state.SetCompletionSink(RetainCompletedHostMatch);
                    });
                    if (!_match)
                    {
                        Status = "Could not spawn the online match prefab.";
                        await StopRunner(runner);
                        return false;
                    }
                }
                _admitted = true;
                RoomName = actualRoom;
                ShareCode = shareCode;
                LastRoomName = _guest ? actualRoom : "";
                _lastRegion = _guest ? actualRegion : "";
                Status = mode == GameMode.Host ? "Room created. Share the full region@room code." :
                    reconnecting ? "Rejoined room. A fresh round is required." : "Connected to room.";
                return true;
            }
            catch (Exception exception)
            {
                Status = $"Room failed: {exception.Message}";
                await StopRunner(runner);
                return false;
            }
            finally
            {
                if (_startCancellation == cancellation) _startCancellation = null;
                if (!_admitted)
                {
                    RoomName = "";
                    ShareCode = "";
                    // Failure must not consume the last successful guest room or region.
                    // A subsequent retry or a different room remains available.
                    if (reconnecting && !_leaving && !string.IsNullOrEmpty(LastRoomName))
                        Status += " You can retry rejoining or choose another room.";
                }
                cancellation.Dispose();
            }
        }

        public Task LeaveAsync()
        {
            if (_leaveTask != null && !_leaveTask.IsCompleted) return _leaveTask;
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _leaveTask = completion.Task;
            _leaving = true;
            _ = LeaveCoreAsync(completion);
            return _leaveTask;
        }

        private async Task LeaveCoreAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                _admitted = false;
                _startCancellation?.Cancel();
                if (_startTask != null) await _startTask;
                if (_recoveryTask != null) await _recoveryTask;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Online leave interrupted: {e.Message}");
            }
            finally
            {
                await StopRunner(_runner);
                _match = null;
                _recoveryRequested = false;
                RoomName = "";
                ShareCode = "";
                LastRoomName = "";
                _lastRegion = "";
                Status = "Offline";
                _leaving = false;
                completion.TrySetResult(true);
            }
        }

        private async Task StopRunner(NetworkRunner runner)
        {
            try
            {
                if (!runner) return;
                if (_match && _match.IsSpawned && _match.Runner == runner)
                    _match.SetCompletionSink(null);
                // Retain status from the caller instead of overwriting it with a routine shutdown.
                runner.RemoveCallbacks(this);
                if (!runner.IsShutdown && !_shutdownObserved)
                    await runner.Shutdown();
                if (runner) Destroy(runner.gameObject);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Online runner shutdown: {e.Message}");
                if (runner) Destroy(runner.gameObject);
            }
            finally
            {
                if (ReferenceEquals(_runner, runner)) { _runner = null; _match = null; _admitted = false; }
            }
        }

        // Fusion callbacks can arrive while its simulation is ticking or disposing.
        // Defer cleanup until Unity Update instead of recursively shutting down in a callback.
        private void Update()
        {
            if (_admitted && (!_runner || _runner.IsShutdown ||
                (_guest && !_runner.IsConnectedToServer)))
                RequestRecovery(_guest
                    ? "Host connection lost. Match abandoned; rejoin for a fresh round or return to lobby."
                    : "Room closed. Match abandoned; create a new room or return to lobby.");
            if (!_recoveryRequested || _leaving || IsStarting ||
                (_recoveryTask != null && !_recoveryTask.IsCompleted)) return;
            _recoveryTask = RecoverAsync();
        }

        private async Task RecoverAsync()
        {
            try { await StopRunner(_runner); }
            finally
            {
                _recoveryRequested = false;
                RoomName = "";
                ShareCode = "";
            }
        }

        private void RequestRecovery(string status)
        {
            if (!_admitted || _leaving) return;
            _admitted = false;
            // Match is already inaccessible through the admission gate. Keep its
            // private reference until StopRunner can detach the local completion sink.
            Status = status;
            _recoveryRequested = true;
        }

        private async void OnDestroy()
        {
            await LeaveAsync();
        }

        public bool SetReady(bool ready) => Match?.SetReady(ready) ?? false;
        public bool StartRound() => Match?.StartRound() ?? false;
        public bool StartMatch() => StartRound();
        public bool SubmitLaunch(LaunchSignature launch) => Match?.SubmitLaunch(launch) ?? false;
        public bool SubmitLaunch(LaunchSignature launch, float charge) => Match?.SubmitLaunch(launch, charge) ?? false;
        public bool SubmitControl(Vector2 direction) => Match?.SubmitControl(direction) ?? false;
        public BattleMatch CompletedHostMatch => Match?.CompletedHostMatch;
        public bool RequestRematch() => Match?.RequestRematch() ?? false;
        public bool SelectLoadout(int blade, int ratchet, int tip, SpinDirection direction) =>
            Match?.SelectLoadout(blade, ratchet, tip, direction) ?? false;
        public bool SelectStadium(int index) => Match?.SelectStadium(index) ?? false;

        internal static bool ValidTop(TopSpec top) =>
            Positive(top.Mass) && Positive(top.Radius) && Positive(top.CenterOfMass) &&
            Positive(top.Grip) && Positive(top.Attack) && Positive(top.Defense) && Positive(top.Stamina) &&
            Positive(top.Balance) && Positive(top.BurstResistance) &&
            (top.Direction == SpinDirection.Left || top.Direction == SpinDirection.Right);

        internal static bool ValidStadium(StadiumSpec s) =>
            Positive(s.Radius) && Positive(s.WallHeight) && NonNegative(s.Friction) &&
            OnlineLaunchRules.Finite(s.Banking) && NonNegative(s.Restitution) && Positive(s.EscapeSpeed);

        private static bool Positive(float f) => OnlineLaunchRules.Finite(f) && f > 0f;
        private static bool NonNegative(float f) => OnlineLaunchRules.Finite(f) && f >= 0f;

        public void OnShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (runner != _runner) return;
            _shutdownObserved = true;
            RequestRecovery(_guest
                ? $"Host connection lost ({reason}). Match abandoned; rejoin for a fresh round or return to lobby."
                : $"Room closed ({reason}). Match abandoned; create a new room or return to lobby.");
        }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            if (runner == _runner)
                RequestRecovery($"Host connection lost ({reason}). Match abandoned; rejoin for a fresh round or return to lobby.");
        }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken token)
        {
            if (runner != _runner) return;
            // BattleMatch is deliberately not migrated or resumed from an incomplete plain-C# state.
            RequestRecovery("Host left. Match abandoned; rejoin for a fresh round or create a new room.");
        }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (runner != _runner || !runner.IsServer || _leaving || _recoveryRequested ||
                (_startCancellation != null && _startCancellation.IsCancellationRequested))
            {
                request.Refuse();
                return;
            }
            if (_match && _match.IsSpawned && !_match.AdmissionOpen)
                request.Refuse();
            else if (OnlineCompatibility.TokenMatches(_connectionToken, token))
                request.Accept();
            else
            {
                Debug.LogWarning("Online compatibility: refused missing or mismatched catalog/protocol connection token.");
                request.Refuse();
            }
        }
        public void OnConnectFailed(NetworkRunner runner, NetAddress address, NetConnectFailedReason reason)
        {
            if (runner == _runner && !_admitted && !IsRecovering) Status = $"Connection failed: {reason}";
        }
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (runner == _runner && runner.IsServer && _match && _match.IsSpawned)
                _match.NotifyPlayerLeft(player);
        }
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessions) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
    }
}
