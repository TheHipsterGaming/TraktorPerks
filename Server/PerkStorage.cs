namespace TraktorPerks.Server;

public static class PerkStorage
{
    public static string DataDirectory(string baseDirectory) => Path.Combine(baseDirectory,"user","TraktorPerks","data");
    private static bool ValidId(string id) => id.Length==24 && id.All(Uri.IsHexDigit);
    private static bool HasState(string file) => File.Exists(file) || File.Exists(PocketCommit.PendingPath(file));

    private static void CopyOnce(string source,string destination)
    {
        if (!File.Exists(source) || File.Exists(destination)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temporary=destination+".migration-tmp";
        File.Copy(source,temporary,true);
        File.Move(temporary,destination);
    }

    // Keep live data outside the replaceable DLL/config-default folder.
    public static string StateFile(string baseDirectory, string profileId)
    {
        if (!ValidId(profileId)) throw new ArgumentException("Invalid perk profile ID.",nameof(profileId));
        string current=Path.Combine(DataDirectory(baseDirectory),profileId+".json");
        lock (RaidSession.For(profileId))
        {
            if (HasState(current)) return current;
            var oldFiles=new[] {"TraktorPerks","WintersPerks"}.Select(mod=>Path.Combine(baseDirectory,"user","mods",mod,"data",profileId+".json")).ToArray();
            string? old=oldFiles.FirstOrDefault(HasState) ?? oldFiles.FirstOrDefault(file=>File.Exists(file+".bak"));
            if (old==null) return current;
            // Copy an unfinished transaction first. If migration is interrupted after this,
            // its full intent remains recoverable before any inventory reaches the client.
            CopyOnce(PocketCommit.PendingPath(old),PocketCommit.PendingPath(current));
            CopyOnce(old+".bak",current+".bak");
            CopyOnce(old,current);
            return current;
        }
    }

    public static void MigrateAll(string baseDirectory,CancellationToken cancellationToken=default)
    {
        var profiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string mod in new[] {"TraktorPerks","WintersPerks"})
        {
            string directory=Path.Combine(baseDirectory,"user","mods",mod,"data");
            if (!Directory.Exists(directory)) continue;
            foreach (string file in Directory.EnumerateFiles(directory,"*.json*"))
            {
                string id=Path.GetFileName(file).Split('.')[0];
                if (ValidId(id)) profiles.Add(id);
            }
        }
        foreach (string id in profiles) { cancellationToken.ThrowIfCancellationRequested(); StateFile(baseDirectory,id); }
    }

    public static string ConfigFile(string baseDirectory,string installedDefaults)
    {
        string current=Path.Combine(baseDirectory,"user","TraktorPerks","config.json");
        CopyOnce(installedDefaults,current);
        return current;
    }
}
