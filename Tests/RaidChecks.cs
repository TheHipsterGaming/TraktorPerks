#nullable enable
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HarmonyLib;
using FikaServer.Models.Enums;
using FikaServer.Models.Fika;
using FikaServer.Services;
using SPTarkov.Server.Core.Controllers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Match;
using SPTarkov.Server.Core.Models.Eft.Profile;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils.Cloners;
using TraktorPerks;
using TraktorPerks.Server;

internal static class RaidChecks
{
    private sealed class Services(MatchService matches) : IServiceProvider
    {
        public object? GetService(Type type) => type == typeof(MatchService) ? matches : null;
    }
    private sealed class UnusedCloner : ICloner { public T? Clone<T>(T? value) => throw new NotSupportedException(); }
    private static Task<StartLocalRaidResponseData> startTask = null!;
    private static Task endTask = Task.CompletedTask;
    private static bool failStart;
    private static Action? duringEnd;
    [HarmonyPriority(Priority.Last)]
    private static bool StartFixture(ref Task<StartLocalRaidResponseData> __result)
    {
        if (failStart) throw new InvalidOperationException("Synchronous start failure");
        __result = startTask; return false;
    }
    [HarmonyPriority(Priority.Last)]
    private static bool EndFixture(ref Task __result)
    {
        duringEnd?.Invoke(); __result = endTask; return false;
    }

