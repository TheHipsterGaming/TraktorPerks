#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Nodes;
using TraktorPerks;
using TraktorPerks.Server;

internal static class SkillsExportChecks
{
    public sealed class Group { public HashSet<string> Weapons { get; set; }=[]; public float ErgoMod { get; set; }=.6f; }
    public sealed class Config { public Group NatoWeapons { get; set; }=new(); public Group EasternWeapons { get; set; }=new(); public int OtherSetting { get; set; }=42; }
    public sealed class Snapshot { public Config Skills { get; set; }=new(); public string Server { get; set; }="unchanged"; public int Revision { get; set; } }
    public sealed record Result(bool Success,string Message);
    public sealed class ShallowController
    {
        public Config SkillsConfig { get; }=new();
        public Task<Snapshot> GetSnapshotAsync() => Task.FromResult(new Snapshot {Skills=SkillsConfig});
        public Task<Result> SaveAsync(Snapshot snapshot) => throw new Exception("A live configuration reference must never reach Save.");
    }
    public sealed class Controller
    {
        public Config SkillsConfig { get; private set; }=new();
        public int Writes,Revision; public bool Conflict;
        public Task<Snapshot> GetSnapshotAsync() => Task.FromResult(new Snapshot {Skills=JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(SkillsConfig))!,Revision=Revision});
        public Task<Result> SaveAsync(Snapshot snapshot)
        {
            if (Conflict || snapshot.Revision!=Revision) return Task.FromResult(new Result(false,"Configuration changed in another editor."));
            SkillsConfig=snapshot.Skills; Writes++; Revision++;
            return Task.FromResult(new Result(true,"Saved"));
        }
    }
    public static int Run() => RunAsync().GetAwaiter().GetResult();
    private static async Task<int> RunAsync()
    {
        int checks=0;
        void Check(bool good,string description) { if (!good) throw new Exception(description); checks++; }
        const string first="111111111111111111111111",second="222222222222222222222222",stale="ffffffffffffffffffffffff";
        var controller=new Controller(); controller.SkillsConfig.NatoWeapons.Weapons=[stale]; controller.SkillsConfig.EasternWeapons.Weapons=[second];
        var result=await SkillsExport.MergeAsync(controller,true,[first,first.ToUpperInvariant()]);
        Check(result.Added==1 && result.Total==2 && controller.SkillsConfig.NatoWeapons.Weapons.SetEquals([first,stale]),
            "Export merges selected IDs without dropping existing entries, including currently unavailable weapon templates");
        Check(controller.SkillsConfig.EasternWeapons.Weapons.SetEquals([second]) && controller.SkillsConfig.OtherSetting==42 && controller.SkillsConfig.NatoWeapons.ErgoMod==.6f,
            "NATO export preserves the Eastern group, proficiency bonuses and unrelated settings");
        Check(result.Message.Contains("Restart connected game clients"),"Successful export explains the required Skills Extended client reload");
        result=await SkillsExport.MergeAsync(controller,true,[first]);
        Check(result.Added==0 && controller.Writes==1,"Repeating an export does not duplicate weapons or rewrite the same configuration");
        result=await SkillsExport.MergeAsync(controller,false,[first]);
        Check(result.Added==1 && controller.SkillsConfig.EasternWeapons.Weapons.SetEquals([first,second]) && controller.SkillsConfig.NatoWeapons.Weapons.Contains(stale),
            "Eastern export only changes its matching group");
        int writes=controller.Writes;
        result=await SkillsExport.MergeAsync(controller,false,[]);
        Check(result.Added==0 && controller.Writes==writes && result.Total==2,"Exporting an empty selection cannot clear the destination list");
        controller.Conflict=true;
        bool rejected=false;
        try { await SkillsExport.MergeAsync(controller,false,[stale]); } catch (InvalidOperationException error) {rejected=error.Message.Contains("another editor");}
        Check(rejected && controller.Writes==writes && !controller.SkillsConfig.EasternWeapons.Weapons.Contains(stale),
            "A native revision conflict preserves the live configuration and reports an actionable error");
        rejected=false;
        try { await SkillsExport.MergeAsync(controller,false,["bad id"]); } catch (InvalidOperationException) {rejected=true;}
        Check(rejected && controller.Writes==writes,"Invalid export IDs are rejected without a save");
        rejected=false;
        try { await SkillsExport.MergeAsync(new object(),true,[first]); } catch (InvalidOperationException error) {rejected=error.Message.Contains("compatible configuration save API");}
        Check(rejected,"An incompatible optional mod version fails explicitly instead of editing its files directly");
        var shallow=new ShallowController(); rejected=false;
        try { await SkillsExport.MergeAsync(shallow,true,[first]); } catch (InvalidOperationException) {rejected=true;}
        Check(rejected && shallow.SkillsConfig.NatoWeapons.Weapons.Count==0,"A live rather than detached API snapshot cannot be mutated before saving");
        var replace=new Controller(); replace.SkillsConfig.NatoWeapons.Weapons=[first,stale]; replace.SkillsConfig.EasternWeapons.Weapons=[second];
        result=await SkillsExport.ReplaceAsync(replace,true,[first]);
        Check(result.Added==0 && result.Removed==1 && result.Total==1 && replace.SkillsConfig.NatoWeapons.Weapons.SetEquals([first]),
            "Export override removes destination-only entries even when it adds no new weapons");
        Check(replace.SkillsConfig.EasternWeapons.Weapons.SetEquals([second]) && replace.SkillsConfig.OtherSetting==42 && replace.SkillsConfig.NatoWeapons.ErgoMod==.6f,
            "Export override preserves the other group, proficiency bonuses and unrelated settings");
        result=await SkillsExport.ReplaceAsync(replace,true,[first,first]);
        Check(result.Removed==0 && result.Added==0 && replace.Writes==1,"Repeating an identical override is a no-op");
        result=await SkillsExport.ReplaceAsync(replace,true,[]);
        Check(result.Removed==1 && result.Total==0 && replace.SkillsConfig.NatoWeapons.Weapons.Count==0,"Explicit export override can clear the selected destination group");
        result=await SkillsExport.ReplaceAsync(replace,false,[first,stale]);
        Check(result.Added==2 && result.Removed==1 && replace.SkillsConfig.EasternWeapons.Weapons.SetEquals([first,stale]) && replace.SkillsConfig.NatoWeapons.Weapons.Count==0,
            "Eastern override replaces only the Eastern group and reports additions/removals accurately");
        replace.Conflict=true; rejected=false;
        try { await SkillsExport.ReplaceAsync(replace,false,[second]); } catch (InvalidOperationException) {rejected=true;}
        Check(rejected && replace.Writes==3 && replace.SkillsConfig.EasternWeapons.Weapons.SetEquals([first,stale]),"An override conflict cannot partially replace the live configuration");
        rejected=false;
        try { await SkillsExport.ReplaceAsync(replace,false,["bad id"]); } catch (InvalidOperationException) {rejected=true;}
        Check(rejected && replace.Writes==3,"Invalid override IDs cannot clear or modify the destination");

        var table=PocketChecks.Table(first,new() {Id=first,Type="Item",Properties=new() {WeapClass="assaultRifle"}});
        table.Items[second]=new() {Id=second,Type="Item",Properties=new() {WeapClass="smg"}};
        var integration=IntegrationCatalog.Open(table,new() {Global=[],Menu=[],Languages=[]},null!,new Dictionary<string,string> {["SkillsExtended"]="unused"},controller:()=>controller);
        controller.Conflict=false;
        var draft=new PerkSettings {UntarWeapons=[first,stale]};
        result=await integration.ExportSkillsAsync(draft,true);
        Check(result.Added==0 && draft.UntarWeapons.SequenceEqual([first,stale]),"Export filters unregistered selections without mutating the Traktor draft");
        result=await integration.ExportSkillsAsync(draft,true,true);
        Check(result.Removed==1 && controller.SkillsConfig.NatoWeapons.Weapons.SetEquals([first]) && draft.UntarWeapons.SequenceEqual([first,stale]),
            "Integration export override uses the effective registered selection without modifying the draft");
        var missing=IntegrationCatalog.Open(table,new() {Global=[],Menu=[],Languages=[]},null!,new Dictionary<string,string>());
        rejected=false;
        try { await missing.ExportSkillsAsync(draft,true); } catch (InvalidOperationException error) {rejected=error.Message.Contains("Install Skills Extended");}
        Check(rejected,"Export cannot act on an absent optional mod");
        checks+=await NativeCheck();
        return checks;
    }
    // Exercise the installed mod's actual transaction API using copies in a temporary directory.
    // The test never constructs its startup services or writes to the live mod installation.
    private static async Task<int> NativeCheck()
    {
        const string installed=@"D:\SPT\SPT_Runtime\user\mods\SkillsExtended";
        if (!new[] {"SkillsExtended.Common.dll","SkillsExtended.Server.dll","Resources/Configs/SkillsConfig.json","Resources/Configs/ServerConfig.json"}.All(name=>File.Exists(Path.Combine(installed,name))))
        { Console.WriteLine("Skipped optional native Skills Extended export check: installed fixtures are unavailable."); return 0; }
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-native-skills-export-"+Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            foreach (string name in new[] {"SkillsConfig.json","ServerConfig.json"}) File.Copy(Path.Combine(installed,"Resources/Configs",name),Path.Combine(root,name));
            foreach (string name in new[] {"SkillsExtended.Common.dll","SkillsExtended.Server.dll"})
                if (!AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name==Path.GetFileNameWithoutExtension(name))) AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(installed,name));
            var assembly=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="SkillsExtended.Server");
            if (assembly.GetType("SkillsExtended.Core.Editing.ConfigFiles")==null || assembly.GetType("SkillsExtended.Core.Editing.ConfigStore")==null ||
                assembly.GetType("SkillsExtended.Core.ConfigController")?.GetMethod("GetSnapshotAsync",Type.EmptyTypes)==null)
            { Console.WriteLine("Skipped optional native Skills Extended export check: this installed version has no supported save API."); return 0; }
            object files=Activator.CreateInstance(assembly.GetType("SkillsExtended.Core.Editing.ConfigFiles",true)!,true)!;
            object store=Activator.CreateInstance(assembly.GetType("SkillsExtended.Core.Editing.ConfigStore",true)!,[root,files])!;
            Type type=assembly.GetType("SkillsExtended.Core.ConfigController",true)!;
            object controller=RuntimeHelpers.GetUninitializedObject(type);
            type.GetField("_store",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(controller,store);
            var initial=(Task)type.GetMethod("GetSnapshotAsync")!.Invoke(controller,null)!; await initial;
            object snapshot=initial.GetType().GetProperty("Result")!.GetValue(initial)!;
            type.GetField("_runtime",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(controller,snapshot);
            object live=type.GetProperty("SkillsConfig")!.GetValue(controller)!;
            var before=IntegrationCatalog.ReadSkillGroup(live,false).ToHashSet();
            string beforeServer=File.ReadAllText(Path.Combine(root,"ServerConfig.json"));
            string id="eeeeeeeeeeeeeeeeeeeeeeee";
            var exported=await SkillsExport.MergeAsync(controller,true,[id]);
            if (exported.Added!=1 || !IntegrationCatalog.ReadSkillGroup(type.GetProperty("SkillsConfig")!.GetValue(controller)!,true).Contains(id)) throw new Exception("Native Skills Extended runtime did not receive the exported list.");
            using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"SkillsConfig.json")));
            if (!json.RootElement.GetProperty("NatoWeapons").GetProperty("Weapons").EnumerateArray().Any(v=>v.GetString()==id)) throw new Exception("Native Skills Extended export was not persisted.");
            if (!before.SetEquals(IntegrationCatalog.ReadSkillGroup(type.GetProperty("SkillsConfig")!.GetValue(controller)!,false))) throw new Exception("Native export changed the other proficiency group.");
            if (!JsonNode.DeepEquals(JsonNode.Parse(beforeServer),JsonNode.Parse(File.ReadAllText(Path.Combine(root,"ServerConfig.json"))))) throw new Exception("Native export changed unrelated server settings.");
            if (IntegrationCatalog.ReadSkillGroup(live,true).Contains(id)) throw new Exception("Export mutated the previous runtime snapshot before its save transaction.");
            var replaced=await SkillsExport.ReplaceAsync(controller,true,[id]);
            if (replaced.Removed==0 || !IntegrationCatalog.ReadSkillGroup(type.GetProperty("SkillsConfig")!.GetValue(controller)!,true).SequenceEqual([id])) throw new Exception("Native override did not replace the target list.");
            using var overridden=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"SkillsConfig.json")));
            if (overridden.RootElement.GetProperty("NatoWeapons").GetProperty("Weapons").GetArrayLength()!=1) throw new Exception("Native override did not persist its replacement.");
            await SkillsExport.ReplaceAsync(controller,true,[]);
            if (IntegrationCatalog.ReadSkillGroup(type.GetProperty("SkillsConfig")!.GetValue(controller)!,true).Length!=0) throw new Exception("Native override could not clear an empty selection.");
            if (!before.SetEquals(IntegrationCatalog.ReadSkillGroup(type.GetProperty("SkillsConfig")!.GetValue(controller)!,false)) || !JsonNode.DeepEquals(JsonNode.Parse(beforeServer),JsonNode.Parse(File.ReadAllText(Path.Combine(root,"ServerConfig.json"))))) throw new Exception("Native override changed unrelated settings.");
            Console.WriteLine("Verified Skills Extended's native add/override API: temporary config saved, runtime refreshed, replacement/clearing persisted, other group/server settings preserved; no live mod files changed.");
            return 9;
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
    }
}
