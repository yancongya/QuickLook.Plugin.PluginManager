using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using QuickLook.Common.Helpers;

namespace QuickLook.Plugin.PluginManager.Services
{
    public sealed class ConfigSettingEntry
    {
        public string Key { get; set; }
        public string Value { get; set; }
        /// <summary>bool / number / ticks / list / empty / xml / text</summary>
        public string Kind { get; set; }
        public List<string> ListItems { get; set; }
        public DateTime? TicksTime { get; set; }
    }

    public sealed class ConfigParseResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public List<ConfigSettingEntry> Entries { get; set; }

        public ConfigParseResult()
        {
            Entries = new List<ConfigSettingEntry>();
        }
    }

    public sealed class ConfigFileEntry
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public bool IsDirectory { get; set; }
        /// <summary>folder / config / json / log / other</summary>
        public string Kind { get; set; }
        public long SizeBytes { get; set; }
        public int ChildCount { get; set; }
        public DateTime ModifiedLocal { get; set; }
    }

    public sealed class LogLineInfo
    {
        public int LineNumber { get; set; }
        public string Text { get; set; }
        /// <summary>Error / Warn / Info</summary>
        public string Level { get; set; }
    }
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

        public IReadOnlyList<ConfigFileEntry> ListDirectory(string path)
        {
            var result = new List<ConfigFileEntry>();
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return result;
            try
            {
                foreach (var entryPath in Directory.GetFileSystemEntries(path, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        var isDir = Directory.Exists(entryPath);
                        var name = Path.GetFileName(entryPath);
                        var info = isDir ? null : new FileInfo(entryPath);
                        var entry = new ConfigFileEntry
                        {
                            Name = name,
                            Path = entryPath,
                            IsDirectory = isDir,
                            Kind = isDir ? "folder" : ClassifyFile(name),
                            SizeBytes = info != null ? info.Length : 0,
                            ModifiedLocal = isDir
                                ? Directory.GetLastWriteTime(entryPath)
                                : info.LastWriteTime
                        };
                        if (isDir)
                        {
                            try { entry.ChildCount = Directory.GetFileSystemEntries(entryPath).Length; }
                            catch { }
                        }
                        result.Add(entry);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return result
                .OrderByDescending(e => e.IsDirectory)
                .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public bool IsLogFile(string path)
        {
            return !string.IsNullOrWhiteSpace(path)
                   && path.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsJsonFile(string path)
        {
            return !string.IsNullOrWhiteSpace(path)
                   && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        }

        private static string ClassifyFile(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "other";
            if (name.EndsWith(".config", StringComparison.OrdinalIgnoreCase)) return "config";
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return "json";
            if (name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) return "log";
            return "other";
        }

        public ConfigParseResult ReadConfigFile(string path)
        {
            return ParseConfigXml(ReadText(path));
        }

        private static readonly Dictionary<string, string[]> EnumSettingOptions =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                { "LastTheme", new[] { "0", "1", "2" } },
                { "LastPreviewMode", new[] { "0", "1" } },
                { "ProcessRenderMode", new[] { "0", "1" } },
                { "WindowBackdrop", new[] { "Auto", "None", "Mica", "Acrylic", "Acrylic10", "Acrylic11", "Tabbed" } }
            };

        /// <summary>返回已知枚举配置的循环取值；非枚举返回 null。</summary>
        public static IReadOnlyList<string> GetEnumOptions(string key)
        {
            string[] options;
            return !string.IsNullOrEmpty(key) && EnumSettingOptions.TryGetValue(key, out options)
                ? options
                : null;
        }

        /// <summary>切换已存在的布尔配置项。</summary>
        public bool TrySetBooleanSetting(string path, string key, bool value, out string error)
        {
            return TrySetSettingValue(path, key, value ? "True" : "False", true, out error);
        }

        /// <summary>写入已知枚举配置项的值（仅允许枚举定义中的取值）。</summary>
        public bool TrySetEnumSetting(string path, string key, string value, out string error)
        {
            var options = GetEnumOptions(key);
            if (options == null)
            {
                error = "Setting is not a known enum: " + key;
                return false;
            }
            if (!options.Contains(value ?? "", StringComparer.Ordinal))
            {
                error = "Invalid enum value: " + value;
                return false;
            }
            return TrySetSettingValue(path, key, value, false, out error);
        }

        private bool TrySetSettingValue(string path, string key, string value, bool requireBoolean, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = "Config file does not exist.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(key))
            {
                error = "Setting key is empty.";
                return false;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            XmlDocument doc;
            XmlElement target;
            if (!TryLoadSettingElement(fullPath, key, requireBoolean, out doc, out target, out error)) return false;

            string domain;
            if (TryGetHostConfigDomain(fullPath, out domain))
            {
                try
                {
                    // 与主程序共用 SettingHelper 缓存，切换后当前进程即可读到新值。
                    SettingHelper.Set(key, value, domain);
                    return true;
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    return false;
                }
            }

            try
            {
                target.InnerText = value;
                doc.Save(fullPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool TryLoadSettingElement(string fullPath, string key, bool requireBoolean,
            out XmlDocument doc, out XmlElement target, out string error)
        {
            doc = null;
            target = null;
            error = null;
            try
            {
                var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using (var reader = XmlReader.Create(fullPath, settings))
                {
                    document.Load(reader);
                }

                var root = document.DocumentElement;
                if (root == null || !string.Equals(root.Name, "Settings", StringComparison.OrdinalIgnoreCase))
                {
                    error = root == null ? "Missing root element" : "Expected <Settings>, found <" + root.Name + ">";
                    return false;
                }

                foreach (XmlNode node in root.ChildNodes)
                {
                    var el = node as XmlElement;
                    if (el == null || !string.Equals(el.Name, key, StringComparison.Ordinal)) continue;
                    if (target != null)
                    {
                        error = "Duplicate setting key: " + key;
                        return false;
                    }
                    target = el;
                }

                if (target == null)
                {
                    error = "Setting key not found: " + key;
                    return false;
                }

                if (requireBoolean)
                {
                    bool parsed;
                    if (!bool.TryParse((target.InnerText ?? "").Trim(), out parsed))
                    {
                        error = "Setting is not a boolean: " + key;
                        return false;
                    }
                }

                doc = document;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool TryGetHostConfigDomain(string fullPath, out string domain)
        {
            domain = null;
            try
            {
                var root = Path.GetFullPath(SettingHelper.LocalDataPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var dir = Path.GetDirectoryName(fullPath);
                if (string.IsNullOrEmpty(dir)
                    || !string.Equals(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                        root, StringComparison.OrdinalIgnoreCase))
                    return false;

                var fileName = Path.GetFileName(fullPath);
                if (!fileName.EndsWith(".config", StringComparison.OrdinalIgnoreCase)) return false;
                var baseName = Path.GetFileNameWithoutExtension(fileName);
                if (!string.Equals(baseName, "QuickLook", StringComparison.OrdinalIgnoreCase)
                    && !baseName.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase))
                    return false;
                domain = baseName;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>解析 QuickLook 的 &lt;Settings&gt; 配置；失败时给出原因供 UI 回退原文。</summary>
        public static ConfigParseResult ParseConfigXml(string raw)
        {
            var result = new ConfigParseResult();
            if (string.IsNullOrWhiteSpace(raw))
            {
                result.Error = "Empty file";
                return result;
            }

            XmlDocument doc;
            try
            {
                doc = new XmlDocument { XmlResolver = null };
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using (var sr = new StringReader(raw))
                using (var reader = XmlReader.Create(sr, settings))
                {
                    doc.Load(reader);
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }

            var root = doc.DocumentElement;
            if (root == null || !string.Equals(root.Name, "Settings", StringComparison.OrdinalIgnoreCase))
            {
                result.Error = root == null ? "Missing root element" : "Expected <Settings>, found <" + root.Name + ">";
                return result;
            }

            foreach (XmlNode node in root.ChildNodes)
            {
                var el = node as XmlElement;
                if (el == null) continue;
                var value = el.InnerText == null ? "" : el.InnerText.Trim();
                var entry = new ConfigSettingEntry
                {
                    Key = el.Name,
                    Value = value
                };
                if (value.Length == 0)
                {
                    entry.Kind = "empty";
                }
                else if (bool.TryParse(value, out _))
                {
                    entry.Kind = "bool";
                }
                else if (el.ChildNodes.OfType<XmlElement>().Any())
                {
                    entry.Kind = "xml";
                }
                else
                {
                    long longValue;
                    double doubleValue;
                    var isLong = long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out longValue);
                    var isDouble = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out doubleValue);
                    if (isLong && el.Name.EndsWith("Ticks", StringComparison.OrdinalIgnoreCase)
                        && longValue >= DateTime.MinValue.Ticks && longValue <= DateTime.MaxValue.Ticks)
                    {
                        entry.Kind = "ticks";
                        entry.TicksTime = new DateTime(longValue);
                    }
                    else if (isLong || isDouble)
                    {
                        entry.Kind = "number";
                    }
                    else if (value.IndexOf(',') >= 0)
                    {
                        var items = value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(p => p.Trim())
                            .Where(p => p.Length > 0)
                            .ToList();
                        if (items.Count > 1)
                        {
                            entry.Kind = "list";
                            entry.ListItems = items;
                        }
                        else
                        {
                            entry.Kind = "text";
                        }
                    }
                    else
                    {
                        entry.Kind = "text";
                    }
                }

                result.Entries.Add(entry);
            }

            result.Success = true;
            return result;
        }

        public static bool TryFormatJson(string raw, out string pretty)
        {
            pretty = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            try
            {
                var token = JToken.Parse(raw);
                pretty = token.ToString(Newtonsoft.Json.Formatting.Indented);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static IReadOnlyList<LogLineInfo> ParseLogLines(string raw, bool onlyErrors)
        {
            var result = new List<LogLineInfo>();
            if (raw == null) return result;
            var lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var text = lines[i];
                var level = ClassifyLogLevel(text);
                if (onlyErrors && !string.Equals(level, "Error", StringComparison.Ordinal)) continue;
                result.Add(new LogLineInfo
                {
                    LineNumber = i + 1,
                    Text = text,
                    Level = level
                });
            }
            return result;
        }

        private static string ClassifyLogLevel(string line)
        {
            if (string.IsNullOrEmpty(line)) return "Info";
            if (ContainsAny(line, "Exception", "Error", "Fatal", "Fail", "异常", "失败"))
                return "Error";
            if (ContainsAny(line, "Warn", "警告"))
                return "Warn";
            return "Info";
        }

        private static bool ContainsAny(string text, params string[] keywords)
        {
            foreach (var key in keywords)
            {
                if (text.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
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
