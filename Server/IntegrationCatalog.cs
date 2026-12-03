using System.Collections;
using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using Path = System.IO.Path;

namespace TraktorPerks.Server;

public sealed record WeaponOption(string Id, string Name);

[Injectable(InjectionType.Singleton)]
public sealed class IntegrationCatalog
{
    private readonly TemplateTable templates;
    private readonly LocaleTable locales;
    private readonly IServiceProvider services;
    private readonly IReadOnlyDictionary<string,string> roots;
    private readonly Func<bool,string[]>? testImport;
    private readonly Func<object>? testController;
    private readonly Lazy<WeaponOption[]> weapons;
    private readonly Lazy<HashSet<string>> weaponIds;
    private readonly Lazy<WeaponDetection> detection;
    public bool Lotus => roots.ContainsKey("Lotus");
    public bool Aishi => roots.ContainsKey("Aishi");
    public bool SkillsExtended => roots.ContainsKey("SkillsExtended");
    public WeaponOption[] Weapons => weapons.Value;
    public IReadOnlySet<string> AishiWeapons => detection.Value.Aishi;
    public WeaponSource[] WeaponSources => detection.Value.Sources;
    public string[] DetectWeapons(bool nato,string? source=null) => detection.Value.Detected(nato,source);
    public bool WeaponInSource(string id,string source) => detection.Value.BelongsTo(id,source);
    public string WeaponSourceLabel(string id) => detection.Value.Label(id);
    public bool PerkVisible(int id) => new ModSupport { Lotus=Lotus,Aishi=Aishi }.PerkAvailable(id);

    public IntegrationCatalog(TemplateTable templates, LocaleTable locales, IServiceProvider services)
        : this(templates,locales,services,Detect(AppDomain.CurrentDomain.GetAssemblies()),null,null) { }
    private IntegrationCatalog(TemplateTable templates, LocaleTable locales, IServiceProvider services, IReadOnlyDictionary<string,string> roots, Func<bool,string[]>? import, Func<object>? controller)
    {
        this.templates=templates; this.locales=locales; this.services=services; this.roots=roots; testImport=import; testController=controller;
        weapons = new(BuildWeapons); weaponIds = new(()=>templates.Items.Values.Where(item=>IsWeapon(item,templates))
            .Select(item=>item.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase)); detection = new(()=>new WeaponDetection(templates,roots));
    }
    public static IntegrationCatalog Open(TemplateTable templates, LocaleTable locales, IServiceProvider services, IReadOnlyDictionary<string,string> roots, Func<bool,string[]>? import = null, Func<object>? controller = null)
        => new(templates,locales,services,roots,import,controller);

