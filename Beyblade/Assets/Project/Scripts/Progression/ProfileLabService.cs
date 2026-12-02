using System;

namespace BeybladeCombat
{
    public sealed partial class ProfileService
    {
        /// <summary>Returns an independent preset, or null for missing, invalid or unavailable content.</summary>
        public LabPreset GetLabPreset(int slot, CombatCatalog catalog)
        {
            if (!ValidLabSlot(slot)) return null;
            lock (Gate)
            {
                var slots = data.LabPresets;
                if (slots == null || slot >= slots.Length) return null;
                LabPreset preset = slots[slot];
                return ValidLabPreset(preset, catalog) ? preset.Copy() : null;
            }
        }

        /// <summary>Replaces one explicit slot atomically; all catalog parts are available in the lab.
        /// Does not equip parts, grant items, spend SUPI or record matches.</summary>
        public bool SaveLabPreset(int slot, LabPreset preset, CombatCatalog catalog)
        {
            if (!ValidLabSlot(slot))
            {
                LastError = "Laboratory preset slot must be between 0 and 2.";
                return false;
            }
            LabPreset snapshot = preset?.Copy();
            if (!ValidLabPreset(snapshot, catalog))
            {
                LastError = "Laboratory preset contains unavailable content or invalid launch values.";
                return false;
            }
            return Transact(next =>
            {
                // Older schema-3 files may omit this field. Unity may also serialize
                // empty inline class entries as default objects; invalid reads stay null.
                var slots = new LabPreset[LabPreset.SlotCount];
                if (next.LabPresets != null)
                    Array.Copy(next.LabPresets, slots, Math.Min(slots.Length, next.LabPresets.Length));
                slots[slot] = snapshot;
                next.LabPresets = slots;
                return true;
            });
        }

        static bool ValidLabSlot(int slot) => slot >= 0 && slot < LabPreset.SlotCount;

        static bool ValidLabPreset(LabPreset p, CombatCatalog catalog)
        {
            if (p == null || catalog == null || catalog.Parts == null || catalog.Stadiums == null)
                return false;
            return ValidLabPart(catalog, p.BladeA, PartKind.Blade) &&
                ValidLabPart(catalog, p.RatchetA, PartKind.Ratchet) &&
                ValidLabPart(catalog, p.TipA, PartKind.Tip) &&
                ValidLabPart(catalog, p.BladeB, PartKind.Blade) &&
                ValidLabPart(catalog, p.RatchetB, PartKind.Ratchet) &&
                ValidLabPart(catalog, p.TipB, PartKind.Tip) &&
                ValidLabStadium(catalog, p.StadiumId) &&
                (p.DirectionA == SpinDirection.Left || p.DirectionA == SpinDirection.Right) &&
                (p.DirectionB == SpinDirection.Left || p.DirectionB == SpinDirection.Right) &&
                LabRange(p.RpmA, 650f, UnityEngine.Mathf.Max(8000f,BattleTuning.Current.MaxLaunchRpm)) &&
                LabRange(p.RpmB, 650f, UnityEngine.Mathf.Max(8000f,BattleTuning.Current.MaxLaunchRpm)) &&
                Unit(p.QualityA) && Unit(p.QualityB) &&
                LabRange(p.TiltA, 0f, 25f) && LabRange(p.TiltB, 0f, 25f) &&
                LabRange(p.AimA, -45f, 45f) && LabRange(p.AimB, -45f, 45f) &&
                p.Spawn >= 0 && p.Spawn <= 2;
        }

        static bool LabRange(float value, float minimum, float maximum) =>
            !float.IsNaN(value) && !float.IsInfinity(value) && value >= minimum && value <= maximum;

        static bool ValidLabPart(CombatCatalog catalog, string id, PartKind kind)
        {
            if (!ValidId(id)) return false;
            bool found = false;
            foreach (TopPart part in catalog.Parts)
            {
                if (part == null || !string.Equals(part.Id, id, StringComparison.Ordinal)) continue;
                // Duplicate IDs are ambiguous even if one has the requested kind.
                if (found || part.Kind != kind) return false;
                found = true;
            }
            return found;
        }

        static bool ValidLabStadium(CombatCatalog catalog, string id)
        {
            if (!ValidId(id)) return false;
            bool found = false;
            foreach (StadiumDefinition stadium in catalog.Stadiums)
            {
                if (stadium == null || !string.Equals(stadium.Id, id, StringComparison.Ordinal)) continue;
                if (found) return false;
                found = true;
            }
            return found;
        }
    }
}
