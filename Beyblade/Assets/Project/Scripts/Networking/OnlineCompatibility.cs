using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Fusion;

namespace BeybladeCombat
{
    /// <summary>Versioned wire contract and ordered simulation catalog identity.
    /// Increment ProtocolVersion whenever the wire layout, match rules or simulation semantics change.</summary>
    public static class OnlineCompatibility
    {
        public const int ProtocolVersion = 4;
        public const string ProtocolProperty = "bcs_protocol";
        public const string CatalogProperty = "bcs_catalog";

        public static string ComputeFingerprint(CombatCatalog catalog)
        {
            byte[] digest = ComputeDigest(catalog);
            var result = new StringBuilder(digest.Length * 2);
            foreach (byte b in digest) result.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return result.ToString();
        }

        internal static byte[] ComputeDigest(CombatCatalog catalog) =>
            ComputeDigestForProtocol(catalog, ProtocolVersion);

        // Allows a compatibility probe to vary only the protocol discriminator.
        internal static byte[] ComputeDigestForProtocol(CombatCatalog catalog, int version)
        {
            if (!catalog || catalog.Parts == null || catalog.Parts.Length == 0 ||
                catalog.Stadiums == null || catalog.Stadiums.Length == 0)
                throw new ArgumentException("Online catalog is missing parts or stadiums.");

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
            writer.Write("BeybladeCombat/online");
            writer.Write(version);
            WriteFloat(writer, BattleSimulation.FixedDelta);
            WriteFloat(writer, BattleMatch.DefaultTimeoutSeconds);
            WriteFloat(writer, OnlineMatchState.LaunchTimeoutSeconds);
            WriteFloat(writer, OnlineLaunchRules.MinRpm);
            WriteFloat(writer, OnlineLaunchRules.MaxRpm);
            WriteFloat(writer, OnlineLaunchRules.MaxAngle);
            WriteFloat(writer, OnlineLaunchRules.MaxAim);
            writer.Write(OnlineControlRules.Quantization);
            WriteFloat(writer, OnlineControlRules.SendIntervalSeconds);
            WriteFloat(writer, OnlineControlRules.StaleSeconds);

            var ids = new HashSet<string>(StringComparer.Ordinal);
            writer.Write(catalog.Parts.Length);
            foreach (var p in catalog.Parts)
            {
                if (!p || string.IsNullOrWhiteSpace(p.Id) || !ids.Add(p.Id) ||
                    (p.Kind != PartKind.Blade && p.Kind != PartKind.Ratchet && p.Kind != PartKind.Tip))
                    throw new ArgumentException("Online catalog has missing, duplicate or invalid part IDs.");
                writer.Write(p.Id);
                writer.Write((int)p.Kind);
                WriteFloat(writer, p.Mass);
                WriteFloat(writer, p.Radius);
                WriteFloat(writer, p.Height);
                WriteFloat(writer, p.Grip);
                WriteFloat(writer, p.Attack);
                WriteFloat(writer, p.Defense);
                WriteFloat(writer, p.Stamina);
                WriteFloat(writer, p.Balance);
                WriteFloat(writer, p.BurstResistance);
            }

            ids.Clear();
            writer.Write(catalog.Stadiums.Length);
            foreach (var s in catalog.Stadiums)
            {
                if (!s || string.IsNullOrWhiteSpace(s.Id) || !ids.Add(s.Id) ||
                    !OnlineSession.ValidStadium(s.Spec))
                    throw new ArgumentException("Online catalog has missing, duplicate or invalid stadiums.");
                writer.Write(s.Id);
                WriteFloat(writer, s.Spec.Radius);
                WriteFloat(writer, s.Spec.WallHeight);
                WriteFloat(writer, s.Spec.Friction);
                WriteFloat(writer, s.Spec.Banking);
                WriteFloat(writer, s.Spec.Restitution);
                WriteFloat(writer, s.Spec.EscapeSpeed);
            }

            writer.Flush();
            using var sha = SHA256.Create();
            return sha.ComputeHash(stream.ToArray());
        }

        private static void WriteFloat(BinaryWriter writer, float value)
        {
            if (!OnlineLaunchRules.Finite(value))
                throw new ArgumentException("Online catalog contains a non-finite simulation value.");
            // BinaryWriter writes IEEE 754 little-endian bytes independent of culture;
            // normalize signed zero, which has the same simulation meaning.
            writer.Write(value == 0f ? 0f : value);
        }

        internal static bool TokenMatches(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null || expected.Length != actual.Length) return false;
            int different = 0;
            for (int i = 0; i < expected.Length; i++) different |= expected[i] ^ actual[i];
            return different == 0;
        }

        internal static Dictionary<string, SessionProperty> Properties(string fingerprint) =>
            new Dictionary<string, SessionProperty>
            {
                [ProtocolProperty] = ProtocolVersion,
                [CatalogProperty] = fingerprint
            };

        internal static bool MatchesSession(SessionInfo session, string fingerprint)
        {
            if (session == null || !session.IsValid) return false;
            var properties = session.Properties;
            return properties != null &&
                properties.TryGetValue(ProtocolProperty, out var version) && version.IsInt &&
                (int)version == ProtocolVersion &&
                properties.TryGetValue(CatalogProperty, out var catalog) && catalog.IsString &&
                string.Equals((string)catalog, fingerprint, StringComparison.Ordinal);
        }
    }
}
