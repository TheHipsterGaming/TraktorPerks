#nullable enable
using System.Runtime.CompilerServices;
using System.Text.Json;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using TraktorPerks;
using TraktorPerks.Server;
using Path = System.IO.Path;

internal static class InstalledWeaponChecks
{
    private sealed record Custom(string Donor,string Parent,string Name,string? Class);
    private static string Text(JsonElement element,string name) => element.ValueKind==JsonValueKind.Object && element.TryGetProperty(name,out var p) && p.ValueKind==JsonValueKind.String ? p.GetString()! : "";
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run()
    {
        const string backend=@"D:\SPT\SPT_Runtime", m4="5447a9cd4bdc2dbd208b4567", ak="5644bd2b4bdc2d3b4c8b4572";
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var table=PocketChecks.Table(m4,new() {Id=m4}); table.Items.Clear();
        using (var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(backend,"SPT_Data/database/templates/items.json"))))
            foreach (var item in json.RootElement.EnumerateObject())
            {
                string type=Text(item.Value,"_type"), cls="", name=Text(item.Value,"_name");
                if (item.Value.TryGetProperty("_props",out var props)) { cls=Text(props,"weapClass"); name=Text(props,"Name") is var n && n.Length>0 ? n : name; }
                if (type!="Node" && cls.Length==0) continue;
                table.Items[item.Name]=new() {Id=item.Name,Type=type,Name=name,Parent=Text(item.Value,"_parent"),Properties=new() {Name=name,WeapClass=cls}};
            }
        var roots=new Dictionary<string,string> {
            ["WTTContentBackport"]=Path.Combine(backend,"user/mods/WTT-ContentBackport"),
            ["WTTArmory"]=Path.Combine(backend,"user/mods/WTT-Armory"),["Aishi"]=Path.Combine(backend,"user/mods/ISB-Aishi")
        };
        var custom=new Dictionary<string,Custom>();
        string Normalize(string value) => System.Text.RegularExpressions.Regex.Replace(value.ToUpperInvariant(),"[^A-Z0-9]","");
        var categories=table.Items.Values.Where(item=>item.Type=="Node").GroupBy(item=>Normalize(item.Name ?? "")).ToDictionary(g=>g.Key,g=>g.First().Id);
        foreach (string root in roots.Values)
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root,"db/CustomItems"),"*.json",SearchOption.AllDirectories))
            {
                using var json=JsonDocument.Parse(File.ReadAllText(file),new JsonDocumentOptions {AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
                foreach (var item in json.RootElement.EnumerateObject())
                {
                    string name=""; string? cls=null;
                    if (item.Value.TryGetProperty("overrideProperties",out var props)) { name=Text(props,"Name"); if (props.TryGetProperty("weapClass",out _)) cls=Text(props,"weapClass"); }
                    custom[item.Name]=new(Text(item.Value,"itemTplToClone"),Text(item.Value,"parentId"),name,cls);
                }
            }
        bool Resolve(string id,HashSet<string> chain)
        {
            if (table.Items.ContainsKey(id)) return true;
            if (!chain.Add(id) || !custom.TryGetValue(id,out var data) || !Resolve(data.Donor,chain)) return false;
            var donor=table.Items[data.Donor];
            table.Items[id]=new() {Id=id,Type="Item",Name=data.Name.Length>0 ? data.Name : donor.Name,
                Parent=data.Parent.Length==24 && data.Parent.All(Uri.IsHexDigit) ? (MongoId)data.Parent : categories.GetValueOrDefault(Normalize(data.Parent),donor.Parent),
                Properties=new() {Name=data.Name.Length>0 ? data.Name : donor.Properties?.Name,WeapClass=data.Class ?? donor.Properties?.WeapClass}};
            return true;
        }
        foreach (string id in custom.Keys) Resolve(id,[]);
        var locales=(LocaleTable)RuntimeHelpers.GetUninitializedObject(typeof(LocaleTable));
        var detectionTimer=System.Diagnostics.Stopwatch.StartNew();
        var installed=IntegrationCatalog.Open(table,locales,null!,roots);
        var snapshot=installed.Snapshot(new()); detectionTimer.Stop();
        if (!snapshot.UntarWeapons.Contains(m4) || !snapshot.EfreitorWeapons.Contains(ak)) throw new Exception("Base-game eligibility is missing without Skills Extended.");
        foreach (var source in installed.WeaponSources)
        {
            if (!source.Installed || source.Count==0 || source.NatoCount==0 || source.EasternCount==0) throw new Exception("Missing installed weapon group: "+source.Name);
            Console.WriteLine($"{source.Name}: {source.Count} registered, {source.NatoCount} NATO, {source.EasternCount} Eastern");
        }
        if (!snapshot.EfreitorWeapons.Contains("69f9ebbcaae020b0db02f65d") || snapshot.UntarWeapons.Contains("69f9ebbcaae020b0db02f65d")) throw new Exception("Backport QBZ-191 must use its Eastern identity despite a western donor.");
        if (!snapshot.UntarWeapons.Contains("669fca7f9ed4916116c76d5e") || snapshot.EfreitorWeapons.Contains("669fca7f9ed4916116c76d5e")) throw new Exception("Armory Browning must use its western identity despite an Eastern donor.");
        foreach (string id in WeaponAssignmentsChecks.Untar)
            if (!snapshot.UntarWeapons.Contains(id) || snapshot.EfreitorWeapons.Contains(id)) throw new Exception("Incorrect required UNTAR-only assignment: "+id);
        foreach (string id in WeaponAssignmentsChecks.Ruaf)
            if (!snapshot.EfreitorWeapons.Contains(id) || snapshot.UntarWeapons.Contains(id)) throw new Exception("Incorrect required RUAF-only assignment: "+id);
        Console.WriteLine("Verified all 12 explicit UNTAR/RUAF assignments, including the Aishi RUAF exception.");
        Console.WriteLine($"Verified installed base game + WTT Backport + WTT Armory + Aishi without Skills Extended. Detection {detectionTimer.ElapsedMilliseconds}ms; including fixture construction {timer.ElapsedMilliseconds}ms. No live server/profile files changed.");
    }
}
