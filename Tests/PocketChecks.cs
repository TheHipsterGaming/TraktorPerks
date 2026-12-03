using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Services.Modding.Custom;
using System.Reflection;
using System.Text.Json;
using TraktorPerks;
using TraktorPerks.Server;
using Path = System.IO.Path;

internal static class PocketChecks
{
    internal static TemplateTable Table(MongoId id, TemplateItem item) => new() {
        Items = new() { [id] = item }, Character = [], CustomisationStorage = [], Prestige = null!,
        Quests = [], RepeatableQuests = null!, Handbook = null!, Customization = [], Dialogue = null!,
        Profiles = [], Prices = [], DefaultEquipmentPresets = [], Achievements = [], CustomAchievements = [], LocationServices = null!
    };
    private sealed class CopyTemplates : ICloner
    {
        public T Clone<T>(T input)
        {
            if (input is not TemplateItem item) throw new NotSupportedException();
            return (T)(object)(item with { Properties = item.Properties! with {
                Grids = item.Properties!.Grids!.Select(g => g with { Properties = g.Properties! with { } }).ToArray(),
                Slots = item.Properties.Slots?.Select(s => s with { Properties = s.Properties == null ? null : s.Properties with { } }).ToArray()
            } });
        }
    }

    public static int Run()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        int registrationOrder = typeof(PocketVariants).GetCustomAttribute<Injectable>()!.TypePriority;
        Check(registrationOrder > OnLoadOrder.Preload + 1000 && registrationOrder < OnLoadOrder.GameCallbacks,
            "Pocket variants register after SVM preload callbacks and before game/profile callbacks");
        MongoId original = "627a4e6b255f7527fb05a0f6", equipment = "111111111111111111111111",
            pocketId = "222222222222222222222222", childId = "333333333333333333333333";
        var source = new TemplateItem { Id = original, Type = "Item", Name = "Pockets", Properties = new() {
            Grids = Enumerable.Range(1, 4).Select(n => new Grid { Name = "pocket" + n,
                Id = n.ToString(), Parent = original.ToString(), Properties = new() { CellsH = 1, CellsV = n == 2 ? 2 : 1 } }).ToArray()
        } };
        var table = Table(original, source);
        checks += CheckModdedStartup(source, equipment, pocketId, registrationOrder);
        var lateTable = Table(original, new CopyTemplates().Clone(source));
        var lateIntegrity = new DatabaseIntegrityService(lateTable);
        lateIntegrity.TakeItemSnapshot();
        new PocketVariants(lateTable, new CopyTemplates()).OnLoadAsync().GetAwaiter().GetResult();
        bool lateRejected = false;
        try { lateIntegrity.OnLoadAsync(CancellationToken.None).GetAwaiter().GetResult(); }
        catch (Exception error) when (error.Message.Contains("added to the database after profiles loaded", StringComparison.OrdinalIgnoreCase))
        { lateRejected = true; }
        Check(lateRejected, "Native integrity guard reproduces rejection of the old late-registration sequence");
        var service = new PocketVariants(table, new CopyTemplates());
        service.OnLoadAsync().GetAwaiter().GetResult();
        var integrity = new DatabaseIntegrityService(table);
        integrity.TakeItemSnapshot();
        integrity.OnLoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        Check(table.Items.Count == 2, "Registered templates pass native SPT startup integrity check");
        var variant = table.Items.Values.Single(i => i.Id != original);
        Check(variant.Id.ToString() == "eda07f3245261585f274743d",
            "Traktor rename preserves the pocket template ID stored by existing profiles");
        var grids = variant.Properties!.Grids!.ToArray();
        Check(table.Items.Count == 2, "One pocket variant registered");
        Check(grids[1].Properties!.CellsH == 2 && grids[2].Properties!.CellsH == 2, "Pocket two and three widened");
        Check(grids[0].Properties!.CellsH == 1 && grids[3].Properties!.CellsH == 1 && grids[1].Properties!.CellsV == 2,
            "Other dimensions preserved");
        Check(source.Properties.Grids!.All(g => g.Properties!.CellsH == 1), "Original template unchanged");
        Check(grids.All(g => g.Parent == variant.Id.ToString()), "Cloned grid parents updated");
        service.RegisterTemplates();
        service.OnLoadAsync().GetAwaiter().GetResult();
        integrity.EnsureNoItemsAddedSinceProfilesLoaded();
        Check(table.Items.Count == 2, "Template registration idempotent");
        var pocket = new Item { Id = pocketId, Template = original, ParentId = equipment.ToString(), SlotId = "Pockets" };
        var pmc = new PmcData { Inventory = new() { Equipment = equipment, Items = [pocket] } };
        Check(service.ValidateChange(pmc, true) == "", "Empty pocket expansion permitted");
        Check(service.ApplyChange(pmc, true) && pocket.Template == variant.Id && pocket.Id == pocketId,
            "Expansion preserves inventory item identity");
        Check(service.IsExpanded(pmc) && !service.ApplyChange(pmc, true), "Expansion cannot stack");
        var child = new Item { Id = childId, Template = original, ParentId = pocketId.ToString(), SlotId = "pocket2" };
        pmc.Inventory.Items.Add(child);
        Check(service.ValidateChange(pmc, false) != "", "Occupied pocket shrink blocked");
        try { service.ApplyChange(pmc, false); throw new Exception("Occupied pocket mutation permitted"); }
        catch (InvalidOperationException) { checks++; }
        Check(pocket.Template == variant.Id && pmc.Inventory.Items.Contains(child), "Rejected shrink preserves all items");
        pmc.Inventory.Items.Remove(child);
        Check(service.ApplyChange(pmc, false) && pocket.Template == original, "Original template restored");
        child.SlotId = "SpecialSlot1"; pmc.Inventory.Items.Add(child);
        Check(service.ValidateChange(pmc, true) != "", "Special-slot occupancy also blocks changes");
        pmc.Inventory.Items.Remove(child);
        pocket.Template = "444444444444444444444444";
        Check(service.ValidateChange(pmc, true) != "", "Unknown pocket template refused");
        Check(!service.ApplyChange(pmc, false), "Unequipped unsupported pockets left alone");
        pocket.Template = original;
        pmc.Inventory.Items.Add(pocket with { Id = childId });
        Check(service.ValidateChange(pmc, true) != "", "Ambiguous equipped pockets refused");
        Check(service.ValidateChange(new PmcData(), true) != "", "Missing inventory handled safely");
        var another = Table(original, new CopyTemplates().Clone(source));
        new PocketVariants(another, new CopyTemplates()).RegisterTemplates();
        Check(another.Items.Keys.Any(id => id == variant.Id), "Stable variant IDs across backend restarts");
        var nativeTable = Table(original, new CopyTemplates().Clone(source));
        new PocketVariants(nativeTable, new FastCloner()).RegisterTemplates();
        Check(nativeTable.Items[original].Properties!.Grids!.All(g => g.Properties!.CellsH == 1),
            "Installed backend cloner preserves original pocket dimensions");
        pmc.Inventory.Items.RemoveAt(1);
        var savedState = PerkState.Create(equipment.ToString());
        savedState.Rewards[(int)Perk.Simp - Rules.GenericCount] = true;
        savedState.Slots[0] = (int)Perk.Simp;
        savedState.Points[0] = 49; // Valid under an increased cap at the time the transaction began.
        var recovery = new PocketCommit(service);
        string directory = Path.Combine(AppContext.BaseDirectory, "pocket-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string file = Path.Combine(directory, equipment + ".json");
        try
        {
            try { recovery.Execute(file, savedState, pmc, () => throw new IOException("Simulated profile save failure"));
                throw new Exception("Save failure swallowed"); }
            catch (IOException) { checks++; }
            Check(File.Exists(PocketCommit.PendingPath(file)) && !File.Exists(file), "Write-ahead intent survives failed profile save");
            int profileSaves = 0;
            var recovered = recovery.Recover(file, equipment.ToString(), pmc, () => profileSaves++);
            Check(recovered!.Slots[0] == (int)Perk.Simp && profileSaves == 1, "Interrupted change replayed");
            Check(recovered.Points[0] == 49, "Pending pocket recovery accepts allocations above the original default cap");
            Check(File.Exists(file) && !File.Exists(PocketCommit.PendingPath(file)), "Replay finalizes state and removes intent");
            Check(service.IsExpanded(pmc), "Recovered profile has matching expanded pockets");
            Check(recovery.Recover(file, equipment.ToString(), pmc, () => profileSaves++) == null && profileSaves == 1,
                "Completed transaction never replayed twice");
            savedState.Slots[0] = -1;
            try { recovery.Execute(file, savedState, pmc, () => throw new IOException("Interrupted shrink")); }
            catch (IOException) { checks++; }
            pocket.Template = variant.Id; // Simulate reopening the last successfully saved profile.
            child.SlotId = "pocket2"; pmc.Inventory.Items.Add(child);
            try { recovery.Recover(file, equipment.ToString(), pmc, () => profileSaves++);
                throw new Exception("Recovery shrank occupied pockets"); }
            catch (InvalidOperationException) { checks++; }
            Check(File.Exists(PocketCommit.PendingPath(file)) && pmc.Inventory.Items.Contains(child) && service.IsExpanded(pmc),
                "Recovery preserves occupied pockets and its pending intent");
            pmc.Inventory.Items.Remove(child);
            recovery.Recover(file, equipment.ToString(), pmc, () => profileSaves++);
            Check(!service.IsExpanded(pmc), "Pending shrink finishes after pockets emptied");
            savedState.Profile = childId.ToString();
            File.WriteAllText(PocketCommit.PendingPath(file), JsonSerializer.Serialize(savedState));
            try { recovery.Recover(file, equipment.ToString(), pmc, () => profileSaves++);
                throw new Exception("Foreign-profile recovery accepted"); }
            catch (InvalidDataException) { checks++; }
            Check(!service.IsExpanded(pmc), "Invalid recovery file cannot change inventory");
        }
        finally
        {
            foreach (string temporary in Directory.GetFiles(directory)) File.Delete(temporary);
            Directory.Delete(directory);
        }
        return checks;
    }

