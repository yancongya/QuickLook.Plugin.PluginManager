using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class UsefulDirectoryInfo
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public string PurposeKey { get; set; }
        public long TotalBytes { get; set; }
        public int FileCount { get; set; }
    }

    public sealed class DataRootUsageSummary
    {
        public long TotalBytes { get; set; }
        public long PluginBytes { get; set; }
        public long OtherBytes { get; set; }
    }

    public sealed class ConfigLogService
    {
        public string DataRoot
        {
            get { return DataRootResolver.DataRoot; }
        }

        public string LogPath
        {
            get
            {
                var root = DataRoot;
                return string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "QuickLook.Exception.log");
            }
        }

        public string ManagerLogPath
        {
            get
            {
                var root = DataRoot;
                return string.IsNullOrWhiteSpace(root) ? null : Path.Combine(root, "PluginManager", "manager.log");
            }
        }

        public DataRootUsageSummary ComputeUsage()
        {
            var summary = new DataRootUsageSummary();
            var root = DataRoot;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return summary;
            var userPlugins = DataRootResolver.UserPluginPath;
            summary.TotalBytes = SumBytes(root, out _);
            if (!string.IsNullOrWhiteSpace(userPlugins) && Directory.Exists(userPlugins))
                summary.PluginBytes = SumBytes(userPlugins, out _);
            summary.OtherBytes = Math.Max(0, summary.TotalBytes - summary.PluginBytes);
            return summary;
        }

        public IReadOnlyList<UsefulDirectoryInfo> GetUsefulDirectories()
        {
            var list = new List<UsefulDirectoryInfo>();
            var root = DataRoot;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return list;

            AddDirIfExists(list, "QuickLook.Plugin", DataRootResolver.UserPluginPath, "Dir_PurposePlugins");
            AddDirIfExists(list, "QuickLook", root, "Dir_PurposeRoot");
            AddDirIfExists(list, "PluginManager", Path.Combine(root, "PluginManager"), "Dir_PurposeManager");
            return list;
        }

        private static void AddDirIfExists(List<UsefulDirectoryInfo> list, string name, string path, string purposeKey)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            int files;
            var bytes = SumBytes(path, out files);
            list.Add(new UsefulDirectoryInfo
            {
                Name = name,
                Path = path,
                PurposeKey = purposeKey,
                TotalBytes = bytes,
                FileCount = files
            });
        }

        private static long SumBytes(string dir, out int fileCount)
        {
            long total = 0;
            fileCount = 0;
            try
            {
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    fileCount++;
                    try { total += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
            return total;
        }

        public IReadOnlyList<string> GetConfigFiles()
        {
            var result = new List<string>();
            var root = DataRoot;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return result;
            try
            {
                foreach (var file in Directory.GetFiles(root, "QuickLook*.config", SearchOption.TopDirectoryOnly))
                {
                    var name = Path.GetFileName(file);
                    if (string.Equals(name, "QuickLook.config", StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase))
                        result.Add(file);
                }
            }
            catch
            {
            }
            return result.OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public string ReadText(string path, int maxBytes = 512 * 1024)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length > maxBytes)
                        stream.Seek(stream.Length - maxBytes, SeekOrigin.Begin);
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                    {
                        return reader.ReadToEnd();
                    }
                }
            }
            catch (Exception ex)
            {
                return "[" + ex.Message + "]";
            }
        }

        public bool TryClearLog(out string error)
        {
            error = null;
            var path = LogPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = "Log file does not exist.";
                return false;
            }
            try
            {
                using (new FileStream(path, FileMode.Truncate, FileAccess.Write, FileShare.ReadWrite))
                {
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
