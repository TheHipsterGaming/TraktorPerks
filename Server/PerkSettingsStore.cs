using System.Text.Json;
using SPTarkov.DI.Annotations;

namespace TraktorPerks.Server;

public sealed record SettingsSnapshot(int Revision, PerkSettings Settings);

[Injectable(InjectionType.Singleton)]
public sealed class PerkSettingsStore
{
    private readonly object gate = new();
    private PerkSettings current;
    private int revision;
    public string FilePath { get; }
    private static readonly JsonSerializerOptions Formatting = new() { WriteIndented = true };

    public PerkSettingsStore() : this(PerkStorage.ConfigFile(AppContext.BaseDirectory,
        Path.Combine(Path.GetDirectoryName(typeof(PerkSettingsStore).Assembly.Location)!, "config.json"))) { }
    private PerkSettingsStore(string file)
    {
        FilePath = file;
        current = new();
        if (File.Exists(file))
        {
            string json = File.ReadAllText(file);
            current = JsonSerializer.Deserialize<PerkSettings>(json) ?? throw new InvalidDataException("Empty Traktor Perks config.");
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            // Upgrade the untouched old factory price set once. Customized prices remain
            // authoritative, including a deliberate cost of one saved by the new web page.
            var oldCosts = Rules.Catalog.Take(Rules.GenericCount).Select(d=>d.Cost).ToArray();
            oldCosts[(int)Perk.Damage] = 1;
            if (!root.TryGetProperty(nameof(PerkSettings.CostDefaultsVersion), out _) && root.TryGetProperty(nameof(PerkSettings.Costs), out _) &&
                current.Costs != null && current.Costs.SequenceEqual(oldCosts)) current.Costs[(int)Perk.Damage] = 2;
            current.CostDefaultsVersion = 2;
            // Migrate the 0.4.0 combined option. Explicit new options always take precedence.
            if (root.TryGetProperty("PersistQuestUnlocksOnPrestige", out var legacy))
            {
                bool enabled = legacy.GetBoolean();
                if (!root.TryGetProperty(nameof(PerkSettings.PersistPerkSlotsOnPrestige), out _)) current.PersistPerkSlotsOnPrestige = enabled;
                if (!root.TryGetProperty(nameof(PerkSettings.PersistQuestPerksOnPrestige), out _)) current.PersistQuestPerksOnPrestige = enabled;
            }
        }
        string error = current.Validate();
        if (error.Length != 0) throw new InvalidDataException("Traktor Perks config: " + error);
        WeaponAssignments.Normalize(current);
    }
    public static PerkSettingsStore Open(string file) => new(file);
    public SettingsSnapshot Read() { lock (gate) return new(revision, current.Copy()); }

    public SettingsSnapshot Save(PerkSettings settings, int expectedRevision)
    {
        string error = settings.Validate();
        if (error.Length != 0) throw new InvalidOperationException(error);
        var next = settings.Copy();
        WeaponAssignments.Normalize(next);
        lock (gate)
        {
            if (expectedRevision != revision) throw new InvalidOperationException("Settings changed in another page. Reload before saving.");
            int nextRevision = checked(revision + 1);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(next, Formatting));
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, FilePath + ".bak");
            else File.Move(temporary, FilePath);
            current = next;
            revision = nextRevision;
            return new(revision, current.Copy());
        }
    }
}
