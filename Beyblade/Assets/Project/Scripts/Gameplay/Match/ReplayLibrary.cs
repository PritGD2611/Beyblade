using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace BeybladeCombat
{
    [Serializable]
    public sealed class ReplayTopConfiguration
    {
        public string BladeId, RatchetId, TipId, CosmeticId;
        public SpinDirection Direction = SpinDirection.Right;
    }

    [Serializable]
    public sealed class ReplayMetadata
    {
        public string Id, CreatedUtc, StadiumId;
        public MatchMode Mode;
        public ReplayTopConfiguration A, B;
        public ReplayTopConfiguration[] ExtraCompetitors;
        public LaunchSignature[] ExtraLaunchInputs;
        public int CompetitorCount => 2 + (ExtraCompetitors?.Length ?? 0);
        public float Duration;
        public FinishReason Reason;
        public int Winner, FrameCount;
        public int CollisionCount;
        public bool CollisionsTruncated;
        public bool HasVerticalState;
        // Optional v3 extension. 0 = old writer/unspecified, 1 = recorded, 2 = unavailable.
        public int CollisionTrackStatus;
        public bool HasMeasuredReport;
        // Local provenance label, not a cryptographic authentication of the host.
        public bool HostAuthoritative;
        public bool HasLaunchInputs;
        public LaunchSignature LaunchA, LaunchB;
        public string EncounterId;
    }

    public sealed class SavedReplay
    {
        public ReplayMetadata Metadata { get; }
        public MatchReplay Replay { get; }
        internal SavedReplay(ReplayMetadata metadata, MatchReplay replay)
        {
            Metadata = metadata;
            Replay = replay;
        }
    }

    /// <summary>Local, completed matches. Online archives are written only by the authoritative caller;
    /// no replay data can grant progression rewards or authenticate a remote result.</summary>
    public sealed class ReplayLibrary
    {
        public const int Version = 3;
        public const int MultiCompetitorVersion = 4;
        private const int LegacyVersion = 1;
        private const int CollisionVersion = 2;
        public const int MaxFiles = 20;
        public const long MaxTotalBytes = 64L * 1024 * 1024;
        public const long MaxFileBytes = 12L * 1024 * 1024;
        private const string Prefix = "replay-";
        private static readonly object Gate = new object();
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly string directory;
        private readonly CombatCatalog catalog;

        [Serializable] private sealed class Envelope
        {
            public int Version;
            public string Payload, Checksum;
        }
        [Serializable] private sealed class Payload
        {
            public ReplayMetadata Metadata;
            public MatchSnapshot[] Frames;
            public ReplayCollisionEvent[] Collisions;
            public MatchReport MeasuredReport;
        }

        public string LastError { get; private set; }
        public ReplayLibrary(CombatCatalog catalog) : this(Path.Combine(Application.persistentDataPath, "Replays"), catalog) { }
        public ReplayLibrary(string directory, CombatCatalog catalog)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Replay directory required.", nameof(directory));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            this.directory = Path.GetFullPath(directory);
            this.catalog = catalog;
        }

        public bool Save(string id, MatchMode mode, string stadiumId, ReplayTopConfiguration a,
            ReplayTopConfiguration b, MatchReplay replay)
            => SaveInternal(id, mode, stadiumId, a, b, replay, false);

        // Additive local v3 context, not inferred from sampled states.
        public bool SaveLocalWithLaunchInputs(string id, MatchMode mode, string stadiumId, ReplayTopConfiguration a,
            ReplayTopConfiguration b, MatchReplay replay, LaunchSignature launchA, LaunchSignature launchB, string encounterId)
            => SaveInternal(id, mode, stadiumId, a, b, replay, false, true, launchA, launchB, encounterId);

        public bool SaveLocalIndexed(string id, MatchMode mode, string stadiumId,
            ReplayTopConfiguration[] competitors, MatchReplay replay, LaunchSignature[] launches, string encounterId)
        {
            if (competitors == null || launches == null || competitors.Length < 2 || competitors.Length > 8 ||
                launches.Length != competitors.Length || replay == null || replay.CompetitorCount != competitors.Length)
            { lock (Gate) return Fail("Invalid indexed replay configuration."); }
            var extra = new ReplayTopConfiguration[competitors.Length - 2];
            var extraLaunches = new LaunchSignature[extra.Length];
            Array.Copy(competitors, 2, extra, 0, extra.Length);
            Array.Copy(launches, 2, extraLaunches, 0, extra.Length);
            return SaveInternal(id, mode, stadiumId, competitors[0], competitors[1], replay, false, true,
                launches[0], launches[1], encounterId, extra, extraLaunches);
        }

        /// <summary>Host-only entry point: the coordinator must obtain the completed plain C# match
        /// from the server's state-authority accessor, never from client snapshots or RPC data.
        /// The archive is local and cannot be used to authorize rewards.</summary>
        public bool SaveAuthoritativeOnline(string id, string stadiumId, ReplayTopConfiguration a,
            ReplayTopConfiguration b, BattleMatch completedMatch)
        {
            if (completedMatch == null || !completedMatch.Finished || completedMatch.Replay.Count == 0)
            {
                lock (Gate) return Fail("A completed authoritative match is required.");
            }
            var final = completedMatch.Replay[completedMatch.Replay.Count - 1];
            var report = completedMatch.Report;
            if (final.Time != report.Duration || final.Reason != report.Reason || final.Winner != report.Winner)
            {
                lock (Gate) return Fail("Authoritative match and replay results differ.");
            }
            return SaveInternal(id, MatchMode.Online, stadiumId, a, b, completedMatch.Replay, true);
        }

        public bool SaveAuthoritativeOnlineIndexed(string id, string stadiumId,
            ReplayTopConfiguration[] competitors, BattleMatch completedMatch)
        {
            if (completedMatch == null || !completedMatch.Finished || competitors == null ||
                competitors.Length < 2 || competitors.Length > 8 || completedMatch.Replay.CompetitorCount != competitors.Length)
            { lock (Gate) return Fail("A completed authoritative indexed match is required."); }
            var final = completedMatch.Replay[completedMatch.Replay.Count - 1];
            var report = completedMatch.Report;
            if (final.Time != report.Duration || final.Reason != report.Reason || final.Winner != report.Winner)
            { lock (Gate) return Fail("Authoritative match and replay results differ."); }
            var extra = new ReplayTopConfiguration[competitors.Length - 2];
            Array.Copy(competitors, 2, extra, 0, extra.Length);
            return SaveInternal(id, MatchMode.Online, stadiumId, competitors[0], competitors[1],
                completedMatch.Replay, true, extraCompetitors: extra);
        }

        private bool SaveInternal(string id, MatchMode mode, string stadiumId, ReplayTopConfiguration a,
            ReplayTopConfiguration b, MatchReplay replay, bool hostAuthoritative, bool hasLaunchInputs=false,
            LaunchSignature launchA=default, LaunchSignature launchB=default, string encounterId=null,
            ReplayTopConfiguration[] extraCompetitors=null, LaunchSignature[] extraLaunches=null)
        {
            lock (Gate)
            {
                LastError = null;
                if (!ValidMode(mode, hostAuthoritative))
                    return Fail("Online replays require the authoritative host save path.");
                if (!ValidFileId(id) || replay == null || replay.Count == 0)
                    return Fail("Invalid replay ID or empty replay.");
                string target = FilePath(id);
                string temporary = null;
                try
                {
                    var final = replay[replay.Count - 1];
                    bool hasReport = replay.TryGetMeasuredReport(out var measuredReport);
                    var payload = new Payload
                    {
                        Metadata = new ReplayMetadata
                        {
                            Id = id, CreatedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                            Mode = mode, StadiumId = stadiumId, A = a, B = b, Duration = final.Time,
                            Reason = final.Reason, Winner = final.Winner, FrameCount = replay.Count,
                            CollisionCount = replay.CollisionCount, CollisionsTruncated = replay.CollisionsTruncated,
                            HasVerticalState = replay.HasVerticalState, HostAuthoritative = hostAuthoritative,
                            CollisionTrackStatus = replay.HasCollisionTrack ? 1 : 2,
                            HasMeasuredReport = hasReport, HasLaunchInputs = hasLaunchInputs,
                            LaunchA = launchA, LaunchB = launchB, EncounterId = encounterId,
                            ExtraCompetitors = extraCompetitors, ExtraLaunchInputs = extraLaunches
                        },
                        Frames = replay.ToArray(), Collisions = replay.ToCollisionArray(),
                        MeasuredReport = measuredReport
                    };
                    if (!Valid(payload, id)) return Fail("Replay or catalog references are invalid.");
                    if (File.Exists(target)) return Fail("A replay with this ID already exists.");
                    string json = JsonUtility.ToJson(payload);
                    byte[] bytes = Utf8.GetBytes(JsonUtility.ToJson(new Envelope
                    {
                        Version = replay.CompetitorCount > 2 ? MultiCompetitorVersion : Version, Payload = json, Checksum = Hash(json)
                    }));
                    if (bytes.LongLength > MaxFileBytes) return Fail("Replay exceeds file size limit.");
                    Directory.CreateDirectory(directory);
                    EnsureOrdinaryDirectory();
                    // Stage and flush before removing old entries. The final move never overwrites an existing replay.
                    CleanupStaging();
                    string staging = Path.Combine(directory, Prefix + id + ".tmp");
                    using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        temporary = staging;
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    var files = ManagedFiles();
                    long total = bytes.LongLength;
                    foreach (var file in files) total += file.Length;
                    files.Sort((x, y) =>
                    {
                        int compare = x.LastWriteTimeUtc.CompareTo(y.LastWriteTimeUtc);
                        return compare != 0 ? compare : StringComparer.Ordinal.Compare(x.Name, y.Name);
                    });
                    int remaining = files.Count;
                    foreach (var old in files)
                    {
                        if (remaining < MaxFiles && total <= MaxTotalBytes) break;
                        long length = old.Length;
                        old.Delete();
                        remaining--;
                        total -= length;
                    }
                    File.Move(temporary, target);
                    temporary = null;
                    return true;
                }
                catch (Exception ex) when (StorageError(ex)) { return Fail(ex.Message); }
                finally
                {
                    if (temporary != null)
                        try { if (File.Exists(temporary)) File.Delete(temporary); }
                        catch (Exception ex) when (StorageError(ex)) { Debug.LogWarning("Replay staging cleanup failed: " + ex.Message); }
                }
            }
        }

        /// <summary>Newest first. Invalid, unsupported or missing-catalog replays are skipped without rewriting them.</summary>
        public ReplayMetadata[] List()
        {
            lock (Gate)
            {
                LastError = null;
                var result = new List<ReplayMetadata>();
                try
                {
                    if (!Directory.Exists(directory)) return result.ToArray();
                    foreach (var file in ManagedFiles())
                    {
                        try { result.Add(Read(file, IdFromName(file.Name)).Metadata); }
                        catch (Exception ex) when (StorageError(ex)) { LastError = "One or more replays could not be read: " + ex.Message; }
                    }
                    result.Sort((x, y) =>
                    {
                        int compare = StringComparer.Ordinal.Compare(y.CreatedUtc, x.CreatedUtc);
                        return compare != 0 ? compare : StringComparer.Ordinal.Compare(x.Id, y.Id);
                    });
                }
                catch (Exception ex) when (StorageError(ex)) { LastError = ex.Message; }
                return result.ToArray();
            }
        }

        public bool TryLoad(string id, out SavedReplay saved)
        {
            lock (Gate)
            {
                saved = null;
                LastError = null;
                if (!ValidFileId(id)) return Fail("Invalid replay ID.");
                try
                {
                    EnsureOrdinaryDirectory();
                    var payload = Read(new FileInfo(FilePath(id)), id);
                    var replay = new MatchReplay(payload.Frames, payload.Collisions,
                        payload.Metadata.CollisionsTruncated, payload.Metadata.HasVerticalState,
                        payload.Metadata.CollisionTrackStatus == 1);
                    if (payload.Metadata.HasMeasuredReport) replay.AttachMeasuredReport(payload.MeasuredReport);
                    saved = new SavedReplay(payload.Metadata, replay);
                    return true;
                }
                catch (Exception ex) when (StorageError(ex)) { return Fail(ex.Message); }
            }
        }

        public bool Delete(string id)
        {
            lock (Gate)
            {
                LastError = null;
                if (!ValidFileId(id)) return Fail("Invalid replay ID.");
                try
                {
                    EnsureOrdinaryDirectory();
                    var file = new FileInfo(FilePath(id));
                    if (!file.Exists || IsLink(file)) return Fail("Replay not found.");
                    file.Delete();
                    return true;
                }
                catch (Exception ex) when (StorageError(ex)) { return Fail(ex.Message); }
            }
        }

        private Payload Read(FileInfo file, string id)
        {
            if (!file.Exists || IsLink(file) || file.Length <= 0 || file.Length > MaxFileBytes)
                throw new InvalidDataException("Replay missing or exceeds size limit.");
            // Recheck the opened stream length to avoid unbounded allocations if a file changed since enumeration.
            byte[] bytes;
            using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length <= 0 || stream.Length > MaxFileBytes) throw new InvalidDataException("Replay exceeds size limit.");
                bytes = new byte[(int)stream.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count == 0) throw new InvalidDataException("Truncated replay.");
                    offset += count;
                }
                if (stream.ReadByte() != -1) throw new InvalidDataException("Replay changed during read.");
            }
            var envelope = JsonUtility.FromJson<Envelope>(Utf8.GetString(bytes));
            if (envelope == null || (envelope.Version != MultiCompetitorVersion && envelope.Version != Version &&
                envelope.Version != CollisionVersion && envelope.Version != LegacyVersion))
                throw new InvalidDataException("Unsupported replay version.");
            if (string.IsNullOrEmpty(envelope.Payload) || !string.Equals(Hash(envelope.Payload), envelope.Checksum, StringComparison.Ordinal))
                throw new InvalidDataException("Replay checksum failed.");
            var payload = JsonUtility.FromJson<Payload>(envelope.Payload);
            if (payload?.Metadata != null && ((envelope.Version == MultiCompetitorVersion) != (payload.Metadata.CompetitorCount > 2)))
                throw new InvalidDataException("Replay competitor format differs from archive version.");
            if (envelope.Version < Version && payload?.Metadata != null)
            {
                // v1/v2 had only planar states and could not contain online archives.
                payload.Metadata.HostAuthoritative = false;
                payload.Metadata.HasVerticalState = false;
                payload.Metadata.HasMeasuredReport = false;
                payload.Metadata.HasLaunchInputs = false;
                payload.Metadata.EncounterId = null;
                payload.Metadata.CollisionTrackStatus = envelope.Version == LegacyVersion ? 2 : 1;
                if (payload.Frames != null)
                    for (int i = 0; i < payload.Frames.Length; i++)
                    {
                        var frame = payload.Frames[i];
                        frame.A = LegacyPlanar(frame.A);
                        frame.B = LegacyPlanar(frame.B);
                        payload.Frames[i] = frame;
                    }
            }
            if (envelope.Version == LegacyVersion && payload?.Metadata != null)
            {
                payload.Collisions = Array.Empty<ReplayCollisionEvent>();
                payload.Metadata.CollisionCount = 0;
                payload.Metadata.CollisionsTruncated = false;
            }
            if (payload?.Metadata != null && payload.Metadata.CollisionTrackStatus == 0)
            {
                // Original v3 has no explicit provenance marker. An empty planar track could
                // be a v1 archive resaved by that writer; don't claim known zero contacts.
                payload.Metadata.CollisionTrackStatus = payload.Metadata.HasVerticalState ||
                    payload.Metadata.CollisionCount > 0 ? 1 : 2;
            }
            if (!Valid(payload, id)) throw new InvalidDataException("Invalid replay contents or unavailable catalog items.");
            return payload;
        }

        private bool Valid(Payload p, string id)
        {
            var m = p?.Metadata;
            var frames = p?.Frames;
            if (m == null || m.Id != id || !ValidFileId(m.Id) || !ValidMode(m.Mode, m.HostAuthoritative) ||
                !DateTime.TryParseExact(m.CreatedUtc, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created) ||
                created.Kind != DateTimeKind.Utc ||
                !ValidTop(m.A) || !ValidTop(m.B) || !ValidCatalogId(m.StadiumId) ||
                catalog.Stadiums == null || !Array.Exists(catalog.Stadiums, s => s != null && s.Id == m.StadiumId) ||
                frames == null || frames.Length < 1 || frames.Length > MatchReplay.Capacity ||
                m.FrameCount != frames.Length || !Bound(m.Duration, 0f, 3600f) ||
                frames[0].Time != 0f) return false;
            int count = m.CompetitorCount;
            if (count > 8 || (m.ExtraCompetitors != null && Array.Exists(m.ExtraCompetitors, t => !ValidTop(t)))) return false;
            if (!Terminal(m.Reason,m.Winner,count)) return false;
            if (m.HasLaunchInputs && (m.Mode == MatchMode.Online ||
                !ValidLaunchInput(m.LaunchA, m.A.Direction) || !ValidLaunchInput(m.LaunchB, m.B.Direction))) return false;
            if (m.HasLaunchInputs && count > 2)
            {
                if (m.ExtraLaunchInputs == null || m.ExtraLaunchInputs.Length != count - 2) return false;
                for (int i = 0; i < count - 2; i++)
                    if (!ValidLaunchInput(m.ExtraLaunchInputs[i], m.ExtraCompetitors[i].Direction)) return false;
            }
            if (!string.IsNullOrEmpty(m.EncounterId) &&
                (!m.HasLaunchInputs || m.Mode != MatchMode.Career || !ValidFileId(m.EncounterId))) return false;

            float previous = -1f;
            for (int i = 0; i < frames.Length; i++)
            {
                var f = frames[i];
                if (!Bound(f.Time, 0f, 3600f) || f.Time <= previous || f.Count != count) return false;
                for (int slot = 0; slot < count; slot++)
                {
                    var state = f.GetState(slot);
                    if (!ValidState(state)) return false;
                    if (i == 0) continue;
                    var prior = frames[i - 1].GetState(slot);
                    if (state.ControlEnergySpent < prior.ControlEnergySpent || state.LandingCount < prior.LandingCount ||
                        (Eliminated(prior) && !Eliminated(state))) return false;
                }
                if (!m.HasVerticalState && (!LegacyFields(f.A) || !LegacyFields(f.B))) return false;
                if (i > 0)
                {
                    var before = frames[i - 1];
                    if (f.A.ControlEnergySpent < before.A.ControlEnergySpent ||
                        f.B.ControlEnergySpent < before.B.ControlEnergySpent ||
                        f.A.LandingCount < before.A.LandingCount || f.B.LandingCount < before.B.LandingCount)
                        return false;
                }
                bool last = i == frames.Length - 1;
                if (last)
                {
                    if (f.Time != m.Duration || f.Reason != m.Reason || f.Winner != m.Winner ||
                        !ConsistentFinish(f)) return false;
                }
                else if (f.Reason != FinishReason.None || f.Winner != -1 || AliveCount(f) < 2)
                    return false;
                previous = f.Time;
            }
            var collisions = p.Collisions;
            if (collisions == null || collisions.Length > MatchReplay.CollisionCapacity ||
                m.CollisionCount != collisions.Length ||
                (m.CollisionsTruncated && collisions.Length != MatchReplay.CollisionCapacity)) return false;
            if (m.CollisionTrackStatus != 1 && m.CollisionTrackStatus != 2 ||
                (m.CollisionTrackStatus == 2 && (collisions.Length != 0 || m.CollisionsTruncated))) return false;
            previous = 0f;
            foreach (var collision in collisions)
            {
                if (!collision.IsValid(m.Duration,count) || collision.Time < previous) return false;
                previous = collision.Time;
            }
            return !m.HasMeasuredReport || ValidMeasuredReport(p);
        }

        // Only accept the optional tick-measured report if its bounded values agree with
        // the immutable endpoints and retained contact track. No replay authenticates
        // a remote result or establishes causation beyond the measured fields.
        private static bool ValidMeasuredReport(Payload p)
        {
            if (p.Metadata.CompetitorCount > 2) return ValidIndexedMeasuredReport(p);
            var m = p.Metadata;
            var r = p.MeasuredReport;
            var first = p.Frames[0];
            var last = p.Frames[p.Frames.Length - 1];
            // At most one top contact and two wall contacts per physics tick.
            // One tick of rounding slack for serialized elapsed time, none for t=0.
            int maxContacts = r.Duration == 0f ? 0 :
                (int)Math.Min(3601 * 240 * 3, (Math.Ceiling(m.Duration / (double)BattleSimulation.FixedDelta) + 1) * 3);
            if (!m.HasVerticalState || m.CollisionTrackStatus != 1 ||
                r.Duration != m.Duration || r.Reason != m.Reason || r.Winner != m.Winner ||
                r.TopContacts < 0 || r.TopContacts > maxContacts ||
                r.WallContacts < 0 || r.WallContacts > maxContacts ||
                r.CollisionCount != r.TopContacts + r.WallContacts || r.CollisionCount > maxContacts ||
                !Bound(r.PeakImpulse, 0f, 10000f) ||
                !ValidMeasuredTop(r.A, first.A, last.A, r.Duration, maxContacts) ||
                !ValidMeasuredTop(r.B, first.B, last.B, r.Duration, maxContacts) ||
                r.A.TopContacts != r.TopContacts || r.B.TopContacts != r.TopContacts ||
                r.A.WallContacts + r.B.WallContacts != r.WallContacts ||
                !Near(r.PeakImpulse, Mathf.Max(r.A.PeakImpulse, r.B.PeakImpulse))) return false;

            int top = 0, wallA = 0, wallB = 0;
            float peakA = 0f, peakB = 0f;
            foreach (var e in p.Collisions)
            {
                if (e.B != -1) top++;
                else if (e.A == 0) wallA++;
                else wallB++;
                if (e.A == 0 || e.B == 0) peakA = Mathf.Max(peakA, e.Impulse);
                if (e.A == 1 || e.B == 1) peakB = Mathf.Max(peakB, e.Impulse);
            }
            if (r.TopContacts < top || r.A.WallContacts < wallA || r.B.WallContacts < wallB ||
                r.A.PeakImpulse + .00001f < peakA || r.B.PeakImpulse + .00001f < peakB) return false;
            if (!m.CollisionsTruncated && (r.TopContacts != top || r.A.WallContacts != wallA ||
                r.B.WallContacts != wallB || !Near(r.A.PeakImpulse, peakA) || !Near(r.B.PeakImpulse, peakB)))
                return false;
            if (m.CollisionsTruncated && r.CollisionCount <= p.Collisions.Length) return false;

            foreach (var frame in p.Frames)
            {
                if (r.A.PeakRpm + .00001f < frame.A.Rpm || r.B.PeakRpm + .00001f < frame.B.Rpm ||
                    r.A.PeakLandingImpulse + .00001f < frame.A.LandingImpulse ||
                    r.B.PeakLandingImpulse + .00001f < frame.B.LandingImpulse) return false;
            }
            return true;
        }

        private static bool ValidIndexedMeasuredReport(Payload p)
        {
            var m=p.Metadata;var r=p.MeasuredReport;
            var first=p.Frames[0];var last=p.Frames[p.Frames.Length-1];
            int n=m.CompetitorCount;
            int maxContacts=(int)Math.Min(int.MaxValue,(Math.Ceiling(m.Duration/(double)BattleSimulation.FixedDelta)+1)*(n*(n-1)/2+n));
            if(!m.HasVerticalState||m.CollisionTrackStatus!=1||r.Count!=n||r.Duration!=m.Duration||r.Reason!=m.Reason||r.Winner!=m.Winner||
                r.TopContacts<0||r.WallContacts<0||r.CollisionCount<0||r.CollisionCount>maxContacts||
                (long)r.TopContacts+r.WallContacts!=r.CollisionCount||!Bound(r.PeakImpulse,0,10000)||
                r.Placements==null||r.Placements.Length!=n||r.Knockouts==null||r.Knockouts.Length!=n||
                r.EliminationReasons==null||r.EliminationReasons.Length!=n)return false;
            int[] top=new int[n],wall=new int[n];float[] peak=new float[n];
            int observedTop=0,observedWall=0;
            foreach(var e in p.Collisions)
            {
                peak[e.A]=Mathf.Max(peak[e.A],e.Impulse);
                if(e.B<0){wall[e.A]++;observedWall++;}
                else{top[e.A]++;top[e.B]++;observedTop++;peak[e.B]=Mathf.Max(peak[e.B],e.Impulse);}
            }
            long totalTop=0,totalWall=0;int totalKo=0;float measuredPeak=0;
            for(int i=0;i<n;i++)
            {
                var a=r.GetAnalytics(i);var final=last.GetState(i);
                if(!ValidMeasuredTop(a,first.GetState(i),final,r.Duration,maxContacts)||!Bound(a.TimeAlive,0,r.Duration+.01f)||
                    r.GetPlacement(i)<1||r.GetPlacement(i)>n||r.GetKnockouts(i)<0||r.GetKnockouts(i)>=n||
                    a.TopContacts<top[i]||a.WallContacts<wall[i]||a.PeakImpulse+.00001f<peak[i])return false;
                if(r.Winner==i&&r.GetPlacement(i)!=1)return false;
                if(!m.CollisionsTruncated&&(a.TopContacts!=top[i]||a.WallContacts!=wall[i]||!Near(a.PeakImpulse,peak[i])))return false;
                foreach(var f in p.Frames)
                {
                    var s=f.GetState(i);
                    if(a.PeakRpm+.00001f<s.Rpm||a.PeakLandingImpulse+.00001f<s.LandingImpulse)return false;
                }
                var loss=r.GetEliminationReason(i);
                if(loss!=FinishReason.None&&loss!=FinishReason.Disconnect&&loss!=Loss(final))return false;
                if(loss==FinishReason.Disconnect&&!Eliminated(final))return false;
                totalTop+=a.TopContacts;totalWall+=a.WallContacts;totalKo+=r.GetKnockouts(i);measuredPeak=Mathf.Max(measuredPeak,a.PeakImpulse);
            }
            return totalTop==(long)r.TopContacts*2&&totalWall==r.WallContacts&&totalKo<=n-(r.Winner>=0?1:0)&&Near(measuredPeak,r.PeakImpulse)&&
                r.TopContacts>=observedTop&&r.WallContacts>=observedWall&&
                (m.CollisionsTruncated?r.CollisionCount>p.Collisions.Length:r.CollisionCount==p.Collisions.Length);
        }

        private static bool ValidMeasuredTop(TopMatchAnalytics r, TopState first, TopState last,
            float duration, int maxContacts)
        {
            if (!Bound(r.PeakRpm, 0f, 1000000f) || !Bound(r.FinalRpm, 0f, 1000000f) ||
                !Bound(r.DistanceTravelled, 0f, 1000000000f) ||
                !Bound(r.AverageStability, 0f, 1.00001f) ||
                !Bound(r.ScrapingTime, 0f, duration + Mathf.Max(.01f, duration * .01f)) ||
                !Bound(r.InitialEnergy, 0f, 1000000000f) || !Bound(r.FinalEnergy, 0f, 1000000000f) ||
                !Bound(r.ControlEnergySpent, 0f, 1000000000f) ||
                !Bound(r.PeakImpulse, 0f, 10000f) || !Bound(r.PeakLandingImpulse, 0f, 10000f) ||
                r.TopContacts < 0 || r.TopContacts > maxContacts ||
                r.WallContacts < 0 || r.WallContacts > maxContacts ||
                r.CollisionCount != r.TopContacts + r.WallContacts || r.CollisionCount > maxContacts ||
                r.LandingCount != last.LandingCount ||
                !Near(r.InitialEnergy, first.Energy) || !Near(r.FinalEnergy, last.Energy) ||
                !Near(r.FinalRpm, last.Rpm) || !Near(r.ControlEnergySpent, last.ControlEnergySpent)) return false;
            float denominator = r.InitialEnergy + r.ControlEnergySpent;
            return Near(r.EnergyRetention, r.InitialEnergy > 0f ? r.FinalEnergy / r.InitialEnergy : 0f) &&
                Near(r.Efficiency, denominator > 0f ? r.FinalEnergy / denominator : 0f);
        }

        private static bool Near(float a, float b) =>
            !float.IsNaN(a) && !float.IsInfinity(a) && !float.IsNaN(b) && !float.IsInfinity(b) &&
            Mathf.Abs(a - b) <= Mathf.Max(.00001f, Mathf.Abs(b) * .00001f);

        private bool ValidTop(ReplayTopConfiguration top)
        {
            return top != null && Enum.IsDefined(typeof(SpinDirection), top.Direction) &&
                HasPart(top.BladeId, PartKind.Blade) && HasPart(top.RatchetId, PartKind.Ratchet) &&
                HasPart(top.TipId, PartKind.Tip) &&
                (string.IsNullOrEmpty(top.CosmeticId) || (ValidCatalogId(top.CosmeticId) && catalog.Cosmetics != null &&
                    Array.Exists(catalog.Cosmetics, c => c != null && c.Id == top.CosmeticId)));
        }

        private bool HasPart(string id, PartKind kind) => ValidCatalogId(id) && catalog.Parts != null &&
            Array.Exists(catalog.Parts, p => p != null && p.Id == id && p.Kind == kind);

        private static bool ValidState(TopState s) =>
            Bound(s.Position.x, -1000f, 1000f) && Bound(s.Position.y, -1000f, 1000f) &&
            Bound(s.Velocity.x, -10000f, 10000f) && Bound(s.Velocity.y, -10000f, 10000f) &&
            Bound(s.Rpm, 0f, 1000000f) && Bound(s.AngularMomentum, -1000000f, 1000000f) &&
            Bound(s.Energy, 0f, 1000000000f) && Bound(s.Stability, 0f, 1f) &&
            Bound(s.Wobble, 0f, 360f) && Bound(s.BurstStress, 0f, 1f) &&
            Bound(s.Rotation, 0f, 360f) && Bound(s.ScrapingTime, 0f, 3601f) &&
            Bound(s.Height, 0f, 100f) && Bound(s.VerticalVelocity, -10000f, 10000f) &&
            Bound(s.GyroSupport, 0f, 1f) && Bound(s.ControlEnergySpent, 0f, 1000000000f) &&
            Bound(s.LastHitImpulse, 0f, 10000f) && Bound(s.RpmDecayPerSecond, 0f, 240000000f) &&
            Bound(s.TimeAlive, 0f, 3601f) && Bound(s.StaggerSeconds, 0f, 3601f) && Bound(s.HitMomentum, 0f, 1f) &&
            Bound(s.LandingImpulse, 0f, 10000f) && s.LandingCount >= 0 &&
            s.LandingCount <= 3601 * 240 && (!s.Grounded || (s.Height == 0f && s.VerticalVelocity == 0f));
        private static TopState LegacyPlanar(TopState s)
        {
            s.Height = s.VerticalVelocity = s.GyroSupport = s.ControlEnergySpent = s.LandingImpulse = 0f;
            s.LandingCount = 0;
            s.Grounded = true;
            return s;
        }
        private static bool LegacyFields(TopState s) => s.Grounded && s.Height == 0f &&
            s.VerticalVelocity == 0f && s.GyroSupport == 0f && s.ControlEnergySpent == 0f &&
            s.LandingImpulse == 0f && s.LandingCount == 0;
        private static bool ValidLaunchInput(LaunchSignature launch, SpinDirection direction) =>
            launch.Direction == direction && (Bound(launch.Rpm,650f,1250f) || Bound(launch.Rpm,6000f,16000f)) && Bound(launch.Angle,0f,25f) &&
            Bound(launch.Aim,-45f,45f) && Bound(launch.Quality,0f,1f);
        private static bool Bound(float value, float min, float max) => value >= min && value <= max;
        private static bool Offline(MatchMode mode) => mode == MatchMode.Practice || mode == MatchMode.SinglePlayer || mode == MatchMode.Career;
        private static bool ValidMode(MatchMode mode, bool hostAuthoritative) =>
            hostAuthoritative ? mode == MatchMode.Online : Offline(mode);
        private static bool Terminal(FinishReason reason, int winner, int count = 2) => reason == FinishReason.Draw ? winner == -1 :
            (winner >= 0 && winner < count) && (reason == FinishReason.Burst || reason == FinishReason.RingOut ||
                reason == FinishReason.SpinOut || reason == FinishReason.Timeout || reason == FinishReason.Disconnect);

        // Replay v1 records the original match rules (spin-outs publish zero RPM).
        private static FinishReason Loss(TopState state) => state.Burst ? FinishReason.Burst :
            state.Out ? FinishReason.RingOut : state.Rpm <= 35f ? FinishReason.SpinOut : FinishReason.None;
        private static bool Eliminated(TopState state) => Loss(state) != FinishReason.None;
        private static int AliveCount(MatchSnapshot frame)
        {
            int alive = 0;
            for (int slot = 0; slot < frame.Count; slot++) if (!Eliminated(frame.GetState(slot))) alive++;
            return alive;
        }
        private static bool ConsistentFinish(MatchSnapshot frame)
        {
            if (frame.Count > 2)
            {
                int alive = AliveCount(frame);
                if (alive == 0) return frame.Reason == FinishReason.Draw && frame.Winner == -1;
                if (alive == 1) return frame.Winner >= 0 && !Eliminated(frame.GetState(frame.Winner)) &&
                    (frame.Reason == FinishReason.Burst || frame.Reason == FinishReason.RingOut || frame.Reason == FinishReason.SpinOut || frame.Reason == FinishReason.Disconnect);
                float best = -1f, second = -1f;
                int winner = -1;
                for (int slot = 0; slot < frame.Count; slot++)
                {
                    var state = frame.GetState(slot);
                    if (Eliminated(state)) continue;
                    if (state.Rpm > best) { second = best; best = state.Rpm; winner = slot; }
                    else if (state.Rpm > second) second = state.Rpm;
                }
                return best - second <= BattleMatch.TimeoutTieRpm ? frame.Reason == FinishReason.Draw && frame.Winner == -1 :
                    frame.Reason == FinishReason.Timeout && frame.Winner == winner;
            }
            FinishReason a = Loss(frame.A), b = Loss(frame.B);
            if (a != FinishReason.None && b != FinishReason.None)
                return frame.Reason == FinishReason.Draw;
            if(frame.Reason==FinishReason.Disconnect)return (a!=FinishReason.None&&frame.Winner==1)||(b!=FinishReason.None&&frame.Winner==0);
            if (a != FinishReason.None) return frame.Winner == 1 && frame.Reason == a;
            if (b != FinishReason.None) return frame.Winner == 0 && frame.Reason == b;
            float difference = frame.A.Rpm - frame.B.Rpm;
            if (Mathf.Abs(difference) <= 25f) return frame.Reason == FinishReason.Draw;
            return frame.Reason == FinishReason.Timeout && frame.Winner == (difference > 0f ? 0 : 1);
        }

        private static bool ValidCatalogId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128 || id != id.Trim()) return false;
            foreach (char c in id) if (char.IsControl(c)) return false;
            return true;
        }

        private static bool ValidFileId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 80) return false;
            foreach (char c in id)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') || c == '-' || c == '_')) return false;
            return true;
        }

        private string FilePath(string id) => Path.Combine(directory, Prefix + id + ".json");
        private static string IdFromName(string name) => name.Substring(Prefix.Length, name.Length - Prefix.Length - 5);
        private static bool IsLink(FileSystemInfo file) => (file.Attributes & FileAttributes.ReparsePoint) != 0;
        private void EnsureOrdinaryDirectory()
        {
            var info = new DirectoryInfo(directory);
            if (info.Exists && IsLink(info)) throw new IOException("Replay directory is a link.");
        }

        private List<FileInfo> ManagedFiles()
        {
            EnsureOrdinaryDirectory();
            var result = new List<FileInfo>();
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles(Prefix + "*.json"))
                if (file.Name.StartsWith(Prefix, StringComparison.Ordinal) &&
                    file.Name.EndsWith(".json", StringComparison.Ordinal) &&
                    ValidFileId(IdFromName(file.Name)) && !IsLink(file)) result.Add(file);
            return result;
        }

        private void CleanupStaging()
        {
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles(Prefix + "*.tmp"))
                if (file.Name.StartsWith(Prefix, StringComparison.Ordinal) &&
                    file.Name.EndsWith(".tmp", StringComparison.Ordinal) &&
                    ValidFileId(file.Name.Substring(Prefix.Length, file.Name.Length - Prefix.Length - 4)) &&
                    !IsLink(file)) file.Delete();
        }

        private bool Fail(string error) { LastError = error; return false; }
        private static string Hash(string text)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Utf8.GetBytes(text))).Replace("-", "");
        }
        private static bool StorageError(Exception ex) => ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
            ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException;
    }
}
