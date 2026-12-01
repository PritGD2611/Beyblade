using System;
using UnityEngine;

namespace BeybladeCombat
{
    // Wire indices refer to the published catalog arrays, not a filtered inventory.
    internal readonly struct OnlineLoadout
    {
        public readonly int Blade, Ratchet, Tip;
        public readonly SpinDirection Direction;
        public OnlineLoadout(int blade, int ratchet, int tip, SpinDirection direction)
        {
            Blade = blade; Ratchet = ratchet; Tip = tip; Direction = direction;
        }

        public bool TryResolve(CombatCatalog catalog, out TopSpec spec)
        {
            spec = default;
            if (!catalog || (Direction != SpinDirection.Right && Direction != SpinDirection.Left) ||
                !PartIs(catalog, Blade, PartKind.Blade) || !PartIs(catalog, Ratchet, PartKind.Ratchet) ||
                !PartIs(catalog, Tip, PartKind.Tip)) return false;
            spec = catalog.Assemble(catalog.Parts[Blade], catalog.Parts[Ratchet], catalog.Parts[Tip], Direction);
            return OnlineSession.ValidTop(spec);
        }

        private static bool PartIs(CombatCatalog catalog, int index, PartKind kind) =>
            catalog.Parts != null && index >= 0 && index < catalog.Parts.Length &&
            catalog.Parts[index] && catalog.Parts[index].Kind == kind;

        internal static bool TryStadium(CombatCatalog catalog, int index, out StadiumSpec spec)
        {
            spec = default;
            if (!catalog || catalog.Stadiums == null || index < 0 || index >= catalog.Stadiums.Length ||
                !catalog.Stadiums[index]) return false;
            spec = catalog.Stadiums[index].Spec;
            return OnlineSession.ValidStadium(spec);
        }

        internal static OnlineLoadout Stock(CombatCatalog catalog)
        {
            int blade = DefaultPart(catalog, PartKind.Blade, "blade_ember");
            int ratchet = DefaultPart(catalog, PartKind.Ratchet, "ratchet_standard");
            int tip = DefaultPart(catalog, PartKind.Tip, "tip_ball");
            return new OnlineLoadout(blade, ratchet, tip, SpinDirection.Right);
        }

        private static int DefaultPart(CombatCatalog catalog, PartKind kind, string id)
        {
            int fallback = -1;
            if (!catalog || catalog.Parts == null) return fallback;
            for (int i = 0; i < catalog.Parts.Length; i++)
            {
                if (!PartIs(catalog, i, kind)) continue;
                if (catalog.Parts[i].Id == id) return i;
                if (fallback < 0) fallback = i;
            }
            return fallback;
        }

        // Compatibility with the previous Configure(TopSpec, TopSpec, StadiumSpec) API.
        // Only exact catalog assemblies are accepted; arbitrary custom statistics are not.
        internal static bool TryFind(CombatCatalog catalog, TopSpec target, out OnlineLoadout loadout)
        {
            loadout = Stock(catalog);
            if (!catalog || catalog.Parts == null) return false;
            for (int b = 0; b < catalog.Parts.Length; b++)
            {
                if (!PartIs(catalog, b, PartKind.Blade)) continue;
                for (int r = 0; r < catalog.Parts.Length; r++)
                {
                    if (!PartIs(catalog, r, PartKind.Ratchet)) continue;
                    for (int t = 0; t < catalog.Parts.Length; t++)
                    {
                        var candidate = new OnlineLoadout(b, r, t, target.Direction);
                        if (candidate.TryResolve(catalog, out var spec) && spec.Equals(target))
                        {
                            loadout = candidate;
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
