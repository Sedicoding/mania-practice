using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using osu.Game.Collections;
using osu.Game.Database;
using Realms;

namespace osu.Game.Practice
{
    /// <summary>
    /// One-time transfer of the local osu!lazer library (all beatmaps, local scores and skins) into Renma's storage.
    /// Both clients share the same osu!lazer Realm schema (53), so Renma can adopt a copy of the lazer database and
    /// hard-link the lazer file store (no data duplication) before Realm is opened. The previous Renma Realm is backed
    /// up, and Renma collections are recreated in the transferred database.
    /// </summary>
    public static class PracticeLazerTransfer
    {
        private const string renma_folder_name = "mania.practice";
        private const string lazer_folder_name = "osu";
        private const string renma_realm_filename = "client_53.realm";
        private const string lazer_realm_filename = "client.realm";
        private const string transfer_marker = "lazer-transfer.done";
        private const string request_file = "lazer-transfer.request";
        private const string collections_backup = "renma-collections-backup.json";
        private const int realm_schema_version = 53;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

        private sealed class BackupCollection
        {
            public string Name { get; set; } = string.Empty;
            public List<string> Hashes { get; set; } = new List<string>();
        }

        public static string? TransferStatus { get; private set; }

        public static bool IsLazerAvailable()
        {
            if (!OperatingSystem.IsWindows())
                return false;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string lazerDir = Path.Combine(appData, lazer_folder_name);

            return File.Exists(Path.Combine(lazerDir, lazer_realm_filename)) && Directory.Exists(Path.Combine(lazerDir, "files"));
        }

        public static bool IsTransferred()
        {
            if (!OperatingSystem.IsWindows())
                return false;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return File.Exists(Path.Combine(appData, renma_folder_name, transfer_marker));
        }

        public static void RequestTransferOnNextStartup()
        {
            if (!OperatingSystem.IsWindows())
                return;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string renmaDir = Path.Combine(appData, renma_folder_name);
            Directory.CreateDirectory(renmaDir);
            File.WriteAllText(Path.Combine(renmaDir, request_file), DateTimeOffset.UtcNow.ToString("O"));
        }

