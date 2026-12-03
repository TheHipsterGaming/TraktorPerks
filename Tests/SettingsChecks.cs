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

internal static class SettingsChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        string temporary = Path.Combine(Path.GetTempPath(), "TraktorPerks-settings-" + Guid.NewGuid().ToString("N"));
        string configFile = Path.Combine(temporary, "config.json");
        string profileId = "dddddddddddddddddddddddd";
        string stateFile = PerkStorage.StateFile(AppContext.BaseDirectory, profileId);
        try
        {
            var store = PerkSettingsStore.Open(configFile);
            Check((store.Read().Settings.PersistPerkSlotsOnPrestige && store.Read().Settings.PersistQuestPerksOnPrestige) && store.Read().Settings.Caps[0] == 35,
                "Missing settings preserve existing caps and prestige behavior");
            var draft = store.Read().Settings;
            draft.Caps[0] = 80;
            Check(store.Read().Settings.Caps[0] == 35, "Settings snapshots cannot mutate shared runtime state");
            var changed = store.Save(draft, 0);
            Check(changed.Revision == 1 && PerkSettingsStore.Open(configFile).Read().Settings.Caps[0] == 80,
                "Admin settings apply and survive reload");
            changed.Settings.Caps[0] = 1;
            Check(store.Read().Settings.Caps[0] == 80, "Save results cannot mutate the accepted settings");
            bool stale = false;
            try { store.Save(new(), 0); } catch (InvalidOperationException) { stale = true; }
            Check(stale && store.Read().Settings.Caps[0] == 80, "Stale settings pages cannot overwrite another administrator");
            foreach (var invalid in new[] {
                new PerkSettings { Caps = [] }, new PerkSettings { Caps = new int[14] },
                new PerkSettings { Caps = Enumerable.Repeat(10001,14).ToArray() } })
            {
                bool rejected = false;
                try { store.Save(invalid, 1); } catch (InvalidOperationException) { rejected = true; }
                Check(rejected && store.Read().Revision == 1 && store.Read().Settings.Caps[0] == 80,
                    "Invalid settings do not mutate disk or runtime state");
            }
            foreach (var perk in new[] { Perk.Damage, Perk.Metabolism, Perk.Recoil })
            {
                var invalid = store.Read().Settings; invalid.Caps[(int)perk] = 101;
                Check(invalid.Validate().Length != 0, "Reduction caps cannot turn reductions into inverted effects");
            }
            var state = PerkState.Create(profileId);
            state.Points[(int)Perk.Healing] = 9; state.Points[(int)Perk.Stamina] = 12;
            var lower = new PerkSettings(); lower.Caps[(int)Perk.Healing] = 4;
            Rules.Reconcile(state, profileId, 500, [], lower);
            Check(state.Points[(int)Perk.Healing] == 3 && state.Points[(int)Perk.Stamina] == 12 && Rules.Spent(state) == 18,
                "Lower caps refund only excess weighted upgrades and preserve other allocations");
            state.Rewards[0] = true; state.QuestUnlocks = null;
            Rules.Reconcile(state, profileId, 500, [], prestige: 3);
            Check(Rules.CanEquip(state, (int)Perk.Efreitor) && state.LastPrestige == 3,
                "Existing saves migrate quest access without losing earned perks");

            var saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
            MongoId session = profileId;
            var pmc = new PmcData { Info = new() { Level = 200, PrestigeLevel = 0 }, Quests = [] };
            var profiles = new ConcurrentDictionary<MongoId, SptProfile>();
            profiles[session] = new() { CharacterData = new() { PmcData = pmc } };
            typeof(SaveServer).GetField("profiles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(saves, profiles);
            var service = new PerkService(saves, settingsStore: store);
            var view = service.Process(session);
            Check(view.Ok && view.Settings.Caps[0] == 80 && view.SettingsRevision == 1, "Server publishes authoritative caps to clients");
            pmc.Quests.Add(new() { QId = Rules.QuestIds[0], StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
            pmc.Quests.Add(new() { QId = Rules.Catalog[(int)Perk.Efreitor].QuestId, StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
            view = service.Process(session);
            var loadout = JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(view.State))!;
            loadout.Slots[0] = (int)Perk.Damage; loadout.Slots[1] = (int)Perk.Efreitor;
            loadout.Points[0] = 49;
            view = service.Process(session, loadout, true);
            Check(view.Ok && Math.Abs(view.Effects[0] - .50f) < .00001f, "Server accepts and applies allocations above the original cap");
            var settings = store.Read().Settings; settings.Caps[0] = 20;
            store.Save(settings, store.Read().Revision);
            var reduced = service.Process(session);
            Check(reduced.Ok && reduced.State.Points[0] == 19 && reduced.State.Revision > view.State.Revision,
                "Live cap reduction clamps saved upgrades and advances their revision");
            Check(!service.Process(session, loadout, true).Ok, "Old loadout cannot reintroduce points above a reduced cap");
            settings.PersistPerkSlotsOnPrestige = false; settings.PersistQuestPerksOnPrestige = false;
            store.Save(settings, store.Read().Revision);
            Check(service.Process(session).SlotCount == 2, "Unchecking persistence does not erase current-prestige progress");
            pmc.Quests.Clear(); pmc.Info.PrestigeLevel = 1; pmc.Info.Level = 1;
            var reset = service.Process(session);
            Check(reset.Ok && reset.SlotCount == 1 && !Rules.CanEquip(reset.State, (int)Perk.Efreitor) && reset.State.Slots[1] == -1,
                "Prestige with persistence off relocks extra slots and unequips quest perks");
            Check(Rules.Bonus(reset.State) == 5 && reset.Budget == 7, "Prestige keeps permanent quest bonus points without scaling them");
            Check(service.Process(session).State.LastPrestige == 1, "Repeated refresh does not repeat the prestige reset");
            pmc.Quests.Add(new() { QId = Rules.QuestIds[0], StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
            pmc.Quests.Add(new() { QId = Rules.Catalog[(int)Perk.Efreitor].QuestId, StartTime = 0, StatusTimers = new(), Status = QuestStatusEnum.Success });
            var reearned = service.Process(session);
            Check(reearned.Ok && reearned.SlotCount == 2 && Rules.CanEquip(reearned.State, (int)Perk.Efreitor) && Rules.Bonus(reearned.State) == 5,
                "Repeating quests unlocks access again without duplicating bonus point rewards");
            settings.PersistPerkSlotsOnPrestige = true; settings.PersistQuestPerksOnPrestige = true;
            store.Save(settings, store.Read().Revision);
            pmc.Quests.Clear(); pmc.Info.PrestigeLevel = 2;
            var kept = service.Process(session);
            Check(kept.Ok && kept.SlotCount == 2 && Rules.CanEquip(kept.State, (int)Perk.Efreitor),
                "Checked persistence keeps both slots and quest perks after prestige");
            Check(new PerkService(saves, settingsStore: PerkSettingsStore.Open(configFile)).Process(session).SlotCount == 2,
                "Prestige tracking and settings survive service reload");
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, true);
            foreach (string suffix in new[] { "", ".bak", ".tmp", ".pocket-pending" })
                if (File.Exists(stateFile + suffix)) File.Delete(stateFile + suffix);
        }
        return checks;
    }
}
