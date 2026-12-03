#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;
using TraktorPerks;
using TraktorPerks.Server;
using TraktorPerks.Server.Pages;
using Path = System.IO.Path;

internal static class WeaponDetectionChecks
{
    public static int Run() => RunAsync().GetAwaiter().GetResult();
    private static async Task<int> RunAsync()
    {
        int checks=0;
        void Check(bool good,string description) { if (!good) throw new Exception(description); checks++; }
        const string m4="5447a9cd4bdc2dbd208b4567", ak="5644bd2b4bdc2d3b4c8b4572", west="aaaaaaaaaaaaaaaaaaaaaaaa", east="bbbbbbbbbbbbbbbbbbbbbbbb",
            browning="cccccccccccccccccccccccc", aishi="dddddddddddddddddddddddd", attachment="eeeeeeeeeeeeeeeeeeeeeeee", missing="ffffffffffffffffffffffff",
            cycle1="abababababababababababab",cycle2="cdcdcdcdcdcdcdcdcdcdcdcd", weaponRoot="5422acb9af1c889c16000029",stockRoot="55818a594bdc2db9688b456a";
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-detection-"+Guid.NewGuid().ToString("N"));
        var table=PocketChecks.Table(m4,new() {Id=m4,Type="Item",Name="M4",Parent=weaponRoot,Properties=new() {WeapClass="assaultRifle"}});
        foreach (var (id,name) in new[] {(ak,"AK-74N"),(west,"New rifle"),(east,"New rifle"),(browning,"New shotgun"),(aishi,"Aishi gun"),(cycle1,"Unknown 1"),(cycle2,"Unknown 2")})
            table.Items[id]=new() {Id=id,Type="Item",Name=name,Parent=weaponRoot,Properties=new() {WeapClass="assaultRifle"}};
        table.Items[weaponRoot]=new() {Id=weaponRoot,Type="Node"}; table.Items[stockRoot]=new() {Id=stockRoot,Type="Node"};
        table.Items[attachment]=new() {Id=attachment,Type="Item",Name="Badly cloned stock",Parent=stockRoot,Properties=new() {WeapClass="shotgun"}};
        var locales=(LocaleTable)RuntimeHelpers.GetUninitializedObject(typeof(LocaleTable));
        try
        {
            var absent=IntegrationCatalog.Open(table,locales,null!,new Dictionary<string,string>());
            var defaults=absent.Snapshot(new());
            Check(defaults.UntarWeapons.SequenceEqual([m4]) && defaults.EfreitorWeapons.SequenceEqual([ak]),
                "Base-game NATO and Eastern weapons work with no optional mods installed");
            Check(absent.WeaponSources.Length==4 && absent.WeaponSources.Count(s=>s.Installed)==1 && absent.WeaponSources[0].Name=="Base Game",
                "Four source groups are exposed and missing mods remain unavailable");
            Check(!absent.Weapons.Any(w=>w.Id==attachment),"Attachment category overrides an inherited weapon class from its cloning donor");
            Check(absent.Snapshot(new() {UntarWeapons=[],EfreitorWeapons=[]}).UntarWeapons.Length==0,
                "An intentionally empty manual list is preserved instead of silently enabling defaults");
            var unavailable=IntegrationCatalog.Open(table,locales,null!,new Dictionary<string,string> {["SkillsExtended"]=root},_=>throw new InvalidOperationException("Not ready"));
            var fallback=unavailable.Snapshot(new());
            Check(fallback.UntarWeapons.Contains(m4) && fallback.EfreitorWeapons.Contains(ak) && fallback.Warning.Length>0,
                "Failure of the optional skill API cannot erase built-in weapon eligibility");
            var roots=new Dictionary<string,string> { ["WTTContentBackport"]=Path.Combine(root,"backport"),["WTTArmory"]=Path.Combine(root,"armory"),["Aishi"]=Path.Combine(root,"aishi") };
            void Data(string key,string file,object data)
            {
                string path=Path.Combine(roots[key],file); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path,JsonSerializer.Serialize(data));
            }
            Data("WTTContentBackport","db/CustomItems/guns.json",new Dictionary<string,object> {
                [west]=new {itemTplToClone=m4}, [east]=new {itemTplToClone=ak},[attachment]=new {itemTplToClone=m4},[missing]=new {itemTplToClone=m4}
            });
            Data("WTTArmory","db/CustomItems/guns.json",new Dictionary<string,object> {
                [browning]=new {itemTplToClone=ak,locales=new {en=new {name="Browning Auto-5"}}},
                [cycle1]=new {itemTplToClone=cycle2},[cycle2]=new {itemTplToClone=cycle1}
            });
            Data("Aishi","db/CustomItems/guns.json",new Dictionary<string,object> {[aishi]=new {itemTplToClone=ak}});
            Data("Aishi","db/CustomWeaponPresets/guns.json",new Dictionary<string,object> {[missing]=new {_items=new object[] {new {_tpl=ak},new {_tpl=attachment,parentId="root"}}}});
            var installed=IntegrationCatalog.Open(table,locales,null!,roots);
            Check(installed.WeaponSources.All(s=>s.Installed),"All four source groups detect their loaded content");
            Check(installed.DetectWeapons(true,"WTTContentBackport").SequenceEqual([west]) && installed.DetectWeapons(false,"WTTContentBackport").SequenceEqual([east]),
                "Backport weapons inherit the right group from their registered clone donors");
            Check(installed.DetectWeapons(true,"WTTArmory").SequenceEqual([browning]) && !installed.DetectWeapons(false,"WTTArmory").Contains(browning),
                "A western weapon identity overrides an Eastern implementation donor");
            Check(!installed.DetectWeapons(true).Contains(cycle1) && !installed.DetectWeapons(false).Contains(cycle1),
                "Unclassifiable cyclic clone metadata terminates safely and remains available for manual selection");
            var support=installed.Snapshot(new());
            Check(support.UntarWeapons.ToHashSet().SetEquals([m4,west,browning,aishi,ak]) && support.EfreitorWeapons.ToHashSet().SetEquals([ak,east,aishi]),
                "Automatic defaults combine all detected sources while keeping all Aishi weapons eligible for UNTAR");
            Check(!support.UntarWeapons.Contains(attachment) && !support.UntarWeapons.Contains(missing),"Detection excludes attachments and templates that never registered");
            Check(installed.WeaponSourceLabel(ak).Contains("Base Game") && installed.WeaponSourceLabel(ak).Contains("Aishi"),
                "Preset roots can belong to both the base game and their content source");
            Check(absent.DetectWeapons(true).SequenceEqual([m4]),"Unloaded source files do not activate mods in another catalog");
            string broken=Path.Combine(roots["WTTArmory"],"db/CustomItems/broken.json"); File.WriteAllText(broken,"{ broken");
            var damaged=IntegrationCatalog.Open(table,locales,null!,roots).Snapshot(new());
            Check(damaged.Warning.Contains("unreadable weapon metadata") && damaged.UntarWeapons.Contains(m4) && damaged.UntarWeapons.Contains(browning),
                "One malformed mod metadata file reports a warning without disabling valid weapon groups");

            var services=new ServiceCollection().AddLogging().BuildServiceProvider();
            await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
            string html=await renderer.Dispatcher.InvokeAsync(async()=>
                (await renderer.RenderComponentAsync<WeaponListEditor>(ParameterView.FromDictionary(new Dictionary<string,object?> {
                    ["Draft"]=new PerkSettings(),["Integration"]=installed,["Nato"]=true
                }))).ToHtmlString());
            Check(new[] {"Base Game","WTT Content Backport","WTT Armory","Aishi","USE AUTOMATIC DETECTION","Filter weapon source"}.All(html.Contains),
                "Weapon editor renders all four detection groups, automatic mode and source filtering");
            var editor=new WeaponListEditor();
            typeof(WeaponListEditor).GetProperty(nameof(editor.Draft))!.SetValue(editor,new PerkSettings {UntarWeapons=[m4]});
            typeof(WeaponListEditor).GetProperty(nameof(editor.Integration))!.SetValue(editor,installed);
            typeof(WeaponListEditor).GetProperty(nameof(editor.Nato))!.SetValue(editor,true);
            await (Task)typeof(WeaponListEditor).GetMethod("AddDetected",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(editor,["WTTArmory"])!;
            Check(editor.Draft.UntarWeapons!.ToHashSet().SetEquals([m4,browning]),"Adding a detected source preserves manual choices and selects only that source's matching group");
            await (Task)typeof(WeaponListEditor).GetMethod("UseAutomatic",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(editor,null)!;
            Check(editor.Draft.UntarWeapons==null && installed.Snapshot(editor.Draft).UntarWeapons.Contains(west),
                "Automatic mode restores source detection after manual edits");

            string config=Path.Combine(root,"config.json");
            int[] old=[1,1,2,1,1,1,1,2,1,1,1,1,1,1];
            File.WriteAllText(config,JsonSerializer.Serialize(new {Costs=old}));
            var store=PerkSettingsStore.Open(config);
            Check(Rules.Catalog[0].Cost==2 && store.Read().Settings.Costs[0]==2,"Damage reduction defaults to two points and untouched old factory prices upgrade automatically");
            var changed=store.Read().Settings; changed.Costs[0]=1; store.Save(changed,0);
            Check(PerkSettingsStore.Open(config).Read().Settings.Costs[0]==1,"A deliberate new administrator override survives restart instead of being remigrated");
            old[2]=5; File.WriteAllText(config,JsonSerializer.Serialize(new {Costs=old}));
            Check(PerkSettingsStore.Open(config).Read().Settings.Costs[0]==1,"A customized old price set remains authoritative");
            var state=PerkState.Create("111111111111111111111111"); state.Points[0]=2;
            Check(Rules.Spent(state)==4 && Rules.Validate(state,state,3).Length>0 && Rules.Validate(state,state,4)=="",
                "Two damage upgrades cost four points and the server rejects an undersized budget");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        return checks;
    }
}
