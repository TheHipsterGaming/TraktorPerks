using System.Collections.Concurrent;
using System.Text.Json;
using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Quest;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;

namespace TraktorPerks.Server;

public sealed class RaidSession
{
    internal static readonly ConcurrentDictionary<string, RaidSession> Sessions = new();
    public static RaidSession For(MongoId id) => Sessions.GetOrAdd(id.ToString(), _ => new());
    private long generation;
    private bool fikaManaged;
    public bool Active { get; private set; }
    public long Begin(bool inFikaMatch = false) { lock (this) { Active = true; fikaManaged = inFikaMatch; return ++generation; } }
    public long Token() { lock (this) return generation; }
    public void Finish(long token) { lock (this) { if (token == generation) Active = false; } }
    public bool Reconcile(bool? fikaActive)
    {
        lock (this)
        {
            if (fikaActive == true) { fikaManaged = true; return true; }
            // Fika can retain its hosted match after a player leaves, and some exit paths
            // do not complete the matching native end callback. Clear only a known Fika raid.
            // A native/solo raid that has no Fika membership must remain protected.
            if (fikaActive == false && fikaManaged) { Active = false; fikaManaged = false; }
            return Active;
        }
    }
}

[Injectable(InjectionType.Singleton)]
public sealed class LifecycleHooks(PocketProfileCoordinator coordinator) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        PerkStorage.MigrateAll(AppContext.BaseDirectory,cancellationToken);
        coordinator.Install(new Harmony("com.traktor.perks.server"));
        return Task.CompletedTask;
    }
}

[HarmonyPatch(typeof(MatchController), nameof(MatchController.StartLocalRaidAsync))]
internal static class StartRaid
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MongoId sessionId, out long __state) => __state =
        PocketProfileCoordinator.Current?.BeginRaid(sessionId) ?? RaidSession.For(sessionId).Begin();
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(MongoId sessionId, long __state, ref Task<StartLocalRaidResponseData> __result) =>
        __result = Observe(__result, RaidSession.For(sessionId), __state);
    private static async Task<StartLocalRaidResponseData> Observe(Task<StartLocalRaidResponseData> task, RaidSession state, long token)
    {
        try { return await task.ConfigureAwait(false); }
        catch { state.Finish(token); throw; }
    }
    private static Exception? Finalizer(MongoId sessionId, long __state, Exception? __exception)
    {
        if (__exception != null) RaidSession.For(sessionId).Finish(__state);
        return __exception;
    }
}

[HarmonyPatch(typeof(MatchController), nameof(MatchController.EndLocalRaidAsync))]
internal static class EndRaid
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MongoId sessionId, out long __state) => __state = RaidSession.For(sessionId).Token();
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(MongoId sessionId, long __state, ref Task __result)
    {
        var state = RaidSession.For(sessionId);
        __result = Observe(__result, state, __state);
    }
    private static async Task Observe(Task task, RaidSession state, long token)
    {
        await task.ConfigureAwait(false);
        state.Finish(token);
    }
}

