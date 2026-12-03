using System.Text.Json;
using TraktorPerks;
using TraktorPerks.Server;

internal static class StorageChecks
{
    public static int Run()
    {
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-storage-"+Guid.NewGuid().ToString("N"));
        string profile="111111111111111111111111", other="222222222222222222222222";
        string current=Path.Combine(root,"user","TraktorPerks","data",profile+".json");
        string installed=Path.Combine(root,"user","mods","TraktorPerks","data",profile+".json");
        string legacy=Path.Combine(root,"user","mods","WintersPerks","data",profile+".json");
        int checks=0;
        void Check(bool condition,string message) { if (!condition) throw new Exception(message); checks++; }
        try
        {
            Check(PerkStorage.StateFile(root,profile)==current,"New state lives outside replaceable mod folders");
            Directory.CreateDirectory(Path.GetDirectoryName(legacy)!);
            File.WriteAllText(legacy,"legacy state");
            File.WriteAllText(legacy+".bak","legacy backup");
            File.WriteAllText(PocketCommit.PendingPath(legacy),"legacy pending intent");
            Check(PerkStorage.StateFile(root,profile)==current && File.ReadAllText(current)=="legacy state","Winters saves migrate to persistent storage");
            Check(File.ReadAllText(current+".bak")=="legacy backup" && File.ReadAllText(PocketCommit.PendingPath(current))=="legacy pending intent","Migration preserves backups and pending pocket recovery");
            Check(File.ReadAllText(legacy)=="legacy state","Migration retains old source files as a fallback backup");
            File.WriteAllText(legacy,"changed old state");
            Check(PerkStorage.StateFile(root,profile)==current && File.ReadAllText(current)=="legacy state","Persistent state takes precedence over obsolete mod-folder files");
            string second=Path.Combine(root,"user","mods","TraktorPerks","data",other+".json");
            Directory.CreateDirectory(Path.GetDirectoryName(second)!);
            File.WriteAllText(second,"unopened profile state");
            PerkStorage.MigrateAll(root);
            string secondDestination=Path.Combine(PerkStorage.DataDirectory(root),other+".json");
            Check(File.ReadAllText(secondDestination)=="unopened profile state","Startup migration protects profiles before their owners log in");
            string defaults=Path.Combine(root,"user","mods","TraktorPerks","config.json");
            var settings=new PerkSettings(); settings.Caps[0]=77;
            File.WriteAllText(defaults,JsonSerializer.Serialize(settings));
            string config=PerkStorage.ConfigFile(root,defaults);
            Check(config==Path.Combine(root,"user","TraktorPerks","config.json") && PerkSettingsStore.Open(config).Read().Settings.Caps[0]==77,"Existing configuration migrates outside the replaceable folder");
            File.WriteAllText(defaults,JsonSerializer.Serialize(new PerkSettings()));
            Check(PerkSettingsStore.Open(PerkStorage.ConfigFile(root,defaults)).Read().Settings.Caps[0]==77,"New package defaults cannot overwrite established server settings");
            Directory.Delete(Path.Combine(root,"user","mods"),true);
            Check(File.ReadAllText(PerkStorage.StateFile(root,profile))=="legacy state" && File.Exists(PocketCommit.PendingPath(current)),"Deleting every installed mod folder preserves migrated state and its recovery intent");
            Check(File.ReadAllText(PerkStorage.StateFile(root,other))=="unopened profile state" && PerkSettingsStore.Open(config).Read().Settings.Caps[0]==77,"Folder replacement preserves all migrated profiles and configuration");
            Directory.CreateDirectory(Path.GetDirectoryName(installed)!);
            File.Delete(current); File.Delete(PocketCommit.PendingPath(current));
            File.WriteAllText(PocketCommit.PendingPath(installed),"pending-only transaction");
            Check(PerkStorage.StateFile(root,profile)==current && File.ReadAllText(PocketCommit.PendingPath(current))=="pending-only transaction","Pending-only changes migrate without requiring a main state file");
            bool invalid=false;
            try { PerkStorage.StateFile(root,"../outside"); } catch (ArgumentException) { invalid=true; }
            Check(invalid,"Storage rejects profile paths that are not valid IDs");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        return checks;
    }
}
