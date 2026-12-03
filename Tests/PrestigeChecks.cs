using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils.Cloners;
using TraktorPerks;
using TraktorPerks.Server;

internal static class PrestigeChecks
{
    private static PmcData pmc = null!;
    private sealed class UnusedCloner : ICloner { public T Clone<T>(T value) => throw new NotSupportedException(); }
    [HarmonyPriority(Priority.Last)]
    private static bool ResetQuests(ref Task __result)
    {
        pmc.Info!.PrestigeLevel++; pmc.Info.Level = 1; pmc.Quests!.Clear();
        __result = Task.CompletedTask;
        return false;
    }
    public static int Run()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        string root = Path.Combine(Path.GetTempPath(), "TraktorPerks-prestige-" + Guid.NewGuid().ToString("N"));
        string profileId = "eeeeeeeeeeeeeeeeeeeeeeee";
        string file = PerkStorage.StateFile(AppContext.BaseDirectory, profileId);
        var production = new Harmony("com.traktor.perks.tests.prestige-capture");
        var fixture = new Harmony("com.traktor.perks.tests.prestige-reset");
        var native = typeof(PrestigeController).GetMethod(nameof(PrestigeController.ObtainPrestige))!;
        try
        {
            var store = PerkSettingsStore.Open(Path.Combine(root, "config.json"));
            var saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
            pmc = new() { Info = new() { Level = 50, PrestigeLevel = 0 }, Quests = [] };
            var profiles = new ConcurrentDictionary<MongoId, SptProfile>();
            MongoId session = profileId;
            profiles[session] = new() { CharacterData = new() { PmcData = pmc } };
            typeof(SaveServer).GetField("profiles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(saves, profiles);
            var pockets = new PocketVariants(PocketChecks.Table("111111111111111111111111", new() { Type = "Other" }), new UnusedCloner());
            pockets.RegisterTemplates();
            var service = new PerkService(saves, pockets: pockets, settingsStore: store);
            Check(service.Process(session).Ok, "Prestige fixture profile initialized");
            var coordinator = new PocketProfileCoordinator(service, saves, pockets);
            coordinator.Install(production);
            fixture.Patch(native, prefix: new HarmonyMethod(typeof(PrestigeChecks), nameof(ResetQuests)));
            var controller = RuntimeHelpers.GetUninitializedObject(typeof(PrestigeController));
            void CompleteQuests()
            {
                pmc.Quests!.Add(new() { QId = Rules.QuestIds[0], StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
                pmc.Quests.Add(new() { QId = Rules.Catalog[(int)Perk.Efreitor].QuestId, StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
            }
            CompleteQuests(); // Deliberately no intervening perk poll.
            ((Task)native.Invoke(controller, [session, null])!).GetAwaiter().GetResult();
            var kept = service.Process(session);
            Check(kept.Ok && kept.SlotCount == 2 && Rules.CanEquip(kept.State, (int)Perk.Efreitor) && Rules.Bonus(kept.State) == 5,
                "Native prestige hook records last-moment quests before the reset");
            var settings = store.Read().Settings; settings.PersistPerkSlotsOnPrestige = false; settings.PersistQuestPerksOnPrestige = false;
            store.Save(settings, store.Read().Revision);
            CompleteQuests();
            ((Task)native.Invoke(controller, [session, null])!).GetAwaiter().GetResult();
            var reset = service.Process(session);
            Check(reset.Ok && reset.SlotCount == 1 && !Rules.CanEquip(reset.State, (int)Perk.Efreitor) && Rules.Bonus(reset.State) == 5,
                "Same native prestige path resets access when unchecked while keeping permanent rewards");
        }
        finally
        {
            production.UnpatchSelf(); fixture.UnpatchSelf();
            // Install with a disposable coordinator in the next fixture; avoid retaining test profile references.
            typeof(PocketProfileCoordinator).GetField("Current", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            if (Directory.Exists(root)) Directory.Delete(root, true);
            foreach (string suffix in new[] { "", ".bak", ".tmp", ".pocket-pending" })
                if (File.Exists(file + suffix)) File.Delete(file + suffix);
        }
        return checks;
    }
}
