using System.Text.Json;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace TraktorPerks.Server;

// Write-ahead intent makes the profile save and the separate perk file recoverable.
// Never delete a pending intent on failure: replay it before accepting a new edit.
public sealed class PocketCommit(PocketVariants pockets)
{
    public static string PendingPath(string stateFile) => stateFile + ".pocket-pending";

    public void Execute(string stateFile, PerkState state, PmcData pmc, Action saveProfile, bool restoringProfile = false)
    {
        string validation = pockets.ValidateChange(pmc, state.Slots.Contains((int)Perk.Simp), restoringProfile);
        if (validation.Length != 0) throw new InvalidOperationException(validation);
        Write(PendingPath(stateFile), state);
        Replay(stateFile, state, pmc, saveProfile, restoringProfile);
    }

    public PerkState? Recover(string stateFile, string profileId, PmcData pmc, Action saveProfile, bool restoringProfile = false)
    {
        string journal = PendingPath(stateFile);
        if (!File.Exists(journal)) return null;
        var state = JsonSerializer.Deserialize<PerkState>(File.ReadAllText(journal))
            ?? throw new InvalidDataException("Empty pocket recovery file.");
        if (state.Schema != Rules.Schema || state.Profile != profileId ||
            state.Unlocks?.Length != Rules.QuestIds.Length ||
            state.Rewards?.Length != Rules.Catalog.Length - Rules.GenericCount ||
            state.QuestUnlocks != null && state.QuestUnlocks.Length != state.Rewards.Length ||
            Rules.Validate(state, state, int.MaxValue, new PerkSettings { Caps = Enumerable.Range(0, Rules.GenericCount).Select(PerkSettings.Limit).ToArray() }).Length != 0)
            throw new InvalidDataException("Invalid pocket recovery file. Restore your matching profile and perk backups.");
        Replay(stateFile, state, pmc, saveProfile, restoringProfile);
        return state;
    }

    private void Replay(string stateFile, PerkState state, PmcData pmc, Action saveProfile, bool restoringProfile)
    {
        pockets.ApplyChange(pmc, state.Slots.Contains((int)Perk.Simp), restoringProfile);
        saveProfile();
        Write(stateFile, state);
        File.Delete(PendingPath(stateFile));
    }

    internal static void Write(string file, PerkState state)
    {
        string temporary = file + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(file)) File.Replace(temporary, file, file + ".bak");
        else File.Move(temporary, file);
    }
}
