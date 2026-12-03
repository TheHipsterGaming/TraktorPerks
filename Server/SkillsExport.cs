using System.Reflection;

namespace TraktorPerks.Server;

public sealed record SkillsExportResult(int Added,int Removed,int Total,string Message);
public sealed record SkillsExportRequest(bool Nato,bool Overwrite);

// Use the optional mod's snapshot/save API so its revision checks, file transaction,
// runtime refresh and Saved event remain in charge of committing configuration.
public static class SkillsExport
{
    private const string Unsupported="This Skills Extended version does not expose a compatible configuration save API. Update Skills Extended to enable export.";
    private static object Required(object target,string property) => target.GetType().GetProperty(property)?.GetValue(target)
        ?? throw new InvalidOperationException(Unsupported);
    private static async Task<object> Invoke(object target,MethodInfo method,params object[] args)
    {
        Task task;
        try { task=method.Invoke(target,args) as Task ?? throw new InvalidOperationException(Unsupported); }
        catch (TargetInvocationException error) { throw new InvalidOperationException(error.InnerException?.Message ?? error.Message,error.InnerException); }
        await task.ConfigureAwait(false);
        return Required(task,"Result");
    }
    public static Task<SkillsExportResult> MergeAsync(object controller,bool nato,IEnumerable<string> selected) => ApplyAsync(controller,nato,selected,false);
    public static Task<SkillsExportResult> ReplaceAsync(object controller,bool nato,IEnumerable<string> selected) => ApplyAsync(controller,nato,selected,true);
    private static async Task<SkillsExportResult> ApplyAsync(object controller,bool nato,IEnumerable<string> selected,bool overwrite)
    {
        string groupName=nato ? "NATO" : "Eastern";
        var read=controller.GetType().GetMethod("GetSnapshotAsync",Type.EmptyTypes) ?? throw new InvalidOperationException(Unsupported);
        object snapshot=await Invoke(controller,read).ConfigureAwait(false);
        var save=controller.GetType().GetMethod("SaveAsync",[snapshot.GetType()]) ?? throw new InvalidOperationException(Unsupported);
        object config=Required(snapshot,"Skills");
        object group=Required(config,nato ? "NatoWeapons" : "EasternWeapons");
        object? live=controller.GetType().GetProperty("SkillsConfig")?.GetValue(controller);
        if (ReferenceEquals(config,live) || live!=null && ReferenceEquals(group,Required(live,nato ? "NatoWeapons" : "EasternWeapons")))
            throw new InvalidOperationException(Unsupported);
        var weapons=group.GetType().GetProperty("Weapons");
        if (weapons?.CanWrite!=true || !weapons.PropertyType.IsAssignableFrom(typeof(HashSet<string>))) throw new InvalidOperationException(Unsupported);
        var existing=IntegrationCatalog.ReadSkillGroup(config,nato).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var target=overwrite ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : new HashSet<string>(existing,StringComparer.OrdinalIgnoreCase);
        foreach (string id in selected)
        {
            if (id==null || id.Length!=24 || !id.All(Uri.IsHexDigit)) throw new InvalidOperationException("Export contains an invalid weapon template ID.");
            target.Add(id.ToLowerInvariant());
        }
        int added=target.Except(existing,StringComparer.OrdinalIgnoreCase).Count();
        int removed=existing.Except(target,StringComparer.OrdinalIgnoreCase).Count();
        if (added==0 && removed==0) return new(0,0,target.Count,"Skills Extended's "+groupName+" list already "+(overwrite ? "matches the current selection" : "contains every selected weapon")+". No configuration changes were needed.");
        // GetSnapshotAsync returns a detached draft. Never mutate the live SkillsConfig object.
        weapons.SetValue(group,target);
        object result=await Invoke(controller,save,snapshot).ConfigureAwait(false);
        if (Required(result,"Success") is not true)
            throw new InvalidOperationException(result.GetType().GetProperty("Message")?.GetValue(result)?.ToString() ?? "Skills Extended rejected the export. Reload its configuration and try again.");
        string change=overwrite ? "Replaced Skills Extended's "+groupName+" list with "+target.Count+" weapon(s): "+added+" added, "+removed+" removed." :
            "Exported "+added+" new weapon(s) to Skills Extended's "+groupName+" list ("+target.Count+" total). Existing entries were preserved.";
        return new(added,removed,target.Count,change+" Restart connected game clients to load the updated Skills Extended settings.");
    }
}
