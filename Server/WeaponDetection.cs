using System.Text.Json;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace TraktorPerks.Server;

public sealed record WeaponSource(string Key, string Name, bool Installed, int Count, int NatoCount, int EasternCount);

// Built once after database loading. Polling clients and rendering the picker never rescan mod files.
internal sealed class WeaponDetection
{
    private sealed class Defaults
    {
        public string[] BaseGame { get; set; } = [];
        public string[] Nato { get; set; } = [];
        public string[] Eastern { get; set; } = [];
    }
    private sealed record Custom(string Donor, string Name);
    private static readonly Lazy<Defaults> BuiltIn = new(() => {
        using var stream = typeof(WeaponDetection).Assembly.GetManifestResourceStream("TraktorPerks.WeaponDefaults.json")
            ?? throw new InvalidOperationException("Built-in weapon defaults are missing.");
        return JsonSerializer.Deserialize<Defaults>(stream)!;
    });
    private static readonly (string Key,string Name)[] Kinds = [
        ("BaseGame","Base Game"), ("WTTContentBackport","WTT Content Backport"), ("WTTArmory","WTT Armory"), ("Aishi","Aishi")
    ];
    private static readonly Regex Western = new(@"\b(colt|fn|hk|heckler|sig|glock|beretta|remington|browning|mossberg|marlin|henry|accuracy international|surgeon|barrett|bofors|iwi|magpul|tavor|ruger|radian|staccato|springfield|knight'?s|knights|tar(a)?n tactical|howa)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Eastern = new(@"\b(kalashnikov|izhmash|izhmeh|izhevsk|molot|tochmash|toz|kmz|zid|ckib|lobaev|orsis|adar|stmarms|simonov|konstantinov|norinco|custom guns|saiga|tkpd|rshg|ussr|ppsh|sks|vss|svd|vpo|mosin|dvl|akm|aks|ak[- ]?\d{2,3}|cz[- ]?75|sv[- ]?98)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private readonly Dictionary<string,HashSet<string>> sources = new(StringComparer.Ordinal);
    private readonly Dictionary<string,Custom> custom = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,int> groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> names = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> valid;
    public WeaponSource[] Sources { get; }
    public string Warning { get; }
    public IReadOnlySet<string> Aishi { get; }

    public WeaponDetection(TemplateTable templates, IReadOnlyDictionary<string,string> roots)
    {
        valid = templates.Items.Values.Where(item=>IntegrationCatalog.IsWeapon(item,templates)).Select(item=>item.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in templates.Items.Values.Where(item=>valid.Contains(item.Id.ToString())))
            names[item.Id.ToString()] = item.Properties?.Name ?? item.Name ?? "";
        foreach (var (key,_) in Kinds) sources[key] = new(StringComparer.OrdinalIgnoreCase);
        sources["BaseGame"].UnionWith(BuiltIn.Value.BaseGame.Where(valid.Contains));
        foreach (string id in BuiltIn.Value.Nato) groups[id] = 1;
        foreach (string id in BuiltIn.Value.Eastern) groups[id] = 2;
        var warnings = new List<string>();
        foreach (var (key,label) in Kinds.Where(k=>k.Key!="BaseGame"))
        {
            if (!roots.TryGetValue(key,out string? root)) continue;
            foreach (string folder in new[] {"db/CustomItems","db/CustomWeaponPresets"})
            {
                string path=Path.Combine(root,folder);
                if (!Directory.Exists(path)) continue;
                try
                {
                    foreach (string file in Directory.EnumerateFiles(path,"*.json",SearchOption.AllDirectories))
                    {
                        try
                        {
                            using var json=JsonDocument.Parse(File.ReadAllText(file),new JsonDocumentOptions {AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
                            if (json.RootElement.ValueKind!=JsonValueKind.Object) continue;
                            foreach (var item in json.RootElement.EnumerateObject())
                            {
                                if (valid.Contains(item.Name))
                                {
                                    sources[key].Add(item.Name);
                                    string clone=Text(item.Value,"itemTplToClone"), name="";
                                    if (item.Value.ValueKind==JsonValueKind.Object && item.Value.TryGetProperty("locales",out var locales) && locales.ValueKind==JsonValueKind.Object && locales.TryGetProperty("en",out var en)) name=Text(en,"name");
                                    if (name.Length==0 && item.Value.ValueKind==JsonValueKind.Object && item.Value.TryGetProperty("overrideProperties",out var props)) name=Text(props,"Name");
                                    custom[item.Name]=new(clone,name);
                                }
                                if (folder.EndsWith("CustomWeaponPresets") && item.Value.ValueKind==JsonValueKind.Object && item.Value.TryGetProperty("_items",out var parts) && parts.ValueKind==JsonValueKind.Array)
                                    foreach (var part in parts.EnumerateArray())
                                        if (Text(part,"parentId").Length==0 && valid.Contains(Text(part,"_tpl"))) sources[key].Add(Text(part,"_tpl"));
                            }
                        }
                        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
                        { warnings.Add(label+" has unreadable weapon metadata ("+Path.GetFileName(file)+"). Review its detected list."); }
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { warnings.Add(label+" weapon metadata could not be enumerated. Review its detected list."); }
            }
        }
        foreach (string id in valid) Classify(id,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        Aishi=sources["Aishi"].Where(id=>WeaponAssignments.Allowed(id,true)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Sources=Kinds.Select(k=>new WeaponSource(k.Key,k.Name,k.Key=="BaseGame" || roots.ContainsKey(k.Key),sources[k.Key].Count,
            Detected(true,k.Key).Length,Detected(false,k.Key).Length)).ToArray();
        Warning=string.Join(" ",warnings.Distinct().Take(3));
    }
    private static string Text(JsonElement element,string name) => element.ValueKind==JsonValueKind.Object && element.TryGetProperty(name,out var property) && property.ValueKind==JsonValueKind.String ? property.GetString()! : "";
    private int Classify(string id,HashSet<string> visited)
    {
        if (WeaponAssignments.AssignedTo(id,true)) return groups[id]=1;
        if (WeaponAssignments.AssignedTo(id,false)) return groups[id]=2;
        if (groups.TryGetValue(id,out int group)) return group;
        if (!visited.Add(id)) return 0;
        custom.TryGetValue(id,out var metadata);
        string name=(metadata?.Name ?? "").Replace('_',' ');
        if (name.Length==0) name=names.GetValueOrDefault(id,"").Replace('_',' ');
        // Prefer actual weapon identity over the implementation's clone donor.
        group=Western.IsMatch(name) ? 1 : Eastern.IsMatch(name) ? 2 : 0;
        if (group==0 && metadata?.Donor.Length>0) group=Classify(metadata.Donor,visited);
        return groups[id]=group;
    }
    public string[] Detected(bool nato,string? source=null) => sources.Where(s=>source==null || s.Key==source).SelectMany(s=>s.Value)
        .Where(id=>WeaponAssignments.Allowed(id,nato) && ((nato && sources["Aishi"].Contains(id)) || groups.GetValueOrDefault(id)==(nato?1:2)))
        .Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
    public bool BelongsTo(string id,string source) => sources.TryGetValue(source,out var ids) && ids.Contains(id);
    public string Label(string id) => string.Join(" / ",Kinds.Where(k=>sources[k.Key].Contains(id)).Select(k=>k.Name));
}
