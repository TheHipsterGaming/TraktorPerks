using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using TraktorPerks;
using TraktorPerks.Server;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using Path = System.IO.Path;

internal static class Program
{
    private const string Profile = "111111111111111111111111";
    private const string Other = "222222222222222222222222";
    private static int checks;
    private static void Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += (context, name) => {
            var file = Path.Combine(@"D:\SPT\SPT_Runtime", name.Name + ".dll");
            return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
        };
        if (args.Contains("--verify-installed-weapons")) InstalledWeaponChecks.Run();
        else Run();
    }
    private static void Check(bool condition, string text)
    {
        if (!condition) throw new Exception(text);
        checks++;
    }
    private static void Near(float value, float expected, string text) => Check(Math.Abs(value - expected) < .00001f, text);
    private static PerkState Copy(PerkState state) => JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(state))!;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        Check(Rules.Catalog.Length == 27 && Rules.GenericCount == 14 && Rules.SlotLimit == 7, "Spreadsheet catalog dimensions");
        Check(Rules.Budget(20, 0) == 20 && Rules.Budget(20, 2) == 60, "Level times prestige plus one");
        var state = PerkState.Create(Profile);
        Rules.Reconcile(state, Profile, 20, [Rules.QuestIds[0]]);
        Check(Rules.Slots(state) == 2, "Milestone unlocks a slot");
        Rules.Reconcile(state, Profile, 20, []);
        Check(Rules.Slots(state) == 2, "Slot unlock survives prestige quest reset");
        state.Slots[0] = (int)Perk.Damage;
        state.Slots[1] = (int)Perk.Healing;
        state.Points[0] = 4; state.Points[2] = 3;
        Check(Rules.Spent(state) == 14, "Weighted costs: damage reduction and healing cost two per upgrade");
        Near(Rules.Effects(state)[0], .05f, "Free baseline plus upgrades");
        Near(Rules.Effects(state)[2], .04f, "Two-point healing upgrades are whole percentage steps");
        Near(Rules.Effects(state)[1], 0, "Unequipped perk has no effect");
        Check(Rules.Validate(Copy(state), state, 14) == "", "Valid allocation accepted");
        var draft = Copy(state); draft.Points[2]++;
        Check(Rules.Validate(draft, state, 15) != "", "One remaining point cannot buy a two-point step");
        draft = Copy(state); draft.Points[0] = -1;
        Check(Rules.Validate(draft, state, 1000) != "", "Negative allocation rejected");
        draft.Points[0] = int.MaxValue;
        Check(Rules.Validate(draft, state, int.MaxValue) != "", "Extreme allocation rejected");
        draft = Copy(state); draft.Slots[1] = draft.Slots[0];
        Check(Rules.Validate(draft, state, 1000) != "", "Duplicate perks rejected");
        draft = Copy(state); draft.Slots[2] = (int)Perk.Stamina;
        Check(Rules.Validate(draft, state, 1000) != "", "Locked slot rejected");
        draft = Copy(state); draft.Slots[1] = (int)Perk.Mtf; draft.Rewards = Enumerable.Repeat(true, 13).ToArray();
        Check(Rules.Validate(draft, state, 1000) != "", "Forged client quest unlock cannot equip a unique perk");
        draft = Copy(state); draft.Profile = Other;
        Check(Rules.Validate(draft, state, 1000) != "", "Foreign profile rejected");
        draft = Copy(state); draft.Revision++;
        Check(Rules.Validate(draft, state, 1000) != "", "Stale revision rejected");
        for (int i = 0; i < Rules.GenericCount; i++)
        {
            draft = PerkState.Create(Profile); draft.Points[i] = Rules.Catalog[i].Maximum - 1; draft.Slots[0] = i;
            Check(Rules.Validate(draft, PerkState.Create(Profile), 10000) == "", "Cap accepted: " + i);
            Near(Rules.Effects(draft)[i], Rules.Catalog[i].Maximum / 100f, "Cap includes free baseline: " + i);
            draft.Points[i]++;
            Check(Rules.Validate(draft, PerkState.Create(Profile), 10000) != "", "Over cap rejected: " + i);
        }
        var completed = Rules.Catalog.Skip(Rules.GenericCount).Select(d => d.QuestId).Concat(Rules.QuestIds).ToArray();
        var earned = PerkState.Create(Profile);
        Rules.Reconcile(earned, Profile, 20, completed);
        Check(Rules.Slots(earned) == 7 && Rules.Bonus(earned) == 80, "All milestones and permanent quest rewards");
        Rules.Reconcile(earned, Profile, 60, completed);
        Check(Rules.Bonus(earned) == 80, "Quest reward points neither duplicate nor scale with prestige");
        Rules.Reconcile(earned, Profile, 1, []);
        Check(Rules.Bonus(earned) == 80 && earned.Rewards.All(x => x), "Unique unlocks and rewards survive reset");
        earned.Slots[0] = (int)Perk.Mtf;
        Check(Rules.Validate(Copy(earned), earned, 81) == "" && Rules.Spent(earned) == 0, "Unique perk costs no upgrade points");
        Near(Rules.Effects(earned)[(int)Perk.Mtf], 1, "Equipped unique effect active");
        var legacy = new PerkState { Points = [10, 4, 9, 0], Slots = [0, 2, -1, -1], Unlocks = [true, false, true] };
        Rules.Reconcile(legacy, Profile, 100, []);
        Check(legacy.Schema == 2 && legacy.Profile == Profile && legacy.Slots.Length == 7, "Prototype save migrated");
        Check(legacy.Points[0] == 5 && legacy.Points[2] == 4 && Rules.Spent(legacy) == 22, "Migration preserves cost budget with odd point refunded");
        Check(legacy.Unlocks[0] && legacy.Unlocks[2] && legacy.Slots[1] == 2, "Legacy unlock and perk IDs preserved");
        Rules.Reconcile(legacy, Profile, 2, []);
        Check(Rules.Spent(legacy) == 0, "Reduced budget refunds invalid spending");
        Near(Modifiers.Incoming(.35f, 1), .60f, "Incoming generic and MTF bonuses add");
        Near(Modifiers.Armor(1, 1), .50f, "Model and MTF armor bonuses add");
        Near(Modifiers.GunWear(1, 1), .35f, "Weapon wear bonuses add");
        Near(Modifiers.Recoil(.10f, .10f, .20f), .60f, "All recoil bonuses add");
        Near(Modifiers.Chance(.50f, true, 1), .55f, "Positive chance scales existing probability");
        Near(Modifiers.Chance(.50f, false, 1), .45f, "Negative chance scales existing probability");
        Near(Modifiers.Chance(.95f, true, 1), 1f, "Probability capped at one");
        Near(Modifiers.StimDuration(100, true, 1, 1), 120, "Positive duration bonuses add");
        Near(Modifiers.StimDuration(100, false, 1, 1), 100, "Negative durations unchanged");
        checks += ModIdentityChecks.Run();
        ServerChecks();
        checks += StorageChecks.Run();
        checks += SettingsChecks.Run();
        checks += PointSettingsChecks.Run();
        checks += UniqueSettingsChecks.Run();
        checks += WebChecks.Run();
        checks += PrestigeChecks.Run();
        checks += PocketChecks.Run();
        checks += MenuChecks.Run();
        checks += RaidSummaryChecks.Run();
        checks += LoginChecks.Run();
        checks += RaidChecks.Run();
        checks += IntegrationChecks.Run();
        checks += WeaponDetectionChecks.Run();
        checks += WeaponAssignmentsChecks.Run();
        checks += DeletedDataChecks.Run();
        checks += SkillsExportChecks.Run();
        Console.WriteLine($"Passed {checks} rules, settings, administrator page, prestige, persistence, login, raid lifecycle, pocket safety and menu interaction checks.");
    }

    private static void ServerChecks()
    {
        var directory = PerkStorage.DataDirectory(AppContext.BaseDirectory);
        Directory.CreateDirectory(directory);
        // Clear this fixture's previous versions too, so storage migration cannot
        // re-import stale synthetic progress left by an earlier test build.
        foreach (var fixtureDirectory in new[] { directory,
            Path.Combine(AppContext.BaseDirectory, "user", "mods", "TraktorPerks", "data"),
            Path.Combine(AppContext.BaseDirectory, "user", "mods", "WintersPerks", "data") })
        foreach (var id in new[] { Profile, Other })
            foreach (var suffix in new[] { ".json", ".json.bak", ".json.tmp", ".json.pocket-pending" })
            {
                string path = Path.Combine(fixtureDirectory, id + suffix);
                if (File.Exists(path)) File.Delete(path);
            }
        var saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
        MongoId session = Profile, other = Other;
        var pmc = new PmcData { Info = new() { Level = 20, PrestigeLevel = 1 }, Quests = [] };
        var profiles = new ConcurrentDictionary<MongoId, SptProfile>();
        profiles[session] = new() { CharacterData = new() { PmcData = pmc } };
        profiles[other] = new() { CharacterData = new() { PmcData = new() { Info = new() { Level = 1, PrestigeLevel = 0 }, Quests = [] } } };
        typeof(SaveServer).GetField("profiles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(saves, profiles);
        var service = new PerkService(saves);
        var view = service.Process(session);
        Check(view.Ok && view.Budget == 40 && view.SlotCount == 1, "Server derives level and prestige");
        var draft = Copy(view.State); draft.Slots[0] = (int)Perk.Damage; draft.Points[0] = 5;
        var result = service.Process(session, draft, true);
        Check(result.Ok && result.State.Points[0] == 5, "Server persists loadout");
        Check(!service.Process(session, draft, true).Ok, "Server rejects stale write");
        Check(new PerkService(saves).Process(session).State.Points[0] == 5, "Loadout survives service reload");
        Check(service.Process(other).State.Points[0] == 0, "Profile saves isolated");
        var raid = RaidSession.For(session);
        long first = raid.Begin(); long second = raid.Begin(); raid.Finish(first);
        Check(raid.Active, "Old raid completion cannot unlock new raid editing");
        draft = Copy(result.State); draft.Points[0] = 0;
        Check(!service.Process(session, draft, true).Ok, "Server rejects raid save");
        Check(service.Process(session).State.Points[0] == 5, "Rejected raid write preserves saved loadout");
        raid.Finish(second);
        Check(service.Process(session, draft, true).Ok, "Editing resumes after raid");
        pmc.Quests.Add(new() { QId = Rules.QuestIds[2], StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Started });
        Check(service.Process(session).SlotCount == 1, "Started quest insufficient for unlock");
        pmc.Quests[0].Status = QuestStatusEnum.Success;
        Check(service.Process(session).SlotCount == 2, "Turned-in quest grants slot");
        pmc.Quests.Add(new() { QId = Rules.Catalog[(int)Perk.Mtf].QuestId, StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
        view = service.Process(session);
        Check(view.Budget == 55 && Rules.Bonus(view.State) == 15, "Unique quest adds permanent unscaled bonus");
        Check(service.Process(session).Budget == 55, "Repeated refresh cannot award twice");
        pmc.Info.PrestigeLevel = 2;
        Check(service.Process(session).Budget == 75, "Prestige scales level points only");
        pmc.Quests.Clear();
        Check(service.Process(session).Budget == 75 && service.Process(session).SlotCount == 2, "Earned progress persists after quest reset");
        view = service.Process(session); draft = Copy(view.State);
        draft.Points[0] = 10; draft.Slots[0] = (int)Perk.Mtf;
        Check(service.Process(session, draft, true).Ok, "Unlocked fixed perk and free redistribution accepted");
        string statePath = Path.Combine(directory, Profile + ".json");
        Check(File.Exists(statePath + ".bak"), "Previous save retained as backup");
        File.WriteAllText(statePath, "broken JSON");
        Check(!service.Process(session).Ok && File.ReadAllText(statePath) == "broken JSON", "Corrupt state fails closed without overwriting");
        File.Copy(statePath + ".bak", statePath, true);
    }
}
