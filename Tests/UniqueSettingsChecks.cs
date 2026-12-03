using System.Reflection;
using System.Text.Json;
using TraktorPerks;
using TraktorPerks.Server;

internal static class UniqueSettingsChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        void Near(float actual, float expected, string message) => Check(Math.Abs(actual - expected) < .00001f, message);
        string profile = "ffffffffffffffffffffffff";
        string[] quests = [Rules.QuestIds[0], Rules.Catalog[(int)Perk.Efreitor].QuestId];
        foreach (bool slots in new[] { false, true })
        foreach (bool perks in new[] { false, true })
        {
            var settings = new PerkSettings { PersistPerkSlotsOnPrestige = slots, PersistQuestPerksOnPrestige = perks };
            var state = PerkState.Create(profile);
            Rules.Reconcile(state, profile, 100, quests, settings, 0);
            state.Slots[0] = (int)Perk.Efreitor; state.Slots[1] = (int)Perk.Damage;
            Rules.Reconcile(state, profile, 100, [], settings, 1);
            Check(Rules.Slots(state) == (slots ? 2 : 1), "Slot persistence is independent: " + slots + "/" + perks);
            Check(Rules.CanEquip(state, (int)Perk.Efreitor) == perks, "Quest perk persistence is independent: " + slots + "/" + perks);
            Check(state.Slots[0] == (perks ? (int)Perk.Efreitor : -1) && state.Slots[1] == (slots ? (int)Perk.Damage : -1),
                "Equipped loadout obeys both independent prestige choices");
            Check(Rules.Bonus(state) == 5, "Permanent bonus points survive every persistence combination");
        }
        var custom = new PerkSettings();
        Check(UniqueBonuses.Catalog.Length == Enum.GetValues<UniqueStat>().Length && custom.UniquePercent.Length == 21, "Unique settings cover all percentage-based effects");
        custom.UniquePercent[(int)UniqueStat.ModelArmorWear] = 70;
        custom.UniquePercent[(int)UniqueStat.MtfArmorWear] = 60;
        custom.UniquePercent[(int)UniqueStat.WeaponSmithWear] = 80;
        custom.UniquePercent[(int)UniqueStat.MtfWeaponWear] = 90;
        custom.UniquePercent[(int)UniqueStat.MtfDamage] = 12.5f;
        custom.UniquePercent[(int)UniqueStat.AttendingPositiveChance] = 40;
        custom.UniquePercent[(int)UniqueStat.AttendingNegativeChance] = 20;
        custom.UniquePercent[(int)UniqueStat.AddictDuration] = 35;
        custom.UniquePercent[(int)UniqueStat.MtfDuration] = 15;
        Near(Modifiers.Armor(1,1,custom),1,"Stacked armor reductions cannot invert durability damage");
        Near(Modifiers.GunWear(1,1,custom),1,"Stacked weapon reductions cannot invert weapon wear");
        Near(Modifiers.Incoming(.2f,1,custom),.675f,"MTF incoming damage uses configured percentage");
        Near(Modifiers.Chance(.5f,true,1,custom),.7f,"Positive stim chance has its own relative setting");
        Near(Modifiers.Chance(.5f,false,1,custom),.4f,"Negative stim chance has its own relative setting");
        Near(Modifiers.StimDuration(100,true,1,1,custom),150,"Configured positive duration bonuses add");
        Near(Modifiers.StimDuration(100,false,1,1,custom),100,"Configured duration still leaves negative effects unchanged");
        foreach (UniqueStat stat in Enum.GetValues<UniqueStat>())
        {
            var settings = new PerkSettings();
            settings.UniquePercent[(int)stat] = 37.5f;
            Near(UniqueBonuses.Bonus(stat,1,settings),.375f,"Configured fractional bonus: " + stat);
            Near(UniqueBonuses.Bonus(stat,0,settings),0,"Unequipped unique perk has no effect: " + stat);
            string description = UniqueBonuses.Description((int)UniqueBonuses.Catalog[(int)stat].Perk, settings);
            Check(description.Contains("37.5%"),"Menu describes configured percentage: " + stat);
        }
        var copy = custom.Copy(); copy.UniquePercent[0] = 0;
        Check(custom.UniquePercent[0] == 10, "Settings copies isolate unique percentage arrays");
        foreach (float invalid in new[] { -1f, 10001f, float.NaN, float.PositiveInfinity })
        {
            var settings = new PerkSettings(); settings.UniquePercent[0] = invalid;
            Check(settings.Validate().Length != 0, "Invalid unique percentage rejected");
        }
        custom.UniquePercent[(int)UniqueStat.HoodedNoise] = 101;
        Check(custom.Validate().Length != 0, "Noise reductions cannot exceed 100 percent");
        custom.UniquePercent[(int)UniqueStat.HoodedNoise] = 45;
        // Verify the exact values broadcast for remote Fika players as well as local modifiers.
        var roster = new MatchRoster(null!,null!);
        float[] effects = new float[Rules.Catalog.Length];
        effects[(int)Perk.Model] = effects[(int)Perk.Mtf] = effects[(int)Perk.Hooded] = 1;
        roster.Observe(profile, effects, custom);
        var accepted = (System.Collections.Concurrent.ConcurrentDictionary<string,PeerEffects>)typeof(MatchRoster)
            .GetField("accepted",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(roster)!;
        Near(accepted[profile].Armor,1,"Fika peer armor uses configured stacked reductions");
        Near(accepted[profile].Noise,.45f,"Fika peer noise uses configured unique percentage");

        string root = Path.Combine(Path.GetTempPath(),"TraktorPerks-split-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string file = Path.Combine(root,"config.json");
        try
        {
            File.WriteAllText(file,JsonSerializer.Serialize(new { Caps = new PerkSettings().Caps, PersistQuestUnlocksOnPrestige = false }));
            var store = PerkSettingsStore.Open(file);
            var migrated = store.Read().Settings;
            Check(!migrated.PersistPerkSlotsOnPrestige && !migrated.PersistQuestPerksOnPrestige && migrated.UniquePercent.SequenceEqual(UniqueBonuses.Defaults()),
                "Old combined false option migrates to both false, with default unique bonuses");
            migrated.PersistQuestPerksOnPrestige = true;
            migrated.UniquePercent[0] = 37.5f;
            store.Save(migrated,0);
            var reloaded = PerkSettingsStore.Open(file).Read().Settings;
            Check(!reloaded.PersistPerkSlotsOnPrestige && reloaded.PersistQuestPerksOnPrestige && reloaded.UniquePercent[0] == 37.5f,
                "Split choices and unique percentages survive disk reload");
            Check(!File.ReadAllText(file).Contains("PersistQuestUnlocksOnPrestige"), "New settings saves omit the legacy combined key");
            File.WriteAllText(file,JsonSerializer.Serialize(new { Caps = new PerkSettings().Caps, PersistQuestUnlocksOnPrestige = false, PersistPerkSlotsOnPrestige = true }));
            var mixed = PerkSettingsStore.Open(file).Read().Settings;
            Check(mixed.PersistPerkSlotsOnPrestige && !mixed.PersistQuestPerksOnPrestige,"Explicit split options override legacy migration independently");
        }
        finally { Directory.Delete(root,true); }
        return checks;
    }
}
