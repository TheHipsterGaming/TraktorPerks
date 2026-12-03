using HarmonyLib;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Servers;

namespace TraktorPerks.Server;

[Injectable(InjectionType.Singleton)]
public sealed class PocketProfileCoordinator(PerkService service, SaveServer saves, PocketVariants pockets)
{
    internal static PocketProfileCoordinator? Current;

    public void Install(Harmony harmony)
    {
        Current = this;
        harmony.PatchAll(typeof(PocketProfileCoordinator).Assembly);
    }

    public void PrepareProfile(MongoId session)
    {
        // Wiped/new profiles are handled by SPT's own profile creation flow.
        if (saves.GetProfile(session)?.CharacterData?.PmcData?.Info == null) return;
        var result = service.Process(session, loadingProfile: true);
        if (!result.Ok) throw new InvalidOperationException("Traktor Perks could not prepare pockets safely: " + result.Error);
    }

    public void RecordBeforePrestige(MongoId session)
    {
        // Capture quests turned in since the last client poll, before the native prestige wipes them.
        var result = service.Process(session);
        if (!result.Ok) throw new InvalidOperationException("Traktor Perks could not record progress before prestige: " + result.Error);
    }

    public long BeginRaid(MongoId session) => service.BeginRaid(session);

    public IDisposable BeginProfileDelivery(MongoId session)
    {
        var gate = RaidSession.For(session);
        Monitor.Enter(gate);
        try { PrepareProfile(session); return new Scope(() => Monitor.Exit(gate)); }
        catch { Monitor.Exit(gate); throw; }
    }

    public IDisposable PreserveExpandedPockets(MongoId session)
    {
        var gate = RaidSession.For(session);
        Monitor.Enter(gate);
        try
        {
            var pmc = saves.GetProfile(session)?.CharacterData?.PmcData;
            Item? existing = pmc != null && pockets.IsExpanded(pmc) ? PocketVariants.Pocket(pmc) : null;
            MongoId template = existing?.Template ?? default;
            return new Scope(() => {
                try
                {
                    // SVM's GetPrestige prefix normalizes pockets even though this is a read operation.
                    // Preserve only an already-expanded PMC item, without changing its identity or children.
                    var current = pmc == null ? null : PocketVariants.Pocket(pmc);
                    if (existing != null && current?.Id == existing.Id) current.Template = template;
                }
                finally { Monitor.Exit(gate); }
            });
        }
        catch { Monitor.Exit(gate); throw; }
    }

    private sealed class Scope(Action release) : IDisposable
    {
        private Action? action = release;
        public void Dispose() => Interlocked.Exchange(ref action, null)?.Invoke();
    }
}

[HarmonyPatch(typeof(PrestigeController), nameof(PrestigeController.ObtainPrestige))]
internal static class RecordPerksBeforePrestige
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MongoId __0) => PocketProfileCoordinator.Current?.RecordBeforePrestige(__0);
}

[HarmonyPatch(typeof(PrestigeController), nameof(PrestigeController.GetPrestige))]
internal static class PreservePocketsOnPrestigeRead
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MongoId sessionId, out IDisposable? __state) =>
        __state = PocketProfileCoordinator.Current?.PreserveExpandedPockets(sessionId);

    [HarmonyPriority(Priority.Last)]
    private static Exception? Finalizer(Exception? __exception, IDisposable? __state)
    {
        __state?.Dispose();
        return __exception;
    }
}

[HarmonyPatch(typeof(ProfileHelper), nameof(ProfileHelper.GetCompleteProfile))]
internal static class PreparePocketsForClient
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(MongoId __0, out IDisposable? __state) =>
        __state = PocketProfileCoordinator.Current?.BeginProfileDelivery(__0);

    private static Exception? Finalizer(Exception? __exception, IDisposable? __state)
    {
        __state?.Dispose();
        return __exception;
    }
}
