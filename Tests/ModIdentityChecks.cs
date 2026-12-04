using TraktorPerks;
using TraktorPerks.Server;

internal static class ModIdentityChecks
{
    public static int Run()
    {
        int checks=0;
        void Check(bool good,string description) { if (!good) throw new Exception(description); checks++; }
        Check(ModIdentity.Guid=="com.traktor.perks" && new Metadata().ModGuid==ModIdentity.Guid,"Server metadata declares the unified Forge mod GUID");
        string root=Path.Combine(Path.GetTempPath(),"TraktorPerks-guid-migration-"+Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            string current=Path.Combine(root,ModIdentity.Guid+".cfg"), old=Path.Combine(root,"com.traktor.perks.client.cfg");
            Check(!ClientConfigMigration.CopyLegacy(current) && !File.Exists(current),"A fresh install does not invent an old client config");
            const string original="[UI]\nOpen Perks = F9\n\n[Other]\nSaved Value = preserve me\n";
            File.WriteAllText(old,original);
            Check(ClientConfigMigration.CopyLegacy(current) && File.ReadAllText(current)==original,"GUID migration preserves the full client config including a custom opening key");
            Check(File.ReadAllText(old)==original,"The old client config remains available as a fallback");
            File.WriteAllText(current,"[UI]\nOpen Perks = F10\n");
            Check(!ClientConfigMigration.CopyLegacy(current) && File.ReadAllText(current).Contains("F10"),"An existing unified-GUID config takes precedence over old settings");
            File.WriteAllText(old,"modified old config");
            Check(!ClientConfigMigration.CopyLegacy(current) && File.ReadAllText(current).Contains("F10"),"Repeated launches cannot replace the user's newer key binding");
            bool rejected=false;
            try { ClientConfigMigration.CopyLegacy(Path.Combine(root,"other-mod.cfg")); } catch (ArgumentException) {rejected=true;}
            Check(rejected && !File.Exists(Path.Combine(root,"other-mod.cfg")),"Migration cannot target another plugin's configuration filename");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        return checks;
    }
}
