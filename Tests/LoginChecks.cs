using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils.Cloners;
using TraktorPerks;
using TraktorPerks.Server;
using Path = System.IO.Path;

internal static class LoginChecks
{
    private static readonly MongoId Session = "333333333333333333333333", BasePocket = "a8edfb0bce53d103d3f62b9b";
    private static SaveServer saves = null!;
    private static PmcData pmc = null!;
    private static int profileWrites;
    private static bool failPrestige;

    // Reproduce the installed SVM prefix: GetPrestige resets PMC pockets, despite being a read.
    // The real native method is patched and invoked; this fixture replaces only its SVM dependencies.
    private static bool NormalizePockets(MongoId __0, ref Prestige __result)
    {
        if (__0 != Session) return true;
        pmc.Inventory!.Items!.Single(i => i.SlotId == "Pockets").Template = BasePocket;
        if (failPrestige) throw new InvalidOperationException("Simulated prestige query failure");
        __result = null!;
        return false;
    }
    private static bool SaveSyntheticProfile(SaveServer __instance, ref Task<long> __result)
    {
        if (!ReferenceEquals(__instance, saves)) return true;
        profileWrites++;
        __result = Task.FromResult(0L);
        return false;
    }
    private static bool CloneForDelivery(MongoId __0, ref List<PmcData> __result)
    {
        if (__0 != Session) return true;
        __result = [new FastCloner().Clone(pmc)!];
        return false;
    }

