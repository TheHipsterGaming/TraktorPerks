using System.Security.Cryptography;
using System.Text;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils.Cloners;

namespace TraktorPerks.Server;

// Run at the end of preload: SVM creates custom pockets at Preload+5 and other
// preload mods may then change their dimensions/filters. Profiles load at SaveCallbacks.
// Never add templates during PostLoad or a profile request.
[Injectable(InjectionType.Singleton, OnLoadOrder.GameCallbacks - 1)]
public sealed class PocketVariants(TemplateTable templates, ICloner cloner) : IOnLoad
{
    private readonly Dictionary<MongoId, MongoId> expanded = [];
    private readonly Dictionary<MongoId, MongoId> originals = [];
    private bool ready;

    public Task OnLoadAsync(CancellationToken cancellationToken = default)
    {
        RegisterTemplates();
        return Task.CompletedTask;
    }

    public void RegisterTemplates()
    {
        if (ready) return;
        foreach (var source in templates.Items.Values.ToArray())
        {
            var grids = source.Properties?.Grids?.ToArray();
            if (source.Type != "Item" || grids == null ||
                grids.Count(g => g.Name == "pocket2") != 1 ||
                grids.Count(g => g.Name == "pocket3") != 1 ||
                grids.Any(g => g.Properties?.CellsH is not > 0 || g.Properties.CellsV is not > 0))
                continue;

            MongoId variantId = Id("pockets:" + source.Id);
            if (templates.Items.ContainsKey(variantId))
                throw new InvalidOperationException("Traktor Perks pocket template ID collision: " + variantId);
            var variant = cloner.Clone(source)!;
            variant.Id = variantId;
            var clonedGrids = variant.Properties!.Grids!.ToArray();
            foreach (var grid in clonedGrids)
            {
                grid.Parent = variantId.ToString();
                grid.Id = Id("grid:" + variantId + ":" + grid.Name).ToString();
                if (grid.Name is "pocket2" or "pocket3") grid.Properties!.CellsH += 1;
            }
            variant.Properties.Grids = clonedGrids;
            // Special slots must keep their names/filters but belong to this cloned template.
            if (variant.Properties.Slots != null)
                foreach (var slot in variant.Properties.Slots)
                {
                    slot.Parent = variantId;
                    slot.Id = Id("slot:" + variantId + ":" + slot.Name);
                }
            templates.Items.Add(variantId, variant);
            expanded.Add(source.Id, variantId);
            originals.Add(variantId, source.Id);
        }
        ready = true;
    }

    // This immutable legacy seed is part of saved item identity, not the mod's branding.
    // Renaming it would invalidate expanded pockets already stored in player profiles.
    private static MongoId Id(string value) => new(
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("WintersPerks/v2/" + value)))[..24].ToLowerInvariant());

    internal static Item? Pocket(PmcData pmc)
    {
        var inventory = pmc.Inventory;
        if (inventory?.Equipment == null || inventory.Items == null) return null;
        var matches = inventory.Items.Where(i => i.SlotId == "Pockets" &&
            i.ParentId == inventory.Equipment.Value.ToString()).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public bool IsExpanded(PmcData pmc) => Pocket(pmc) is { } pocket && originals.ContainsKey(pocket.Template);

    public string ValidateChange(PmcData pmc, bool enabled, bool restoringProfile = false)
    {
        if (!ready) return "Pocket templates are not ready. Restart the backend before changing Simp.";
        var pocket = Pocket(pmc);
        if (pocket == null) return "Unable to identify your equipped pockets. Simp has not been changed.";
        bool current = originals.ContainsKey(pocket.Template);
        if (current == enabled) return "";
        if (!current && !expanded.ContainsKey(pocket.Template))
            return $"Pocket layout {pocket.Template} was not registered at startup. Update Traktor Perks on the backend, restart it, then relaunch the game.";
        // A saved, already-equipped perk may be restored before delivering the profile.
        // Widening its known base preserves contents. Interactive changes and all shrinking still require empty pockets.
        if (!(restoringProfile && enabled) && pmc.Inventory!.Items!.Any(i => i.ParentId == pocket.Id.ToString()))
            return "Empty all pockets, including special slots, before equipping or removing Simp. A relog is required afterward.";
        return "";
    }

    // Caller must hold the profile/loadout lock, persist the profile and require a relog.
    // The existing item ID, other fields and every inventory child are preserved.
    public bool ApplyChange(PmcData pmc, bool enabled, bool restoringProfile = false)
    {
        string error = ValidateChange(pmc, enabled, restoringProfile);
        if (error.Length != 0) throw new InvalidOperationException(error);
        var pocket = Pocket(pmc)!;
        if (originals.TryGetValue(pocket.Template, out var original))
        {
            if (enabled) return false;
            pocket.Template = original;
        }
        else
        {
            if (!enabled) return false;
            pocket.Template = expanded[pocket.Template];
        }
        return true;
    }
}
