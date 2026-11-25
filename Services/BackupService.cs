using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class BackupFileEntry
    {
        public string RelativePath { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
    }

    public sealed class BackupManifest
    {
        public int SchemaVersion { get; set; } = 1;
        public string CreatedAtUtc { get; set; }
        public string QuickLookVersion { get; set; }
        public int PluginCount { get; set; }
        public int ConfigCount { get; set; }
        public List<BackupFileEntry> Entries { get; set; } = new List<BackupFileEntry>();
    }

    public sealed class BackupExportResult
    {
        public bool Success { get; set; }
        public string ZipPath { get; set; }
        public string PackageSha256 { get; set; }
        public int FileCount { get; set; }
        public int PluginCount { get; set; }
        public int ConfigCount { get; set; }
        public string Error { get; set; }
    }

    public enum BackupCompareStatus
    {
        New,
        Conflict,
        Identical
    }

    public sealed class BackupCompareItem
    {
        public bool IsSelected { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string RelativeRoot { get; set; }
        public bool IsDirectory { get; set; }
        public BackupCompareStatus Status { get; set; }
        public string StatusText
        {
            get
            {
                if (Status == BackupCompareStatus.New) return Loc.Get("Backup_Conflict_New");
                if (Status == BackupCompareStatus.Conflict) return Loc.Get("Backup_Conflict_Overwrite");
                return Loc.Get("Backup_Conflict_Same");
            }
        }
        public bool IsConflict => Status == BackupCompareStatus.Conflict;
    }

    public sealed class BackupImportPlan
    {
        public string ZipPath { get; set; }
        public string PackageSha256 { get; set; }
        public string StagingRoot { get; set; }
        public string DataRoot { get; set; }
        public string UserPluginPath { get; set; }
        public int FileCount { get; set; }
        public int PluginCount { get; set; }
        public int ConfigCount { get; set; }
        public List<BackupCompareItem> Items { get; set; } = new List<BackupCompareItem>();
    }

    public static class BackupService
    {
        public const string ManifestFileName = "backup-manifest.json";

        public static BackupExportResult ExportBackup(string zipPath)
        {
            var res = new BackupExportResult { ZipPath = zipPath };
            if (string.IsNullOrWhiteSpace(zipPath))
            {
                res.Error = "Invalid destination path.";
                return res;
            }

            var rootInfo = DataRootResolver.Resolve();
            if (!rootInfo.Success || string.IsNullOrWhiteSpace(rootInfo.DataRoot))
            {
                res.Error = rootInfo.Error ?? "Could not resolve QuickLook data root.";
                return res;
            }

            try
            {
                var manifest = new BackupManifest
                {
                    CreatedAtUtc = DateTime.UtcNow.ToString("o"),
                    QuickLookVersion = ReadHostVersion()
                };

                var items = new List<KeyValuePair<string, string>>();
                var pluginDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (!string.IsNullOrWhiteSpace(rootInfo.UserPluginPath) && Directory.Exists(rootInfo.UserPluginPath))
                {
                    foreach (var file in Directory.GetFiles(rootInfo.UserPluginPath, "*", SearchOption.AllDirectories))
                    {
                        if (file.EndsWith(".to_be_deleted", StringComparison.OrdinalIgnoreCase)) continue;
                        var rel = MakeRelative(rootInfo.DataRoot, file);
                        if (string.IsNullOrEmpty(rel)) continue;
                        items.Add(new KeyValuePair<string, string>(rel, file));

                        var parts = rel.Split('/');
                        if (parts.Length >= 2) pluginDirs.Add(parts[1]);
                    }
                }

                var configSvc = new ConfigLogService();
                var configs = configSvc.GetConfigFiles();
                foreach (var cfg in configs)
                {
                    var rel = MakeRelative(rootInfo.DataRoot, cfg);
                    if (string.IsNullOrEmpty(rel)) continue;
                    items.Add(new KeyValuePair<string, string>(rel, cfg));
                }

                manifest.PluginCount = pluginDirs.Count;
                manifest.ConfigCount = configs.Count;

                var parent = Path.GetDirectoryName(zipPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                if (File.Exists(zipPath)) File.Delete(zipPath);

                using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
                {
                    foreach (var kv in items)
                    {
                        var sha = SafeArchive.ComputeSha256(kv.Value);
                        var len = new FileInfo(kv.Value).Length;
                        manifest.Entries.Add(new BackupFileEntry
                        {
                            RelativePath = kv.Key,
                            Size = len,
                            Sha256 = sha
                        });
                        archive.CreateEntryFromFile(kv.Value, kv.Key, CompressionLevel.Optimal);
                    }

                    var manifestEntry = archive.CreateEntry(ManifestFileName, CompressionLevel.Optimal);
                    using (var sw = new StreamWriter(manifestEntry.Open(), new UTF8Encoding(false)))
                    {
                        sw.Write(JsonConvert.SerializeObject(manifest, Formatting.Indented));
                    }
                }

                res.PackageSha256 = SafeArchive.ComputeSha256(zipPath);
                res.FileCount = manifest.Entries.Count;
                res.PluginCount = manifest.PluginCount;
                res.ConfigCount = manifest.ConfigCount;
                res.Success = true;
                return res;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
                res.Error = ex.Message;
                return res;
            }
        }

        public static BackupImportPlan VerifyAndStageBackup(string zipPath, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
            {
                error = "Backup file does not exist.";
                return null;
            }
            if (!SafeArchive.LooksLikeZip(zipPath))
            {
                error = "File is not a valid ZIP archive.";
                return null;
            }

            var rootInfo = DataRootResolver.Resolve();
            if (!rootInfo.Success || string.IsNullOrWhiteSpace(rootInfo.DataRoot))
            {
                error = rootInfo.Error ?? "Could not resolve QuickLook data root.";
                return null;
            }

            var stagingRoot = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager",
                "restore-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stagingRoot);

            try
            {
                var fullRoot = Path.GetFullPath(stagingRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                BackupManifest manifest = null;

                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    var mfEntry = archive.Entries.FirstOrDefault(e =>
                        string.Equals(MetadataReader.NormalizeEntry(e.FullName), ManifestFileName, StringComparison.OrdinalIgnoreCase));
                    if (mfEntry == null)
                        throw new InvalidOperationException("Backup archive is missing " + ManifestFileName + ".");

                    using (var sr = new StreamReader(mfEntry.Open(), Encoding.UTF8, true))
                    {
                        manifest = JsonConvert.DeserializeObject<BackupManifest>(sr.ReadToEnd());
                    }
                    if (manifest == null || manifest.Entries == null || manifest.Entries.Count == 0)
                        throw new InvalidOperationException("Backup manifest is empty or invalid.");

                    var extracted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var entry in archive.Entries)
                    {
                        var norm = MetadataReader.NormalizeEntry(entry.FullName);
                        if (string.IsNullOrWhiteSpace(norm) || norm.EndsWith("/", StringComparison.Ordinal))
                            continue;
                        if (string.Equals(norm, ManifestFileName, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (SafeArchive.IsUnsafeEntry(entry.FullName))
                            throw new InvalidOperationException("Unsafe archive entry: " + entry.FullName);

                        var dest = Path.GetFullPath(Path.Combine(stagingRoot, norm.Replace('/', Path.DirectorySeparatorChar)));
                        if (!dest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Path traversal detected: " + entry.FullName);

                        var parent = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(dest, true);
                        extracted[norm] = dest;
                    }

                    foreach (var item in manifest.Entries)
                    {
                        var key = MetadataReader.NormalizeEntry(item.RelativePath);
                        if (!extracted.TryGetValue(key, out var diskPath) || !File.Exists(diskPath))
                            throw new InvalidOperationException("Missing file in backup: " + item.RelativePath);
                        if (!SafeArchive.VerifySha256(diskPath, item.Sha256))
                            throw new InvalidOperationException("SHA-256 verification failed for: " + item.RelativePath);
                    }
                }

                var plan = new BackupImportPlan
                {
                    ZipPath = zipPath,
                    PackageSha256 = SafeArchive.ComputeSha256(zipPath),
                    StagingRoot = stagingRoot,
                    DataRoot = rootInfo.DataRoot,
                    UserPluginPath = rootInfo.UserPluginPath,
                    FileCount = manifest.Entries.Count,
                    PluginCount = manifest.PluginCount,
                    ConfigCount = manifest.ConfigCount,
                    Items = BuildCompareItems(manifest.Entries, rootInfo.DataRoot)
                };
                return plan;
            }
            catch (Exception ex)
            {
                try { if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true); } catch { }
                error = ex.Message;
                return null;
            }
        }

        private static List<BackupCompareItem> BuildCompareItems(List<BackupFileEntry> entries, string dataRoot)
        {
            var result = new List<BackupCompareItem>();
            var pluginGroups = new Dictionary<string, List<BackupFileEntry>>(StringComparer.OrdinalIgnoreCase);
            var configFiles = new List<BackupFileEntry>();

            foreach (var e in entries)
            {
                var norm = MetadataReader.NormalizeEntry(e.RelativePath);
                var parts = norm.Split('/');
                if (parts.Length >= 2 && string.Equals(parts[0], "QuickLook.Plugin", StringComparison.OrdinalIgnoreCase))
                {
                    var pluginKey = parts[0] + "/" + parts[1];
                    if (!pluginGroups.TryGetValue(pluginKey, out var list))
                    {
                        list = new List<BackupFileEntry>();
                        pluginGroups[pluginKey] = list;
                    }
                    list.Add(e);
                }
                else
                {
                    configFiles.Add(e);
                }
            }

            foreach (var kv in pluginGroups.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var folderName = kv.Key.Substring("QuickLook.Plugin/".Length);
                var localDir = Path.Combine(dataRoot, "QuickLook.Plugin", folderName);
                var status = CompareDirectory(localDir, kv.Value, dataRoot);
                result.Add(new BackupCompareItem
                {
                    Name = folderName,
                    Kind = Loc.Get("Type_User"),
                    RelativeRoot = kv.Key,
                    IsDirectory = true,
                    Status = status,
                    IsSelected = status != BackupCompareStatus.Identical
                });
            }

            foreach (var cfg in configFiles.OrderBy(c => c.RelativePath, StringComparer.OrdinalIgnoreCase))
            {
                var norm = MetadataReader.NormalizeEntry(cfg.RelativePath);
                var localPath = Path.Combine(dataRoot, norm.Replace('/', Path.DirectorySeparatorChar));
                BackupCompareStatus status;
                if (!File.Exists(localPath))
                    status = BackupCompareStatus.New;
                else
                    status = SafeArchive.VerifySha256(localPath, cfg.Sha256)
                        ? BackupCompareStatus.Identical
                        : BackupCompareStatus.Conflict;

                result.Add(new BackupCompareItem
                {
                    Name = Path.GetFileName(norm),
                    Kind = Loc.Get("Config_PillConfig"),
                    RelativeRoot = norm,
                    IsDirectory = false,
                    Status = status,
                    IsSelected = status != BackupCompareStatus.Identical
                });
            }

            return result;
        }

        private static BackupCompareStatus CompareDirectory(string localDir, List<BackupFileEntry> entries, string dataRoot)
        {
            if (!Directory.Exists(localDir)) return BackupCompareStatus.New;
            foreach (var e in entries)
            {
                var norm = MetadataReader.NormalizeEntry(e.RelativePath);
                var localFile = Path.Combine(dataRoot, norm.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(localFile) || !SafeArchive.VerifySha256(localFile, e.Sha256))
                    return BackupCompareStatus.Conflict;
            }
            return BackupCompareStatus.Identical;
        }

        public static bool ApplyRestoreAndRestart(BackupImportPlan plan, out string error)
        {
            var selected = plan?.Items?.Where(i => i.IsSelected).Select(i => i.RelativeRoot).ToList();
            return ApplyRestoreAndRestart(plan, selected, out error);
        }

        public static bool ApplyRestoreAndRestart(BackupImportPlan plan, IEnumerable<string> selectedRoots, out string error)
        {
            error = null;
            if (plan == null || string.IsNullOrWhiteSpace(plan.StagingRoot) || !Directory.Exists(plan.StagingRoot))
            {
                error = "Invalid restore plan.";
                return false;
            }

            var picks = (selectedRoots ?? Enumerable.Empty<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (picks.Count == 0)
            {
                error = "No items selected to restore.";
                return false;
            }

            try
            {
                var proc = Process.GetCurrentProcess();
                var exePath = proc.MainModule != null ? proc.MainModule.FileName : null;
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    error = "Could not locate QuickLook executable.";
                    return false;
                }

                var helperPath = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager",
                    "restore-" + Guid.NewGuid().ToString("N") + ".ps1");
                var helperDir = Path.GetDirectoryName(helperPath);
                if (!string.IsNullOrEmpty(helperDir)) Directory.CreateDirectory(helperDir);

                var script = new StringBuilder();
                script.AppendLine("$ErrorActionPreference = 'Stop'");
                script.AppendLine("try {");
                script.AppendLine("  Wait-Process -Id " + proc.Id + " -Timeout 15 -ErrorAction SilentlyContinue");
                script.AppendLine("  Start-Sleep -Milliseconds 300");
                script.AppendLine("  $staging = " + HotUpdateService.PsQuote(plan.StagingRoot));
                script.AppendLine("  $dataRoot = " + HotUpdateService.PsQuote(plan.DataRoot));
                foreach (var rel in picks)
                {
                    var winRel = MetadataReader.NormalizeEntry(rel).Replace('/', Path.DirectorySeparatorChar);
                    script.AppendLine("  $src = Join-Path $staging " + HotUpdateService.PsQuote(winRel));
                    script.AppendLine("  $dst = Join-Path $dataRoot " + HotUpdateService.PsQuote(winRel));
                    script.AppendLine("  if (Test-Path -LiteralPath $src -PathType Container) {");
                    script.AppendLine("    if (Test-Path -LiteralPath $dst) { Remove-Item -LiteralPath $dst -Recurse -Force }");
                    script.AppendLine("    $p = Split-Path -Parent $dst; if (-not (Test-Path -LiteralPath $p)) { New-Item -ItemType Directory -Path $p -Force | Out-Null }");
                    script.AppendLine("    Copy-Item -LiteralPath $src -Destination $dst -Recurse -Force");
                    script.AppendLine("  } elseif (Test-Path -LiteralPath $src -PathType Leaf) {");
                    script.AppendLine("    $p = Split-Path -Parent $dst; if (-not (Test-Path -LiteralPath $p)) { New-Item -ItemType Directory -Path $p -Force | Out-Null }");
                    script.AppendLine("    Copy-Item -LiteralPath $src -Destination $dst -Force");
                    script.AppendLine("  }");
                }
                script.AppendLine("  Get-ChildItem -LiteralPath $dataRoot -Recurse -File | ForEach-Object { Unblock-File -LiteralPath $_.FullName -ErrorAction SilentlyContinue }");
                script.AppendLine("  if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue }");
                script.AppendLine("} finally {");
                script.AppendLine("  Start-Process -FilePath " + HotUpdateService.PsQuote(exePath) + " -WorkingDirectory " + HotUpdateService.PsQuote(Path.GetDirectoryName(exePath) ?? ""));
                script.AppendLine("  Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue");
                script.AppendLine("}");

                File.WriteAllText(helperPath, script.ToString(), new UTF8Encoding(true));

                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + helperPath + "\"",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });

                proc.Kill();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string MakeRelative(string root, string fullPath)
        {
            var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var f = Path.GetFullPath(fullPath);
            if (!f.StartsWith(r, StringComparison.OrdinalIgnoreCase)) return null;
            return f.Substring(r.Length).Replace(Path.DirectorySeparatorChar, '/');
        }

        private static string ReadHostVersion()
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                return string.IsNullOrEmpty(exe) ? "" : FileVersionInfo.GetVersionInfo(exe).FileVersion;
            }
            catch { return ""; }
        }
    }
}
