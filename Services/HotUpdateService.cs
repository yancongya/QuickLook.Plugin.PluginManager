using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class HotUpdatePlan
    {
        public string Namespace { get; set; }
        public string Version { get; set; }
        public string PackagePath { get; set; }
        public string PackageSha256 { get; set; }
        public string StagingDir { get; set; }
        public string TargetDir { get; set; }
    }

    public static class HotUpdateService
    {
        public static HotUpdatePlan PreparePlan(string packagePath, string expectedNamespace, out string error, params string[] aliases)
        {
            error = null;
            var validation = SafeArchive.ValidatePackage(packagePath, expectedNamespace, aliases);
            if (!validation.Success || validation.Metadata == null)
            {
                error = validation.Error ?? "Package validation failed.";
                return null;
            }

            var rootInfo = DataRootResolver.Resolve();
            if (!rootInfo.Success || string.IsNullOrWhiteSpace(rootInfo.UserPluginPath))
            {
                error = rootInfo.Error ?? "Could not resolve QuickLook user plugin directory.";
                return null;
            }

            var ns = validation.Metadata.Namespace;
            if (!ns.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase))
            {
                error = "Invalid plugin namespace: " + ns;
                return null;
            }

            var targetDir = Path.Combine(rootInfo.UserPluginPath, ns);
            if (!DataRootResolver.IsUnderDataRoot(targetDir))
            {
                error = "Target directory is outside QuickLook data root.";
                return null;
            }

            var stagingRoot = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager",
                "hot-" + Guid.NewGuid().ToString("N"));
            var stagingDir = Path.Combine(stagingRoot, ns);
            Directory.CreateDirectory(stagingDir);

            try
            {
                var fullStaging = Path.GetFullPath(stagingDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                using (var archive = ZipFile.OpenRead(packagePath))
                {
                    foreach (var entry in archive.Entries)
                    {
                        var norm = MetadataReader.NormalizeEntry(entry.FullName);
                        if (string.IsNullOrWhiteSpace(norm) || norm.EndsWith("/", StringComparison.Ordinal))
                            continue;
                        if (SafeArchive.IsUnsafeEntry(entry.FullName))
                            throw new InvalidOperationException("Unsafe archive entry: " + entry.FullName);

                        var destPath = Path.GetFullPath(Path.Combine(stagingDir, norm.Replace('/', Path.DirectorySeparatorChar)));
                        if (!destPath.StartsWith(fullStaging, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Path traversal detected: " + entry.FullName);

                        var parent = Path.GetDirectoryName(destPath);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(destPath, true);
                    }
                }

                var sha256 = SafeArchive.ComputeSha256(packagePath);
                return new HotUpdatePlan
                {
                    Namespace = ns,
                    Version = validation.Metadata.Version,
                    PackagePath = packagePath,
                    PackageSha256 = sha256,
                    StagingDir = stagingDir,
                    TargetDir = targetDir
                };
            }
            catch (Exception ex)
            {
                try { if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true); } catch { }
                error = ex.Message;
                return null;
            }
        }

        public static bool ApplyAndRestart(HotUpdatePlan plan, out string error)
        {
            error = null;
            if (plan == null || string.IsNullOrWhiteSpace(plan.StagingDir) || string.IsNullOrWhiteSpace(plan.TargetDir))
            {
                error = "Invalid hot-update plan.";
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

                var backupDir = Path.Combine(Path.GetTempPath(), "ql-plugin-backups",
                    plan.Namespace + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                var helperPath = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager",
                    "apply-" + Guid.NewGuid().ToString("N") + ".ps1");
                var helperDir = Path.GetDirectoryName(helperPath);
                if (!string.IsNullOrEmpty(helperDir)) Directory.CreateDirectory(helperDir);

                var script = new StringBuilder();
                script.AppendLine("$ErrorActionPreference = 'Stop'");
                script.AppendLine("try {");
                script.AppendLine("  Wait-Process -Id " + proc.Id + " -Timeout 15 -ErrorAction SilentlyContinue");
                script.AppendLine("  Start-Sleep -Milliseconds 300");
                script.AppendLine("  $target = " + PsQuote(plan.TargetDir));
                script.AppendLine("  $staging = " + PsQuote(plan.StagingDir));
                script.AppendLine("  $backup = " + PsQuote(backupDir));
                script.AppendLine("  if (Test-Path -LiteralPath $target) {");
                script.AppendLine("    $bkParent = Split-Path -Parent $backup");
                script.AppendLine("    if (-not (Test-Path -LiteralPath $bkParent)) { New-Item -ItemType Directory -Path $bkParent -Force | Out-Null }");
                script.AppendLine("    Move-Item -LiteralPath $target -Destination $backup -Force");
                script.AppendLine("  }");
                script.AppendLine("  $tParent = Split-Path -Parent $target");
                script.AppendLine("  if (-not (Test-Path -LiteralPath $tParent)) { New-Item -ItemType Directory -Path $tParent -Force | Out-Null }");
                script.AppendLine("  Copy-Item -LiteralPath $staging -Destination $target -Recurse -Force");
                script.AppendLine("  Get-ChildItem -LiteralPath $target -Recurse -File | ForEach-Object { Unblock-File -LiteralPath $_.FullName -ErrorAction SilentlyContinue }");
                script.AppendLine("  $stagingRoot = Split-Path -Parent $staging");
                script.AppendLine("  if (Test-Path -LiteralPath $stagingRoot) { Remove-Item -LiteralPath $stagingRoot -Recurse -Force -ErrorAction SilentlyContinue }");
                script.AppendLine("} finally {");
                script.AppendLine("  Start-Process -FilePath " + PsQuote(exePath) + " -WorkingDirectory " + PsQuote(Path.GetDirectoryName(exePath) ?? ""));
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

        internal static string PsQuote(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }
    }
}