[Injectable(InjectionType.Singleton)]
public sealed class PerkService(SaveServer saves, QuestHelper? questHelper = null, MatchRoster? roster = null,
    PocketVariants? pockets = null, PerkSettingsStore? settingsStore = null, IntegrationCatalog? integrations = null)
{
    public long BeginRaid(MongoId session)
    {
        var state = RaidSession.For(session);
        lock (state) return state.Begin(roster?.RaidState(session) == true);
    }
    private static readonly JsonSerializerOptions Formatting = new() { WriteIndented = true };
    private readonly Lazy<string[]> missing = new(() =>
    {
        if (questHelper == null) return [];
        var installed = questHelper.GetQuestsFromDb().Select(q => q.Id.ToString()).ToHashSet();
        return Rules.QuestIds.Zip(Rules.UnlockNames).Concat(Rules.Catalog.Skip(Rules.GenericCount)
            .Select(d => (d.QuestId, d.Quest))).Where(pair => !installed.Contains(pair.Item1))
            .Select(pair => $"{pair.Item2} ({pair.Item1})").ToArray();
    });

    public PerkView Process(MongoId session, PerkState? candidate = null, bool save = false, bool loadingProfile = false)
    {
        string id = session.ToString();
        if (id.Length != 24 || id.Any(c => !Uri.IsHexDigit(c))) return new() { Error = "Invalid profile session." };
        var raid = RaidSession.For(session);
        lock (raid)
        {
            var settingsSnapshot = settingsStore?.Read() ?? new SettingsSnapshot(0, new PerkSettings());
            var settings = settingsSnapshot.Settings;
            var support = new ModSupport();
            bool relog = false;
            string? pendingFile = null;
            try
            {
                support = integrations?.Snapshot(settings) ?? support;
                var profile = saves.GetProfile(session);
                var pmc = profile?.CharacterData?.PmcData;
                if (pmc?.Info == null) return new() { Error = "PMC profile is not ready." };
                bool inRaid = raid.Reconcile(roster?.RaidState(session));
                if (save && inRaid) return new() { Error = "Loadouts can only be saved outside a raid." };
                int level = Math.Max(1, pmc.Info.Level ?? 1);
                int prestige = Math.Max(0, pmc.Info.PrestigeLevel ?? 0);
                int baseBudget = Rules.Budget(level, prestige, settings);
                string file = PerkStorage.StateFile(AppContext.BaseDirectory, id);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                pendingFile = PocketCommit.PendingPath(file);
                void SaveProfile() => saves.SaveProfileAsync(session).GetAwaiter().GetResult();
                if (File.Exists(pendingFile))
                {
                    if (inRaid) return new() { Error = "A pocket change is pending. Finish the raid and relog before editing perks." };
                    if (!loadingProfile) return new() { Error = "A pocket change is waiting for profile loading. Relaunch the game to recover it.", RelogRequired = save };
                    if (pockets == null) throw new InvalidOperationException("Pocket recovery service is unavailable.");
                    new PocketCommit(pockets).Recover(file, id, pmc, SaveProfile, restoringProfile: true);
                    relog = true;
                    // A previous attempt has now committed; the caller must refresh its revision.
                    save = false;
                }
                bool exists = File.Exists(file);
                var state = exists ? JsonSerializer.Deserialize<PerkState>(File.ReadAllText(file))
                    ?? throw new InvalidDataException("Empty saved state.") : PerkState.Create(id);
                string before = JsonSerializer.Serialize(state);
                Rules.Reconcile(state, id, baseBudget, pmc.Quests?.Where(q => q.Status == QuestStatusEnum.Success)
                    .Select(q => q.QId.ToString()) ?? [], settings, prestige);
                if (before != JsonSerializer.Serialize(state))
                {
                    state.Revision = checked(state.Revision + 1);
                    Persist(file, state);
                }
                else if (!exists) Persist(file, state);
                int budget = checked(baseBudget + Rules.Bonus(state));
                if (save)
                {
                    string error = Rules.Validate(candidate!, state, budget, settings, support);
                    if (error.Length > 0) return new() { Error = error };
                    bool wanted = candidate!.Slots.Contains((int)Perk.Simp);
                    if (pockets == null && (wanted || state.Slots.Contains((int)Perk.Simp)))
                        return new() { Error = "Pocket service is unavailable. Restart the backend." };
                    bool changedPockets = pockets != null && wanted != pockets.IsExpanded(pmc);
                    if (changedPockets)
                    {
                        error = pockets!.ValidateChange(pmc, wanted);
                        if (error.Length != 0) return new() { Error = error };
                    }
                    state.Points = (int[])candidate!.Points.Clone();
                    state.Slots = (int[])candidate.Slots.Clone();
                    state.Revision = checked(state.Revision + 1);
                    if (changedPockets)
                    {
                        new PocketCommit(pockets!).Execute(file, state, pmc, SaveProfile);
                        relog = true;
                    }
                    else Persist(file, state);
                }
                // A background state read must not resize inventory after the client has loaded it.
                // Restore saved layouts only in the native profile-delivery path, before its clone/serialization.
                bool expanded=pockets?.IsExpanded(pmc)==true;
                bool wantsExpanded=state.Slots.Contains((int)Perk.Simp);
                // Deleting/replacing the old mod folder could erase its state while the profile
                // retained expanded pockets. Keep that valid inventory visible until an explicit
                // save can safely reconcile it. Never infer quest rewards or shrink on a read/login.
                bool orphanedExpansion=expanded && !wantsExpanded;
                if (!inRaid && pockets != null && expanded != wantsExpanded && !orphanedExpansion)
                {
                    if (!loadingProfile) return new() { Error = "Pocket layout is waiting for profile loading. Relaunch the game if this persists." };
                    string error = pockets.ValidateChange(pmc, state.Slots.Contains((int)Perk.Simp), restoringProfile: true);
                    if (error.Length != 0) return new() { Error = error };
                    new PocketCommit(pockets).Execute(file, state, pmc, SaveProfile, restoringProfile: true);
                    relog = true;
                }
                var effects = Rules.Effects(state,support);
                if (pmc.Id.HasValue) roster?.Observe(pmc.Id.Value.ToString(), effects, settings);
                string notice = orphanedExpansion ?
                    "Existing expanded pockets were preserved because this loadout does not equip the pocket perk. Empty all pockets and Save to remove the expansion, or equip the perk to keep it if unlocked." :
                    !support.Lotus && state.Slots.Contains((int)Perk.Simp) ?
                    "Empty your pockets, then save and relaunch to safely remove the previous pocket expansion." : support.Warning;
                return new() { Ok = true, PmcId = pmc.Id?.ToString() ?? "", Level = level, Prestige = prestige, Budget = budget, SlotCount = Rules.Slots(state,support),
                    State = state, Effects = effects, MissingQuests = missing.Value.Where(q =>
                        !Rules.QuestIds.Where((_,i)=>!support.MilestoneAvailable(i)).Any(q.Contains) &&
                        !Rules.Catalog.Where((_,i)=>!support.PerkAvailable(i)).Any(d=>q.Contains(d.QuestId))).ToArray(), RelogRequired = relog && !loadingProfile,
                    Settings = settings, SettingsRevision = settingsSnapshot.Revision, Support = support, Notice = notice,
                    PocketsExpanded = pockets?.IsExpanded(pmc)==true };
            }
            catch (Exception e)
            {
                bool pending = pendingFile != null && File.Exists(pendingFile);
                return new() { Error = "Perk request failed: " + e.Message +
                    (pending ? " A pocket change is pending recovery. Relog before using your inventory, then reopen perks." : ""),
                    RelogRequired = !loadingProfile && (relog || pending) };
            }
        }
    }

    private static void Persist(string file, PerkState state)
    {
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(state, Formatting));
        if (File.Exists(file)) File.Replace(tmp, file, file + ".bak");
        else File.Move(tmp, file);
    }
}

[Injectable(InjectionType.Singleton)]
public sealed class PerkRouter(JsonUtil json, PerkService service, MatchRoster roster) : StaticRouter(json, new RouteAction[] {
    new RouteAction<EmptyRequestData>("/traktor/perks/state", (url,info,session,output,cancel) =>
        ValueTask.FromResult(JsonSerializer.Serialize(service.Process(session)))),
    new RouteAction<EmptyRequestData>("/traktor/perks/peers", (url,info,session,output,cancel) =>
        ValueTask.FromResult(JsonSerializer.Serialize(roster.Read(session)))),
    new RouteAction<SaveRequest>("/traktor/perks/save", (url,info,session,output,cancel) =>
        ValueTask.FromResult(JsonSerializer.Serialize(service.Process(session,info.Loadout,true))))
});

