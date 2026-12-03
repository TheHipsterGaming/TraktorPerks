#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SPTarkov.Server.Core.Models.Spt.Tables;
using TraktorPerks;
using TraktorPerks.Server;
using TraktorPerks.Server.Pages;

internal static class WeaponAssignmentsChecks
{
    internal static readonly string[] Untar=["676bf44c5539167c3603e869","67748ec2e6a045dc97e2f978","6661012d16fbd2fb75408f87","602a9740da11d6478d5a06dc","62e14904c2699c0ec93adc47"];
    internal static readonly string[] Ruaf=["5bfea6e90db834001b7347f3","628b9c37a733087d0d7fe84b","628b5638ad252a16da6dd245","628a60ae6b1d481ff772e9c8","65fb023261d5829b2d090755","661ceb1b9311543c7104149b","661cec09b2c6356b4d0c7a36"];
    public static int Run() => RunAsync().GetAwaiter().GetResult();
    private static async Task<int> RunAsync()
    {
        int checks=0;
        void Check(bool good,string description) { if (!good) throw new Exception(description); checks++; }
        const string ordinary="5ba26383d4351e00334c93d9";
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-assignments-"+Guid.NewGuid().ToString("N"));
        var table=PocketChecks.Table(ordinary,new() {Id=ordinary,Type="Item",Name="MP7",Properties=new() {WeapClass="smg"}});
        foreach (string id in Untar.Concat(Ruaf)) table.Items[id]=new() {Id=id,Type="Item",Name="Weapon",Properties=new() {WeapClass="assaultRifle"}};
        var locales=(LocaleTable)RuntimeHelpers.GetUninitializedObject(typeof(LocaleTable));
        try
        {
            string armory=Path.Combine(root,"armory"), aishi=Path.Combine(root,"aishi");
            Directory.CreateDirectory(Path.Combine(armory,"db/CustomItems")); Directory.CreateDirectory(Path.Combine(aishi,"db/CustomWeaponPresets"));
            File.WriteAllText(Path.Combine(armory,"db/CustomItems/cz.json"),JsonSerializer.Serialize(Untar.Skip(1).Take(2).ToDictionary(id=>id,_=>new {itemTplToClone=Ruaf[0]})));
            File.WriteAllText(Path.Combine(aishi,"db/CustomWeaponPresets/presets.json"),JsonSerializer.Serialize(new {
                regular=new {_items=new[] {new {_tpl=ordinary}}},exception=new {_items=new[] {new {_tpl=Ruaf[^1]}}}
            }));
            var roots=new Dictionary<string,string> {["WTTArmory"]=armory,["Aishi"]=aishi};
            var catalog=IntegrationCatalog.Open(table,locales,null!,roots);
            var defaults=catalog.Snapshot(new());
            foreach (string id in Untar) Check(defaults.UntarWeapons.Contains(id) && !defaults.EfreitorWeapons.Contains(id),"Required UNTAR-only assignment: "+id);
            foreach (string id in Ruaf) Check(defaults.EfreitorWeapons.Contains(id) && !defaults.UntarWeapons.Contains(id),"Required RUAF-only assignment: "+id);
            Check(!catalog.AishiWeapons.Contains(Ruaf[^1]) && catalog.AishiWeapons.Contains(ordinary),
                "Specific RUAF assignment overrides Aishi's general UNTAR rule without changing other Aishi weapons");
            Check(catalog.WeaponInSource(Ruaf[^1],"Aishi") && catalog.WeaponSourceLabel(Ruaf[^1]).Contains("Aishi"),"Assignment correction preserves the weapon's actual Aishi provenance");
            Check(WeaponAssignments.AssignedTo(Untar[1].ToUpperInvariant(),true) && !WeaponAssignments.Allowed(Ruaf[0].ToUpperInvariant(),true),"Explicit assignments compare template IDs without case sensitivity");

            roots["SkillsExtended"]=root;
            var wrongSkills=IntegrationCatalog.Open(table,locales,null!,roots,nato=>nato ? Ruaf : Untar);
            Check(wrongSkills.ImportSkills(true).ToHashSet().SetEquals(Untar) && wrongSkills.ImportSkills(false).ToHashSet().SetEquals(Ruaf),
                "Both import modes receive corrected assignments even when the external skill groups are reversed");
            var followed=wrongSkills.Snapshot(new());
            Check(Untar.All(id=>followed.UntarWeapons.Contains(id) && !followed.EfreitorWeapons.Contains(id)) && Ruaf.All(id=>followed.EfreitorWeapons.Contains(id) && !followed.UntarWeapons.Contains(id)),
                "Automatic Skills Extended following cannot reintroduce the opposite assignments");
            var manual=new PerkSettings {UntarWeapons=Ruaf,EfreitorWeapons=Untar};
            var effective=catalog.Snapshot(manual);
            Check(Untar.All(effective.UntarWeapons.Contains) && Ruaf.All(effective.EfreitorWeapons.Contains) && !effective.UntarWeapons.Intersect(Ruaf).Any() && !effective.EfreitorWeapons.Intersect(Untar).Any(),
                "Existing reversed manual selections resolve to their assigned groups");
            Check(manual.UntarWeapons.SequenceEqual(Ruaf) && manual.EfreitorWeapons.SequenceEqual(Untar),"Runtime resolution does not mutate its caller's draft");
            string config=Path.Combine(root,"config.json"); File.WriteAllText(config,JsonSerializer.Serialize(manual));
            var store=PerkSettingsStore.Open(config);
            Check(store.Read().Settings.UntarWeapons!.ToHashSet().SetEquals(Untar) && store.Read().Settings.EfreitorWeapons!.ToHashSet().SetEquals(Ruaf),
                "Settings load migrates saved selections into the correct weapon lists");
            store.Save(manual,0);
            var persisted=PerkSettingsStore.Open(config).Read().Settings;
            Check(persisted.UntarWeapons!.ToHashSet().SetEquals(Untar) && persisted.EfreitorWeapons!.ToHashSet().SetEquals(Ruaf),"Settings saves persist corrections without losing selected weapons");
            var disabled=catalog.Snapshot(new() {UntarWeapons=[],EfreitorWeapons=[]});
            Check(disabled.EfreitorWeapons.Length==0 && disabled.UntarWeapons.SequenceEqual([ordinary]),
                "Assignments constrain groups without forcing every corrected weapon into intentionally empty manual selections");
            var automatic=new PerkSettings {UntarWeapons=Ruaf,EfreitorWeapons=null}; WeaponAssignments.Normalize(automatic);
            Check(automatic.UntarWeapons.Length==0 && automatic.EfreitorWeapons==null,"Migrating assignments preserves automatic mode on the destination");

            var controller=new SkillsExportChecks.Controller(); controller.SkillsConfig.NatoWeapons.Weapons=Ruaf.ToHashSet();
            var exported=IntegrationCatalog.Open(table,locales,null!,roots,controller:()=>controller);
            await exported.ExportSkillsAsync(manual,true);
            Check(Ruaf.All(controller.SkillsConfig.NatoWeapons.Weapons.Contains),"Export Add still preserves existing external entries until an explicit override is requested");
            var replaced=await exported.ExportSkillsAsync(manual,true,true);
            Check(replaced.Removed==Ruaf.Length && controller.SkillsConfig.NatoWeapons.Weapons.SetEquals(Untar.Append(ordinary)),
                "Export Override applies the corrected effective UNTAR selection and removes former opposite-group entries");
            await exported.ExportSkillsAsync(manual,false,true);
            Check(controller.SkillsConfig.EasternWeapons.Weapons.SetEquals(Ruaf),"Export Override writes all seven corrected RUAF weapons to the Eastern group");

            var services=new ServiceCollection().AddLogging().BuildServiceProvider();
            await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
            string html=await renderer.Dispatcher.InvokeAsync(async()=>
                (await renderer.RenderComponentAsync<WeaponListEditor>(ParameterView.FromDictionary(new Dictionary<string,object?> {
                    ["Draft"]=store.Read().Settings,["Integration"]=catalog,["Nato"]=true
                }))).ToHtmlString());
            Check(html.Contains("RUAF ONLY") && html.Contains("explicit RUAF-only assignments"),"Weapon picker explains opposite-group and Aishi exceptions");
            var editor=new WeaponListEditor();
            typeof(WeaponListEditor).GetProperty(nameof(editor.Draft))!.SetValue(editor,new PerkSettings {UntarWeapons=[],EfreitorWeapons=[]});
            typeof(WeaponListEditor).GetProperty(nameof(editor.Integration))!.SetValue(editor,catalog);
            typeof(WeaponListEditor).GetProperty(nameof(editor.Nato))!.SetValue(editor,true);
            await (Task)typeof(WeaponListEditor).GetMethod("Toggle",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(editor,[Ruaf[0],true])!;
            Check(editor.Draft.UntarWeapons!.Length==0,"A forged picker event cannot select a RUAF-only weapon for UNTAR");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        return checks;
    }
}