        public static void RunIfNeeded()
        {
            if (!OperatingSystem.IsWindows())
                return;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string lazerDir = Path.Combine(appData, lazer_folder_name);
            string renmaDir = Path.Combine(appData, renma_folder_name);

            if (Directory.Exists(renmaDir))
            {
                bool requested = File.Exists(Path.Combine(renmaDir, request_file));

                if (requested)
                {
                    try
                    {
                        File.Delete(Path.Combine(renmaDir, transfer_marker));
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }

            if (!IsLazerAvailable(lazerDir, out string lazerRealm, out string lazerFiles))
                return;

            if (File.Exists(Path.Combine(renmaDir, transfer_marker)))
                return;

            try
            {
                if (IsAnyOsuProcessRunning())
                {
                    TransferStatus = "osu!lazer is running; transfer will retry on next Renma launch.";
                    return;
                }

                Directory.CreateDirectory(renmaDir);
                Directory.CreateDirectory(Path.Combine(renmaDir, "backups"));

                string targetRealm = Path.Combine(renmaDir, renma_realm_filename);

                // Export Renma collections and back up the existing practice realm.
                if (File.Exists(targetRealm))
                {
                    try
                    {
                        exportCollections(targetRealm, Path.Combine(renmaDir, collections_backup));
                    }
                    catch
                    {
                        // Collection backup is best-effort; the old realm backup remains available.
                    }

                    string backupRealm = Path.Combine(renmaDir, "backups", $"practice-realm-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.realm");
                    File.Copy(targetRealm, backupRealm, true);
                }

                // Adopt the lazer database (schema 53).
                File.Copy(lazerRealm, targetRealm, true);

                try
                {
                    File.Delete(targetRealm + ".lock");
                }
                catch
                {
                    // ignore
                }

                try
                {
                    string management = targetRealm + ".management";

                    if (Directory.Exists(management))
                        Directory.Delete(management, true);
                }
                catch
                {
                    // ignore
                }

                // Hard-link the lazer file store into Renma's store so all beatmaps, skins and replay files resolve.
                string renmaFiles = Path.Combine(renmaDir, "files");
                Directory.CreateDirectory(renmaFiles);

                int linked = 0;
                int copied = 0;
                int existing = 0;

                foreach (string source in Directory.EnumerateFiles(lazerFiles, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(lazerFiles, source);

                    if (relative.Equals("IMPORTANT READ ME.txt", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string destination = Path.Combine(renmaFiles, relative);
                    string? destinationDirectory = Path.GetDirectoryName(destination);

                    if (destinationDirectory != null)
                        Directory.CreateDirectory(destinationDirectory);

                    if (File.Exists(destination))
                    {
                        existing++;
                        continue;
                    }

                    if (CreateHardLinkW(destination, source, IntPtr.Zero))
                    {
                        linked++;
                        continue;
                    }

                    try
                    {
                        File.Copy(source, destination);
                        copied++;
                    }
                    catch
                    {
                        // Ignore individual unreadable files.
                    }
                }

                File.WriteAllText(Path.Combine(renmaDir, transfer_marker),
                    JsonSerializer.Serialize(new
                    {
                        transferredAt = DateTimeOffset.UtcNow,
                        source = lazerDir,
                        linked,
                        copied,
                        existing,
                    }));

                try
                {
                    File.Delete(Path.Combine(renmaDir, request_file));
                }
                catch
                {
                    // ignore
                }

                TransferStatus = $"Transferred osu!lazer library: {linked} files linked, {existing} already present.";
            }
            catch (Exception ex)
            {
                TransferStatus = $"Transfer failed: {ex.Message}";
            }
        }

        private static bool IsLazerAvailable(string lazerDir, out string realmPath, out string filesPath)
        {
            realmPath = Path.Combine(lazerDir, lazer_realm_filename);
            filesPath = Path.Combine(lazerDir, "files");
            return File.Exists(realmPath) && Directory.Exists(filesPath);
        }

        private static bool IsAnyOsuProcessRunning()
        {
            try
            {
                foreach (var process in Process.GetProcesses())
                {
                    string name = process.ProcessName;

                    if (name.Equals("osu!", StringComparison.OrdinalIgnoreCase) || name.Equals("osu", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch
            {
                // If process inspection fails, continue with transfer.
            }

            return false;
        }

        private static void exportCollections(string realmPath, string backupPath)
        {
            try
            {
                var config = new RealmConfiguration(realmPath)
                {
                    IsReadOnly = true,
                    SchemaVersion = realm_schema_version,
                };

                using var realm = Realm.GetInstance(config);
                var collections = realm.All<BeatmapCollection>()
                                       .Select(c => new BackupCollection
                                       {
                                           Name = c.Name,
                                           Hashes = c.BeatmapMD5Hashes.ToList(),
                                       })
                                       .ToList();

                File.WriteAllText(backupPath, JsonSerializer.Serialize(collections));
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>
        /// Recreates Renma collections backed up before adopting the osu!lazer database.
        /// </summary>
        public static void RestoreCollectionsIfNeeded(RealmAccess realmAccess)
        {
            if (!OperatingSystem.IsWindows())
                return;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string backupPath = Path.Combine(appData, renma_folder_name, collections_backup);

            if (!File.Exists(backupPath))
                return;

            try
            {
                var collections = JsonSerializer.Deserialize<List<BackupCollection>>(File.ReadAllText(backupPath));

                if (collections == null || collections.Count == 0)
                {
                    File.Delete(backupPath);
                    return;
                }

                realmAccess.Write(r =>
                {
                    foreach (var backup in collections)
                    {
                        if (string.IsNullOrWhiteSpace(backup.Name))
                            continue;

                        var collection = r.All<BeatmapCollection>()
                                          .AsEnumerable()
                                          .FirstOrDefault(c => c.Name.Equals(backup.Name, StringComparison.OrdinalIgnoreCase));

                        if (collection == null)
                        {
                            collection = new BeatmapCollection(backup.Name);
                            r.Add(collection);
                        }

                        foreach (string hash in backup.Hashes)
                        {
                            if (!string.IsNullOrEmpty(hash) && !collection.BeatmapMD5Hashes.Contains(hash))
                                collection.BeatmapMD5Hashes.Add(hash);
                        }

                        collection.LastModified = DateTimeOffset.UtcNow;
                    }
                });

                File.Delete(backupPath);
            }
            catch
            {
                // ignore restore failures
            }
        }
    }
}
