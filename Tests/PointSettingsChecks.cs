using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using TraktorPerks;
using TraktorPerks.Server;

internal static class PointSettingsChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool good, string description) { if (!good) throw new Exception(description); checks++; }
        string root = Path.Combine(Path.GetTempPath(), "TraktorPerks-points-" + Guid.NewGuid().ToString("N"));
        string id = "909090909090909090909090";
        string file = PerkStorage.StateFile(AppContext.BaseDirectory, id);
        try
        {
            Directory.CreateDirectory(root);
            string config = Path.Combine(root, "config.json");
            // Existing servers do not need to replace their persistent configuration file.
            File.WriteAllText(config, "{\"Caps\":[35,100,10,25,10,15,30,50,200,200,200,200,200,200]}");
            var store = PerkSettingsStore.Open(config);
            var defaults = store.Read().Settings;
            Check(defaults.Costs.SequenceEqual(Rules.Catalog.Take(Rules.GenericCount).Select(d => d.Cost)) && defaults.PrestigePointBonus == 1,
                "Old configuration files inherit historical point costs and prestige progression");
            var snapshot = store.Read(); snapshot.Settings.Costs[0] = 9;
            Check(store.Read().Settings.Costs[0] == 2, "Point cost snapshots cannot mutate live settings");
            foreach (var invalid in new[] {
                new PerkSettings { Costs = null! }, new PerkSettings { Costs = [] },
                new PerkSettings { Costs = new int[Rules.GenericCount] },
                new PerkSettings { Costs = Enumerable.Repeat(1001, Rules.GenericCount).ToArray() },
                new PerkSettings { PrestigePointBonus = -1 }, new PerkSettings { PrestigePointBonus = 1001 } })
            {
                bool rejected = false;
                try { store.Save(invalid, 0); } catch (InvalidOperationException) { rejected = true; }
                Check(rejected && store.Read().Revision == 0, "Invalid point settings leave configuration unchanged");
            }
            var settings = store.Read().Settings;
            settings.Costs[0] = 3; settings.Costs[(int)Perk.Healing] = 5; settings.PrestigePointBonus = 2;
            store.Save(settings, 0);
            var persisted = PerkSettingsStore.Open(config).Read().Settings;
            Check(persisted.Costs[0] == 3 && persisted.Costs[(int)Perk.Healing] == 5 && persisted.PrestigePointBonus == 2,
                "Custom costs and prestige bonus survive server restart");
            Check(Rules.Budget(20, 0, settings) == 20 && Rules.Budget(20, 1, settings) == 60 && Rules.Budget(20, 2, settings) == 100,
                "Prestige bonus adds the configured points per player level for each prestige");
            var noBonus = settings.Copy(); noBonus.PrestigePointBonus = 0;
            Check(Rules.Budget(20, 9, noBonus) == 20, "Zero prestige bonus keeps the base level budget");
            Check(Rules.Budget(0, -1, settings) == 1, "Invalid profile levels retain existing minimum protections");
            bool overflow = false;
            try { Rules.Budget(int.MaxValue, int.MaxValue, settings); } catch (OverflowException) { overflow = true; }
            Check(overflow, "Extreme profile values cannot wrap the point budget");

            var state = PerkState.Create(id); state.Slots[0] = (int)Perk.Damage; state.Points[0] = 2;
            Check(Rules.Spent(state, settings) == 6 && Math.Abs(Rules.Effects(state)[0] - .03f) < .00001f,
                "Configured cost changes spending while each upgrade still adds exactly one percentage point");
            Check(Rules.Validate(state, state, 6, settings) == "" && Rules.Validate(state, state, 5, settings) != "",
                "Configured cost enforces exact affordability including the final point");
            var prototype = new PerkState { Points = [9, 0, 10, 0], Slots = [0, 2, -1, -1], Unlocks = [true, false, false] };
            Rules.Reconcile(prototype, id, 100, [], settings);
            Check(prototype.Points[0] == 3 && prototype.Points[2] == 2 && Rules.Spent(prototype, settings) == 19,
                "Prototype migration converts invested points with the configured prices");

            var saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
            MongoId session = id;
            var pmc = new PmcData { Info = new() { Level = 20, PrestigeLevel = 2 }, Quests = [new() {
                QId = Rules.Catalog[(int)Perk.Efreitor].QuestId, Status = QuestStatusEnum.Success, StartTime = 0, StatusTimers = new() }] };
            var profiles = new ConcurrentDictionary<MongoId, SptProfile>();
            profiles[session] = new() { CharacterData = new() { PmcData = pmc } };
            typeof(SaveServer).GetField("profiles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(saves, profiles);
            var service = new PerkService(saves, settingsStore: store);
            var view = service.Process(session);
            Check(view.Ok && view.Budget == 105 && view.Settings.Costs[0] == 3 && view.Settings.PrestigePointBonus == 2,
                "Backend publishes configured progression and keeps quest points outside the prestige multiplier");
            var draft = JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(view.State))!;
            draft.Slots[0] = (int)Perk.Damage; draft.Points[0] = 34; // 102 of 105 points.
            var saved = service.Process(session, draft, true);
            Check(saved.Ok && Rules.Spent(saved.State, saved.Settings) == 102 && Math.Abs(saved.Effects[0] - .35f) < .00001f,
                "Backend accepts a loadout using customized point prices");
            settings.Costs[0] = 4; store.Save(settings, store.Read().Revision);
            var refunded = service.Process(session);
            Check(refunded.Ok && refunded.State.Points.All(p => p == 0) && refunded.State.Slots[0] == (int)Perk.Damage && refunded.State.Revision > saved.State.Revision,
                "Increasing cost beyond the budget refunds upgrades and preserves equipped perks");
            Check(!service.Process(session, draft, true).Ok, "Drafts from before a price increase cannot restore unaffordable upgrades");
            draft = JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(refunded.State))!;
            draft.Points[0] = 27; // Old price would allow this; current price requires 108.
            Check(!service.Process(session, draft, true).Ok, "Server rejects spending calculated with a stale client price");
            draft.Points[0] = 26;
            Check(service.Process(session, draft, true).Ok, "New maximum affordable allocation is accepted");
            settings.Costs[0] = 2; store.Save(settings, store.Read().Revision);
            var cheaper = service.Process(session);
            Check(cheaper.Ok && cheaper.State.Points[0] == 26 && Rules.Spent(cheaper.State, cheaper.Settings) == 52,
                "Lower point costs release spending without increasing the existing percentage");
            settings.PrestigePointBonus = 0; store.Save(settings, store.Read().Revision);
            var reduced = service.Process(session);
            Check(reduced.Ok && reduced.Budget == 25 && reduced.State.Points.All(p => p == 0) && Rules.Bonus(reduced.State) == 5,
                "Lowering prestige bonus applies live, refunds unaffordable upgrades and preserves quest rewards");
            Check(new PerkService(saves, settingsStore: PerkSettingsStore.Open(config)).Process(session).Budget == 25,
                "Configured progression remains authoritative after service reload");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
            foreach (string suffix in new[] { "", ".bak", ".tmp", ".pocket-pending" })
                if (File.Exists(file + suffix)) File.Delete(file + suffix);
        }
        return checks;
    }
}
