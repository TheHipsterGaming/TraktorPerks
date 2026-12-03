#nullable enable
using System;
using System.Linq;

namespace TraktorPerks
{
    public sealed class PerkSettings
    {
        public int[] Caps { get; set; } = Rules.Catalog.Take(Rules.GenericCount).Select(d => d.Maximum).ToArray();
        public int[] Costs { get; set; } = Rules.Catalog.Take(Rules.GenericCount).Select(d => d.Cost).ToArray();
        public int CostDefaultsVersion { get; set; } = 2;
        public int PrestigePointBonus { get; set; } = 1;
        public bool PersistPerkSlotsOnPrestige { get; set; } = true;
        public bool PersistQuestPerksOnPrestige { get; set; } = true;
        public float[] UniquePercent { get; set; } = UniqueBonuses.Defaults();
        // Null uses automatic detection plus optional Skills Extended lists; empty disables manual eligibility.
        public string[]? UntarWeapons { get; set; }
        public string[]? EfreitorWeapons { get; set; }

        public static int Limit(int id) => id == (int)Perk.Damage || id == (int)Perk.Metabolism || id == (int)Perk.Recoil ? 100 : 10000;
        public string Validate()
        {
            if (Caps == null || Caps.Length != Rules.GenericCount) return "Supply a cap for each of the 14 generic perks.";
            for (int i = 0; i < Caps.Length; i++)
                if (Caps[i] < 1 || Caps[i] > Limit(i))
                    return Rules.Catalog[i].Name + " cap must be between 1% and " + Limit(i) + "%.";
            if (Costs == null || Costs.Length != Rules.GenericCount) return "Supply a point cost for each of the 14 generic perks.";
            for (int i = 0; i < Costs.Length; i++)
                if (Costs[i] < 1 || Costs[i] > 1000)
                    return Rules.Catalog[i].Name + " cost must be between 1 and 1000 points per 1%.";
            if (PrestigePointBonus < 0 || PrestigePointBonus > 1000) return "Prestige point bonus must be between 0 and 1000.";
            if (UniquePercent == null || UniquePercent.Length != UniqueBonuses.Catalog.Length) return "Supply each unique perk percentage.";
            for (int i = 0; i < UniquePercent.Length; i++)
                if (float.IsNaN(UniquePercent[i]) || float.IsInfinity(UniquePercent[i]) || UniquePercent[i] < 0 || UniquePercent[i] > UniqueBonuses.Catalog[i].Maximum)
                    return Rules.Catalog[(int)UniqueBonuses.Catalog[i].Perk].Name + ": " + UniqueBonuses.Catalog[i].Label + " must be between 0% and " + UniqueBonuses.Catalog[i].Maximum + "%.";
            foreach (var list in new[] { UntarWeapons, EfreitorWeapons })
                if (list != null && (list.Length > 10000 || list.Any(id => id == null || id.Length != 24 || !id.All(Uri.IsHexDigit))))
                    return "Weapon lists must contain valid 24-character template IDs (maximum 10,000 entries).";
            return "";
        }
        public PerkSettings Copy() => new PerkSettings {
            Caps = (int[])Caps.Clone(), Costs = (int[])Costs.Clone(), CostDefaultsVersion = CostDefaultsVersion, PrestigePointBonus = PrestigePointBonus,
            UniquePercent = (float[])UniquePercent.Clone(),
            UntarWeapons = UntarWeapons?.Select(id => id.ToLowerInvariant()).Distinct().ToArray(),
            EfreitorWeapons = EfreitorWeapons?.Select(id => id.ToLowerInvariant()).Distinct().ToArray(),
            PersistPerkSlotsOnPrestige = PersistPerkSlotsOnPrestige, PersistQuestPerksOnPrestige = PersistQuestPerksOnPrestige
        };
    }
}
