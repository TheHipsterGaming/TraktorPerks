using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TraktorPerks.Server;
using TraktorPerks.Server.Pages;
using TraktorPerks;

internal static class WebChecks
{
    private sealed class UserState : AuthenticationStateProvider
    {
        public ClaimsPrincipal User = new(new ClaimsIdentity());
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(User));
    }

    public static int Run() => RunAsync().GetAwaiter().GetResult();
    private static async Task<int> RunAsync()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        string temporary = Path.Combine(Path.GetTempPath(), "TraktorPerks-page-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = PerkSettingsStore.Open(Path.Combine(temporary, "config.json"));
            var identity = new UserState();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthorizationCore(options => options.AddPolicy("Administrator", policy => policy.RequireRole("Admin")));
            services.AddSingleton(store);
            services.AddSingleton(IntegrationCatalog.Open(PocketChecks.Table("111111111111111111111111",new() { Type="Other" }),new() {Global=[],Menu=[],Languages=[]},null!,
                new Dictionary<string,string> { ["Lotus"]=temporary,["Aishi"]=temporary }));
            services.AddSingleton<AuthenticationStateProvider>(identity);
            await using var provider = services.BuildServiceProvider();
            var pageType = typeof(PerksSettings);
            Check(pageType.GetCustomAttribute<AuthorizeAttribute>()?.Policy == "Administrator", "Mod Page requires the native administrator policy");
            Check(pageType.GetCustomAttribute<RouteAttribute>()?.Template == new Metadata().HomePage, "Mod Pages card points at the compiled settings page");
            await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
            string html = await renderer.Dispatcher.InvokeAsync(async () =>
                (await renderer.RenderComponentAsync<PerksSettings>(ParameterView.Empty)).ToHtmlString());
            Check(Regex.Matches(html, "<input[^>]*type=\"number\"").Count == 50, "Rendered page contains fourteen caps, fourteen point costs, one prestige bonus and twenty-one unique percentage controls");
            Check(html.Contains("id=\"cost-13\"") && html.Contains("id=\"prestige-bonus\"") && html.Contains("60 points before quest rewards"),
                "Point cost controls and the prestige formula example render with default progression");
            Check(Regex.Matches(html, "<input[^>]*type=\"checkbox\"[^>]*checked").Count == 2, "Two independent persistence checkboxes render enabled by default");
            Check(html.Contains("RESET CAP DEFAULTS") && html.Contains("RESET UNIQUE DEFAULTS") && html.Contains("UNTAR CPL WEAPONS") && html.Contains("RUAF EFREITOR WEAPONS"), "Page exposes both resets and the two weapon tabs");
            Check(html.Contains("TRAKTOR / SERVER SETTINGS") && html.Contains("SAVE SETTINGS"), "Settings page renders its branding and save control");

            // Invoke the actual event handler to verify that a forged interactive event also checks authorization.
            object page = Activator.CreateInstance(pageType)!;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            pageType.GetProperty("Store", flags)!.SetValue(page, store);
            pageType.GetProperty("Authentication", flags)!.SetValue(page, identity);
            pageType.GetProperty("Authorization", flags)!.SetValue(page, provider.GetRequiredService<IAuthorizationService>());
            var draft = (PerkSettings)pageType.GetField("draft", flags)!.GetValue(page)!;
            draft.Caps[0] = 90; draft.UniquePercent[0] = 37.5f; draft.Costs[0] = 7; draft.PrestigePointBonus = 3;
            draft.PersistPerkSlotsOnPrestige = false;
            pageType.GetMethod("ResetCaps", flags)!.Invoke(page, null);
            Check(draft.Caps.SequenceEqual(new PerkSettings().Caps) && draft.UniquePercent[0] == 37.5f && !draft.PersistPerkSlotsOnPrestige && draft.PersistQuestPerksOnPrestige,
                "Cap reset restores every cap without changing unique bonuses or either checkbox");
            Check(store.Read().Revision == 0 && !File.Exists(store.FilePath), "Caps reset is a draft change until Save settings");
            draft.Caps[0]=90; draft.UntarWeapons=["111111111111111111111111"];
            pageType.GetMethod("ResetUnique",flags)!.Invoke(page,null);
            Check(draft.UniquePercent.SequenceEqual(UniqueBonuses.Defaults()) && draft.Caps[0]==90 && !draft.PersistPerkSlotsOnPrestige && draft.UntarWeapons.Length==1,
                "Unique reset restores every percentage without changing caps, weapon lists, or persistence choices");
            Check(store.Read().Revision==0,"Unique reset stays in the draft until saved");
            pageType.GetMethod("ResetCosts", flags)!.Invoke(page, null);
            Check(draft.Costs.SequenceEqual(new PerkSettings().Costs) && draft.Caps[0] == 90 && draft.PrestigePointBonus == 3 && !draft.PersistPerkSlotsOnPrestige,
                "Point cost reset preserves caps, prestige bonus and persistence choices");
            Check(store.Read().Revision == 0, "Point cost reset stays in the draft until saved");
            draft.Costs[0] = 3; draft.PrestigePointBonus = 2;
            draft.UniquePercent[0]=37.5f;
            var save = pageType.GetMethod("Save", flags)!;
            await (Task)save.Invoke(page, null)!;
            Check(store.Read().Revision == 0 && !File.Exists(store.FilePath), "Anonymous save event cannot change server settings");
            identity.User = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "player")], "test"));
            await (Task)save.Invoke(page, null)!;
            Check(store.Read().Revision == 0, "Non-administrator account cannot change server settings");
            identity.User = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "test"));
            await (Task)save.Invoke(page, null)!;
            Check(store.Read().Revision == 1 && File.Exists(store.FilePath), "Administrator save event persists accepted settings");
            Check(store.Read().Settings.UniquePercent[0] == 37.5f && !store.Read().Settings.PersistPerkSlotsOnPrestige && store.Read().Settings.PersistQuestPerksOnPrestige,
                "Administrator save preserves independent options and fractional unique percentages");
            Check(store.Read().Settings.Costs[0] == 3 && store.Read().Settings.PrestigePointBonus == 2,
                "Administrator event saves point costs and prestige progression together");
            var exportController=new SkillsExportChecks.Controller();
            const string first="111111111111111111111111",second="222222222222222222222222";
            var exportTable=PocketChecks.Table(first,new() {Id=first,Type="Item",Properties=new() {WeapClass="assaultRifle"}});
            exportTable.Items[second]=new() {Id=second,Type="Item",Properties=new() {WeapClass="smg"}};
            var integration=IntegrationCatalog.Open(exportTable,new() {Global=[],Menu=[],Languages=[]},null!,
                new Dictionary<string,string> {["SkillsExtended"]=temporary},controller:()=>exportController);
            pageType.GetProperty("Integration",flags)!.SetValue(page,integration);
            var exportDraft=(PerkSettings)pageType.GetField("draft",flags)!.GetValue(page)!;
            exportDraft.UntarWeapons=[first];
            var export=pageType.GetMethod("ExportSkills",flags)!;
            identity.User=new(new ClaimsIdentity());
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,false)])!;
            Check(exportController.Writes==0,"Anonymous forged export event cannot change Skills Extended settings");
            identity.User=new(new ClaimsIdentity([new Claim(ClaimTypes.Name,"player")],"test"));
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,false)])!;
            Check(exportController.Writes==0,"Non-administrator export event cannot change Skills Extended settings");
            identity.User=new(new ClaimsIdentity([new Claim(ClaimTypes.Role,"Admin")],"test"));
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,false)])!;
            Check(exportController.Writes==1 && exportController.SkillsConfig.NatoWeapons.Weapons.Contains(first),
                "Administrator export event merges the currently selected NATO weapons");
            Check(store.Read().Revision==1 && pageType.GetField("message",flags)!.GetValue(page)!.ToString()!.Contains("Restart connected game clients"),
                "External export does not implicitly save the Traktor draft and reports the client restart requirement");
            exportController.Conflict=true; exportDraft.UntarWeapons=[first,second];
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,false)])!;
            Check(exportController.Writes==1 && !exportController.SkillsConfig.NatoWeapons.Weapons.Contains(second) &&
                pageType.GetField("message",flags)!.GetValue(page)!.ToString()!.Contains("another editor") &&
                pageType.GetField("exporting",flags)!.GetValue(page) is false,
                "Export conflicts keep existing settings, display the native error and leave the button available for retry");
            identity.User=new(new ClaimsIdentity());
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,true)])!;
            Check(exportController.Writes==1,"Anonymous override event cannot replace external configuration");
            identity.User=new(new ClaimsIdentity([new Claim(ClaimTypes.Name,"player")],"test"));
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,true)])!;
            Check(exportController.Writes==1,"Non-administrator override event cannot replace external configuration");
            identity.User=new(new ClaimsIdentity([new Claim(ClaimTypes.Role,"Admin")],"test"));
            exportController.Conflict=false; exportDraft.UntarWeapons=[second];
            await (Task)export.Invoke(page,[new SkillsExportRequest(true,true)])!;
            Check(exportController.Writes==2 && exportController.SkillsConfig.NatoWeapons.Weapons.SetEquals([second]) && store.Read().Revision==1,
                "Authorized override replaces the destination list without implicitly saving the Traktor draft");
            Check(pageType.GetField("message",flags)!.GetValue(page)!.ToString()!.Contains("1 added, 1 removed"),"Override reports the actual addition and removal counts");
        }
        finally { if (Directory.Exists(temporary)) Directory.Delete(temporary, true); }
        return checks;
    }
}
