using System.Text.Json;
using TraktorPerks;

namespace TraktorPerks.Server;

// Explicit template assignments take precedence over names, clone donors, Aishi's
// general UNTAR rule and the groups supplied by an older Skills Extended config.
public static class WeaponAssignments
{
    private sealed class Assignments
    {
        public string[] UntarOnly { get; set; }=[];
        public string[] RuafOnly { get; set; }=[];
    }
    private static readonly Lazy<Dictionary<string,bool>> Groups=new(()=> {
        using var stream=typeof(WeaponAssignments).Assembly.GetManifestResourceStream("TraktorPerks.WeaponDefaults.json")
            ?? throw new InvalidOperationException("Built-in weapon assignments are missing.");
        var defaults=JsonSerializer.Deserialize<Assignments>(stream)!;
        var result=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in defaults.UntarOnly) result.Add(id,true);
        foreach (string id in defaults.RuafOnly) result.Add(id,false);
        return result;
    });
    public static bool AssignedTo(string id,bool nato) => id!=null && Groups.Value.TryGetValue(id,out bool group) && group==nato;
    public static bool Allowed(string id,bool nato) => id!=null && (!Groups.Value.TryGetValue(id,out bool group) || group==nato);
    public static IEnumerable<string> Reassign(IEnumerable<string> selected,IEnumerable<string> other,bool nato) =>
        selected.Where(id=>Allowed(id,nato)).Concat(other.Where(id=>AssignedTo(id,nato)));
    public static void Normalize(PerkSettings settings)
    {
        var nato=settings.UntarWeapons; var eastern=settings.EfreitorWeapons;
        // Null retains automatic mode. Explicit lists move existing selections to their
        // assigned group; two empty manual lists remain empty rather than enabling perks.
        if (nato!=null) settings.UntarWeapons=Reassign(nato,eastern ?? [],true).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        if (eastern!=null) settings.EfreitorWeapons=Reassign(eastern,nato ?? [],false).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
    }
}