    public static int Run()
    {
        int checks = 0;
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
        MongoId host = "121212121212121212121212", pmc = "343434343434343434343434", scav = "565656565656565656565656",
            guest = "787878787878787878787878", guestPmc = "909090909090909090909090", guestScav = "abababababababababababab";
        var profiles = new ConcurrentDictionary<MongoId,SptProfile>();
        profiles[host] = new() { CharacterData = new() {
            PmcData = new() { Id = pmc, Info = new() { Level = 20, PrestigeLevel = 0 }, Quests = [] },
            ScavData = new() { Id = scav } } };
        profiles[guest] = new() { CharacterData = new() {
            PmcData = new() { Id = guestPmc, Info = new() { Level = 20, PrestigeLevel = 0 }, Quests = [] },
            ScavData = new() { Id = guestScav } } };
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var saves = (SaveServer)RuntimeHelpers.GetUninitializedObject(typeof(SaveServer));
        typeof(SaveServer).GetField("profiles",fields)!.SetValue(saves,profiles);
        // Use the installed Fika lookup methods, with only their backing state replaced by synthetic profiles.
        var matches = (MatchService)RuntimeHelpers.GetUninitializedObject(typeof(MatchService));
        var table = new ConcurrentDictionary<MongoId,FikaMatch>();
        typeof(MatchService).GetField("<saveServer>P",fields)!.SetValue(matches,saves);
        typeof(MatchService).GetField("<Matches>k__BackingField",fields)!.SetValue(matches,table);
        var match = (FikaMatch)RuntimeHelpers.GetUninitializedObject(typeof(FikaMatch));
        var players = new Dictionary<MongoId,FikaPlayer> { [pmc] = new(), [guestPmc] = new() };
        typeof(FikaMatch).GetProperty(nameof(FikaMatch.Players))!.SetValue(match,players);
        match.Status = EFikaMatchStatus.LOADING;
        table[pmc] = match;
        var roster = new MatchRoster(new Services(matches),saves);
        var pockets = new PocketVariants(PocketChecks.Table("111111111111111111111111",new() { Type = "Other" }),new UnusedCloner());
        pockets.RegisterTemplates();
        var service = new PerkService(saves,roster:roster,pockets:pockets);
        var coordinator = new PocketProfileCoordinator(service,saves,pockets);
        var production = new Harmony("com.traktor.perks.tests.raid-state");
        var fixture = new Harmony("com.traktor.perks.tests.raid-flow");
        var start = typeof(MatchController).GetMethod(nameof(MatchController.StartLocalRaidAsync))!;
        var end = typeof(MatchController).GetMethod(nameof(MatchController.EndLocalRaidAsync))!;
        var controller = RuntimeHelpers.GetUninitializedObject(typeof(MatchController));
        PerkState Draft(MongoId id) => JsonSerializer.Deserialize<PerkState>(JsonSerializer.Serialize(service.Process(id).State))!;
        Task<StartLocalRaidResponseData> Start() => (Task<StartLocalRaidResponseData>)start.Invoke(controller,[host,null,CancellationToken.None])!;
        Task End() => (Task)end.Invoke(controller,[host,null,CancellationToken.None])!;
        try
        {
            coordinator.Install(production);
            fixture.Patch(start,prefix:new HarmonyMethod(typeof(RaidChecks),nameof(StartFixture)));
            fixture.Patch(end,prefix:new HarmonyMethod(typeof(RaidChecks),nameof(EndFixture)));
            startTask = Task.FromResult<StartLocalRaidResponseData>(null!);
            Check(roster.RaidState(host) == true,"Actual Fika loading membership blocks editing");
            Check(!service.Process(host,Draft(host),true).Ok,"Backend rejects loadout saves while joining a Fika raid");
            Start().GetAwaiter().GetResult();
            match.Status = EFikaMatchStatus.IN_GAME;
            Check(!service.Process(host,Draft(host),true).Ok,"Actual Fika raid membership blocks loadout saves");
            players[pmc].IsDead = true;
            Check(!service.Process(host,Draft(host),true).Ok,"Dead/spectating players still in the raid cannot edit");
            players.Remove(pmc);
            Check(matches.GetMatchIdByProfile(host) == null && matches.GetMatch(pmc) != null,
                "Reproduced Fika host match surviving the host's departure");
            Check(roster.RaidState(host) == false && match.Status == EFikaMatchStatus.IN_GAME,
                "Hosted match status does not classify the departed player as in raid");
            Check(RaidSession.For(host).Active,"Reproduced stale native raid flag when no end callback arrives");
            var edit = Draft(host); edit.Slots[0] = (int)Perk.Damage; edit.Points[0] = 3;
            Check(service.Process(host,edit,true).Ok && !RaidSession.For(host).Active,
                "Departed Fika player can save and stale native raid state is reconciled");
            Check(!service.Process(guest,Draft(guest),true).Ok,"Other match participants remain blocked after the host leaves");
            roster.Observe(guestPmc.ToString(),new float[Rules.Catalog.Length]);
            Check(roster.Read(host).ContainsKey(guestPmc.ToString()),"Headless/host peer lookup still works for the surviving match");
            players[scav] = new();
            Check(roster.RaidState(host) == true && !service.Process(host,Draft(host),true).Ok,
                "Scav membership also protects the profile from in-raid edits");
            players.Remove(scav);
            Check(service.Process(host,Draft(host),true).Ok,"Scav departure clears only that profile's raid lock");
            players[pmc] = new();
            Start().GetAwaiter().GetResult();
            match.Status = EFikaMatchStatus.COMPLETE;
            Check(service.Process(host,Draft(host),true).Ok,"Completed Fika matches cannot leave a player locked in raid");
            match.Status = EFikaMatchStatus.IN_GAME;
            Start().GetAwaiter().GetResult();
            table.Clear();
            Check(RaidSession.For(host).Active && roster.RaidState(host) == false,
                "Reproduced extraction/death followed by full Fika match teardown with a stale native flag");
            Check(service.Process(host,Draft(host),true).Ok && !RaidSession.For(host).Active,
                "Loadout saves recover after the entire Fika match/headless session has ended");
            Start().GetAwaiter().GetResult();
            Check(!service.Process(host,Draft(host),true).Ok,"Native/solo raids remain blocked even with Fika installed and no match");
            endTask = Task.CompletedTask;
            End().GetAwaiter().GetResult();
            Check(service.Process(host,Draft(host),true).Ok,"Successful native end restores loadout saving");
            failStart = true;
            bool syncFailure = false;
            try { Start().GetAwaiter().GetResult(); } catch (TargetInvocationException) { syncFailure = true; }
            failStart = false;
            Check(syncFailure && !RaidSession.For(host).Active,"Synchronous native start failure does not leave a stale lock");
            startTask = Task.FromException<StartLocalRaidResponseData>(new IOException("Async start failure"));
            bool asyncFailure = false;
            try { Start().GetAwaiter().GetResult(); } catch (IOException) { asyncFailure = true; }
            Check(asyncFailure && !RaidSession.For(host).Active,"Asynchronous start failure also clears its raid lock");
            startTask = Task.FromResult<StartLocalRaidResponseData>(null!);
            Start().GetAwaiter().GetResult();
            endTask = Task.FromException(new IOException("End save failure"));
            bool endFailure = false;
            try { End().GetAwaiter().GetResult(); } catch (IOException) { endFailure = true; }
            Check(endFailure && RaidSession.For(host).Active,"Failed native end does not open editing during an unfinished solo raid");
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            endTask = completion.Task;
            duringEnd = () => service.BeginRaid(host);
            var previousEnd = End();
            duringEnd = null;
            completion.SetResult(); previousEnd.GetAwaiter().GetResult();
            Check(RaidSession.For(host).Active,"Older end callback captures its original generation and cannot unlock a new raid");
            Check(!service.Process(host,Draft(host),true).Ok,"New raid remains protected after an older end task completes");
            endTask = Task.CompletedTask; End().GetAwaiter().GetResult();
            Check(service.Process(host,Draft(host),true).Ok,"Latest raid's own end unlocks editing normally");
        }
        finally
        {
            production.UnpatchSelf(); fixture.UnpatchSelf();
            typeof(PocketProfileCoordinator).GetField("Current",BindingFlags.Static|BindingFlags.NonPublic)!.SetValue(null,null);
            failStart = false; duringEnd = null;
            foreach (var id in new[] {host,guest})
            {
                var gate = RaidSession.For(id); gate.Finish(gate.Token());
                string path = PerkStorage.StateFile(AppContext.BaseDirectory,id.ToString());
                foreach (string suffix in new[] {"",".bak",".tmp",".pocket-pending"})
                    if (File.Exists(path+suffix)) File.Delete(path+suffix);
            }
        }
        return checks;
    }
}
