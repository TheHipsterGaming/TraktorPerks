using System;
using System.IO;

namespace TraktorPerks
{
    public static class ClientConfigMigration
    {
        // Copy only on the first launch under the unified GUID. Keep an existing new
        // config authoritative and retain the legacy file as a fallback.
        public static bool CopyLegacy(string currentPath)
        {
            if (!string.Equals(Path.GetFileName(currentPath), ModIdentity.Guid + ".cfg", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Unexpected client config filename.", nameof(currentPath));
            if (File.Exists(currentPath)) return false;
            string directory = Path.GetDirectoryName(Path.GetFullPath(currentPath))
                ?? throw new ArgumentException("Client config directory is missing.", nameof(currentPath));
            string legacy = Path.Combine(directory, "com.traktor.perks.client.cfg");
            if (!File.Exists(legacy)) return false;
            Directory.CreateDirectory(directory);
            File.Copy(legacy, currentPath, false);
            return true;
        }
    }
}
