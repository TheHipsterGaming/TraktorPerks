using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils.Cloners;
using TraktorPerks;
using TraktorPerks.Server;
using Path=System.IO.Path;

internal static class DeletedDataChecks
{
    private static readonly MongoId Session="efefefefefefefefefefefef";
    private static SaveServer saves=null!;
    private static PmcData pmc=null!;
    private static int writes;
    private static bool Save(SaveServer __instance,ref Task<long> __result)
    {
        if (!ReferenceEquals(__instance,saves)) return true;
        writes++; __result=Task.FromResult(0L); return false;
    }
    private static bool Deliver(MongoId __0,ref List<PmcData> __result)
    {
        if (__0!=Session) return true;
        __result=[new FastCloner().Clone(pmc)!]; return false;
    }
    public static int Run()
    {
        int checks=0;
        void Check(bool value,string label) { if (!value) throw new Exception(label); checks++; }
        var fixture=new Harmony("com.traktor.perks.tests.deleted-data");
        var production=new Harmony("com.traktor.perks.tests.orphan-pockets");
        string file=PerkStorage.StateFile(AppContext.BaseDirectory,Session.ToString());
        foreach (string suffix in new[]{"",".bak",".tmp",".pocket-pending"}) if (File.Exists(file+suffix)) File.Delete(file+suffix);
        MongoId original="627a4e6b255f7527fb05a0f6", equipment="abababababababababababab", pocketId="bcbcbcbcbcbcbcbcbcbcbcbc";
        var table=PocketChecks.Table(original,new() {Id=original,Type="Item",Properties=new() {
            Grids=Enumerable.Range(1,4).Select(n=>new Grid {Name="pocket"+n,Properties=new() {CellsH=1,CellsV=1}}).ToArray()
        }});
        var pockets=new PocketVariants(table,new FastCloner()); pockets.RegisterTemplates();
        var pocket=new Item {Id=pocketId,Template=original,ParentId=equipment.ToString(),SlotId="Pockets"};
        var child=new Item {Id="dededededededededededede",Template=original,ParentId=pocketId.ToString(),SlotId="pocket2"};
        pmc=new() {Info=new() {Level=40,PrestigeLevel=3},Quests=[],Inventory=new() {Equipment=equipment,Items=[pocket,child]}};
        pockets.ApplyChange(pmc,true,restoringProfile:true);
        MongoId expanded=pocket.Template;
        saves=(SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
        var profiles=new ConcurrentDictionary<MongoId,SptProfile>(); profiles[Session]=new() {CharacterData=new() {PmcData=pmc}};
        typeof(SaveServer).GetField("profiles",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.SetValue(saves,profiles);
        var service=new PerkService(saves,pockets:pockets);
        var coordinator=new PocketProfileCoordinator(service,saves,pockets);
        var native=typeof(ProfileHelper).GetMethod(nameof(ProfileHelper.GetCompleteProfile))!;
        var helper=RuntimeHelpers.GetUninitializedObject(typeof(ProfileHelper));
        writes=0;
        try
        {
            fixture.Patch(typeof(SaveServer).GetMethod(nameof(SaveServer.SaveProfileAsync))!,prefix:new HarmonyMethod(typeof(DeletedDataChecks),nameof(Save)));
            fixture.Patch(native,prefix:new HarmonyMethod(typeof(DeletedDataChecks),nameof(Deliver)) {priority=Priority.Last});
            coordinator.Install(production);
            var early=service.Process(Session);
            Check(early.Ok && !early.RelogRequired && early.PocketsExpanded==true && early.Notice.Length>0,"Missing perk file plus expanded pockets connects without a forced relaunch loop");
            Check(early.State.Points.All(p=>p==0) && !early.State.Rewards.Any(b=>b) && !early.State.Slots.Contains((int)Perk.Simp) && early.Budget==160,"Recovery reconstructs level budget without inventing lost allocations or quest rewards");
            Check(pocket.Template==expanded && pmc.Inventory!.Items!.Contains(child) && writes==0,"Early recovery reads never resize or rewrite occupied inventory");
            Check(LoadoutEditor.NeedsPocketReload(early.State,early),"Save-and-quit detection uses physical expanded pockets even when saved slots are empty");
            for (int attempt=0;attempt<5;attempt++)
            {
                var delivered=(List<PmcData>)native.Invoke(helper,[Session])!;
                var accepted=service.Process(Session);
                Check(delivered[0].Inventory!.Items!.Any(i=>i.Id==child.Id) && delivered[0].Inventory.Items.Any(i=>i.Id==pocketId && i.Template==expanded),"Real native profile delivery preserves orphaned expanded pockets and contents");
                Check(accepted.Ok && !accepted.RelogRequired && writes==0,"Repeated recovery login and refresh stay usable without profile writes");
            }
            var current=service.Process(Session);
            string before=File.ReadAllText(file);
            var blocked=service.Process(Session,current.State,true);
            Check(!blocked.Ok && blocked.Error.Contains("Empty all pockets") && !blocked.RelogRequired,"Removing orphaned expansion requires empty pockets and returns a usable error");
            Check(File.ReadAllText(file)==before && pocket.Template==expanded && writes==0,"Rejected cleanup changes neither progression nor inventory");
            pmc.Inventory.Items.Remove(child);
            var removed=service.Process(Session,current.State,true);
            Check(removed.Ok && removed.RelogRequired && removed.PocketsExpanded==false && pocket.Template==original && writes==1,"Explicit empty-pocket cleanup restores normal template and requests one relaunch");
            native.Invoke(helper,[Session]);
            Check(service.Process(Session).Ok && !service.Process(Session).RelogRequired,"Cleanup remains stable after native profile reload");
            // Handle an empty state already recreated by an older version's failed background poll.
            pocket.Template=expanded; pmc.Inventory.Items.Add(child);
            native.Invoke(helper,[Session]);
            current=service.Process(Session);
            Check(current.Ok && current.PocketsExpanded==true && writes==1,"Already-recreated empty state recovers without requiring the file to be absent");
            pmc.Quests.Add(new() {QId=Rules.Catalog[(int)Perk.Simp].QuestId,Status=QuestStatusEnum.Success,StartTime=0,StatusTimers=new()});
            current=service.Process(Session);
            var draft=JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(current.State))!;
            draft.Slots[0]=(int)Perk.Simp;
            Check(!LoadoutEditor.NeedsPocketReload(draft,current),"Re-equipping an unlocked perk keeps an already loaded expansion without an unnecessary quit");
            var kept=service.Process(Session,draft,true);
            Check(kept.Ok && !kept.RelogRequired && kept.State.Slots[0]==(int)Perk.Simp && writes==1 && pmc.Inventory.Items.Contains(child),"Unlocked perk can be re-equipped with contents intact and no inventory rewrite");
            string acceptedFile=File.ReadAllText(file);
            File.WriteAllText(file,"corrupt JSON");
            Check(!service.Process(Session).Ok && File.ReadAllText(file)=="corrupt JSON", "Existing corrupt state fails closed rather than being silently reset");
            File.WriteAllText(file,acceptedFile);
            var legacyView=new PerkView {State=draft};
            Check(!LoadoutEditor.NeedsPocketReload(draft,legacyView),"Older backend responses retain the previous logical-slot fallback");
        }
        finally
        {
            production.UnpatchSelf(); fixture.UnpatchSelf();
            typeof(PocketProfileCoordinator).GetField("Current",BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,null);
            foreach (string suffix in new[]{"",".bak",".tmp",".pocket-pending"}) if (File.Exists(file+suffix)) File.Delete(file+suffix);
        }
        return checks;
    }
}
