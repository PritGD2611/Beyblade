using System;

namespace BeybladeCombat
{
    /// <summary>Region-qualified share codes route named Photon rooms without changing their actual names.</summary>
    public static class OnlineRoomCode
    {
        public const int MaxRoomLength = 40;
        public const int MaxRegionLength = 15;
        public const int MaxLength = MaxRegionLength + 1 + MaxRoomLength;

        private static bool Letter(char c) => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        private static bool Digit(char c) => c >= '0' && c <= '9';
        private static bool RoomCharacter(char c) => Letter(c) || Digit(c) || c == '-' || c == '_';

        // Input filter only. The full parser enforces positions, lengths, and a single delimiter.
        public static bool IsInputCharacter(char c) => RoomCharacter(c) || c == '@';

        public static bool IsRoomName(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > MaxRoomLength) return false;
            foreach (char c in value) if (!RoomCharacter(c)) return false;
            return true;
        }

        public static bool TryNormalizeRegion(string value, out string region)
        {
            region = "";
            if (string.IsNullOrEmpty(value) || value.Length > MaxRegionLength || !Letter(value[0])) return false;
            foreach (char c in value) if (!Letter(c) && !Digit(c)) return false;
            region = value.ToLowerInvariant();
            return true;
        }

        /// <summary>Accepts a raw room or a single region@room pair; only region is case-normalized.
        /// Surrounding ASCII whitespace is ignored for clipboard compatibility.</summary>
        public static bool TryParse(string code, out string region, out string room)
        {
            region = room = "";
            code = (code ?? "").Trim(' ', '\t', '\r', '\n');
            if (code.Length == 0 || code.Length > MaxLength) return false;
            int at = code.IndexOf('@');
            if (at < 0)
            {
                if (!IsRoomName(code)) return false;
                room = code;
                return true;
            }

            if (at != code.LastIndexOf('@') || !TryNormalizeRegion(code.Substring(0, at), out var normalized) ||
                !IsRoomName(code.Substring(at + 1))) return false;
            region = normalized;
            room = code.Substring(at + 1);
            return true;
        }

        public static bool TryFormat(string region, string room, out string code)
        {
            code = "";
            if (!TryNormalizeRegion(region, out var normalized) || !IsRoomName(room)) return false;
            code = normalized + "@" + room;
            return true;
        }
    }
}
