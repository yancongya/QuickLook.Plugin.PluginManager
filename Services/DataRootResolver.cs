using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class DataRootInfo
    {
        public bool Success { get; set; }
        public string DataRoot { get; set; }
        /// <summary>解析符号链接 / junction / subst / 8.3 短名之后的真实路径；解析失败时等于 DataRoot。</summary>
        public string CanonicalDataRoot { get; set; }
        public string UserPluginPath { get; set; }
        public string AppPath { get; set; }
        public string Source { get; set; }
        public string Error { get; set; }
    }

    /// <summary>解析所需的外部输入，生产环境来自反射与当前程序集位置，测试可注入。</summary>
    internal sealed class DataRootProbe
    {
        public string AppUserPluginPath { get; set; }
        public string LocalDataPath { get; set; }
        public string AppPath { get; set; }
        public string SelfAssemblyPath { get; set; }
        public string RoamingAppData { get; set; }
    }

    public static class DataRootResolver
    {
        public const string SelfNamespace = "QuickLook.Plugin.PluginManager";

        private const int CanonicalCacheLimit = 1024;
        private const uint FileFlagBackupSemantics = 0x02000000;
        private const uint OpenExisting = 3;
        private const uint ShareAll = 0x00000007; // READ | WRITE | DELETE

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, string> CanonicalCache =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static DataRootInfo _cached;

        public static DataRootInfo Resolve()
        {
            lock (Sync)
            {
                if (_cached != null) return _cached;
                _cached = ResolveWithProbe(BuildProbe());
                return _cached;
            }
        }

        public static void ResetForTests()
        {
            lock (Sync)
            {
                _cached = null;
                CanonicalCache.Clear();
            }
        }

        internal static void SetForTests(DataRootInfo info)
        {
            lock (Sync)
            {
                _cached = info;
            }
        }

        internal static bool SuppressLog { get; set; }

        public static string DataRoot
        {
            get
            {
                var info = Resolve();
                return info.Success ? info.DataRoot : null;
            }
        }

        public static string UserPluginPath
        {
            get
            {
                var info = Resolve();
                return info.Success ? info.UserPluginPath : null;
            }
        }

        public static string AppPath
        {
            get
            {
                var info = Resolve();
                return info.Success ? info.AppPath : null;
            }
        }

        public static string SelfPluginDirectory
        {
            get { return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? ""; }
        }

        public static bool IsUnderDataRoot(string path)
        {
            return IsUnderDataRoot(Resolve(), path);
        }

        internal static bool IsUnderDataRoot(DataRootInfo info, string path)
        {
            if (info == null || !info.Success || string.IsNullOrWhiteSpace(path)) return false;
            var root = Normalize(info.DataRoot);
            var target = Normalize(path);
            if (root.Length == 0 || target.Length == 0) return false;

            // 快路径：纯字符串比较，零磁盘 I/O（CanHandle 对每个预览文件都会走到这里）
            if (Under(root, target)) return true;

            // 慢路径：root 或目标任一经过 junction / subst / 8.3 短名 / 符号链接 / MSIX 重定向时，
            // 字符串形态不同但物理目录相同，需要解析到真实路径再比一次
            var canonicalRoot = string.IsNullOrEmpty(info.CanonicalDataRoot) ? root : info.CanonicalDataRoot;
            if (!string.Equals(canonicalRoot, root, StringComparison.OrdinalIgnoreCase) && Under(canonicalRoot, target))
                return true;

            var canonicalTarget = Canonicalize(target);
            if (string.IsNullOrEmpty(canonicalTarget)) return false;
            return Under(canonicalRoot, canonicalTarget);
        }

        public static bool IsSelfPath(string path)
        {
            var self = Normalize(SelfPluginDirectory);
            var target = Normalize(path);
            if (self.Length == 0 || target.Length == 0) return false;
            if (Relates(self, target)) return true;

            var canonicalSelf = Canonicalize(self);
            var canonicalTarget = Canonicalize(target);
            if (string.IsNullOrEmpty(canonicalSelf) || string.IsNullOrEmpty(canonicalTarget)) return false;
            return Relates(canonicalSelf, canonicalTarget);
        }

        internal static DataRootProbe BuildProbe()
        {
            return new DataRootProbe
            {
                AppUserPluginPath = ReflectStaticString("QuickLook", "QuickLook.App", "UserPluginPath"),
                LocalDataPath = ReflectStaticString("QuickLook.Common", "QuickLook.Common.Helpers.SettingHelper", "LocalDataPath"),
                AppPath = ReflectStaticString("QuickLook", "QuickLook.App", "AppPath"),
                SelfAssemblyPath = SelfPluginDirectory,
                RoamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            };
        }

        private static DataRootInfo ResolveWithProbe(DataRootProbe probe)
        {
            DataRootInfo info = ResolveCore(probe);
            WriteResolutionLog(probe, info);
            return info;
        }

        internal static DataRootInfo ResolveCore(DataRootProbe probe)
        {
            var appPath = probe.AppPath;

            // 1. 宿主自己报告的插件目录（最权威）
            if (!string.IsNullOrWhiteSpace(probe.AppUserPluginPath))
            {
                var root = Path.GetDirectoryName(Normalize(probe.AppUserPluginPath));
                if (LooksLikeDataRoot(root, probe.SelfAssemblyPath))
                    return Success(root, probe.AppUserPluginPath, appPath, "App.UserPluginPath", probe);
            }

            // 2. 宿主的数据目录配置
            if (!string.IsNullOrWhiteSpace(probe.LocalDataPath))
            {
                var pluginDir = Path.Combine(probe.LocalDataPath, "QuickLook.Plugin");
                if (LooksLikeDataRoot(probe.LocalDataPath, probe.SelfAssemblyPath))
                    return Success(probe.LocalDataPath, pluginDir, appPath, "SettingHelper.LocalDataPath", probe);
            }

            // 3. 从自身程序集位置反推：插件通常位于 {DataRoot}\QuickLook.Plugin\{Namespace}\
            //    不依赖宿主内部字段，也不受 MSIX 重定向 / Scoop junction / subst 影响
            var selfRoot = DataRootFromSelfAssembly(probe.SelfAssemblyPath);
            if (selfRoot != null && LooksLikeDataRoot(selfRoot, probe.SelfAssemblyPath))
                return Success(selfRoot, Path.Combine(selfRoot, "QuickLook.Plugin"), appPath, "SelfAssembly", probe);

            // 4. 最后回退到默认漫游目录
            var fallbackRoot = string.IsNullOrWhiteSpace(probe.RoamingAppData)
                ? null
                : Path.Combine(probe.RoamingAppData, "pooi.moe", "QuickLook");
            if (LooksLikeDataRoot(fallbackRoot, probe.SelfAssemblyPath))
                return Success(fallbackRoot, Path.Combine(fallbackRoot, "QuickLook.Plugin"), appPath, "fallback", probe);

            return new DataRootInfo
            {
                Success = false,
                Error = "Could not resolve the QuickLook data folder.",
                AppPath = appPath,
                Source = "none"
            };
        }

        /// <summary>由程序集路径上两级推出候选数据根：...\QuickLook.Plugin\{Namespace}\xxx.dll → ...\。不是该布局时返回 null。</summary>
        internal static string DataRootFromSelfAssembly(string selfAssemblyPath)
        {
            if (string.IsNullOrWhiteSpace(selfAssemblyPath)) return null;
            var selfDir = Path.GetDirectoryName(Normalize(selfAssemblyPath));
            if (string.IsNullOrEmpty(selfDir)) return null;
            var pluginDir = Path.GetDirectoryName(selfDir);
            if (string.IsNullOrEmpty(pluginDir)) return null;
            if (!string.Equals(Path.GetFileName(pluginDir), "QuickLook.Plugin", StringComparison.OrdinalIgnoreCase))
                return null;
            var root = Path.GetDirectoryName(pluginDir);
            return string.IsNullOrEmpty(root) ? null : root;
        }

        private static DataRootInfo Success(string root, string userPluginPath, string appPath, string source, DataRootProbe probe)
        {
            root = Normalize(root);
            userPluginPath = Normalize(userPluginPath);
            appPath = Normalize(appPath);
            if (root.Length == 0)
                return Failure("Resolved data folder is empty.", appPath, source);

            var canonicalRoot = Canonicalize(root);
            var canonicalApp = appPath.Length == 0 ? null : Canonicalize(appPath);

            var sameAsApp = (appPath.Length > 0 && string.Equals(root, appPath, StringComparison.OrdinalIgnoreCase))
                            || (!string.IsNullOrEmpty(canonicalRoot) && !string.IsNullOrEmpty(canonicalApp)
                                && string.Equals(canonicalRoot, canonicalApp, StringComparison.OrdinalIgnoreCase));
            if (sameAsApp)
                return Failure("Resolved data folder is the application folder.", appPath, source);

            return new DataRootInfo
            {
                Success = true,
                DataRoot = root,
                CanonicalDataRoot = string.IsNullOrEmpty(canonicalRoot) ? root : canonicalRoot,
                UserPluginPath = userPluginPath,
                AppPath = appPath,
                Source = source
            };
        }

        private static DataRootInfo Failure(string error, string appPath, string source)
        {
            return new DataRootInfo
            {
                Success = false,
                Error = error,
                AppPath = appPath,
                Source = source
            };
        }

        private static bool LooksLikeDataRoot(string root, string selfAssemblyPath)
        {
            if (string.IsNullOrWhiteSpace(root)) return false;
            try
            {
                if (!Directory.Exists(root)) return false;
                if (Directory.Exists(Path.Combine(root, "QuickLook.Plugin"))) return true;
                if (File.Exists(Path.Combine(root, "QuickLook.config"))) return true;
                if (Directory.Exists(Path.Combine(root, "WebView2_Data"))) return true;
                var name = Path.GetFileName(root.TrimEnd('\\', '/'));
                if (string.Equals(name, "UserData", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(name, "QuickLook", StringComparison.OrdinalIgnoreCase))
                {
                    var parent = Path.GetFileName(Path.GetDirectoryName(root.TrimEnd('\\', '/')));
                    if (string.Equals(parent, "pooi.moe", StringComparison.OrdinalIgnoreCase)) return true;
                }
                var self = Normalize(selfAssemblyPath ?? "");
                if (self.Length > 0
                    && self.StartsWith(Normalize(root) + "\\", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch
            {
            }
            return false;
        }

        private static string ReflectStaticString(string assemblyName, string typeName, string fieldName)
        {
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase));
                if (assembly == null) return null;
                var type = assembly.GetType(typeName, false);
                if (type == null) return null;
                var field = type.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
                if (field == null || field.FieldType != typeof(string)) return null;
                return field.GetValue(null) as string;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteResolutionLog(DataRootProbe probe, DataRootInfo info)
        {
            if (SuppressLog) return;
            try
            {
                var root = info.Success ? info.DataRoot : null;
                var baseDir = !string.IsNullOrWhiteSpace(root)
                    ? Path.Combine(root, "PluginManager")
                    : Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager");
                Directory.CreateDirectory(baseDir);
                var path = Path.Combine(baseDir, "manager.log");
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024)
                    File.WriteAllText(path, "", new UTF8Encoding(false));

                var line = new StringBuilder();
                line.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss "));
                if (info.Success)
                    line.Append("DataRoot resolved: ").Append(info.DataRoot).Append(" | source=").Append(info.Source);
                else
                    line.Append("DataRoot FAILED: ").Append(info.Error ?? "unknown").Append(" | source=").Append(info.Source);
                if (info.Success && !string.Equals(info.CanonicalDataRoot, info.DataRoot, StringComparison.OrdinalIgnoreCase))
                    line.Append(" | canonical=").Append(info.CanonicalDataRoot);
                if (!info.Success)
                {
                    line.Append(" | App.UserPluginPath=").Append(probe.AppUserPluginPath ?? "<null>")
                        .Append(" | SettingHelper.LocalDataPath=").Append(probe.LocalDataPath ?? "<null>")
                        .Append(" | AppPath=").Append(probe.AppPath ?? "<null>")
                        .Append(" | SelfAssembly=").Append(probe.SelfAssemblyPath ?? "<null>");
                }
                File.AppendAllText(path, line.Append(Environment.NewLine).ToString(), new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        // ---- 路径规范化与重解析 ----

        private static bool Under(string root, string target)
        {
            if (string.Equals(target, root, StringComparison.OrdinalIgnoreCase)) return true;
            return target.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)
                   || target.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>两个路径互为祖先或相等（双向）。</summary>
        private static bool Relates(string a, string b)
        {
            return Under(a, b) || Under(b, a);
        }

        internal static string CanonicalizeForTests(string path)
        {
            var normalized = Normalize(path);
            return normalized.Length == 0 ? null : Canonicalize(normalized);
        }

        /// <summary>解析到真实路径（去 junction / symlink / subst / 8.3 短名）。失败返回 null，不抛异常。</summary>
        private static string Canonicalize(string normalizedPath)
        {
            if (string.IsNullOrEmpty(normalizedPath)) return null;
            lock (Sync)
            {
                string cached;
                if (CanonicalCache.TryGetValue(normalizedPath, out cached)) return cached;
            }

            var result = TryGetFinalPath(normalizedPath);
            if (result == null)
            {
                // 目标本身可能不存在（拖拽路径 / 待删除项）：解析父目录后再拼回名字
                var parent = Path.GetDirectoryName(normalizedPath);
                var name = Path.GetFileName(normalizedPath);
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                {
                    var canonicalParent = Canonicalize(parent);
                    if (!string.IsNullOrEmpty(canonicalParent))
                        result = Normalize(Path.Combine(canonicalParent, name));
                }
            }

            lock (Sync)
            {
                if (CanonicalCache.Count >= CanonicalCacheLimit) CanonicalCache.Clear();
                CanonicalCache[normalizedPath] = result;
            }
            return result;
        }

        private static string TryGetFinalPath(string path)
        {
            foreach (var candidate in CandidatePaths(path))
            {
                try
                {
                    using (var handle = CreateFileW(candidate, 0, ShareAll, IntPtr.Zero, OpenExisting, FileFlagBackupSemantics, IntPtr.Zero))
                    {
                        if (handle == null || handle.IsInvalid) continue;
                        var sb = new StringBuilder(1024);
                        var n = GetFinalPathNameByHandleW(handle, sb, (uint)sb.Capacity, 0);
                        if (n == 0) continue;
                        if (n >= sb.Capacity)
                        {
                            sb = new StringBuilder((int)n + 1);
                            n = GetFinalPathNameByHandleW(handle, sb, (uint)sb.Capacity, 0);
                            if (n == 0) continue;
                        }
                        return Normalize(StripDevicePrefix(sb.ToString()));
                    }
                }
                catch
                {
                    // 继续尝试下一种写法
                }
            }
            return null;
        }

        private static IEnumerable<string> CandidatePaths(string path)
        {
            yield return path;
            // 超过 MAX_PATH 的路径用长路径前缀再试一次
            if (path.Length >= 240 && !path.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                yield return path.StartsWith(@"\\", StringComparison.Ordinal)
                    ? @"\\?\UNC\" + path.Substring(2)
                    : @"\\?\" + path;
            }
        }

        private static string StripDevicePrefix(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
                return @"\\" + path.Substring(8);
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
                return path.Substring(4);
            return path;
        }

        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                var full = Path.GetFullPath(path);
                return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.Trim().TrimEnd('\\', '/');
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle hFile,
            StringBuilder lpszFilePath,
            uint cchFilePath,
            uint dwFlags);
    }
}