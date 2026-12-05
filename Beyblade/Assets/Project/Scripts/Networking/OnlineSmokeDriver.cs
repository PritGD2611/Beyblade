using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace BeybladeCombat
{
    /// <summary>Explicit standalone QA only; uses the real Fusion cloud and isolated local data.</summary>
    internal sealed class OnlineSmokeDriver : MonoBehaviour
    {
        static readonly string[] Args = Environment.GetCommandLineArgs();
        static readonly string[] Roles = { "--bcs-smoke-host", "--bcs-smoke-join", "--bcs-smoke-incompatible",
            "--bcs-smoke-rejoin", "--bcs-smoke-protocol", "--bcs-smoke-replay", "--bcs-smoke-third" };
        static readonly string RunId = Guid.NewGuid().ToString("N");
        internal static bool IsRequested => !Application.isEditor &&
            Args.Count(a => a == "--bcs-online-qa") == 1 &&
            !Args.Any(a => string.Equals(a, "-offline-qa", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "-visual-qa", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "-career-outcome-qa", StringComparison.OrdinalIgnoreCase)) &&
            Args.Count(a => Roles.Contains(a)) == 1 &&
            Roles.Any(role => Array.IndexOf(Args, role) is int i && i >= 0 && i + 1 < Args.Length &&
                (role == "--bcs-smoke-host" ? ValidRoom(Args[i + 1]) :
                    role == "--bcs-smoke-replay" ? Guid.TryParseExact(Args[i + 1], "N", out _) :
                    TryShareCode(Args[i + 1], out _)));
        internal static string RootPath => Path.Combine(Application.persistentDataPath, "OnlineQA", RunId);
        internal static string ProfilePath => Path.Combine(RootPath, "profile.json");
        internal static string ReplayPath => Path.Combine(RootPath, "Replays");
        internal static string InputPreferenceKey => "BeybladeCombat.OnlineQA." + RunId;
        static bool ValidRoom(string s) => s.Length >= 1 && s.Length <= 31 &&
            s.All(c => c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-' || c == '_');
        static bool TryShareCode(string code, out string room)
        {
            return OnlineRoomCode.TryParse(code, out string region, out room) &&
                region.Length > 0 && code == region + "@" + room;
        }
        static void CheckShareCode(OnlineSession session, string room, string expected = null)
        {
            Require(TryShareCode(session.ShareCode, out string actualRoom) && actualRoom == room &&
                session.RoomName == room && session.Runner &&
                string.Equals(session.ShareCode.Split('@')[0], session.Runner.SessionInfo.Region,
                    StringComparison.OrdinalIgnoreCase) &&
                (expected == null || session.ShareCode == expected), "Wrong room or region share code");
        }
        CombatGame game;
        GameHud hud;
        ProfileService profile;
        ReplayLibrary archive;
        int initialBalance, initialXp, initialHistory, initialLedger, initialReplays;
        int expectedReplays;
        readonly HashSet<string> checkedReplays = new HashSet<string>();
        bool finished;
        float watchdog;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIfRequested()
        {
            if (Application.isEditor || !Args.Contains("--bcs-online-qa")) return;
            if (!IsRequested) { Fail("Invalid/conflicting QA opt-in or room"); return; }
            var args = Environment.GetCommandLineArgs();
            int host = Array.IndexOf(args, "--bcs-smoke-host");
            int join = Array.IndexOf(args, "--bcs-smoke-join");
            int incompatible = Array.IndexOf(args, "--bcs-smoke-incompatible");
            int rejoin = Array.IndexOf(args, "--bcs-smoke-rejoin");
            int protocol = Array.IndexOf(args, "--bcs-smoke-protocol");
            int replay = Array.IndexOf(args, "--bcs-smoke-replay");
            int third = Array.IndexOf(args, "--bcs-smoke-third");
            int index = host >= 0 ? host : join >= 0 ? join : incompatible >= 0 ? incompatible :
                rejoin >= 0 ? rejoin : protocol >= 0 ? protocol : replay >= 0 ? replay : third;
            if (index < 0 || index + 1 >= args.Length) return;
            var driver = new GameObject("Fusion integration smoke").AddComponent<OnlineSmokeDriver>();
            driver.watchdog = Time.realtimeSinceStartup + 1500;
            string room = args[index + 1];
            if (incompatible >= 0) driver.StartCoroutine(driver.Guarded(driver.ProbeIncompatible(room)));
            else if (protocol >= 0) driver.StartCoroutine(driver.Guarded(driver.ProbeProtocol(room)));
            else if (replay >= 0) driver.StartCoroutine(driver.Guarded(driver.PlayHostArchive(room)));
            else if (third >= 0) driver.StartCoroutine(driver.Guarded(driver.ProbeFullRoom(room)));
            else if (Args.Contains("--bcs-smoke-count") || Args.Contains("--bcs-smoke-capacity"))
            {
                if (!int.TryParse(Argument("--bcs-smoke-count"), out int count) ||
                    !OnlineMatchState.ValidCapacity(count) || (host < 0 && join < 0))
                { Fail("Invalid indexed competitor count or role"); return; }
                int capacity = count;
                if (Args.Contains("--bcs-smoke-capacity") &&
                    (!int.TryParse(Argument("--bcs-smoke-capacity"), out capacity) ||
                     !OnlineMatchState.ValidCapacity(capacity) || capacity < count))
                { Fail("Invalid indexed room capacity"); return; }
                if (Args.Contains("--bcs-smoke-lobby-capture") &&
                    (host < 0 || Args.Contains("-batchmode") || Args.Contains("-nographics") ||
                     string.IsNullOrWhiteSpace(Argument("--bcs-smoke-lobby-capture")) ||
                     !int.TryParse(Argument("-screen-width"), out int captureWidth) || captureWidth <= 0 ||
                     !int.TryParse(Argument("-screen-height"), out int captureHeight) || captureHeight <= 0))
                { Fail("Indexed lobby capture requires graphical host and explicit screen dimensions"); return; }
                driver.StartCoroutine(driver.Guarded(driver.RunIndexed(host >= 0, room, count, capacity)));
            }
            else if (rejoin >= 0)
            {
                if (index + 2 >= args.Length || !int.TryParse(args[index + 2], out int abandonedRound))
                { Fail("Rejoin requires the abandoned round number"); return; }
                driver.StartCoroutine(driver.Guarded(driver.Run(false, room, true, abandonedRound)));
            }
            else driver.StartCoroutine(driver.Guarded(driver.Run(host >= 0, room,
                Array.IndexOf(args, "--bcs-smoke-recovery") >= 0)));
        }

        void Update()
        {
            if (!finished && Time.realtimeSinceStartup > watchdog)
            { finished = true; Fail("1500-second QA watchdog"); }
        }

        IEnumerator Guarded(IEnumerator scenario)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(scenario);
            stack.Push(VerifyIsolation());
            while (stack.Count > 0 && !finished)
            {
                bool advanced = false;
                object current = null;
                Exception error = null;
                try
                {
                    advanced = stack.Peek().MoveNext();
                    if (advanced) current = stack.Peek().Current;
                }
                catch (Exception ex) { error = ex; }
                if (error != null) { finished = true; Fail(error.ToString()); yield break; }
                if (!advanced) { stack.Pop(); continue; }
                if (current is IEnumerator nested) stack.Push(nested);
                else yield return current;
            }
            finished = true;
        }

        IEnumerator VerifyIsolation()
        {
            Application.runInBackground = true;
            float deadline = Time.realtimeSinceStartup + 30;
            while (!game || Field<GameHud>(game, "_hud") == null)
            {
                game = FindAnyObjectByType<CombatGame>();
                if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("Game startup");
                yield return null;
            }
            hud = Field<GameHud>(game, "_hud");
            profile = Field<ProfileService>(game, "_profile");
            archive = Field<ReplayLibrary>(game, "_replayLibrary");
            var input = Field<CombatInput>(game, "_input");
            Require(PathEquals(Field<string>(profile, "path"), ProfilePath) &&
                PathEquals(Field<string>(archive, "directory"), ReplayPath) &&
                Field<string>(input, "preferenceKey") == InputPreferenceKey, "QA data isolation was not configured");
            Require(!profile.IsReadOnly && profile.History.Length == 0 && archive.List().Length == 0,
                "QA storage is not fresh");
            initialBalance = profile.Balance; initialXp = profile.Experience;
            initialHistory = profile.History.Length; initialLedger = profile.Transactions.Length;
            initialReplays = archive.List().Length;
            expectedReplays = initialReplays;
            Debug.Log("BCS_SMOKE ISOLATED root=" + RootPath);
        }

        void CheckNoRewards()
        {
            Require(profile.Balance == initialBalance && profile.Experience == initialXp &&
                profile.History.Length == initialHistory && profile.Transactions.Length == initialLedger &&
                archive.List().Length == expectedReplays, "Unexpected online progression or replay archive mutation");
            Debug.Log("BCS_SMOKE NO LOCAL REWARDS");
        }

        static T Field<T>(object instance, string name) => (T)(instance.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(instance.GetType().Name, name)).GetValue(instance);
        static bool PathEquals(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
            StringComparison.OrdinalIgnoreCase);
        static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        static float LocalLaunchRpm(OnlineMatchState match, float quality)
        {
            Require(match.GetLoadout(match.LocalSlot).TryResolve(CombatCatalog.Load(), out var spec),
                "Local launch catalog resolution failed");
            return BattleTuning.LaunchRpm(spec, quality);
        }

        static void CheckEmptyIndexedSlots(OnlineMatchState match, int count)
        {
            for (int i = count; i < OnlineMatchState.MaxCapacity; i++)
                Require(!match.GetPlayer(i).IsRealPlayer && !match.GetReady(i) && !match.GetLaunched(i) &&
                    !match.GetRematch(i) && !match.IsEliminated(i) && match.GetPlacement(i) == 0 &&
                    match.GetKnockouts(i) == 0 && match.GetLoadoutRevision(i) == 0 &&
                    match.GetControl(i) == Vector2.zero && match.GetControlSequence(i) == 0 &&
                    match.GetState(i).Equals(default(TopState)), "Unoccupied indexed slot contains live state: " + i);
        }

        IEnumerator RunIndexed(bool host, string code, int count, int capacity)
        {
            yield return Click("Multiplayer");
            var session = FindAnyObjectByType<OnlineSession>();
            Require(session, "OnlineSession missing");
            var connection = host ? session.HostAsync(code, capacity) : session.JoinAsync(code);
            float deadline = Time.realtimeSinceStartup + 60f;
            while (!connection.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Require(connection.IsCompleted && !connection.IsFaulted && connection.Result, "Indexed connect: " + session.Status);
            Debug.Log($"BCS_SMOKE SHARE CODE code={session.ShareCode} room={session.RoomName}");
            bool partial = count < capacity;
            string startGate = Argument("--bcs-smoke-start-gate");
            if (partial && host)
            {
                deadline = Time.realtimeSinceStartup + 15f;
                while (!session.Match && Time.realtimeSinceStartup < deadline) yield return null;
                var solo = session.Match;
                Require(solo && solo.RoomCapacity == capacity && solo.CompetitorCount == 1 &&
                    solo.PlayerCount == 1 && solo.Phase == OnlineMatchPhase.WaitingForPlayers &&
                    !solo.CanStart && !session.StartRound(), "Partial room allowed solo start");
                CheckEmptyIndexedSlots(solo, 1);
                Debug.Log($"BCS_SMOKE PARTIAL SOLO capacity={capacity} count=1 empty={capacity - 1}");
            }
            deadline = Time.realtimeSinceStartup + 180f;
            while ((!session.Match || session.Match.CompetitorCount != count) && Time.realtimeSinceStartup < deadline)
                yield return null;
            var m = session.Match;
            Require(m && m.RoomCapacity == capacity && m.PlayerCount == count && m.Phase == OnlineMatchPhase.Ready,
                "Indexed roster not filled");
            int local = m.LocalSlot, round = m.Round;
            Require(local >= 0 && local < count && m.GetPlayer(local) == session.Runner.LocalPlayer,
                "Local slot inconsistent");
            var roster = Enumerable.Range(0, count).Select(m.GetPlayer).ToArray();
            Require(roster.All(p => p.IsRealPlayer) && roster.Distinct().Count() == count, "Duplicate/missing roster");
            Require(!session.StartRound(), "Start allowed before every competitor ready");
            Require(session.SetReady(true), "Indexed ready rejected");
            string lobbyCapture = host ? Argument("--bcs-smoke-lobby-capture") : null;
            if (partial)
            {
                deadline = Time.realtimeSinceStartup + 45f;
                while (m.Phase == OnlineMatchPhase.Ready &&
                    !Enumerable.Range(0, count).All(m.GetReady) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(m.Phase == OnlineMatchPhase.Ready && m.Round == round &&
                    Enumerable.Range(0, count).All(m.GetReady) && m.CanStart == host,
                    "Partial room all-ready host-only start gate invalid");
                if (!host) Require(!session.StartRound(), "Guest allowed to start all-ready partial room");
                CheckEmptyIndexedSlots(m, count);
                if (lobbyCapture != null)
                    yield return CaptureIndexedLobby(session, m, roster, count, capacity, round, lobbyCapture);
                Debug.Log($"BCS_SMOKE PARTIAL ALL READY capacity={capacity} count={count} empty={capacity - count} slot={local} round={round}");
                if (startGate != null)
                {
                    deadline = Time.realtimeSinceStartup + 30f;
                    while (!File.Exists(startGate) && Time.realtimeSinceStartup < deadline) yield return null;
                    Require(File.Exists(startGate), "Partial room start gate timed out");
                }
            }
            deadline = Time.realtimeSinceStartup + 45f;
            while (m.Phase == OnlineMatchPhase.Ready && Time.realtimeSinceStartup < deadline)
            {
                Require(m.Round == round && m.CompetitorCount == count, "Roster changed before start");
                if (host && m.CanStart)
                {
                    if (!partial && lobbyCapture != null)
                    {
                        yield return CaptureIndexedLobby(session, m, roster, count, capacity, round, lobbyCapture);
                        lobbyCapture = null;
                        Require(Time.realtimeSinceStartup < deadline, "Indexed lobby capture exceeded start deadline");
                    }
                    session.StartRound();
                }
                yield return null;
            }
            Require(m.Phase == OnlineMatchPhase.Launching && m.Round == round &&
                Enumerable.Range(0, count).All(m.GetReady), "Indexed explicit start failed");
            Debug.Log($"BCS_SMOKE INDEXED READY count={count} slot={local} round={round}");
            float quality = .85f + (local % 3) * .05f;
            var launch = new LaunchSignature { Rpm = LocalLaunchRpm(m, quality), Quality = quality,
                Angle = 0f, Aim = 45f, Direction = m.LocalDirection };
            Require(session.SubmitLaunch(launch), "Indexed launch rejected");
            Require(!session.SubmitLaunch(launch), "Duplicate indexed launch accepted");
            deadline = Time.realtimeSinceStartup + 35f;
            while (m.Phase == OnlineMatchPhase.Launching && Time.realtimeSinceStartup < deadline) yield return null;
            Require(m.Phase == OnlineMatchPhase.Running && m.Round == round &&
                Enumerable.Range(0, count).All(m.GetLaunched), "Indexed battle did not start");
            deadline = Time.realtimeSinceStartup + 10f;
            while (m.Elapsed < .5f && m.Phase == OnlineMatchPhase.Running && Time.realtimeSinceStartup < deadline)
                yield return null;
            Require(m.Phase == OnlineMatchPhase.Running && m.Elapsed >= .5f && m.CompetitorCount == count,
                "Indexed simulation did not advance");
            if (partial) CheckEmptyIndexedSlots(m, count);
            for (int i = 0; i < count; i++)
            {
                var s = m.GetState(i);
                Require(m.GetPlayer(i) == roster[i] && OnlineLaunchRules.Finite(s.Rpm) &&
                    OnlineLaunchRules.Finite(s.Position.x) && OnlineLaunchRules.Finite(s.Position.y) &&
                    s.Rpm >= 0 && s.Rpm <= BattleTuning.Current.MaxExplicitRpm,
                    "Invalid indexed authoritative snapshot");
            }
            // Drive every peer's own slot through the production keyboard path.
            // Observe replicated intent and energy before releasing it.
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                var input = Field<CombatInput>(game, "_input");
                var direction = local % 2 == 0 ? Vector2.up : Vector2.down;
                var key = input.GetKey(local % 2 == 0 ? CombatAction.BattleUp : CombatAction.BattleDown);
                float before = m.GetState(local).ControlEnergySpent;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                deadline = Time.realtimeSinceStartup + 8f;
                while (m.Phase == OnlineMatchPhase.Running && !m.IsEliminated(local) &&
                    (m.GetState(local).ControlEnergySpent <= before || Vector2.Dot(m.GetControl(local), direction) < .9f) &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Require(m.Phase == OnlineMatchPhase.Running && m.GetControlSequence(local) > 0 &&
                    m.GetState(local).ControlEnergySpent > before && Vector2.Dot(m.GetControl(local), direction) >= .9f,
                    "Indexed local control did not reach authoritative simulation");
                Debug.Log($"BCS_SMOKE INDEXED CONTROL count={count} slot={local} round={round} sequence={m.GetControlSequence(local)}");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
            }
            finally { if (keyboard.added) InputSystem.RemoveDevice(keyboard); }
            Debug.Log($"BCS_SMOKE INDEXED RUNNING count={count} slot={local} round={round} elapsed={m.Elapsed:F3}");
            if (!host && Args.Contains("--bcs-smoke-depart"))
            {
                string departGate = Argument("--bcs-smoke-depart-gate");
                if (departGate != null)
                {
                    deadline = Time.realtimeSinceStartup + 30;
                    while (!File.Exists(departGate) && m.Phase == OnlineMatchPhase.Running &&
                        Time.realtimeSinceStartup < deadline) yield return null;
                    Require(File.Exists(departGate) && m.Phase == OnlineMatchPhase.Running && !m.IsEliminated(local),
                        "Indexed departure gate did not open while competitor was alive");
                }
                CheckNoRewards();
                var leave = session.LeaveAsync();
                deadline = Time.realtimeSinceStartup + 30;
                while (!leave.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
                Require(leave.IsCompleted && !session.IsConnected, "Indexed departure cleanup failed");
                Debug.Log($"BCS_SMOKE INDEXED DEPARTED count={count} slot={local} round={round}");
                Application.Quit(0); yield break;
            }
            bool observedDeparture = false;
            deadline = Time.realtimeSinceStartup + BattleTuning.Current.MatchTimeoutSeconds + 45f;
            while (m.Phase == OnlineMatchPhase.Running && Time.realtimeSinceStartup < deadline)
            {
                Require(m.Round == round && m.CompetitorCount == count, "Locked roster changed");
                for (int i = 0; i < count; i++)
                {
                    var p = m.GetPlayer(i);
                    Require(!p.IsRealPlayer || p == roster[i], "Stable slot reassigned mid-battle");
                    if (!p.IsRealPlayer)
                    {
                        Require(m.IsEliminated(i), "Disconnected competitor was not eliminated");
                        if (!observedDeparture) Debug.Log($"BCS_SMOKE INDEXED CONTINUED count={count} departed={i} elapsed={m.Elapsed:F3}");
                        observedDeparture = true;
                    }
                }
                yield return null;
            }
            Require(m.Phase == OnlineMatchPhase.Finished && m.Round == round && m.Reason != FinishReason.None &&
                m.Winner >= -1 && m.Winner < count, "Indexed result missing");
            if (host && Args.Contains("--bcs-smoke-expect-departure"))
                Require(observedDeparture || Enumerable.Range(0, count).Any(i => m.GetEliminationReason(i) == FinishReason.Disconnect),
                    "Expected departure never replicated");
            Require(Enumerable.Range(0, count).All(i => m.GetPlacement(i) > 0 && m.GetControl(i) == Vector2.zero),
                "Indexed placements or control cleanup invalid");
            if (partial) CheckEmptyIndexedSlots(m, count);
            Debug.Log($"BCS_SMOKE INDEXED RESULT count={count} slot={local} round={round} winner={m.Winner} reason={m.Reason} elapsed={m.Elapsed:F3}");
            Debug.Log("BCS_SMOKE INDEXED TERMINAL " + string.Join(";", Enumerable.Range(0, count).Select(i =>
            {
                var s = m.GetState(i);
                return FormattableString.Invariant($"{i}:{m.GetPlacement(i)}:{m.GetKnockouts(i)}:{m.GetEliminationReason(i)}:{s.Rpm:F2}:{s.Position.x:F5}:{s.Position.y:F5}:{s.Velocity.x:F5}:{s.Velocity.y:F5}:{s.Stability:F4}:{s.BurstStress:F4}:{s.Burst}:{s.Out}");
            })));
            if (host)
            {
                Require(session.CompletedHostMatch != null && session.CompletedHostMatch.Count == count, "Host indexed completion missing");
                deadline = Time.realtimeSinceStartup + 20f;
                while (archive.List().Length == initialReplays && Time.realtimeSinceStartup < deadline) yield return null;
                Require(archive.List().Length == initialReplays + 1, "Indexed host replay not saved");
                var metadata = archive.List().Single();
                Require(metadata.HostAuthoritative && metadata.Mode == MatchMode.Online &&
                    metadata.CompetitorCount == count && metadata.Winner == m.Winner && metadata.Reason == m.Reason,
                    "Indexed host replay metadata mismatch");
                var disk = new ReplayLibrary(ReplayPath, CombatCatalog.Load());
                Require(disk.TryLoad(metadata.Id, out var saved), "Indexed host replay reload failed: " + disk.LastError);
                var terminal = saved.Replay[saved.Replay.Count - 1];
                Require(terminal.Count == count && terminal.Winner == m.Winner && terminal.Reason == m.Reason,
                    "Indexed host replay terminal roster or result mismatch");
                for (int i = 0; i < count; i++)
                {
                    var a = terminal.GetState(i); var b = m.GetState(i);
                    Require(Mathf.Abs(a.Rpm - b.Rpm) < .02f && (a.Position - b.Position).sqrMagnitude < 1e-8f &&
                        a.Burst == b.Burst && a.Out == b.Out, "Indexed host replay terminal slot mismatch");
                }
                Debug.Log($"BCS_SMOKE INDEXED HOST REPLAY VERIFIED count={count} round={round} id={metadata.Id} frames={metadata.FrameCount}");
                expectedReplays++;
            }
            else Require(session.CompletedHostMatch == null, "Guest exposed authoritative completion");
            CheckNoRewards();
            if (m.PlayerCount >= OnlineMatchState.MinCapacity)
            {
                Require(session.RequestRematch(), "Indexed rematch rejected");
                deadline = Time.realtimeSinceStartup + 45f;
                while (m.Round == round && Time.realtimeSinceStartup < deadline) yield return null;
                Require(m.Round > round && m.Phase == OnlineMatchPhase.Ready && m.Elapsed == 0f &&
                    Enumerable.Range(0, m.CompetitorCount).All(i => !m.GetReady(i) && !m.GetLaunched(i) &&
                        m.GetControl(i) == Vector2.zero && !m.IsEliminated(i)), "Indexed rematch did not reset");
                if (partial)
                {
                    Require(m.RoomCapacity == capacity && m.CompetitorCount == count && m.PlayerCount == count &&
                        m.Winner == -1 && m.Reason == FinishReason.None && m.ImpactSequence == 0 &&
                        Enumerable.Range(0, count).All(i => m.GetPlayer(i) == roster[i] &&
                            m.GetState(i).Equals(default(TopState)) && !m.GetRematch(i) &&
                            m.GetPlacement(i) == 0 && m.GetKnockouts(i) == 0 && m.GetControlSequence(i) == 0),
                        "Partial room rematch left stale roster or result state");
                    CheckEmptyIndexedSlots(m, count);
                    Debug.Log($"BCS_SMOKE PARTIAL RESET capacity={capacity} count={count} empty={capacity - count} slot={local} round={m.Round}");
                }
                Debug.Log($"BCS_SMOKE INDEXED REMATCH count={count} slot={local} round={m.Round}");
            }
            yield return new WaitForSecondsRealtime(2f);
            string cleanupGate = Argument("--bcs-smoke-cleanup-gate");
            if (cleanupGate != null)
            {
                deadline = Time.realtimeSinceStartup + 60f;
                while (!File.Exists(cleanupGate) && Time.realtimeSinceStartup < deadline) yield return null;
                Require(File.Exists(cleanupGate), "Indexed cleanup gate timed out");
            }
            var cleanup = session.LeaveAsync();
            deadline = Time.realtimeSinceStartup + 30f;
            while (!cleanup.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Require(cleanup.IsCompleted && !session.IsConnected, "Indexed cleanup failed");
            Debug.Log($"BCS_SMOKE INDEXED PASSED count={count} slot={local}");
            Application.Quit(0);
        }

        IEnumerator CaptureIndexedLobby(OnlineSession session, OnlineMatchState match, PlayerRef[] roster,
            int count, int capacity, int round, string path)
        {
            Require(!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null,
                "Connected lobby capture requires a real graphical player");
            int width = int.Parse(Argument("-screen-width")), height = int.Parse(Argument("-screen-height"));
            Require(Path.IsPathRooted(path) && !File.Exists(path) && Directory.Exists(Path.GetDirectoryName(path)),
                "Connected lobby capture requires a new absolute PNG path in an existing directory");
            // Read the real host authority and the real visible HUD, independently
            // constructing the expected roster lines (not calling the formatter).
            var lines = Enumerable.Range(0, capacity).Select(i => i < count
                ? (i + 1) + ". Player " + roster[i].PlayerId + (i == 0 ? " [HOST] [YOU]" : "") + "  •  READY"
                : (i + 1) + ". EMPTY").ToArray();
            bool AuthorityReady() => session.IsConnected && session.Match == match && match.IsSpawned &&
                match.HasStateAuthority && match.LocalSlot == 0 && match.Round == round &&
                match.Phase == OnlineMatchPhase.Ready && match.RoomCapacity == capacity &&
                match.CompetitorCount == count && match.PlayerCount == count && match.CanStart &&
                Enumerable.Range(0, count).All(i => match.GetPlayer(i) == roster[i] && match.GetReady(i)) &&
                Enumerable.Range(count, capacity - count).All(i => !match.GetPlayer(i).IsRealPlayer && !match.GetReady(i));
            var body = Field<Text>(hud, "menuBody");
            var title = Field<Text>(hud, "menuTitle");
            var scroll = Field<ScrollRect>(hud, "scroll");
            string header = $"Room: {session.ShareCode} • Round {round} • {count}/{capacity} players";
            bool VisibleRoster() => Field<object>(game, "_screen").ToString() == "Online" &&
                body && body.isActiveAndEnabled && title && title.isActiveAndEnabled &&
                title.text == "ONLINE  /  FUSION" && body.text.StartsWith(header + "\nReady — ", StringComparison.Ordinal) &&
                body.text.Contains("\n" + string.Join("\n", lines) + "\n") &&
                FindButton("Start match") && FindButton("Not ready") && FindButton("Leave room") &&
                !hud.DisplayConfirmationVisible && Screen.width == width && Screen.height == height;
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!VisibleRoster() && Time.realtimeSinceStartup < deadline)
            {
                Require(AuthorityReady(), "Authoritative roster changed while awaiting connected lobby UI");
                yield return null;
            }
            Require(AuthorityReady() && VisibleRoster(), "Connected lobby UI did not reflect authoritative all-ready roster at requested dimensions");
            CheckEmptyIndexedSlots(match, count);
            Require(scroll && scroll.isActiveAndEnabled && scroll.viewport, "Connected lobby scroll viewport missing");
            // Let the final lobby refresh and its automatic action-focus scroll
            // finish before positioning the evidence capture.
            yield return null;
            Require(AuthorityReady() && VisibleRoster(), "Connected lobby changed while settling layout");
            // Show the roster itself rather than the default focus-scrolled action
            // region. This is QA-only presentation and never mutates the match.
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            Require(AuthorityReady() && VisibleRoster() && Time.realtimeSinceStartup < deadline,
                "Connected lobby changed before screenshot");
            // The data must be visible, not merely present in a Text hidden
            // below the scroll mask. Verify the entire roster prefix fits.
            string rosterText = "\n" + string.Join("\n", lines);
            int rosterEnd = body.text.IndexOf(rosterText, StringComparison.Ordinal) + rosterText.Length;
            var bodyBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, body.rectTransform);
            var view = scroll.viewport.rect;
            var settings = body.GetGenerationSettings(new Vector2(body.rectTransform.rect.width, 0f));
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            float rosterHeight = new TextGenerator().GetPreferredHeight(body.text.Substring(0, rosterEnd), settings) /
                Mathf.Max(.001f, settings.scaleFactor);
            Require(rosterHeight > 0 && bodyBounds.max.y <= view.yMax + 2f &&
                bodyBounds.max.y - rosterHeight >= view.yMin - 2f &&
                bodyBounds.min.x >= view.xMin - 2f && bodyBounds.max.x <= view.xMax + 2f,
                "Connected lobby roster is clipped at requested dimensions; no complete capture claimed");
            var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Require(screenshot && screenshot.width == width && screenshot.height == height,
                    "Connected lobby screenshot dimensions differ from requested size");
                var png = screenshot.EncodeToPNG();
                Require(png != null && png.Length > 0, "Connected lobby PNG encoding failed");
                File.WriteAllBytes(path, png);
                Require(Time.realtimeSinceStartup < deadline && AuthorityReady(), "Connected lobby capture exceeded deadline or roster changed");
                Debug.Log($"BCS_SMOKE INDEXED LOBBY CAPTURE count={count} capacity={capacity} empty={capacity - count} round={round} width={width} height={height} path={path}");
            }
            finally { if (screenshot) Destroy(screenshot); }
        }

        Button FindButton(string caption) => hud.GetComponentsInChildren<Button>(false)
            .SingleOrDefault(b => b.isActiveAndEnabled && b.IsInteractable() &&
                b.GetComponentsInChildren<Text>(false).Any(t => t.text == caption));
        IEnumerator Click(string caption)
        {
            float deadline = Time.realtimeSinceStartup + 12;
            Button button;
            while (!(button = FindButton(caption)) && Time.realtimeSinceStartup < deadline) yield return null;
            Require(button, "Missing active UI button: " + caption);
            button.onClick.Invoke();
            Debug.Log("BCS_SMOKE UI CLICK " + caption);
            yield return null;
            yield return null;
        }

        IEnumerator CycleTo(string caption, Func<int> read, int target, int limit)
        {
            for (int i = 0; i < limit && read() != target; i++)
            {
                int before = read();
                yield return Click(caption);
                float deadline = Time.realtimeSinceStartup + 10;
                while (read() == before && Time.realtimeSinceStartup < deadline) yield return null;
                Require(read() != before, "UI selection did not replicate: " + caption);
            }
            Require(read() == target, "UI selection target not reached: " + caption);
        }

        // Run on the host so the actual tick-committed signature can be inspected
        // read-only. The other peer still uses the original LAUNCH button path.
        IEnumerator KeyboardLaunch(OnlineMatchState match, int round)
        {
            Require(match.HasStateAuthority && match.LocalSlot == 0, "Keyboard launch requires host authority");
            var input = Field<CombatInput>(game, "_input");
            Key original = input.GetKey(CombatAction.Launch);
            const Key rebound = Key.J;
            Require(original != rebound && input.TryRebind(CombatAction.Launch, rebound, out _) &&
                input.GetKey(CombatAction.Launch) == rebound, "Could not rebind isolated launch key");
            Keyboard keyboard = null;
            try
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                float deadline = Time.realtimeSinceStartup + 5;
                while ((!FindButton("LAUNCH") || Field<int>(game, "_lastOnlineRound") != round) &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                Require(FindButton("LAUNCH") && match.Phase == OnlineMatchPhase.Launching &&
                    match.Round == round && !match.LaunchedA, "Keyboard launch UI not ready");

                // Produce a small non-default pose with the actual bound keys, then
                // release both before launching to make the displayed sample unambiguous.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(
                    input.GetKey(CombatAction.AimRight), input.GetKey(CombatAction.TiltUp)));
                deadline = Time.realtimeSinceStartup + 2;
                while ((Field<float>(game, "_aim") < 2f || Field<float>(game, "_tilt") < 9f) &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
                Require(Field<float>(game, "_aim") >= 2f && Field<float>(game, "_tilt") >= 9f,
                    "Keyboard launch pose did not respond to bound aim/tilt");

                deadline = Time.realtimeSinceStartup + 5;
                while (Time.realtimeSinceStartup < deadline)
                {
                    float charge = Field<float>(game, "_charge");
                    if (charge >= .77f && charge <= .88f) break;
                    yield return null;
                }
                float displayedCharge = Field<float>(game, "_charge");
                float displayedAim = Field<float>(game, "_aim");
                float displayedTilt = Field<float>(game, "_tilt");
                Require(displayedCharge >= .77f && displayedCharge <= .88f &&
                    match.Phase == OnlineMatchPhase.Launching && match.Round == round && !match.LaunchedA,
                    "Keyboard launch target window or phase unavailable");
                // Corroborate the coordinator values against the actual visible HUD
                // gauge anchors and rounded tilt label before queueing the next input.
                Require(Mathf.Abs(Field<RectTransform>(hud, "powerMarker").anchorMin.x - displayedCharge) < .0001f &&
                    Mathf.Abs(Field<RectTransform>(hud, "aimMarker").anchorMin.x -
                        Mathf.Clamp01(.5f + displayedAim / 90f)) < .0001f &&
                    Field<Text>(hud, "launchStatus").text.Contains($"tilt {displayedTilt:F0}°"),
                    "Displayed launch pose differs from coordinator state");
                float quality = Mathf.Clamp01(1f - Mathf.Abs(displayedCharge - .8f) / .8f);
                var expected = new LaunchSignature
                {
                    Rpm = LocalLaunchRpm(match, quality), Quality = quality,
                    Angle = displayedTilt, Aim = displayedAim, Direction = match.LocalDirection
                };
                // Queue the real remapped key, never invoke the launch action or
                // submit a signature directly. The coordinator consumes the displayed
                // prior-frame sample before advancing charge or pose.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(rebound));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                deadline = Time.realtimeSinceStartup + 5;
                while (!match.LaunchedA && match.Round == round &&
                       match.Phase == OnlineMatchPhase.Launching && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(match.Round == round && match.LaunchedA &&
                    (match.Phase == OnlineMatchPhase.Launching || match.Phase == OnlineMatchPhase.Running),
                    "Remapped keyboard launch did not commit on authority tick");
                var committed = Field<LaunchSignature[]>(match, "_launches")[0];
                Require(Mathf.Abs(committed.Rpm - expected.Rpm) < .01f &&
                    Mathf.Abs(committed.Quality - expected.Quality) < .0001f &&
                    Mathf.Abs(committed.Angle - expected.Angle) < .0001f &&
                    Mathf.Abs(committed.Aim - expected.Aim) < .0001f &&
                    committed.Direction == expected.Direction,
                    $"Keyboard authority signature mismatch: expected q={expected.Quality:F6} rpm={expected.Rpm:F3} aim={expected.Aim:F3} tilt={expected.Angle:F3}; committed q={committed.Quality:F6} rpm={committed.Rpm:F3} aim={committed.Aim:F3} tilt={committed.Angle:F3}");
                Debug.Log($"BCS_SMOKE KEYBOARD LAUNCH VERIFIED slot=0 round={round} key={rebound} charge={displayedCharge:F6} quality={committed.Quality:F6} rpm={committed.Rpm:F3} aim={committed.Aim:F3} tilt={committed.Angle:F3} direction={committed.Direction}");
            }
            finally
            {
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                Require(input.TryRebind(CombatAction.Launch, original, out _), "Could not restore isolated launch binding");
            }
        }

        IEnumerator EnterRoom(string room)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                yield return null;
                yield return Click("Edit room code");
                Require(Field<bool>(game, "_editingRoom"), "Room edit UI did not activate");
                int length = Field<string>(game, "_roomCode").Length;
                for (int i = 0; i < length; i++)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Backspace));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    yield return null;
                }
                Require(Field<string>(game, "_roomCode").Length == 0, "Room edit backspace failed");
                foreach (char c in room) InputSystem.QueueTextEvent(keyboard, c);
                yield return null;
                yield return null;
                Require(Field<string>(game, "_roomCode") == room, "Room edit text input failed");
                Debug.Log("BCS_SMOKE UI ROOM ENTERED " + room);
            }
            finally { if (keyboard.added) InputSystem.RemoveDevice(keyboard); }
        }

        IEnumerator VerifyCompletedArchive(OnlineMatchState match, int iteration, bool host,
            CombatCatalog catalog)
        {
            int round = match.Round, winner = match.Winner;
            FinishReason reason = match.Reason;
            float elapsed = match.Elapsed, rpmA = match.A.Rpm, rpmB = match.B.Rpm;
            string stadiumId = catalog.Stadiums[match.StadiumIndex].Id;
            string bladeA = catalog.Parts[match.BladeA].Id, bladeB = catalog.Parts[match.BladeB].Id;
            string ratchetA = catalog.Parts[match.RatchetA].Id, ratchetB = catalog.Parts[match.RatchetB].Id;
            string tipA = catalog.Parts[match.TipA].Id, tipB = catalog.Parts[match.TipB].Id;
            SpinDirection directionA = match.DirectionA, directionB = match.DirectionB;
            if (!host)
            {
                // Give the normal result presentation/save path a chance to run on this peer.
                yield return new WaitForSecondsRealtime(.25f);
                Require(archive.List().Length == initialReplays, "Guest archived an unauthoritative replay");
                Debug.Log($"BCS_SMOKE GUEST NO REPLAY iteration={iteration} round={round}");
                yield break;
            }
            float deadline = Time.realtimeSinceStartup + 10;
            while (archive.List().Length <= expectedReplays && Time.realtimeSinceStartup < deadline)
                yield return null;
            var entries = archive.List();
            Require(entries.Length == expectedReplays + 1, "Host archive count did not advance exactly once");
            var metadata = entries.Single(e => !checkedReplays.Contains(e.Id));
            Require(metadata.Mode == MatchMode.Online && metadata.HostAuthoritative && metadata.HasVerticalState &&
                metadata.StadiumId == stadiumId &&
                metadata.A.BladeId == bladeA && metadata.B.BladeId == bladeB &&
                metadata.A.RatchetId == ratchetA && metadata.B.RatchetId == ratchetB &&
                metadata.A.TipId == tipA && metadata.B.TipId == tipB &&
                metadata.A.Direction == directionA && metadata.B.Direction == directionB &&
                metadata.Winner == winner && metadata.Reason == reason && Mathf.Abs(metadata.Duration - elapsed) < .002f,
                "Host archive metadata differs from authoritative result");
            var disk = new ReplayLibrary(ReplayPath, catalog);
            Require(disk.TryLoad(metadata.Id, out var saved), "Host archive cannot be reloaded: " + disk.LastError);
            var final = saved.Replay[saved.Replay.Count - 1];
            Require(saved.Replay.Count > 1 && saved.Replay.Count == metadata.FrameCount &&
                final.Winner == winner && final.Reason == reason &&
                Mathf.Abs(final.A.Rpm - rpmA) < .02f && Mathf.Abs(final.B.Rpm - rpmB) < .02f,
                "Host archive terminal snapshot differs from result");
            checkedReplays.Add(metadata.Id);
            expectedReplays++;
            Debug.Log($"BCS_SMOKE HOST REPLAY VERIFIED iteration={iteration} round={round} id={metadata.Id} frames={metadata.FrameCount}");
        }

        // MatchSnapshot is a value type containing an optional array. The replay
        // indexer deliberately clones that array, even when it is empty; default
        // struct Equals would compare array identity rather than recorded values.
        static bool SameRecordedFrame(MatchSnapshot a, MatchSnapshot b)
        {
            if (a.Time != b.Time || a.Winner != b.Winner || a.Reason != b.Reason || a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (!a.GetState(i).Equals(b.GetState(i))) return false;
            return true;
        }

        static void VerifyRecordedPlayback(MatchReplay expected, MatchReplay actual, string id)
        {
            Require(actual.Count == expected.Count && actual.Duration == expected.Duration &&
                actual.CompetitorCount == expected.CompetitorCount &&
                actual.HasVerticalState == expected.HasVerticalState &&
                actual.HasCollisionTrack == expected.HasCollisionTrack &&
                actual.CollisionCount == expected.CollisionCount &&
                actual.CollisionsTruncated == expected.CollisionsTruncated,
                "Playback recording header mismatch: " + id);
            for (int i = 0; i < expected.Count; i++)
                Require(SameRecordedFrame(expected[i], actual[i]),
                    $"Playback recording frame mismatch: {id}, frame={i}");
            for (int i = 0; i < expected.CollisionCount; i++)
                Require(expected.GetCollision(i).Equals(actual.GetCollision(i)),
                    $"Playback recording collision mismatch: {id}, event={i}");
            bool expectedReport = expected.TryGetMeasuredReport(out var report);
            bool actualReport = actual.TryGetMeasuredReport(out var playedReport);
            Require(expectedReport == actualReport && (!expectedReport || report.Equals(playedReport)),
                "Playback measured report mismatch: " + id);
        }

        // Separate process: host has deliberately exited, so validate its exact on-disk
        // recording via a read-only source and a fresh isolated archive for playback.
        IEnumerator PlayHostArchive(string sourceRunId)
        {
            Require(Guid.TryParseExact(sourceRunId, "N", out Guid sourceId) && sourceId.ToString("N") != RunId,
                "Invalid replay source QA run");
            string source = Path.Combine(Application.persistentDataPath, "OnlineQA", sourceId.ToString("N"), "Replays");
            var catalog = CombatCatalog.Load();
            var sourceArchive = new ReplayLibrary(source, catalog);
            var entries = sourceArchive.List();
            Require(entries.Length == 3 && entries.All(e => e.Mode == MatchMode.Online && e.HostAuthoritative && e.HasVerticalState) &&
                entries.Count(e => e.Reason == FinishReason.Disconnect) == 1,
                "Expected three completed authoritative host recordings, including one disconnect result");
            Directory.CreateDirectory(ReplayPath);
            foreach (var metadata in entries)
            {
                Require(sourceArchive.TryLoad(metadata.Id, out var saved) && saved.Replay.Count > 1,
                    "Invalid source host recording: " + metadata.Id);
                string name = "replay-" + metadata.Id + ".json";
                File.Copy(Path.Combine(source, name), Path.Combine(ReplayPath, name), false);
            }
            expectedReplays = entries.Length;
            Require(archive.List().Length == expectedReplays, "Copied QA replay archive is invalid");
            yield return Click("Replays");
            var playedIds = new HashSet<string>();
            // Play each actual entry using the displayed archive action.
            for (int index = 1; index <= expectedReplays; index++)
            {
                string prefix = "Saved replay: " + index + ". ";
                string caption = hud.GetComponentsInChildren<Button>(false)
                    .Where(b => b.isActiveAndEnabled && b.IsInteractable())
                    .SelectMany(b => b.GetComponentsInChildren<Text>(false)).Select(t => t.text)
                    .Single(t => t.StartsWith(prefix, StringComparison.Ordinal));
                yield return Click(caption);
                string selected = Field<string>(game, "_selectedReplayId");
                Require(entries.Any(e => e.Id == selected) && playedIds.Add(selected),
                    "Replay UI selected an unknown or duplicate host recording: " + selected);
                Require(archive.TryLoad(selected, out var recording), "Selected replay cannot be reloaded");
                yield return Click("Play saved replay");
                Require(Field<object>(game, "_screen").ToString() == "Replay" &&
                    Field<MatchReplay>(game, "_playback") != null && Field<bool>(game, "_archivePlayback"),
                    "Actual saved-replay UI did not enter playback");
                var playback = Field<MatchReplay>(game, "_playback");
                VerifyRecordedPlayback(recording.Replay, playback, selected);
                Debug.Log($"BCS_SMOKE HOST REPLAY CONTENT VERIFIED id={selected} frames={playback.Count} slots={playback.CompetitorCount} collisions={playback.CollisionCount}");
                // A legitimate disconnect may occur before a quarter second.
                float progressTarget = Mathf.Min(.25f, playback.Duration * .5f);
                Require(progressTarget > 0f, "Host recording has no positive playback duration");
                float deadline = Time.realtimeSinceStartup + 5;
                while (Field<float>(game, "_replayTime") < progressTarget && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(Field<float>(game, "_replayTime") >= progressTarget, "Playback clock did not advance");
                yield return Click("Replay pause");
                float pausedAt = Field<float>(game, "_replayTime");
                yield return new WaitForSecondsRealtime(.2f);
                Require(Field<bool>(game, "_replayPaused") &&
                    Mathf.Abs(Field<float>(game, "_replayTime") - pausedAt) < .01f, "Playback pause failed");
                yield return Click("Replay restart");
                Require(Field<float>(game, "_replayTime") == 0f && Field<bool>(game, "_replayPaused"),
                    "Paused playback restart did not seek to the initial frame");
                var rendered = Field<TopState[]>(game, "_replayStates");
                var initial = playback[0];
                Require(rendered != null && rendered.Length == initial.Count &&
                    Enumerable.Range(0, initial.Count).All(i => rendered[i].Equals(initial.GetState(i))),
                    "Playback restart did not render the recorded initial state");
                yield return Click("Return to archive");
                Require(Field<object>(game, "_screen").ToString() == "ReplayLibrary", "Replay return failed");
                Debug.Log($"BCS_SMOKE HOST REPLAY PLAYED id={selected} frames={playback.Count}");
            }
            Require(playedIds.Count == entries.Length, "Not every authoritative host recording was played");
            CheckNoRewards();
            Debug.Log("BCS_SMOKE PASSED replay playback");
            Application.Quit(0);
        }

        IEnumerator ProbeIncompatible(string shareCode)
        {
            Application.runInBackground = true;
            yield return null;
            var session = FindAnyObjectByType<OnlineSession>();
            if (!session) { Fail("OnlineSession missing for incompatible probe"); yield break; }
            var catalog = Instantiate(CombatCatalog.Load());
            string originalFingerprint = OnlineCompatibility.ComputeFingerprint(catalog);
            catalog.Parts = (TopPart[])catalog.Parts.Clone();
            var changedPart = Instantiate(catalog.Parts[0]);
            changedPart.Mass *= 1.1f;
            catalog.Parts[0] = changedPart;
            session.Configure(catalog);
            if (session.CatalogFingerprint == originalFingerprint)
            { Fail("Changing a simulation mass did not change the catalog fingerprint"); yield break; }
            Debug.Log($"BCS_SMOKE FINGERPRINT ALTERED original={originalFingerprint} probe={session.CatalogFingerprint}");
            Debug.Log("BCS_SMOKE PROBE SHARE CODE code=" + shareCode);
            var connect = session.JoinAsync(shareCode);
            float deadline = Time.realtimeSinceStartup + 45;
            while (!connect.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (!connect.IsCompleted || connect.IsFaulted || connect.IsCanceled || connect.Result ||
                session.IsConnected || session.Match != null)
            { Fail("Incompatible catalog was not cleanly rejected: " + session.Status); yield break; }
            string status = session.Status;
            if (status.IndexOf("compatib", StringComparison.OrdinalIgnoreCase) < 0 &&
                status.IndexOf("fingerprint", StringComparison.OrdinalIgnoreCase) < 0 &&
                status.IndexOf("catalog", StringComparison.OrdinalIgnoreCase) < 0)
            { Fail("Incompatible probe failed without a compatibility diagnostic: " + status); yield break; }
            Debug.Log("BCS_SMOKE INCOMPATIBLE REJECTED status=" + status);
            CheckNoRewards();
            Destroy(changedPart);
            Destroy(catalog);
            Application.Quit(0);
        }

        IEnumerator ProbeProtocol(string shareCode)
        {
            Require(OnlineRoomCode.TryParse(shareCode, out string region, out string room) && region.Length != 0,
                "Protocol probe requires a qualified share code");
            // Independent client with the same catalog and a deliberately older protocol digest.
            // No production-session overrides or admission bypasses are installed.
            var catalog = CombatCatalog.Load();
            int previousProtocol = OnlineCompatibility.ProtocolVersion - 1;
            byte[] current = OnlineCompatibility.ComputeDigest(catalog);
            byte[] old = OnlineCompatibility.ComputeDigestForProtocol(catalog, previousProtocol);
            Require(!OnlineCompatibility.TokenMatches(current, old), "Protocol version did not change token");
            Debug.Log($"BCS_SMOKE PROTOCOL ALTERED current={OnlineCompatibility.ProtocolVersion} probe={previousProtocol} catalog={OnlineCompatibility.ComputeFingerprint(catalog)}");
            Debug.Log("BCS_SMOKE PROBE SHARE CODE code=" + shareCode);
            var obj = new GameObject("Independent older protocol QA runner");
            var runner = obj.AddComponent<NetworkRunner>();
            runner.ProvideInput = false;
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.FixedRegion = region;
            var connect = runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Client, SessionName = room, PlayerCount = 2,
                EnableClientSessionCreation = false, IsVisible = false, IsOpen = true,
                ConnectionToken = old, CustomPhotonAppSettings = settings,
                SceneManager = obj.AddComponent<NetworkSceneManagerDefault>(),
                ObjectProvider = obj.AddComponent<NetworkObjectProviderDefault>()
            });
            float deadline = Time.realtimeSinceStartup + 45;
            while (!connect.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Require(connect.IsCompleted && !connect.IsCanceled && !connect.IsFaulted &&
                !connect.Result.Ok && (connect.Result.ShutdownReason == ShutdownReason.ConnectionRefused ||
                connect.Result.ShutdownReason == ShutdownReason.IncompatibleConfiguration),
                "Older protocol was not rejected at admission: " +
                (connect.IsCompletedSuccessfully ? connect.Result.ToString() : "timeout/fault"));
            Require(!runner || !runner.IsRunning, "Rejected protocol client is still running");
            Require(FindAnyObjectByType<OnlineMatchState>() == null, "Protocol probe received a match");
            Debug.Log("BCS_SMOKE PROTOCOL REJECTED reason=" + connect.Result.ShutdownReason);
            CheckNoRewards();
            if (obj) Destroy(obj);
            Application.Quit(0);
        }

        static bool ControlsClear(OnlineMatchState m) =>
            m.ControlSequenceA == 0 && m.ControlSequenceB == 0 &&
            m.ControlA == Vector2.zero && m.ControlB == Vector2.zero;

        IEnumerator ExerciseControls(OnlineSession session, int slot, int round, int iteration)
        {
            var match = session.Match;
            int LocalSequence() => slot == 0 ? match.ControlSequenceA : match.ControlSequenceB;
            Vector2 LocalControl() => slot == 0 ? match.ControlA : match.ControlB;
            float LocalEnergy() => slot == 0 ? match.A.ControlEnergySpent : match.B.ControlEnergySpent;
            Vector2 direction = slot == 0 ? Vector2.up : Vector2.down;
            Require(!session.SubmitControl(new Vector2(float.NaN, 0)), "Malformed local tactical input accepted");
            // Exercise the actual battle input path using the isolated binding.
            // The real coordinator, not the QA driver, submits the held direction.
            float startEnergy = LocalEnergy();
            float deadline = Time.realtimeSinceStartup + 5;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            int sent = 0;
            try
            {
                keyboard.MakeCurrent();
                var input = Field<CombatInput>(game, "_input");
                var key = input.GetKey(slot == 0 ? CombatAction.BattleUp : CombatAction.BattleDown);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                while ((LocalEnergy() <= startEnergy || Vector2.Dot(LocalControl(), direction) < .9f ||
                        LocalSequence() == 0 || (iteration >= 3 &&
                        (match.A.ControlEnergySpent <= 0f || match.B.ControlEnergySpent <= 0f))) &&
                       Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    Require(match.Phase == OnlineMatchPhase.Running && match.Round == round, "Match ended during tactical exercise");
                }
                Require(LocalEnergy() > startEnergy && LocalSequence() > 0 &&
                    Vector2.Dot(LocalControl(), direction) >= .9f &&
                    (iteration < 3 || (match.A.ControlEnergySpent > 0f && match.B.ControlEnergySpent > 0f)),
                    "Held battle binding did not apply authoritative tactical input");
                Debug.Log($"BCS_SMOKE CONTROL APPLIED slot={slot} iteration={iteration} round={round} seq={LocalSequence()} energy={LocalEnergy():F6}");
                if (iteration == 2)
                {
                    // Sender throttle: call the real session API many times in one frame.
                    for (int i = 0; i < 64; i++) if (session.SubmitControl(direction)) sent++;
                    Require(sent <= 1, "Local control spam bypassed sender cadence");
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
            }
            finally { if (keyboard.added) InputSystem.RemoveDevice(keyboard); }
            if (iteration != 2) yield break;
            Debug.Log($"BCS_SMOKE CONTROL SENDER BOUNDED slot={slot} round={round} accepted={sent}");
            if (slot != 1) yield break;
            // Probe the actual remote authority RPC, bypassing the client's local guard.
            // A rejected high sequence must not poison later legitimate input.
            const int sentinel = 1000000;
            for (int i = 0; i < 16; i++)
            {
                match.RPC_Control(round - 1, sentinel + i, 127, 0);
                match.RPC_Control(round, sentinel + i, 128, 0);
                match.RPC_Control(round, sentinel + i, 127, 127);
            }
            yield return new WaitForSecondsRealtime(.5f);
            Require(match.Phase == OnlineMatchPhase.Running && match.Round == round &&
                match.ControlSequenceB < sentinel && match.ControlB.sqrMagnitude <= 1.001f,
                "Stale round or malformed remote tactical control was accepted");
            Debug.Log($"BCS_SMOKE CONTROL INVALID REJECTED round={round} seq={match.ControlSequenceB}");
            // Real burst of valid remote messages: only a newest bounded mailbox intent
            // may survive, rather than injecting a force or a separate physics step.
            int burstBase = 10000;
            for (int i = 1; i <= 32; i++) match.RPC_Control(round, burstBase + i, 0, -127);
            deadline = Time.realtimeSinceStartup + 3;
            while (match.ControlSequenceB <= burstBase && Time.realtimeSinceStartup < deadline) yield return null;
            int sequence = match.ControlSequenceB;
            Require(sequence > burstBase && sequence <= burstBase + 32 &&
                match.ControlB.sqrMagnitude <= 1.001f && match.ControlB.y < -.9f,
                "Remote burst did not yield a bounded authoritative mailbox");
            // Repeated duplicates with opposite intent may not renew the mailbox;
            // continue transmitting well beyond the stale input window.
            deadline = Time.realtimeSinceStartup + OnlineControlRules.StaleSeconds + .65f;
            while (Time.realtimeSinceStartup < deadline)
            {
                match.RPC_Control(round, sequence, 127, 0);
                match.RPC_Control(round, sequence - 1, 127, 0);
                yield return new WaitForSecondsRealtime(.05f);
                Require(match.ControlB.x < .01f, "Duplicate/older RPC changed authoritative intent");
            }
            Require(match.Phase == OnlineMatchPhase.Running && match.Round == round &&
                match.ControlSequenceB >= sequence && match.ControlSequenceB <= burstBase + 32 &&
                match.ControlB == Vector2.zero, "Remote duplicate/stale control did not expire to neutral");
            Debug.Log($"BCS_SMOKE CONTROL RPC SPAM BOUNDED round={round} seq={match.ControlSequenceB}");
            Debug.Log($"BCS_SMOKE CONTROL EXPIRED round={round} slot=1");
        }

        static string Argument(string flag)
        {
            int index = Array.IndexOf(Args, flag);
            return index >= 0 && index + 1 < Args.Length ? Args[index + 1] : null;
        }

        static bool IdleSession(OnlineSession session) => !session.IsConnected && !session.IsStarting &&
            !session.IsRecovering && !session.IsLeaving && !session.Runner && session.Match == null &&
            session.RoomName == "" && session.ShareCode == "";

        IEnumerator WaitFailedJoin(OnlineSession session, string label)
        {
            float deadline = Time.realtimeSinceStartup + 45;
            while (!IdleSession(session) && !session.IsConnected && Time.realtimeSinceStartup < deadline)
                yield return null;
            Require(IdleSession(session), label + " did not leave a clean disconnected session");
            deadline = Time.realtimeSinceStartup + 5;
            while ((!FindButton("Join room") || !FindButton("Host room") ||
                (session.CanReconnect && !FindButton("Rejoin previous room"))) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Require(FindButton("Join room") && FindButton("Host room"),
                label + " did not restore usable room actions");
        }

        IEnumerator ProbeFullRoom(string code)
        {
            var session = FindAnyObjectByType<OnlineSession>();
            Require(session, "Third peer missing session");
            yield return Click("Multiplayer");
            yield return EnterRoom(code);
            yield return Click("Join room");
            yield return WaitFailedJoin(session, "Third peer");
            Require(session.Status.StartsWith("Room failed: GameIsFull", StringComparison.Ordinal) &&
                session.Status.Contains("32765") && !session.CanReconnect,
                "Third peer was not explicitly refused as room full: " + session.Status);
            CheckNoRewards();
            Debug.Log("BCS_SMOKE THIRD PEER REFUSED code=" + code);
            Application.Quit(0);
        }

        IEnumerator MissingRoomThenRetry(OnlineSession session, string code)
        {
            Require(OnlineRoomCode.TryParse(code, out string region, out _), "Missing-room probe invalid region");
            string missing = region + "@QA-missing-" + Guid.NewGuid().ToString("N").Substring(0, 20);
            yield return EnterRoom(missing);
            yield return Click("Join room");
            yield return WaitFailedJoin(session, "Missing room");
            Require(session.Status.StartsWith("Room not found (", StringComparison.Ordinal) &&
                !session.CanReconnect && session.LastRoomName == "", "Missing-room join did not report not found: " + session.Status);
            CheckNoRewards();
            Debug.Log("BCS_SMOKE MISSING ROOM REJECTED code=" + missing);
        }

        IEnumerator HoldPairForThirdPeer(OnlineSession session, string gate, int slot)
        {
            float deadline = Time.realtimeSinceStartup + 260;
            while (session.Match == null || session.Match.Phase != OnlineMatchPhase.Ready ||
                !session.Match.PlayerA.IsRealPlayer || !session.Match.PlayerB.IsRealPlayer)
            {
                Require(session.IsConnected && Time.realtimeSinceStartup < deadline, "Pair never reached ready for third-peer probe");
                yield return null;
            }
            var match = session.Match;
            int round = match.Round;
            var a = match.PlayerA; var b = match.PlayerB;
            bool SamePair() => session.IsConnected && session.Match == match && match.Round == round &&
                match.Phase == OnlineMatchPhase.Ready && match.PlayerA == a && match.PlayerB == b &&
                match.LocalSlot == slot && !match.LaunchedA && !match.LaunchedB && match.Elapsed == 0f;
            Require(SamePair() && !match.ReadyA && !match.ReadyB, "Pair not idle before third-peer probe");
            Debug.Log($"BCS_SMOKE THIRD PEER GATE READY slot={slot} round={round}");
            deadline = Time.realtimeSinceStartup + 80;
            while (!File.Exists(gate))
            {
                Require(SamePair() && !match.ReadyA && !match.ReadyB && Time.realtimeSinceStartup < deadline,
                    "Third-peer attempt disrupted waiting pair or gate timed out");
                yield return null;
            }
            Require(SamePair(), "Third-peer probe changed legitimate pair");
            Debug.Log($"BCS_SMOKE THIRD PEER PAIR INTACT slot={slot} round={round}");
        }

        IEnumerator ExerciseLaunchTimeout(OnlineSession session, string resetGate, int slot)
        {
            var match = session.Match;
            Require(match && match.Phase == OnlineMatchPhase.Ready && match.LocalSlot == slot,
                "Launch timeout preflight requires the original ready pair");
            int round = match.Round;
            var a = match.PlayerA;
            var b = match.PlayerB;
            var loadout = new[] { match.BladeA, match.RatchetA, match.TipA, match.BladeB,
                match.RatchetB, match.TipB, match.StadiumIndex, match.LoadoutRevisionA,
                match.LoadoutRevisionB, match.StadiumRevision };
            var directionA = match.DirectionA;
            var directionB = match.DirectionB;
            bool PairAndSelectionsIntact() => session.IsConnected && session.Match == match &&
                match.LocalSlot == slot && match.PlayerA == a && match.PlayerB == b &&
                match.DirectionA == directionA && match.DirectionB == directionB &&
                loadout.SequenceEqual(new[] { match.BladeA, match.RatchetA, match.TipA, match.BladeB,
                    match.RatchetB, match.TipB, match.StadiumIndex, match.LoadoutRevisionA,
                    match.LoadoutRevisionB, match.StadiumRevision });
            bool NoBattle() => match.Elapsed == 0f && match.Winner == -1 &&
                match.Reason == FinishReason.None && match.A.Equals(default(TopState)) &&
                match.B.Equals(default(TopState)) && match.ImpactSequence == 0 &&
                ControlsClear(match) && !match.RematchA && !match.RematchB;

            Require(PairAndSelectionsIntact() && NoBattle() && !match.LaunchedA && !match.LaunchedB,
                "Launch timeout preflight inherited battle state");
            CheckNoRewards();
            yield return Click("Ready");
            float deadline = Time.realtimeSinceStartup + 15f;
            while (match.Phase == OnlineMatchPhase.Ready && Time.realtimeSinceStartup < deadline)
            {
                if (slot == 0 && match.CanStart) session.StartRound();
                Require(PairAndSelectionsIntact() && match.Round == round, "Pair changed before timeout launch");
                yield return null;
            }
            Require(PairAndSelectionsIntact() && match.Round == round &&
                match.Phase == OnlineMatchPhase.Launching && match.ReadyA && match.ReadyB &&
                !match.LaunchedA && !match.LaunchedB && NoBattle(),
                "Launch timeout did not enter the real launch phase");
            var timer = match.LaunchDeadline;
            float observedRemaining = match.RemainingLaunchSeconds;
            Require(observedRemaining > OnlineMatchState.LaunchTimeoutSeconds - 5f &&
                observedRemaining <= OnlineMatchState.LaunchTimeoutSeconds + 1f,
                "Unexpected authoritative launch deadline");
            float started = Time.realtimeSinceStartup;
            var valid = new LaunchSignature
            {
                Quality = .9f, Rpm = LocalLaunchRpm(match, .9f),
                Angle = 8f, Aim = 0f, Direction = match.LocalDirection
            };
            var wrongDirection = valid;
            wrongDirection.Direction = match.LocalDirection == SpinDirection.Right
                ? SpinDirection.Left : SpinDirection.Right;
            Require(!session.SubmitLaunch(wrongDirection), "Wrong-direction launch accepted locally");
            if (slot == 1)
            {
                // Real guest RPCs bypass the local guard, but neither is a valid
                // submission: one refers to a different round, one is out of bounds.
                match.RPC_Launch(round - 1, valid.Rpm, valid.Angle, valid.Aim, valid.Quality);
                match.RPC_Launch(round, 0f, valid.Angle, valid.Aim, valid.Quality);
            }
            // Only slot 0 submits a real launch. Slot 1 deliberately withholds its
            // submission; no synthetic tick, shortened timer or private-state write.
            if (slot == 0)
            {
                deadline = Time.realtimeSinceStartup + 5f;
                while ((Field<float>(game, "_charge") < .77f || !FindButton("LAUNCH")) &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                Require(Field<float>(game, "_charge") >= .77f && FindButton("LAUNCH"),
                    "Timeout preflight launch UI not usable");
                yield return Click("LAUNCH");
            }
            deadline = Time.realtimeSinceStartup + 8f;
            while (!match.LaunchedA && Time.realtimeSinceStartup < deadline)
            {
                Require(PairAndSelectionsIntact() && match.Round == round &&
                    match.Phase == OnlineMatchPhase.Launching && !match.LaunchedB && NoBattle(),
                    "Timeout preflight advanced before host submission");
                yield return null;
            }
            Require(PairAndSelectionsIntact() && match.Round == round &&
                match.Phase == OnlineMatchPhase.Launching && match.LaunchedA && !match.LaunchedB &&
                NoBattle() && match.RemainingLaunchSeconds > 0f,
                "Expected exactly one committed launch and one withheld launch");
            if (slot == 0)
            {
                var committed = Field<LaunchSignature[]>(match, "_launches")[0];
                Require(committed.Rpm >= OnlineLaunchRules.MinRpm &&
                    Field<LaunchSignature[]>(match, "_launches")[1].Equals(default(LaunchSignature)),
                    "Timeout preflight host signature was not committed or guest signature was present");
                Require(!session.SubmitLaunch(valid) &&
                    Field<LaunchSignature[]>(match, "_launches")[0].Equals(committed),
                    "Duplicate host launch was accepted or replaced committed signature");
            }
            else Require(FindButton("LAUNCH"), "Withholding guest cannot use the launch UI");
            Debug.Log($"BCS_SMOKE LAUNCH TIMEOUT ARMED slot={slot} round={round} remaining={match.RemainingLaunchSeconds:F3} launchedA=1 launchedB=0");

            deadline = started + OnlineMatchState.LaunchTimeoutSeconds + 15f;
            while (match.Round == round && Time.realtimeSinceStartup < deadline)
            {
                Require(PairAndSelectionsIntact() && match.Phase == OnlineMatchPhase.Launching &&
                    match.ReadyA && match.ReadyB && match.LaunchedA && !match.LaunchedB && NoBattle(),
                    "Withheld launch unexpectedly started a battle or changed the pair");
                yield return null;
            }
            float waited = Time.realtimeSinceStartup - started;
            bool CleanReset() => PairAndSelectionsIntact() && match.Round == round + 1 &&
                match.Phase == OnlineMatchPhase.Ready && !match.ReadyA && !match.ReadyB &&
                !match.LaunchedA && !match.LaunchedB && match.RemainingLaunchSeconds == 0f &&
                match.LaunchDeadline.Equals(default(Fusion.TickTimer)) && NoBattle();
            Require(CleanReset() && waited >= observedRemaining - 2f,
                "Launch timeout failed to expire naturally into a clean fresh round");
            if (slot == 0)
                Require(timer.Expired(match.Runner) &&
                    Field<LaunchSignature[]>(match, "_launches")[0].Equals(default(LaunchSignature)) &&
                    Field<LaunchSignature[]>(match, "_launches")[1].Equals(default(LaunchSignature)) &&
                    Field<BattleMatch>(match, "_match") == null && session.CompletedHostMatch == null &&
                    session.PendingCompletedHostMatches == 0 && session.DroppedCompletedHostMatches == 0,
                    "Host timeout retained a signature, simulation or completed match");
            CheckNoRewards();
            Debug.Log($"BCS_SMOKE LAUNCH TIMEOUT RESET slot={slot} round={match.Round} previous={round} waited={waited:F3}");
            Require(!session.SubmitLaunch(valid), "Launch accepted outside the fresh launch phase");
            if (slot == 1)
            {
                match.RPC_Ready(match.Round, true, match.LoadoutRevisionB - 1, match.StadiumRevision);
                match.RPC_Launch(round, valid.Rpm, valid.Angle, valid.Aim, valid.Quality);
                yield return new WaitForSecondsRealtime(.5f);
                Require(CleanReset(), "Stale ready revision or expired round launch changed reset state");
            }
            Debug.Log($"BCS_SMOKE LAUNCH TIMEOUT NEGATIVES slot={slot} round={match.Round} previous={round}");
            deadline = Time.realtimeSinceStartup + 5f;
            const string notice = "Launch timed out. Ready up again for a fresh round.";
            bool NoticeVisible() => Field<Text>(hud, "menuBody").isActiveAndEnabled &&
                Field<Text>(hud, "menuBody").text.Contains(notice);
            while ((!FindButton("Ready") || !FindButton("Online next blade") ||
                !FindButton("Leave room") || !NoticeVisible()) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Require(CleanReset() && FindButton("Ready") && FindButton("Online next blade") &&
                FindButton("Leave room") && !FindButton("LAUNCH") && match.CanSelectLoadout &&
                NoticeVisible(),
                "Timeout reset did not restore usable ready/configuration UI");
            Require(!session.SubmitControl(Vector2.right), "Timeout reset accepts tactical input");
            Debug.Log($"BCS_SMOKE LAUNCH TIMEOUT UI READY slot={slot} round={match.Round}");
            deadline = Time.realtimeSinceStartup + 30f;
            while (!File.Exists(resetGate))
            {
                Require(CleanReset() && Time.realtimeSinceStartup < deadline,
                    "Timeout reset changed before both clients verified it or gate timed out");
                yield return null;
            }
        }

        // Separate from the real timeout preflight: a voluntary departure must
        // abandon a partially submitted launch without waiting for its deadline.
        IEnumerator ExerciseLaunchLeave(OnlineSession session, CombatCatalog catalog,
            string gateBase, string shareCode, int slot)
        {
            var match = session.Match;
            Require(match && match.Phase == OnlineMatchPhase.Ready && match.LocalSlot == slot,
                "Launch leave preflight requires the timeout-reset pair");
            int round = match.Round;
            var hostPlayer = match.PlayerA;
            var guestPlayer = match.PlayerB;
            var originalRunner = session.Runner;
            var stock = OnlineLoadout.Stock(catalog);
            bool NoBattle(OnlineMatchState m) => m.Elapsed == 0f && m.Winner == -1 &&
                m.Reason == FinishReason.None && m.A.Equals(default(TopState)) &&
                m.B.Equals(default(TopState)) && m.ImpactSequence == 0 &&
                ControlsClear(m) && !m.RematchA && !m.RematchB;
            bool NoLaunch(OnlineMatchState m) => !m.ReadyA && !m.ReadyB &&
                !m.LaunchedA && !m.LaunchedB && m.RemainingLaunchSeconds == 0f &&
                m.LaunchDeadline.Equals(default(TickTimer)) && NoBattle(m);
            Require(NoBattle(match) && !match.LaunchedA && !match.LaunchedB &&
                match.BladeB == stock.Blade && match.RatchetB == stock.Ratchet &&
                match.TipB == stock.Tip, "Unexpected launch-leave baseline");
            // Deliberately customize both peers: the host's selection must survive,
            // while the departed guest's non-stock direction must not be inherited.
            if (match.LocalDirection != SpinDirection.Left)
                yield return CycleTo("Online spin direction", () => (int)session.Match.LocalDirection,
                    (int)SpinDirection.Left, 2);
            float deadline = Time.realtimeSinceStartup + 15f;
            while ((match.DirectionA != SpinDirection.Left || match.DirectionB != SpinDirection.Left) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Require(match.Phase == OnlineMatchPhase.Ready && match.Round == round &&
                match.DirectionA == SpinDirection.Left && match.DirectionB == SpinDirection.Left &&
                match.PlayerA == hostPlayer && match.PlayerB == guestPlayer,
                "Launch leave loadouts did not replicate");
            int bladeA = match.BladeA, ratchetA = match.RatchetA, tipA = match.TipA;
            int revisionA = match.LoadoutRevisionA, revisionB = match.LoadoutRevisionB;
            int stadium = match.StadiumIndex, stadiumRevision = match.StadiumRevision;
            bool HostSelectionIntact(OnlineMatchState m) => m.PlayerA == hostPlayer &&
                m.BladeA == bladeA && m.RatchetA == ratchetA && m.TipA == tipA &&
                m.DirectionA == SpinDirection.Left && m.LoadoutRevisionA == revisionA &&
                m.StadiumIndex == stadium && m.StadiumRevision == stadiumRevision;
            CheckNoRewards();
            yield return Click("Ready");
            deadline = Time.realtimeSinceStartup + 15f;
            while (match.Phase == OnlineMatchPhase.Ready && Time.realtimeSinceStartup < deadline)
            {
                if (slot == 0 && match.CanStart) session.StartRound();
                yield return null;
            }
            Require(session.Match == match && HostSelectionIntact(match) &&
                match.PlayerB == guestPlayer && match.Round == round && match.Phase == OnlineMatchPhase.Launching &&
                match.ReadyA && match.ReadyB && !match.LaunchedB && NoBattle(match),
                "Launch leave did not enter the real launch phase");
            if (slot == 0)
            {
                deadline = Time.realtimeSinceStartup + 5f;
                while ((Field<float>(game, "_charge") < .77f || !FindButton("LAUNCH")) &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Require(Field<float>(game, "_charge") >= .77f && FindButton("LAUNCH"),
                    "Launch leave host launch UI unavailable");
                yield return Click("LAUNCH");
            }
            deadline = Time.realtimeSinceStartup + 8f;
            while (!match.LaunchedA && Time.realtimeSinceStartup < deadline) yield return null;
            bool Armed() => session.IsConnected && session.Match == match && match.Round == round &&
                match.Phase == OnlineMatchPhase.Launching && HostSelectionIntact(match) &&
                match.PlayerB == guestPlayer && match.DirectionB == SpinDirection.Left &&
                match.LoadoutRevisionB == revisionB && match.ReadyA && match.ReadyB &&
                match.LaunchedA && !match.LaunchedB && NoBattle(match) &&
                match.RemainingLaunchSeconds > 0f;
            Require(Armed() && match.RemainingLaunchSeconds > 10f,
                "Launch leave did not arm one committed and one uncommitted launch");
            var leaveDeadline = match.LaunchDeadline;
            if (slot == 0)
                Require(Field<LaunchSignature[]>(match, "_launches")[0].Rpm >= OnlineLaunchRules.MinRpm &&
                    Field<LaunchSignature[]>(match, "_launches")[1].Equals(default(LaunchSignature)),
                    "Launch leave authority did not retain exactly the host signature");
            else Require(match.CanSubmitLaunch && FindButton("LAUNCH"), "Guest cannot launch before voluntary leave");
            Debug.Log($"BCS_SMOKE LAUNCH LEAVE ARMED slot={slot} round={round} remaining={match.RemainingLaunchSeconds:F3} launchedA=1 launchedB=0");
            // Orchestrator sees both armed markers before permitting the guest to leave.
            deadline = Time.realtimeSinceStartup + 10f;
            while (!File.Exists(gateBase + ".armed"))
            {
                Require(Armed() && Time.realtimeSinceStartup < deadline,
                    "Launch leave arm gate timed out or changed");
                yield return null;
            }
            if (slot == 1)
            {
                Require(Armed() && match.RemainingLaunchSeconds > 5f, "Guest leave was not initiated before expiry");
                // The active launch screen exposes ESC, not a Leave room button.
                // The actual coordinator Menu path invokes LeaveAsync gracefully.
                var keyboard = InputSystem.AddDevice<Keyboard>();
                try
                {
                    keyboard.MakeCurrent();
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
                finally { if (keyboard.added) InputSystem.RemoveDevice(keyboard); }
                deadline = Time.realtimeSinceStartup + 30f;
                while ((!IdleSession(session) || !FindButton("Multiplayer")) &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Require(IdleSession(session) && FindButton("Multiplayer") && !session.CanReconnect &&
                    session.LastRoomName == "" && session.LastShareCode == "" && session.Status == "Offline",
                    "Graceful launch leave did not clear session/context and restore main menu");
                CheckNoRewards();
                Debug.Log($"BCS_SMOKE LAUNCH LEAVE CLEAN slot=1 round={round} code={shareCode}");
                deadline = Time.realtimeSinceStartup + 60f;
                while (!File.Exists(gateBase + ".join"))
                {
                    Require(IdleSession(session) && Time.realtimeSinceStartup < deadline,
                        "Launch leave admission gate timed out or guest session changed");
                    yield return null;
                }
                yield return Click("Multiplayer");
                Require(FindButton("Join room") && !FindButton("Rejoin previous room"),
                    "Fresh admission UI did not become available");
                yield return EnterRoom(shareCode);
                yield return Click("Join room");
                deadline = Time.realtimeSinceStartup + 40f;
                while (!session.IsConnected && Time.realtimeSinceStartup < deadline) yield return null;
                Require(session.IsConnected && !ReferenceEquals(session.Runner, originalRunner),
                    "Fresh guest admission failed: " + session.Status);
                CheckShareCode(session, shareCode.Split('@')[1], shareCode);
                Debug.Log($"BCS_SMOKE LAUNCH LEAVE FRESH JOIN slot=1 previous={round} code={shareCode}");
            }
            else
            {
                deadline = Time.realtimeSinceStartup + 35f;
                while (match.Phase == OnlineMatchPhase.Launching && Time.realtimeSinceStartup < deadline)
                {
                    Require(Armed(), "Launch leave changed before departure");
                    yield return null;
                }
                bool Abandoned() => session.IsConnected && session.Match == match &&
                    session.Runner == originalRunner && match.Round == round + 1 &&
                    match.Phase == OnlineMatchPhase.WaitingForPlayers && !match.PlayerB.IsRealPlayer &&
                    HostSelectionIntact(match) && NoLaunch(match);
                Require(Abandoned() && !leaveDeadline.Expired(match.Runner) &&
                    Field<LaunchSignature[]>(match, "_launches")[0].Equals(default(LaunchSignature)) &&
                    Field<LaunchSignature[]>(match, "_launches")[1].Equals(default(LaunchSignature)) &&
                    !Field<LaunchSignature?[]>(match, "_pendingLaunch")[0].HasValue &&
                    !Field<LaunchSignature?[]>(match, "_pendingLaunch")[1].HasValue &&
                    Field<BattleMatch>(match, "_match") == null &&
                    session.CompletedHostMatch == null && session.PendingCompletedHostMatches == 0 &&
                    session.DroppedCompletedHostMatches == 0, "Host did not abandon the uncommitted launch");
                deadline = Time.realtimeSinceStartup + 5f;
                while ((!FindButton("Leave room") || !FindButton("Copy room code")) &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Require(Abandoned() && FindButton("Leave room") && FindButton("Copy room code") &&
                    !FindButton("LAUNCH") && match.PlayerCount == 1,
                    "Host did not restore the abandoned-room lobby");
                CheckNoRewards();
                Debug.Log($"BCS_SMOKE LAUNCH LEAVE HOST RESET slot=0 round={round} code={shareCode}");
                deadline = Time.realtimeSinceStartup + 60f;
                while (!File.Exists(gateBase + ".join"))
                {
                    Require(Abandoned() && Time.realtimeSinceStartup < deadline,
                        "Abandoned host changed before fresh admission gate");
                    yield return null;
                }
            }

            deadline = Time.realtimeSinceStartup + 60f;
            while ((session.Match == null || session.Match.Phase != OnlineMatchPhase.Ready ||
                session.Match.Round <= round) && Time.realtimeSinceStartup < deadline) yield return null;
            match = session.Match;
            bool FreshReady() => session.IsConnected && match && session.Match == match &&
                match.Round == round + 2 && match.Phase == OnlineMatchPhase.Ready &&
                match.LocalSlot == slot && match.PlayerB.IsRealPlayer && HostSelectionIntact(match) &&
                match.BladeB == stock.Blade && match.RatchetB == stock.Ratchet &&
                match.TipB == stock.Tip && match.DirectionB == stock.Direction &&
                match.LoadoutRevisionB == 1 && NoLaunch(match);
            Require(FreshReady(), "Fresh guest round did not reset flags/controls/loadout or preserve host");
            if (slot == 0)
                Require(session.Runner == originalRunner &&
                    Field<LaunchSignature[]>(match, "_launches")[0].Equals(default(LaunchSignature)) &&
                    Field<LaunchSignature[]>(match, "_launches")[1].Equals(default(LaunchSignature)) &&
                    Field<BattleMatch>(match, "_match") == null && session.PendingCompletedHostMatches == 0 &&
                    session.DroppedCompletedHostMatches == 0,
                    "Fresh admission retained host launch signature or match");
            CheckNoRewards();
            Debug.Log($"BCS_SMOKE LAUNCH LEAVE REJOIN READY slot={slot} round={match.Round} previous={round}");
            deadline = Time.realtimeSinceStartup + 5f;
            while ((!FindButton("Ready") || !FindButton("Online next blade") || !FindButton("Leave room")) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Require(FreshReady() && FindButton("Ready") && FindButton("Online next blade") &&
                FindButton("Leave room") && !FindButton("LAUNCH") && match.CanSelectLoadout,
                "Fresh admission did not restore usable ready UI");
            Debug.Log($"BCS_SMOKE LAUNCH LEAVE UI READY slot={slot} round={match.Round}");
            deadline = Time.realtimeSinceStartup + 30f;
            while (!File.Exists(gateBase + ".ready"))
            {
                Require(FreshReady() && Time.realtimeSinceStartup < deadline, "Fresh admission ready gate failed");
                yield return null;
            }
        }

        IEnumerator Run(bool host, string code, bool recovery = false, int abandonedRound = -1)
        {
            string room = code;
            if (!host) Require(TryShareCode(code, out room), "Guest requires a qualified share code");
            Application.runInBackground = true;
            yield return null;
            var session = FindAnyObjectByType<OnlineSession>();
            if (session == null) { Fail("OnlineSession missing"); yield break; }
            yield return Click("Multiplayer");
            var catalog = CombatCatalog.Load();
            int ember = Array.FindIndex(catalog.Parts, p => p.Id == "blade_ember");
            // Exercise appended catalog identities through the actual online selectors.
            // Solaris and Frostbite have exact Nova/Aegis physical parity, preserving
            // the established recovery scenario while testing new, unowned equipment.
            int solaris = Array.FindIndex(catalog.Parts, p => p.Id == "blade_solaris");
            int frostbite = Array.FindIndex(catalog.Parts, p => p.Id == "blade_frostbite");
            int standard = Array.FindIndex(catalog.Parts, p => p.Id == "ratchet_standard");
            int anchor = Array.FindIndex(catalog.Parts, p => p.Id == "ratchet_anchor");
            int feather = Array.FindIndex(catalog.Parts, p => p.Id == "ratchet_feather");
            int ball = Array.FindIndex(catalog.Parts, p => p.Id == "tip_ball");
            int needle = Array.FindIndex(catalog.Parts, p => p.Id == "tip_needle");
            int vortex = Array.FindIndex(catalog.Stadiums, s => s.Id == "bank");
            if (new[] { ember, solaris, frostbite, standard, anchor, feather, ball, needle, vortex }.Any(i => i < 0))
            { Fail("Required smoke catalog selections missing"); yield break; }
            Require(!profile.Owns("blade_solaris") && !profile.Owns("blade_frostbite"),
                "Expanded online smoke must start without ownership of either new blade");
            string adversarialGate = Argument("--bcs-smoke-adversarial-gate");
            if (!host && abandonedRound < 0 && adversarialGate != null)
                yield return MissingRoomThenRetry(session, code);
            yield return EnterRoom(code);
            if (host)
            {
                // The capacity selector cycles 2..8. Use the real UI for legacy
                // recovery while keeping the room intentionally full with two peers.
                for (int i = 0; i < 7 && Field<int>(game, "_onlineCapacity") != 2; i++)
                    yield return Click("Room capacity: " + Field<int>(game, "_onlineCapacity"));
                Require(Field<int>(game, "_onlineCapacity") == 2, "Two-player capacity selection failed");
                yield return Click("Host room");
            }
            else yield return Click("Join room");
            float deadline = Time.realtimeSinceStartup + 40;
            while (!session.IsConnected && Time.realtimeSinceStartup < deadline) yield return null;
            if (!session.IsConnected || session.RoomName != room)
            {
                Fail("Connect: " + session.Status);
                yield break;
            }
            Debug.Log("BCS_SMOKE CONNECTED " + (host ? "host" : "client"));
            CheckShareCode(session, room, host ? null : code);
            string shareCode = session.ShareCode;
            Debug.Log($"BCS_SMOKE SHARE CODE code={shareCode} room={room}");
            int previousRound = abandonedRound;
            int slot = host ? 0 : 1;
            if (adversarialGate != null && abandonedRound < 0)
            {
                if (!host) Debug.Log("BCS_SMOKE MISSING ROOM RETRY SUCCEEDED code=" + shareCode);
                yield return HoldPairForThirdPeer(session, adversarialGate, slot);
                previousRound = session.Match.Round;
                yield return ExerciseLaunchTimeout(session, adversarialGate + ".launch-reset", slot);
                previousRound = session.Match.Round;
                yield return ExerciseLaunchLeave(session, catalog, adversarialGate + ".launch-leave", shareCode, slot);
                // Launch departure consumes one round for the empty waiting lobby
                // and another for fresh admission. ExerciseLaunchLeave already
                // verifies both transitions. The normal battle loop expects its
                // immediately preceding round, not the abandoned launch round.
                previousRound++;
                Require(session.Match && session.Match.Round == previousRound + 1,
                    "Launch leave handoff did not enter the expected fresh battle round");
            }
            for (int iteration = abandonedRound >= 0 ? 4 : 1; iteration <= (recovery ? 4 : 3); iteration++)
            {
                deadline = Time.realtimeSinceStartup + (host && recovery && iteration == 1 ? 220 :
                    host && recovery && iteration == 4 ? 100 : 45);
                while ((session.Match == null || session.Match.Phase != OnlineMatchPhase.Ready ||
                        session.Match.Round <= previousRound) && Time.realtimeSinceStartup < deadline)
                    yield return null;

                var match = session.Match;
                if (match == null || match.Phase != OnlineMatchPhase.Ready || match.LocalSlot != slot ||
                    match.Round <= previousRound || (previousRound >= 0 && match.Round != previousRound + 1))
                { Fail($"Round {iteration}: ready/reset timeout or incorrect player slot; expected previous={previousRound} slot={slot}, observed round={match?.Round} phase={match?.Phase} slot={match?.LocalSlot}"); yield break; }
                int round = match.Round;
                // The other peer can already have requested ready in the new round.
                // Our own ready flag and all previous-round launch/result flags must be reset.
                if ((slot == 0 ? (bool)match.ReadyA : (bool)match.ReadyB) || match.LaunchedA || match.LaunchedB ||
                    match.RematchA || match.RematchB || match.Winner != -1 || match.Reason != FinishReason.None ||
                    match.Elapsed != 0f || match.A.Rpm != 0f || match.B.Rpm != 0f)
                { Fail($"Round {iteration}: stale state after reset"); yield break; }
                Require(ControlsClear(match) && match.A.ControlEnergySpent == 0f &&
                    match.B.ControlEnergySpent == 0f, "Stale tactical controls after round reset");
                Require(!session.SubmitControl(Vector2.right), "Tactical control accepted outside battle");
                Debug.Log($"BCS_SMOKE CONTROL RESET slot={slot} iteration={iteration} round={round}");
                if (iteration == 4) Debug.Log($"BCS_SMOKE REJOIN READY slot={slot} round={round} previous={previousRound}");
                else if (iteration > 1) Debug.Log($"BCS_SMOKE REMATCH READY iteration={iteration} round={round}");

                bool varied = iteration == 2;
                int bladeA = varied ? solaris : ember, bladeB = varied ? frostbite : ember;
                int ratchetA = varied ? anchor : standard, ratchetB = varied ? feather : standard;
                int tipA = varied ? needle : ball, tipB = ball;
                var directionB = varied ? SpinDirection.Left : SpinDirection.Right;
                int stadium = varied ? vortex : 0;
                if (iteration == 3 && (host
                    ? match.BladeA != solaris || match.RatchetA != anchor || match.TipA != needle
                    : match.BladeB != frostbite || match.RatchetB != feather || match.TipB != ball || match.DirectionB != SpinDirection.Left))
                { Fail("Rematch did not preserve the local catalog selection"); yield break; }
                if (session.SelectLoadout(-1, standard, ball, SpinDirection.Right) ||
                    session.SelectLoadout(standard, ember, ball, SpinDirection.Right) ||
                    session.SelectLoadout(ember, standard, ball, (SpinDirection)0) ||
                    session.SelectStadium(-1) || (!host && session.SelectStadium(stadium)))
                { Fail($"Round {iteration}: invalid selection accepted locally"); yield break; }

                // Exercise the host-side validation too, bypassing the client's local guard.
                if (iteration == 2 && !host)
                {
                    int before = match.LoadoutRevisionB;
                    match.RPC_Loadout(round, standard, ember, ball, SpinDirection.Right);
                    yield return new WaitForSecondsRealtime(.5f);
                    match = session.Match;
                    if (match == null || match.Round != round || match.LoadoutRevisionB != before)
                    { Fail("Invalid remote loadout changed authoritative state"); yield break; }
                    Debug.Log("BCS_SMOKE INVALID REMOTE LOADOUT REJECTED");
                    match.RPC_Ready(round, true, match.LoadoutRevisionB, match.StadiumRevision - 1);
                    yield return new WaitForSecondsRealtime(.5f);
                    match = session.Match;
                    if (match == null || match.Round != round || match.ReadyB)
                    { Fail("Stale remote readiness accepted"); yield break; }
                    Debug.Log("BCS_SMOKE STALE READY REJECTED");
                }

                if (varied)
                {
                    yield return CycleTo("Online next blade", () => slot == 0 ? session.Match.BladeA : session.Match.BladeB,
                        slot == 0 ? bladeA : bladeB, catalog.Parts.Length);
                    yield return CycleTo("Online next ratchet", () => slot == 0 ? session.Match.RatchetA : session.Match.RatchetB,
                        slot == 0 ? ratchetA : ratchetB, catalog.Parts.Length);
                    yield return CycleTo("Online next tip", () => slot == 0 ? session.Match.TipA : session.Match.TipB,
                        slot == 0 ? tipA : tipB, catalog.Parts.Length);
                    if (session.Match.LocalDirection != (slot == 0 ? SpinDirection.Right : directionB))
                        yield return CycleTo("Online spin direction", () => (int)session.Match.LocalDirection,
                            (int)(slot == 0 ? SpinDirection.Right : directionB), 2);
                    if (host) yield return CycleTo("Online next arena", () => session.Match.StadiumIndex, stadium, catalog.Stadiums.Length);
                    Debug.Log($"BCS_SMOKE UI CUSTOMIZED slot={slot} round={round}");
                    match = session.Match;
                }
                else
                {
                if (host && match.StadiumIndex != stadium && !session.SelectStadium(stadium))
                { Fail($"Round {iteration}: stadium request rejected"); yield break; }
                if (slot == 0
                    ? (match.BladeA != bladeA || match.RatchetA != ratchetA || match.TipA != tipA || match.DirectionA != SpinDirection.Right)
                    : (match.BladeB != bladeB || match.RatchetB != ratchetB || match.TipB != tipB || match.DirectionB != directionB))
                {
                    if (!session.SelectLoadout(slot == 0 ? bladeA : bladeB, slot == 0 ? ratchetA : ratchetB,
                            slot == 0 ? tipA : tipB, slot == 0 ? SpinDirection.Right : directionB))
                    { Fail($"Round {iteration}: valid loadout rejected"); yield break; }
                }
                }
                deadline = Time.realtimeSinceStartup + 20;
                while (session.Match != null && session.Match.Round == round &&
                       session.Match.Phase == OnlineMatchPhase.Ready &&
                       !SelectionsMatch(session.Match, bladeA, ratchetA, tipA, bladeB, ratchetB, tipB, directionB, stadium) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                match = session.Match;
                if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Ready ||
                    !SelectionsMatch(match, bladeA, ratchetA, tipA, bladeB, ratchetB, tipB, directionB, stadium))
                { Fail($"Round {iteration}: catalog selection replication timeout"); yield break; }
                Debug.Log($"BCS_SMOKE SELECTIONS iteration={iteration} round={round} " +
                    $"a={catalog.Parts[bladeA].Id}/{catalog.Parts[ratchetA].Id}/{catalog.Parts[tipA].Id}/{match.DirectionA} " +
                    $"b={catalog.Parts[bladeB].Id}/{catalog.Parts[ratchetB].Id}/{catalog.Parts[tipB].Id}/{match.DirectionB} " +
                    $"stadium={catalog.Stadiums[stadium].Id}");
                if (varied)
                {
                    Require(!profile.Owns(catalog.Parts[slot == 0 ? bladeA : bladeB].Id),
                        "Online selection unexpectedly granted offline ownership");
                    Debug.Log($"BCS_SMOKE EXPANDED EQUAL ACCESS slot={slot} round={round} blade={catalog.Parts[slot == 0 ? bladeA : bladeB].Id}");
                }

                if (varied) yield return Click("Ready");
                else if (!session.SetReady(true)) { Fail($"Round {iteration}: ready rejected"); yield break; }
                Debug.Log($"BCS_SMOKE READY REQUEST slot={slot} round={round} iteration={iteration}");
                deadline = Time.realtimeSinceStartup + 45;
                while (session.Match != null && session.Match.Round == round &&
                       session.Match.Phase == OnlineMatchPhase.Ready && Time.realtimeSinceStartup < deadline)
                {
                    if (host && session.Match.CanStart) session.StartRound();
                    yield return null;
                }
                match = session.Match;
                if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Launching ||
                    !match.ReadyA || !match.ReadyB)
                {
                    Fail(match == null ? $"Round {iteration}: match missing before launch" :
                        $"Round {iteration}: launch phase timeout: {match.Phase} readyA={match.ReadyA} readyB={match.ReadyB}");
                    yield break;
                }
                if (match.CanSelectLoadout || match.CanSelectStadium ||
                    session.SelectLoadout(ember, standard, ball, SpinDirection.Right) || session.SelectStadium(0) ||
                    !SelectionsMatch(match, bladeA, ratchetA, tipA, bladeB, ratchetB, tipB, directionB, stadium))
                { Fail($"Round {iteration}: selections were not locked at launch"); yield break; }
                Debug.Log($"BCS_SMOKE SELECTIONS LOCKED iteration={iteration} round={round}");

                // First two rounds keep the known smoke-test inputs. The final round favors
                // endurance and avoids the initial head-on hit while the host detects transport loss.
                float quality = iteration >= 3 ? 1f : (host ? .98f : .70f);
                var launch = new LaunchSignature
                {
                    Quality = quality, Rpm = LocalLaunchRpm(match, quality),
                    Angle = iteration >= 3 ? 0f : 8f, Aim = iteration >= 3 ? 45f : 0f,
                    Direction = match.LocalDirection
                };
                if (varied)
                {
                    if (host) yield return KeyboardLaunch(match, round);
                    else
                    {
                        float chargeDeadline = Time.realtimeSinceStartup + 5;
                        while (Field<float>(game, "_charge") < .77f && Time.realtimeSinceStartup < chargeDeadline)
                            yield return null;
                        Require(Field<float>(game, "_charge") >= .77f, "UI charge gauge did not advance");
                        yield return Click("LAUNCH");
                    }
                    Debug.Log($"BCS_SMOKE UI LAUNCH slot={slot} round={round}");
                }
                else if (!session.SubmitLaunch(launch)) { Fail($"Round {iteration}: launch rejected"); yield break; }
                deadline = Time.realtimeSinceStartup + 35;
                while (session.Match != null && session.Match.Round == round &&
                       session.Match.Phase == OnlineMatchPhase.Launching && Time.realtimeSinceStartup < deadline)
                    yield return null;
                match = session.Match;
                if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Running ||
                    !match.LaunchedA || !match.LaunchedB ||
                    !SelectionsMatch(match, bladeA, ratchetA, tipA, bladeB, ratchetB, tipB, directionB, stadium))
                { Fail($"Round {iteration}: running phase timeout"); yield break; }
                Debug.Log($"BCS_SMOKE RUNNING iteration={iteration} round={round}");
                if (iteration == 4 && !host)
                {
                    // A replacement client cannot submit the abandoned round's
                    // input, even with a new, higher sequence number.
                    for (int i = 0; i < 8; i++) match.RPC_Control(previousRound, 30000 + i, 127, 0);
                    yield return new WaitForSecondsRealtime(.5f);
                    Require(match.Phase == OnlineMatchPhase.Running && match.Round == round &&
                        match.ControlSequenceB < 30000 && match.B.ControlEnergySpent == 0f,
                        "Rejoined client accepted abandoned-round tactical input");
                    Debug.Log($"BCS_SMOKE CONTROL REJOIN STALE REJECTED round={round} previous={previousRound}");
                }
                if (iteration >= 2)
                    yield return ExerciseControls(session, slot, round, iteration);

                if (iteration == 3)
                {
                    if (!host)
                    {
                        // Confirm a live, advancing match before ending the process without
                        // LeaveAsync or Application.Quit (which would invoke Unity teardown).
                        deadline = Time.realtimeSinceStartup + 10;
                        while (session.Match != null && session.Match.Round == round &&
                               session.Match.Phase == OnlineMatchPhase.Running && session.Match.Elapsed < .25f &&
                               Time.realtimeSinceStartup < deadline)
                            yield return null;
                        match = session.Match;
                        if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Running ||
                            match.Elapsed < .25f)
                        { Fail("Round 3: guest did not observe an advancing match"); yield break; }
                        if (recovery)
                        {
                            // Ensure a live non-neutral remote intent immediately before loss;
                            // it must not survive the abandoned match or the next guest.
                            const int disconnectSequence = 20000;
                            deadline = Time.realtimeSinceStartup + 3;
                            do
                            {
                                match.RPC_Control(round, disconnectSequence, 0, -127);
                                yield return null;
                            } while (match.ControlSequenceB != disconnectSequence && Time.realtimeSinceStartup < deadline);
                            Require(match.ControlSequenceB == disconnectSequence && match.ControlB.y < -.9f,
                                "Disconnect probe did not establish a live remote control");
                            Debug.Log($"BCS_SMOKE CONTROL BEFORE LOSS round={round} seq={disconnectSequence}");
                            // Exercise the real recovery API in this same process. Shutting down
                            // the transport directly simulates a lost connection without calling
                            // LeaveAsync (which intentionally clears the previous room).
                            var transportShutdown = session.Runner.Shutdown();
                            deadline = Time.realtimeSinceStartup + 40;
                            while ((!transportShutdown.IsCompleted || session.IsRecovering ||
                                    session.IsConnected || session.Match != null || !session.CanReconnect) &&
                                   Time.realtimeSinceStartup < deadline) yield return null;
                            if (!transportShutdown.IsCompleted || transportShutdown.IsFaulted ||
                                transportShutdown.IsCanceled || session.IsConnected || session.Match != null ||
                                session.IsRecovering || !session.CanReconnect || session.LastRoomName != room ||
                                session.LastShareCode != shareCode)
                            { Fail("Guest transport loss failed to retain reconnect context: " + session.Status); yield break; }
                            Debug.Log($"BCS_SMOKE GUEST RECOVERABLE round={round} room={session.LastRoomName} code={shareCode}");
                            var args = Environment.GetCommandLineArgs();
                            int gateIndex = Array.IndexOf(args, "--bcs-smoke-reconnect-gate");
                            if (gateIndex < 0 || gateIndex + 1 >= args.Length)
                            { Fail("Missing reconnect gate path"); yield break; }
                            string gate = args[gateIndex + 1];
                            deadline = Time.realtimeSinceStartup + 60;
                            while (!System.IO.File.Exists(gate) && Time.realtimeSinceStartup < deadline)
                                yield return null;
                            if (!System.IO.File.Exists(gate))
                            { Fail("Host abandonment confirmation timed out"); yield break; }
                            yield return Click("Rejoin previous room");
                            deadline = Time.realtimeSinceStartup + 45;
                            while (!session.IsConnected && Time.realtimeSinceStartup < deadline) yield return null;
                            if (!session.IsConnected || session.RoomName != room)
                            { Fail("ReconnectAsync failed: " + session.Status); yield break; }
                            CheckShareCode(session, room, shareCode);
                            Debug.Log($"BCS_SMOKE RECONNECT API SUCCEEDED room={room} code={session.ShareCode}");
                            previousRound = round;
                            continue;
                        }
                        Debug.Log($"BCS_SMOKE GUEST ABRUPT EXIT iteration=3 round={round} elapsed={match.Elapsed:F3}");
                        // Let Unity write the marker to the player log before bypassing its shutdown callbacks.
                        yield return null;
                        if (session.Match == null || session.Match.Round != round ||
                            session.Match.Phase != OnlineMatchPhase.Running)
                        { Fail("Round 3: match stopped before guest exit"); yield break; }
                        CheckNoRewards();
                        Environment.Exit(0);
                        yield break;
                    }

                    deadline = Time.realtimeSinceStartup + 45;
                    while (session.Match != null && session.Match.Round == round &&
                           session.Match.Phase == OnlineMatchPhase.Running && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    match = session.Match;
                    if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Finished ||
                        match.PlayerB.IsRealPlayer || match.Winner != 0 || match.Reason != FinishReason.Disconnect ||
                        !match.IsEliminated(1) ||
                        match.RematchA || match.RematchB || match.Elapsed <= 0f || !session.IsConnected)
                    { Fail($"Round 3: expected authoritative disconnect win; observed {match?.Phase.ToString() ?? "missing"}"); yield break; }
                    Require(ControlsClear(match), "Disconnected match retained tactical intent");
                    Debug.Log($"BCS_SMOKE CONTROL ABANDONED CLEARED round={round}");
                    float abandonedAt = match.Elapsed;
                    yield return new WaitForSecondsRealtime(.5f);
                    match = session.Match;
                    if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Finished ||
                        match.Elapsed != abandonedAt)
                    { Fail("Round 3: abandoned simulation continued or changed phase"); yield break; }
                    yield return VerifyCompletedArchive(match, iteration, true, catalog);
                    CheckNoRewards();
                    Debug.Log($"BCS_SMOKE DISCONNECTED iteration=3 round={round} elapsed={abandonedAt:F3} winner={match.Winner} reason={match.Reason}");
                    if (recovery)
                    {
                        previousRound = round;
                        continue;
                    }
                    break;
                }

                if (iteration == 4)
                {
                    deadline = Time.realtimeSinceStartup + 10;
                    while (session.Match != null && session.Match.Round == round &&
                           session.Match.Phase == OnlineMatchPhase.Running && session.Match.Elapsed < .25f &&
                           Time.realtimeSinceStartup < deadline) yield return null;
                    match = session.Match;
                    if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Running ||
                        match.Elapsed < .25f)
                    { Fail("Rejoined match did not advance"); yield break; }
                    Debug.Log($"BCS_SMOKE REJOIN RUNNING slot={slot} round={round} elapsed={match.Elapsed:F3}");
                    if (host)
                    {
                        // Allow the guest to observe an advancing snapshot before the process exits.
                        yield return new WaitForSecondsRealtime(.5f);
                        if (session.Match == null || session.Match.Phase != OnlineMatchPhase.Running)
                        { Fail("Rejoined match stopped before host departure"); yield break; }
                        Debug.Log($"BCS_SMOKE HOST ABRUPT EXIT round={round}");
                        yield return null;
                        CheckNoRewards();
                        Environment.Exit(0);
                        yield break;
                    }
                    deadline = Time.realtimeSinceStartup + 60;
                    while ((session.IsConnected || session.Match != null || session.IsStarting || session.IsRecovering ||
                            !session.CanReconnect) &&
                           Time.realtimeSinceStartup < deadline) yield return null;
                    if (session.IsConnected || session.Match != null || session.IsStarting || session.IsRecovering ||
                        !session.CanReconnect || session.LastRoomName != room || session.LastShareCode != shareCode)
                    { Fail("Host loss did not release the session: " + session.Status); yield break; }
                    string status = session.Status;
                    if (status.IndexOf("host", StringComparison.OrdinalIgnoreCase) < 0)
                    { Fail("Host loss did not expose a host-specific outcome: " + status); yield break; }
                    Debug.Log("BCS_SMOKE HOST LOSS RECOVERED status=" + status);
                    if (adversarialGate != null)
                    {
                        // Allow the departed host's cloud actor/room reservation to expire.
                        // Do not create a replacement room or change the retained code first.
                        yield return new WaitForSecondsRealtime(25f);
                        yield return Click("Rejoin previous room");
                        yield return WaitFailedJoin(session, "Rejoin after host loss");
                        Require(session.CanReconnect && session.LastRoomName == room &&
                            session.LastShareCode == shareCode && FindButton("Rejoin previous room") &&
                            session.Status.Contains("You can retry rejoining or choose another room.") &&
                            (session.Status.StartsWith("Room not found (", StringComparison.Ordinal) ||
                             session.Status.StartsWith("Room failed: GameIsFull", StringComparison.Ordinal) ||
                             session.Status.StartsWith("Room failed: ConnectionTimeout", StringComparison.Ordinal) ||
                             session.Status.StartsWith("Room closed during connection.", StringComparison.Ordinal)),
                            "Failed rejoin did not preserve usable recovery: " + session.Status);
                        Debug.Log("BCS_SMOKE REJOIN FAILURE RECOVERABLE code=" + shareCode);
                    }
                    string newRoom = room.Substring(0, Math.Min(room.Length, 31)) + "-recovery";
                    yield return EnterRoom(newRoom);
                    yield return Click("Host room");
                    deadline = Time.realtimeSinceStartup + 45;
                    while (!session.IsConnected && Time.realtimeSinceStartup < deadline) yield return null;
                    if (!session.IsConnected || session.RoomName != newRoom)
                    { Fail("Could not create recovery room: " + session.Status); yield break; }
                    CheckShareCode(session, newRoom);
                    deadline = Time.realtimeSinceStartup + 15;
                    while ((session.Match == null || session.Match.Phase != OnlineMatchPhase.WaitingForPlayers) &&
                           Time.realtimeSinceStartup < deadline) yield return null;
                    match = session.Match;
                    if (match == null || match.LocalSlot != 0 || match.Phase != OnlineMatchPhase.WaitingForPlayers ||
                        match.PlayerB.IsRealPlayer || match.Elapsed != 0f || match.Winner != -1 ||
                        match.Reason != FinishReason.None || match.ReadyA || match.ReadyB || match.LaunchedA ||
                        match.LaunchedB || match.RematchA || match.RematchB)
                    { Fail("Recovery room inherited stale state"); yield break; }
                    Debug.Log($"BCS_SMOKE RECOVERY ROOM HOSTED room={newRoom} round={match.Round} code={session.ShareCode}");
                    yield return Click("Leave room");
                    deadline = Time.realtimeSinceStartup + 20;
                    while ((session.IsConnected || session.IsLeaving || session.Runner) &&
                           Time.realtimeSinceStartup < deadline) yield return null;
                    if (session.IsConnected || session.IsLeaving || session.Runner)
                    { Fail("Recovery room cleanup failed"); yield break; }
                    Debug.Log("BCS_SMOKE PASSED recovery");
                    CheckNoRewards();
                    Application.Quit(0);
                    yield break;
                }

                deadline = Time.realtimeSinceStartup + BattleTuning.Current.MatchTimeoutSeconds + 45;
                while (session.Match != null && session.Match.Round == round &&
                       session.Match.Phase == OnlineMatchPhase.Running && Time.realtimeSinceStartup < deadline)
                    yield return null;
                match = session.Match;
                if (match == null || match.Round != round || match.Phase != OnlineMatchPhase.Finished ||
                    match.Reason == FinishReason.None || match.Elapsed <= 0f)
                { Fail($"Round {iteration}: completion timeout or invalid result"); yield break; }
                Debug.Log($"BCS_SMOKE RESULT winner={match.Winner} reason={match.Reason} elapsed={match.Elapsed:F3} rpmA={match.A.Rpm:F2} rpmB={match.B.Rpm:F2} iteration={iteration} round={round}");
                Require(ControlsClear(match), "Finished match retained tactical intent");
                Require(host ? session.CompletedHostMatch != null : session.CompletedHostMatch == null,
                    "Completed match authority exposure incorrect");

                yield return VerifyCompletedArchive(match, iteration, host, catalog);
                CheckNoRewards();
                if (varied) yield return Click("Request rematch");
                else if (!session.RequestRematch()) { Fail($"Round {iteration}: rematch rejected"); yield break; }
                Debug.Log($"BCS_SMOKE REMATCH REQUEST iteration={iteration} round={round} slot={slot}");
                previousRound = round;
            }

            var leave = session.LeaveAsync();
            deadline = Time.realtimeSinceStartup + 20;
            while (!leave.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (!leave.IsCompleted || leave.IsFaulted || leave.IsCanceled || session.IsConnected)
            { Fail("Host cleanup failed"); yield break; }
            Debug.Log("BCS_SMOKE PASSED host rounds=3 completed=3 abandoned=0");
            CheckNoRewards();
            Application.Quit(0);
        }

        static bool SelectionsMatch(OnlineMatchState match, int bladeA, int ratchetA, int tipA,
            int bladeB, int ratchetB, int tipB, SpinDirection directionB, int stadium) =>
            match.BladeA == bladeA && match.RatchetA == ratchetA && match.TipA == tipA &&
            match.BladeB == bladeB && match.RatchetB == ratchetB && match.TipB == tipB &&
            match.DirectionA == SpinDirection.Right && match.DirectionB == directionB && match.StadiumIndex == stadium;

        static void Fail(string reason)
        {
            Debug.LogError("BCS_SMOKE FAILED " + reason);
            Application.Quit(1);
        }
    }
}