    public static int Run()
    {
        int checks = 0;
        void Check(bool good, string description) { if (!good) throw new Exception(description); checks++; }
        var fixture = new Harmony("com.traktor.perks.tests.svm-login");
        var production = new Harmony("com.traktor.perks.tests.production-login");
        var prestige = typeof(PrestigeController).GetMethod(nameof(PrestigeController.GetPrestige))!;
        var profile = typeof(ProfileHelper).GetMethod(nameof(ProfileHelper.GetCompleteProfile))!;
        var prestigeController = RuntimeHelpers.GetUninitializedObject(typeof(PrestigeController));
        var profileHelper = RuntimeHelpers.GetUninitializedObject(typeof(ProfileHelper));
        string directory = PerkStorage.DataDirectory(AppContext.BaseDirectory);
        Directory.CreateDirectory(directory);
        string stateFile = Path.Combine(directory, Session + ".json");
        foreach (string file in Directory.GetFiles(directory, Session + ".json*")) File.Delete(file);
        var template = new TemplateItem { Id = BasePocket, Type = "Item", Properties = new() {
            Grids = Enumerable.Range(1, 4).Select(n => new Grid { Name = "pocket" + n,
                Id = n.ToString(), Parent = BasePocket.ToString(), Properties = new() { CellsH = 1, CellsV = 2 } }).ToArray()
        } };
        var table = PocketChecks.Table(BasePocket, template);
        var pockets = new PocketVariants(table, new FastCloner());
        pockets.OnLoadAsync().GetAwaiter().GetResult();
        MongoId equipment = "aaaaaaaaaaaaaaaaaaaaaaaa", pocketId = "bbbbbbbbbbbbbbbbbbbbbbbb";
        var pocket = new Item { Id = pocketId, Template = BasePocket, SlotId = "Pockets", ParentId = equipment.ToString() };
        pmc = new PmcData { Id = "cccccccccccccccccccccccc", Info = new() { Level = 69, PrestigeLevel = 1 }, Quests = [],
            Inventory = new() { Equipment = equipment, Items = [pocket] } };
        var child = new Item { Id = "dddddddddddddddddddddddd", Template = BasePocket, SlotId = "pocket2", ParentId = pocketId.ToString() };
        pockets.ApplyChange(pmc, true);
        MongoId expanded = pocket.Template;
        var state = PerkState.Create(Session.ToString());
        state.Rewards[(int)Perk.Simp - Rules.GenericCount] = true;
        state.Slots[0] = (int)Perk.Simp;
        File.WriteAllText(stateFile, JsonSerializer.Serialize(state));
        saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
        var profiles = new ConcurrentDictionary<MongoId, SptProfile>();
        profiles[Session] = new() { CharacterData = new() { PmcData = pmc } };
        typeof(SaveServer).GetField("profiles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(saves, profiles);
        var service = new PerkService(saves, pockets: pockets);
        var coordinator = new PocketProfileCoordinator(service, saves, pockets);
        profileWrites = 0; failPrestige = false;
        try
        {
            fixture.Patch(prestige, prefix: new HarmonyMethod(typeof(LoginChecks), nameof(NormalizePockets)));
            fixture.Patch(typeof(SaveServer).GetMethod(nameof(SaveServer.SaveProfileAsync))!,
                prefix: new HarmonyMethod(typeof(LoginChecks), nameof(SaveSyntheticProfile)));
            fixture.Patch(profile, prefix: new HarmonyMethod(typeof(LoginChecks), nameof(CloneForDelivery)) { priority = Priority.Last });
            prestige.Invoke(prestigeController, [Session]);
            Check(pocket.Template == BasePocket, "Reproduced SVM login query reverting the expanded template");
            var early = service.Process(Session);
            Check(!early.Ok && !early.RelogRequired && pocket.Template == BasePocket && profileWrites == 0,
                "Early background poll neither mutates inventory nor starts another quit loop");
            pmc.Inventory.Items.Add(child);
            Check(pockets.ValidateChange(pmc, true) != "", "Interactive expansion still requires empty pockets");
            coordinator.Install(production);
            var delivered = (List<PmcData>)profile.Invoke(profileHelper, [Session])!;
            Check(delivered[0].Inventory!.Items!.Single(i => i.Id == pocketId).Template == expanded,
                "Actual profile-delivery hook restores saved pockets before the client clone");
            Check(pocket.Template == expanded && pmc.Inventory.Items.Contains(child) && delivered[0].Inventory.Items.Any(i => i.Id == child.Id),
                "Login restoration preserves occupied pockets and their contents");
            Check(profileWrites == 1, "Restored profile persisted once during delivery");
            for (int attempt = 0; attempt < 8; attempt++)
            {
                prestige.Invoke(prestigeController, [Session]);
                Check(pocket.Template == expanded, "SVM prestige-info query preserves equipped Simp");
                var accepted = service.Process(Session);
                Check(accepted.Ok && !accepted.RelogRequired, "Repeated launch/query/refresh cycle never requests another relog");
                delivered = (List<PmcData>)profile.Invoke(profileHelper, [Session])!;
                Check(delivered[0].Inventory!.Items!.Single(i => i.Id == pocketId).Template == expanded,
                    "Repeated profile delivery matches accepted pocket state");
            }
            Check(profileWrites == 1, "Read-only login queries do not repeatedly save/resize pockets");
            failPrestige = true;
            try { prestige.Invoke(prestigeController, [Session]); throw new Exception("Expected simulated prestige exception"); }
            catch (TargetInvocationException e) when (e.InnerException?.Message == "Simulated prestige query failure") { checks++; }
            failPrestige = false;
            Check(pocket.Template == expanded, "Exception path restores expanded template");
            Check(Task.Run(() => {
                object gate = RaidSession.For(Session);
                if (!Monitor.TryEnter(gate, 500)) return false;
                Monitor.Exit(gate); return true;
            }).GetAwaiter().GetResult(), "Exception path releases profile lock for other requests");
            pocket.Template = BasePocket;
            File.WriteAllText(PocketCommit.PendingPath(stateFile), JsonSerializer.Serialize(state));
            early = service.Process(Session);
            Check(!early.Ok && !early.RelogRequired && File.Exists(PocketCommit.PendingPath(stateFile)), "Pending recovery waits for profile delivery rather than boot polling");
            delivered = (List<PmcData>)profile.Invoke(profileHelper, [Session])!;
            Check(pocket.Template == expanded && !File.Exists(PocketCommit.PendingPath(stateFile)), "Pending expansion recovers before delivering profile");
            Check(service.Process(Session).Ok && !service.Process(Session).RelogRequired, "Recovered launch is immediately usable");
            pmc.Inventory.Items.Remove(child);
            var current = service.Process(Session);
            current.State.Slots[0] = -1;
            var removed = service.Process(Session, current.State, true);
            Check(removed.Ok && removed.RelogRequired && pocket.Template == BasePocket, "Explicit unequip requests one client relaunch");
            prestige.Invoke(prestigeController, [Session]);
            delivered = (List<PmcData>)profile.Invoke(profileHelper, [Session])!;
            Check(delivered[0].Inventory!.Items!.Single(i => i.Id == pocketId).Template == BasePocket,
                "Unequipped perk stays unequipped after the next login");
            Check(service.Process(Session).Ok && !service.Process(Session).RelogRequired, "Unequipped login does not ask for a second restart");
        }
        finally
        {
            production.UnpatchSelf(); fixture.UnpatchSelf();
            foreach (string file in Directory.GetFiles(directory, Session + ".json*")) File.Delete(file);
        }
        return checks;
    }
}
