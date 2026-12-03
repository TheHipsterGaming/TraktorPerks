#nullable enable
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils.Cloners;
using TraktorPerks;
using TraktorPerks.Server;
using TraktorPerks.Server.Pages;
using Path = System.IO.Path;

internal static class IntegrationChecks
{
    public sealed class Group { public HashSet<string> Weapons { get; set; } = []; }
    public sealed class Config { public Group NatoWeapons { get; set; } = new(); public Group EasternWeapons { get; set; } = new(); }
    public static int Run() => RunAsync().GetAwaiter().GetResult();
    private static async Task<int> RunAsync()
    {
        int checks=0;
        void Check(bool value,string label) { if (!value) throw new Exception(label); checks++; }
        const string first="111111111111111111111111", second="222222222222222222222222", attachment="333333333333333333333333", unknown="444444444444444444444444";
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-integrations-"+Guid.NewGuid().ToString("N"));
        var table=PocketChecks.Table(first,new() {Id=first,Type="Item",Name="First",Properties=new() {WeapClass="assaultRifle",Name="Aishi Rifle"}});
        table.Items[second]=new() {Id=second,Type="Item",Name="Second",Properties=new() {WeapClass="smg",Name="Standard SMG"}};
        table.Items[attachment]=new() {Id=attachment,Type="Item",Name="Magazine",Properties=new()};
        var locales=(LocaleTable)RuntimeHelpers.GetUninitializedObject(typeof(LocaleTable));
        string profile="cdcdcdcdcdcdcdcdcdcdcdcd";
        string file=PerkStorage.StateFile(AppContext.BaseDirectory,profile);
        try
        {
            Directory.CreateDirectory(Path.Combine(root,"db/CustomItems"));
            Directory.CreateDirectory(Path.Combine(root,"db/CustomWeaponPresets"));
            File.WriteAllText(Path.Combine(root,"db/CustomItems/weapons.json"),JsonSerializer.Serialize(new Dictionary<string,object> {[first]=new{},[attachment]=new{}}));
            File.WriteAllText(Path.Combine(root,"db/CustomWeaponPresets/preset.json"),JsonSerializer.Serialize(new Dictionary<string,object> {
                [unknown]=new { _items=new object[] {new {_tpl=second},new {_tpl=attachment,parentId="root"}} }
            }));
            var config=new Config { NatoWeapons=new() {Weapons=[first,attachment,unknown]},EasternWeapons=new() {Weapons=[second]} };
            Check(IntegrationCatalog.ReadSkillGroup(config,true).Contains(first) && IntegrationCatalog.ReadSkillGroup(config,false).SequenceEqual([second]),
                "Active Skills Extended NATO and Eastern group APIs read independently");
            var installed=IntegrationCatalog.Open(table,locales,null!,new Dictionary<string,string> {
                ["Aishi"]=root,["Lotus"]=root,["SkillsExtended"]=root
            },nato=>IntegrationCatalog.ReadSkillGroup(config,nato));
            Check(installed.Aishi && installed.Lotus && installed.SkillsExtended,"Loaded mod detection exposes all three integrations");
            Check(installed.Weapons.Length==2 && installed.Weapons.Any(w=>w.Id==first && w.Name=="Aishi Rifle"),"Weapon picker uses registered weapons and readable names, excluding attachments");
            Check(installed.ImportSkills(true).SequenceEqual([first]) && installed.ImportSkills(false).SequenceEqual([second]),
                "Import rejects stale templates and attachments from external skill lists");
            Check(installed.AishiWeapons.SetEquals(new[] {first,second}),"All registered Aishi custom weapons and preset roots become eligible");
            var settings=new PerkSettings {UntarWeapons=[],EfreitorWeapons=[second]};
            var snapshot=installed.Snapshot(settings);
            Check(snapshot.UntarWeapons.ToHashSet().SetEquals(new[] {first,second}) && snapshot.EfreitorWeapons.SequenceEqual([second]),
                "Automatic Aishi weapons are always added to UNTAR without altering RUAF's list");
            Check(settings.UntarWeapons.Length==0,"Automatic additions do not mutate saved manual configuration");
            var missing=IntegrationCatalog.Open(table,locales,null!,new Dictionary<string,string>());
            Check(!missing.Aishi && !missing.Lotus && !missing.SkillsExtended && missing.AishiWeapons.Count==0,
                "Unloaded mods stay absent even when their data files exist elsewhere");
            settings.UntarWeapons=[first];
            Check(missing.Snapshot(settings).UntarWeapons.SequenceEqual([first]),"Manual weapon lists work without Skills Extended or Aishi");
            bool importRejected=false;
            try { missing.ImportSkills(true); } catch (InvalidOperationException) {importRejected=true;}
            Check(importRejected,"Import cannot silently use a missing mod's config");
            settings.UntarWeapons=[];
            Check(missing.Snapshot(settings).UntarWeapons.Length==0,"An explicitly empty list stays empty");
            var defaults=new PerkSettings();
            Check(installed.Manual(defaults,true).ToHashSet().SetEquals([first,second]),"Automatic detection includes Aishi while retaining Skills Extended additions until edited");
            config.NatoWeapons.Weapons=[second];
            Check(installed.ImportSkills(true).SequenceEqual([second]),"Import reads active edited skill configuration rather than a stale file");
            var unavailableSkills=IntegrationCatalog.Open(table,locales,null!,new Dictionary<string,string> {["SkillsExtended"]=root},
                _=>throw new InvalidOperationException("Config not ready"));
            var unavailableSnapshot=unavailableSkills.Snapshot(new());
            Check(unavailableSnapshot.Warning.Length>0 && unavailableSnapshot.UntarWeapons.Length==0,
                "An unavailable optional skill API reports a warning instead of blocking other perks");
            var copy=new PerkSettings {UntarWeapons=[first,first],EfreitorWeapons=[second]}.Copy();
            Check(copy.UntarWeapons!.Length==1 && copy.EfreitorWeapons!.Length==1,"Weapon settings copies normalize duplicate IDs");
            Check(new PerkSettings {UntarWeapons=["bad id"]}.Validate().Length>0,"Invalid weapon IDs are rejected before saving settings");

            var earned=PerkState.Create(profile);
            earned.Unlocks=Enumerable.Repeat(true,6).ToArray(); earned.Rewards=Enumerable.Repeat(true,13).ToArray();
            earned.Slots=[(int)Perk.Simp,(int)Perk.Mtf,(int)Perk.Damage,-1,-1,(int)Perk.Stamina,(int)Perk.Healing];
            var unavailable=missing.Snapshot(new());
            Check(Rules.Slots(earned,unavailable)==5 && unavailable.MissingSlotMod(5)=="Lotus" && unavailable.MissingSlotMod(6)=="Aishi",
                "Missing optional mods reserve X slots with the correct install instructions");
            Check(!Rules.CanEquip(earned,(int)Perk.Simp,unavailable) && !Rules.CanEquip(earned,(int)Perk.Mtf,unavailable),
                "Unavailable mod-dependent perks cannot be equipped even if previously earned");
            var effects=Rules.Effects(earned,unavailable);
            Check(effects[(int)Perk.Simp]==0 && effects[(int)Perk.Mtf]==0 && effects[(int)Perk.Stamina]==0 && effects[(int)Perk.Damage]>.0f,
                "Unavailable perks and inaccessible slots do not apply runtime effects");
            var draft=JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(earned))!;
            Check(unavailable.SanitizeDraft(draft,earned) && draft.Slots[0]==-1 && draft.Slots[1]==-1 && draft.Slots[5]==-1,
                "Client draft hides unsupported equipped perks and unavailable slots");
            Check(earned.Slots[0]==(int)Perk.Simp && Rules.Bonus(earned)==80 && earned.Unlocks.All(b=>b),
                "Mod absence preserves stored progression and permanent quest bonus rewards");
            Check(Rules.Validate(earned,earned,500,new(),unavailable).Length>0 && Rules.Validate(draft,earned,500,new(),unavailable)=="",
                "Backend rejects unsupported loadouts and accepts a supported replacement");
            foreach (bool lotus in new[]{false,true}) foreach (bool aishi in new[]{false,true})
            {
                var support=new ModSupport {Lotus=lotus,Aishi=aishi};
                Check(Rules.Slots(earned,support)==5+(lotus?1:0)+(aishi?1:0),"Slot totals handle every optional-mod combination");
                Check(support.PerkAvailable((int)Perk.Simp)==lotus && support.PerkAvailable((int)Perk.Mtf)==aishi,
                    "Quest catalog visibility handles every optional-mod combination");
            }
            Check(Rules.CanEquip(earned,(int)Perk.Simp,installed.Snapshot(new())) && Rules.Slots(earned,installed.Snapshot(new()))==7,
                "Reinstalling optional mods restores retained unlock access");

            var services=new ServiceCollection().AddLogging().BuildServiceProvider();
            await using var renderer=new HtmlRenderer(services,services.GetRequiredService<ILoggerFactory>());
            async Task<string> Render(IntegrationCatalog integration,PerkSettings draftSettings) => await renderer.Dispatcher.InvokeAsync(async()=>
                (await renderer.RenderComponentAsync<WeaponListEditor>(ParameterView.FromDictionary(new Dictionary<string,object?> {
                    ["Draft"]=draftSettings,["Integration"]=integration,["Nato"]=true
                }))).ToHtmlString());
            string html=await Render(installed,new());
            Check(new[] {"IMPORT ADD","IMPORT OVERRIDE","EXPORT ADD","EXPORT OVERRIDE","AISHI / AUTOMATIC","Aishi Rifle"}.All(html.Contains),
                "Weapon tab renders all four list transfer actions, automatic Aishi badges and readable weapon names");
            Check(!html.Contains("@bind") && !html.Contains("@onclick") && !html.Contains("@onchange"),"Weapon tab binds real interactive event handlers");
            string absentHtml=await Render(missing,new());
            Check(!new[] {"IMPORT ADD","IMPORT OVERRIDE","EXPORT ADD","EXPORT OVERRIDE"}.Any(absentHtml.Contains) && absentHtml.Contains("Skills Extended is not installed"),
                "Weapon tab hides import/export when Skills Extended is absent");
            var editor=new WeaponListEditor();
            typeof(WeaponListEditor).GetProperty(nameof(WeaponListEditor.Draft))!.SetValue(editor,new PerkSettings {UntarWeapons=[first]});
            typeof(WeaponListEditor).GetProperty(nameof(WeaponListEditor.Integration))!.SetValue(editor,installed);
            typeof(WeaponListEditor).GetProperty(nameof(WeaponListEditor.Nato))!.SetValue(editor,true);
            var import=typeof(WeaponListEditor).GetMethod("Import",BindingFlags.Instance|BindingFlags.NonPublic)!;
            await (Task)import.Invoke(editor,[false])!;
            Check(editor.Draft.UntarWeapons!.ToHashSet().SetEquals(new[]{first,second}),"Import merges with existing manually configured weapons");
            editor.Draft.EfreitorWeapons=[first];
            await (Task)import.Invoke(editor,[true])!;
            Check(editor.Draft.UntarWeapons!.SequenceEqual([second]) && editor.Draft.EfreitorWeapons.SequenceEqual([first]),
                "Import override replaces only the editable destination group");
            config.NatoWeapons.Weapons=[];
            await (Task)import.Invoke(editor,[true])!;
            Check(editor.Draft.UntarWeapons is {Length:0},"Import override from an empty group creates an explicit empty manual list");
            Check(installed.Snapshot(editor.Draft).UntarWeapons.ToHashSet().SetEquals([first,second]),
                "Import override retains mandatory Aishi UNTAR eligibility independently of the editable list");
            typeof(WeaponListEditor).GetProperty(nameof(WeaponListEditor.Integration))!.SetValue(editor,unavailableSkills);
            editor.Draft.UntarWeapons=[first];
            await (Task)import.Invoke(editor,[true])!;
            Check(editor.Draft.UntarWeapons.SequenceEqual([first]),"Failed import override preserves the existing draft");
            Check(Rules.Slots(earned,unavailable)==5,"Page editing cannot mutate backend dependency availability");

            // Removing Lotus must never force an unsafe pocket shrink during login.
            MongoId original="627a4e6b255f7527fb05a0f6", equipment="abababababababababababab", pocketId="bcbcbcbcbcbcbcbcbcbcbcbc";
            var pocketsTable=PocketChecks.Table(original,new() {Id=original,Type="Item",Properties=new() {
                Grids=Enumerable.Range(1,4).Select(n=>new Grid {Name="pocket"+n,Properties=new() {CellsH=1,CellsV=1}}).ToArray()
            }});
            var pockets=new PocketVariants(pocketsTable,new FastCloner()); pockets.RegisterTemplates();
            var pmc=new PmcData {Info=new() {Level=20,PrestigeLevel=0},Quests=[],Inventory=new() {
                Equipment=equipment,Items=[new() {Id=pocketId,Template=original,SlotId="Pockets",ParentId=equipment.ToString()}]
            }};
            pockets.ApplyChange(pmc,true);
            pmc.Inventory.Items.Add(new() {Id="dededededededededededede",Template=original,ParentId=pocketId.ToString(),SlotId="pocket2"});
            var saved=PerkState.Create(profile); saved.Rewards[(int)Perk.Simp-Rules.GenericCount]=true; saved.Slots[0]=(int)Perk.Simp;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file,JsonSerializer.Serialize(saved));
            var saveServer=(SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
            var profiles=new ConcurrentDictionary<MongoId,SptProfile>(); profiles[profile]=new() {CharacterData=new() {PmcData=pmc}};
            typeof(SaveServer).GetField("profiles",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.SetValue(saveServer,profiles);
            var perkService=new PerkService(saveServer,pockets:pockets,integrations:missing);
            var view=perkService.Process(profile,loadingProfile:true);
            Check(view.Ok && !view.RelogRequired && pockets.IsExpanded(pmc) && view.Notice.Length>0,
                "Missing Lotus does not trap a profile with occupied expanded pockets in a login/relaunch loop");
            var edit=JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(view.State))!; view.Support.SanitizeDraft(edit,view.State);
            var rejected=perkService.Process(profile,edit,true);
            Check(!rejected.Ok && rejected.Error.Contains("Empty all pockets") && pockets.IsExpanded(pmc),
                "Removing the unavailable pocket perk still requires empty pockets and preserves contents on failure");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root,true);
            foreach (string suffix in new[]{"",".bak",".tmp",".pocket-pending"}) if (File.Exists(file+suffix)) File.Delete(file+suffix);
        }
        return checks;
    }
}
