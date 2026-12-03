using System.Text.Json;
using TraktorPerks;

internal static class RaidSummaryChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool good, string description) { if (!good) throw new Exception(description); checks++; }
        void Near(float? actual, float expected, string description) => Check(actual.HasValue && Math.Abs(actual.Value - expected) < .00001f, description);
        RaidBonus Row(RaidSummary summary, string label) => summary.Bonuses.Single(b => b.Label == label);
        float[] Effects(params (Perk perk, float value)[] entries)
        {
            var result = new float[Rules.Catalog.Length];
            foreach (var entry in entries) result[(int)entry.perk] = entry.value;
            return result;
        }
        var settings = new PerkSettings();
        var held = new RaidWeaponContext { Held = true };
        var empty = RaidSummary.Build(Effects(), settings, held);
        Check(empty.Perks.Length == 0 && empty.Bonuses.Length == 0, "Empty or expired effects cannot display an active bonus");
        var effects = Effects((Perk.Damage,.35f), (Perk.Mtf,1), (Perk.Model,1), (Perk.WeaponSmith,1), (Perk.Addict,1));
        var summary = RaidSummary.Build(effects, settings, held);
        Check(summary.Perks.Length == 5 && summary.Perks.Select(p => p.Id).Distinct().Count() == 5, "Raid list includes each active perk once");
        Near(Row(summary,"Incoming damage").Amount,.40f,"Incoming generic and unique reductions add in the summary");
        Near(Row(summary,"Armor wear").Amount,.50f,"Armor wear bonuses combine into one row");
        Near(Row(summary,"Held weapon wear").Amount,.35f,"Weapon wear bonuses combine into one row");
        Near(Row(summary,"Positive stim duration").Amount,.20f,"Positive stim duration bonuses combine into one row");
        Check(summary.Bonuses.Count(b => b.Label == "Armor wear") == 1 && summary.Perks.Single(p => p.Id == (int)Perk.Damage).Description.StartsWith("+35%"),
            "Individual perk values remain separate from consolidated totals");

        settings.UniquePercent[(int)UniqueStat.MtfDamage] = 90;
        settings.UniquePercent[(int)UniqueStat.ModelArmorWear] = 80;
        settings.UniquePercent[(int)UniqueStat.MtfArmorWear] = 70;
        settings.UniquePercent[(int)UniqueStat.WeaponSmithWear] = 90;
        settings.UniquePercent[(int)UniqueStat.MtfWeaponWear] = 90;
        summary = RaidSummary.Build(effects, settings, held);
        Near(Row(summary,"Incoming damage").Amount,1,"Displayed damage reduction respects the live 100% limit");
        Near(Row(summary,"Armor wear").Amount,1,"Displayed armor reduction respects the live 100% limit");
        Near(Row(summary,"Held weapon wear").Amount,1,"Displayed weapon wear reduction respects the live 100% limit");

        settings = new();
        effects = Effects((Perk.Recoil,.10f), (Perk.Ergonomics,.15f), (Perk.Efreitor,1), (Perk.Untar,1), (Perk.Gunner,1));
        var overlap = new RaidWeaponContext { Held = true, Eastern = true, Nato = true, Lmg = true };
        summary = RaidSummary.Build(effects, settings, overlap);
        Near(Row(summary,"Held weapon recoil").Amount,.50f,"Generic, Eastern, NATO and LMG recoil bonuses add for an overlapping weapon");
        Near(Row(summary,"Held weapon ergonomics").Amount,.35f,"Generic ergonomics adds both matching national bonuses");
        Near(Row(summary,"Held weapon reload speed").Amount,.40f,"Reload speed adds all matching national and LMG bonuses");
        summary = RaidSummary.Build(effects, settings, new RaidWeaponContext { Held = true, Nato = true });
        Near(Row(summary,"Held weapon reload speed").Amount,.10f,"Nonmatching Eastern and LMG bonuses are excluded from a NATO-only held weapon");
        Near(Row(summary,"Held weapon recoil").Amount,.20f,"Held weapon classification also limits recoil totals");
        summary = RaidSummary.Build(effects, settings, held);
        Check(!summary.Bonuses.Any(b => b.Label == "Held weapon reload speed") && summary.Perks.Length == 5,
            "Conditional equipped perks remain visible while an ineligible firearm gains no reload bonus");
        Near(Row(summary,"Held weapon ergonomics").Amount,.15f,"Generic weapon bonuses still apply outside configured weapon lists");
        summary = RaidSummary.Build(effects, settings, new RaidWeaponContext());
        Check(!summary.Bonuses.Any(b => b.Label.StartsWith("Held weapon")) && summary.Perks.Length == 5,
            "Without a firearm, active perks remain listed and weapon-specific totals are omitted");
        settings.UniquePercent[(int)UniqueStat.EfreitorReload] = 27.5f;
        summary = RaidSummary.Build(effects, settings, overlap);
        Near(Row(summary,"Held weapon reload speed").Amount,.575f,"Raid totals honor fractional server-configured unique percentages");
        Check(summary.Perks.Single(p => p.Id == (int)Perk.Efreitor).Description.Contains("27.5%"),
            "The active perk description uses the same server-configured percentage");
        settings.UniquePercent[(int)UniqueStat.EfreitorRecoil] = 100;
        summary = RaidSummary.Build(effects, settings, overlap);
        Near(Row(summary,"Held weapon recoil").Amount,1,"Stacked weapon recoil reduction stops at 100%");

        effects = Effects((Perk.WellFed,1));
        summary = RaidSummary.Build(effects, settings, held);
        Check(summary.Bonuses.Length == 1 && summary.Bonuses[0].Label == "Well Fed" && summary.Bonuses[0].Amount == null,
            "An equipped Well Fed perk without a trigger displays its activation condition instead of active recovery");
        summary = RaidSummary.Build(effects, settings, held, 29.5f, 10);
        Check(Row(summary,"Well Fed energy").Value.Contains("30s left") && Row(summary,"Well Fed hydration").Value.Contains("10s left"),
            "Triggered Well Fed energy and hydration show separate live remaining durations");
        summary = RaidSummary.Build(effects, settings, held, 0, 10);
        Check(!summary.Bonuses.Any(b => b.Label == "Well Fed energy") && summary.Bonuses.Any(b => b.Label == "Well Fed hydration"),
            "Expired Well Fed recovery is removed independently for each resource");
        effects = Effects((Perk.Healing,.04f), (Perk.Attending,1), (Perk.WeaponXp,2), (Perk.Simp,1));
        summary = RaidSummary.Build(effects, settings, held);
        Check(Row(summary,"Health regeneration").Value == "+4% max HP/min", "Health recovery is labeled as maximum HP per minute");
        Check(Row(summary,"Positive stim chance").Value == "+10% relative" && Row(summary,"Negative stim chance").Value == "-10% relative",
            "Stim probabilities distinguish relative chance changes from percentage points");
        Check(Row(summary,"Weapon skill XP").Value == "+200%", "XP bonus percentages are displayed without confusing them with the resulting multiplier");
        Check(Row(summary,"Expanded pockets").Value.Contains("+1 column"), "Nonpercentage pocket effects appear in the summary");

        var state = PerkState.Create("111111111111111111111111");
        state.Slots[0] = (int)Perk.Damage; state.Points[0] = 4;
        string before = JsonSerializer.Serialize(state);
        var draft = JsonSerializer.Deserialize<PerkState>(before)!; draft.Points[0] = 20;
        summary = RaidSummary.Build(Rules.Effects(state), settings, held);
        Near(Row(summary,"Incoming damage").Amount,.05f,"Raid totals are based on saved active effects instead of an unsaved draft");
        Check(JsonSerializer.Serialize(state) == before && draft.Points[0] == 20, "Building the read-only raid summary cannot modify the loadout or draft");
        return checks;
    }
}