    public static Dictionary<string,string> Detect(IEnumerable<Assembly> assemblies)
    {
        var known = new[] { ("Aishi","Aishi.ModMetadata"), ("Lotus","LunnayalunaLotus.ModMetadata"), ("SkillsExtended","SkillsExtended.ModMetadata"),
            ("WTTContentBackport","WTTContentBackport.ModMetadata"), ("WTTArmory","WTTArmory.ModMetadata") };
        var result = new Dictionary<string,string>();
        foreach (var assembly in assemblies)
            foreach (var (name,type) in known)
                if (assembly.GetType(type,false) != null && !string.IsNullOrEmpty(assembly.Location))
                    result[name] = Path.GetDirectoryName(assembly.Location)!;
        return result;
    }
    private WeaponOption[] BuildWeapons()
    {
        var english = locales.Global?.GetValueOrDefault("en")?.Value?.ExtensionData;
        return templates.Items.Values.Where(item => IsWeapon(item,templates))
            .Select(item => { string id=item.Id.ToString(); return new WeaponOption(id,english?.GetValueOrDefault(id+" Name")?.ToString() ?? item.Properties?.Name ?? item.Name ?? id); })
            .OrderBy(item => item.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static bool IsWeapon(TemplateItem item,TemplateTable table)
    {
        if (item.Type!="Item" || string.IsNullOrEmpty(item.Properties?.WeapClass)) return false;
        string parent=item.Parent.ToString();
        var seen=new HashSet<string>();
        bool knownParent=false;
        while (seen.Add(parent) && table.Items.TryGetValue(parent,out var category))
        {
            knownParent=true;
            if (parent=="5422acb9af1c889c16000029") return true;
            parent=category.Parent.ToString();
        }
        // Minimal/custom databases can omit category nodes. Full databases let us reject
        // attachments that inherited weapClass from a firearm used as a cloning donor.
        return !knownParent;
    }
    public string[] Filter(IEnumerable<string> ids)
    {
        var valid = weaponIds.Value;
        return ids.Where(valid.Contains).Select(id=>id.ToLowerInvariant()).Distinct().Order().ToArray();
    }
    public static string[] ReadSkillGroup(object config, bool nato)
    {
        object? group = config.GetType().GetProperty(nato ? "NatoWeapons" : "EasternWeapons")?.GetValue(config);
        if (group?.GetType().GetProperty("Weapons")?.GetValue(group) is not IEnumerable list)
            throw new InvalidOperationException("Skills Extended weapon list API is unavailable in this version.");
        return list.Cast<object>().Select(id=>id.ToString()!).ToArray();
    }
    public string[] ImportSkills(bool nato)
    {
        if (!SkillsExtended) throw new InvalidOperationException("Install Skills Extended to import its weapon lists.");
        if (testImport != null) return Filter(WeaponAssignments.Reassign(testImport(nato),testImport(!nato),nato));
        object controller=SkillsController();
        object? config = controller.GetType().GetProperty("SkillsConfig")?.GetValue(controller);
        if (config == null) throw new InvalidOperationException("Skills Extended's active server configuration is not ready.");
        return Filter(WeaponAssignments.Reassign(ReadSkillGroup(config,nato),ReadSkillGroup(config,!nato),nato));
    }
    private object SkillsController()
    {
        if (!SkillsExtended) throw new InvalidOperationException("Install Skills Extended to exchange weapon lists.");
        if (testController!=null) return testController();
        Type? type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("SkillsExtended.Core.ConfigController")).FirstOrDefault(t=>t!=null);
        return (type==null ? null : services.GetService(type)) ?? throw new InvalidOperationException("Skills Extended's active server configuration is not ready.");
    }
    public Task<SkillsExportResult> ExportSkillsAsync(PerkSettings draft,bool nato,bool overwrite=false)
    {
        object controller=SkillsController();
        // Export the effective selection displayed by this tab, including mandatory Aishi UNTAR weapons.
        string[] selected=Filter(Manual(draft,nato).Concat(nato ? AishiWeapons : Array.Empty<string>()));
        return overwrite ? SkillsExport.ReplaceAsync(controller,nato,selected) : SkillsExport.MergeAsync(controller,nato,selected);
    }
    private string[] Resolve(PerkSettings settings, bool nato, out string warning)
    {
        warning="";
        var configured = nato ? settings.UntarWeapons : settings.EfreitorWeapons;
        if (configured!=null) return Filter(WeaponAssignments.Reassign(configured,(nato ? settings.EfreitorWeapons : settings.UntarWeapons) ?? [],nato));
        var automatic=DetectWeapons(nato);
        if (!SkillsExtended) return automatic;
        try { return automatic.Concat(ImportSkills(nato)).Distinct().Order().ToArray(); }
        catch (Exception error) when (error is InvalidOperationException or TargetInvocationException)
        {
            warning="Skills Extended weapon data is not ready. Built-in automatic weapon detection remains active; configure or import lists under Mod Pages if needed.";
            return automatic;
        }
    }
    public string[] Manual(PerkSettings settings, bool nato) => Resolve(settings,nato,out _);
    public ModSupport Snapshot(PerkSettings settings)
    {
        var nato=Resolve(settings,true,out string warning);
        var eastern=Resolve(settings,false,out string easternWarning);
        return new() {
            Lotus=Lotus,Aishi=Aishi,SkillsExtended=SkillsExtended,
            UntarWeapons=nato.Concat(AishiWeapons).Distinct().Order().ToArray(), EfreitorWeapons=eastern,
            Warning=string.Join(" ",new[] {warning.Length>0 ? warning : easternWarning,detection.Value.Warning}.Where(s=>s.Length>0))
        };
    }
}
