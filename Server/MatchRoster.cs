using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Servers;

namespace TraktorPerks.Server;

// Fika is optional. Its server determines who shares a match; the HTTP caller supplies no player IDs.
[Injectable(InjectionType.Singleton)]
public sealed class MatchRoster(IServiceProvider services, SaveServer saves)
{
    private readonly ConcurrentDictionary<string, PeerEffects> accepted = new();
    private readonly Lazy<Type?> matchType = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .Select(a => a.GetType("FikaServer.Services.MatchService")).FirstOrDefault(t => t != null));

    public void Observe(string pmcId, float[] effects, PerkSettings? settings = null) => accepted[pmcId] = new PeerEffects
    {
        Armor = Modifiers.Armor(effects[(int)Perk.Model], effects[(int)Perk.Mtf], settings),
        Noise = UniqueBonuses.Bonus(UniqueStat.HoodedNoise, effects[(int)Perk.Hooded], settings)
    };

    private object? Find(MongoId session)
    {
        Type? type = matchType.Value;
        if (type == null) return null;
        object service = services.GetService(type) ?? throw new InvalidOperationException("Fika match service unavailable.");
        var pmc = saves.GetProfile(session)?.CharacterData?.PmcData?.Id;
        if (!pmc.HasValue) return null;
        var id = type.GetMethod("GetMatchIdByProfile")!.Invoke(service, [session]);
        MethodInfo get = type.GetMethod("GetMatch")!;
        return get.Invoke(service, [id ?? pmc.Value]) ?? get.Invoke(service, [session]);
    }

    private static bool Active(object? match)
    {
        if (match == null) return false;
        string? status = match.GetType().GetProperty("Status")!.GetValue(match)?.ToString();
        return status == "LOADING" || status == "IN_GAME";
    }

    public bool? RaidState(MongoId session)
    {
        if (matchType.Value == null) return null;
        object? match = Find(session);
        if (!Active(match)) return false;
        // A hosted match can outlive its host/player. The fallback in Find is also
        // needed by a headless host's peer lookup, but is not proof of participation.
        var members = (IDictionary)match!.GetType().GetProperty("Players")!.GetValue(match)!;
        var characters = saves.GetProfile(session)?.CharacterData;
        var pmc = characters?.PmcData?.Id;
        var scav = characters?.ScavData?.Id;
        return pmc.HasValue && members.Contains(pmc.Value) || scav.HasValue && members.Contains(scav.Value);
    }

    public bool InRaid(MongoId session) => RaidState(session) == true;

    public Dictionary<string, PeerEffects> Read(MongoId session)
    {
        var result = new Dictionary<string, PeerEffects>();
        object? match = Find(session);
        if (!Active(match)) return result;
        var members = (IDictionary)match!.GetType().GetProperty("Players")!.GetValue(match)!;
        foreach (object key in members.Keys)
        {
            string? id = key.ToString();
            if (id == null) continue;
            // A headless host can ask before a human client's first refresh after backend restart.
            // Resolve this cache miss from saved progression, never from caller-supplied effects.
            if (!accepted.ContainsKey(id))
            {
                var member = saves.GetProfiles().FirstOrDefault(p => p.Value.CharacterData?.PmcData?.Id?.ToString() == id);
                if (member.Value != null && services.GetService(typeof(PerkService)) is PerkService service)
                    service.Process(member.Key);
            }
            if (accepted.TryGetValue(id, out var effects)) result[id] = effects;
        }
        return result;
    }
}