    private static int CheckModdedStartup(TemplateItem source, MongoId equipment, MongoId pocketId, int registrationOrder)
    {
        int checks = 0;
        void Check(bool good, string description) { if (!good) throw new Exception(description); checks++; }
        MongoId customId = "a8edfb0bce53d103d3f62b9b";
        var table = Table(source.Id, new FastCloner().Clone(source)!);
        var service = new PocketVariants(table, new FastCloner());
        var callbacks = new List<(int Order, Action Run)> {
            (OnLoadOrder.Preload + 5, () => {
                // SVM's installed preload creates this separate PMC template from standard special-slot pockets.
                var custom = new FastCloner().Clone(table.Items[source.Id])!;
                custom.Id = customId;
                custom.Properties!.Slots = Enumerable.Range(1, 3).Select(i => new Slot {
                    Name = "SpecialSlot" + i, Id = new MongoId(), Parent = customId, Properties = new() }).ToArray();
                table.Items.Add(customId, custom);
            }),
            (OnLoadOrder.Preload + 1000, () => {
                // Preserve the installed SVM preset's 1x2 layout, rather than copying the vanilla 1x1 shape.
                foreach (var grid in table.Items[customId].Properties!.Grids!) {
                    grid.Properties!.CellsH = 1; grid.Properties.CellsV = 2;
                }
            }),
            (registrationOrder, () => service.OnLoadAsync().GetAwaiter().GetResult())
        };
        foreach (var callback in callbacks.OrderBy(c => c.Order)) callback.Run();
        var guard = new DatabaseIntegrityService(table);
        guard.TakeItemSnapshot();
        var pocket = new Item { Id = pocketId, Template = customId, ParentId = equipment.ToString(), SlotId = "Pockets" };
        var pmc = new PmcData { Inventory = new() { Equipment = equipment, Items = [pocket] } };
        Check(service.ValidateChange(pmc, true) == "", "SVM pocket template is supported after ordered preload");
        Check(service.ApplyChange(pmc, true), "SVM pocket expansion applies");
        var expanded = table.Items[pocket.Template];
        var grids = expanded.Properties!.Grids!.ToArray();
        Check(grids[1].Properties!.CellsH == 2 && grids[2].Properties!.CellsH == 2,
            "SVM second and third pockets each gain exactly one column");
        Check(grids.All(g => g.Properties!.CellsV == 2) && grids[0].Properties!.CellsH == 1 && grids[3].Properties!.CellsH == 1,
            "SVM heights and other pocket widths preserved");
        Check(table.Items[customId].Properties!.Grids!.All(g => g.Properties!.CellsH == 1), "Shared SVM template remains unchanged");
        Check(expanded.Properties.Slots!.Count() == 3 && expanded.Properties.Slots.All(s => s.Parent == pocket.Template),
            "Special slots retained with correct cloned parents");
        Check(table.Items[customId].Properties!.Slots!.All(s => s.Parent == customId), "Source special-slot parents remain unchanged");
        Check(service.ApplyChange(pmc, false) && pocket.Template == customId, "Unequipping restores exact SVM template");
        int before = table.Items.Count;
        service.OnLoadAsync().GetAwaiter().GetResult();
        guard.OnLoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        Check(table.Items.Count == before, "Profile operations never add templates after native database snapshot");
        return checks;
    }
}
