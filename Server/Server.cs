using System.Collections.Concurrent;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Servers;
using SPTarkov.Server.Core.Utils;
using SemanticVersioning;
using SPTarkov.Server.Web;
namespace TraktorPerks.Server;

public sealed class Metadata : IModMetadata, IModBlazorMetadata
{
    public string ModGuid { get; init; } = "com.traktor.perks.server";
    public string Name { get; init; } = "Traktor Perks"; public string Author { get; init; } = "Traktor";
    public List<string>? Contributors { get; init; } = [];
    public SemanticVersioning.Version Version { get; init; } = new("1.0.0");
    public string? WWWRootUrl { get; init; }
    public string? HomePage { get; init; } = "/traktor-perks";
    public string? HomePageDescription { get; init; } = "Configure perk caps, point costs, unique bonuses and prestige progression.";
    public SemanticVersioning.Range SptVersion { get; init; } = new(">=4.1.0 <4.2.0");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; } = [];
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; } = [];
    public string? Url { get; init; } = ""; public string License { get; init; } = "MIT";
}
public sealed class SaveRequest : IRequestData { public PerkState? Loadout { get; set; } }
