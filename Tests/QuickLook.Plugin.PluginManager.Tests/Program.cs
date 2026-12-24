using System;
using System.IO;
using System.Linq;
using System.Text;
using QuickLook.Plugin.PluginManager.Services;

namespace QuickLook.Plugin.PluginManager.Tests
{
    /// <summary>
    /// DataRootResolver 自动化测试（无需 QuickLook 宿主）。
    /// 运行：dotnet run --project Tests/QuickLook.Plugin.PluginManager.Tests -c Release
    /// 退出码 0 = 全部通过（跳过项不计失败），1 = 有失败。
    /// </summary>
    internal static class Program
    {
        private static int _pass;
        private static int _fail;
        private static int _skip;

        private static int Main()
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            DataRootResolver.SuppressLog = true;

            Test("tier1: App.UserPluginPath 优先", TierAppUserPluginPath);
            Test("tier2: LocalDataPath 兜底", TierLocalDataPath);
            Test("tier3: 反射失败时由自身程序集位置反推（商店版场景）", TierSelfAssembly);
            Test("tier3: LocalDataPath 指向不存在目录时落到 SelfAssembly", TierSelfAssemblyAfterBadLocalData);
            Test("tier3: 自身位置不在 QuickLook.Plugin 布局下不反推", SelfAssemblyLayoutRejects);
            Test("tier4: 漫游目录兜底", TierRoamingFallback);
            Test("tier: 全部无效 → 失败且 source=none", AllInvalidFails);
            Test("校验: 根目录等于 AppPath 时拒绝", SameAsAppPathRejected);
            Test("边界: 数据根路径判定", UnderDataRootBoundaries);
            Test("边界: 数据根同级前缀目录不误命中", SiblingPrefixRejected);
            Test("Plugin.CanHandle: 数据根内触发、.qlplugin 排除", CanHandleContract);
            Test("链接: junction 路径可命中真实数据根", JunctionTargetResolves);
            Test("链接: 数据根本身是 junction 时可命中真实路径", JunctionRootResolves);
            Test("链接: subst 虚拟盘可命中", SubstResolves);
            Test("链接: 8.3 短名可命中", ShortNameResolves);
            Test("缓存: SetForTests / ResetForTests", CacheLifecycle);
            Test("配置: XML Settings 解析为键值与类型", ConfigXmlParsing);
            Test("配置: 非 Settings / 非法 XML 回退", ConfigXmlFallback);
            Test("配置: 布尔项切换并保留其它字段", ConfigXmlBooleanToggle);
            Test("配置: 枚举项循环切换并校验取值", ConfigXmlEnumCycle);
            Test("配置: JSON 格式化", JsonFormatting);
            Test("日志: 行号与级别筛选", LogLineFiltering);
            Test("目录: 列出子项并分类排序", DirectoryListing);

            Console.WriteLine();
            Console.WriteLine("TOTAL pass=" + _pass + " fail=" + _fail + " skip=" + _skip);
            return _fail == 0 ? 0 : 1;
        }

        // ---------------- 各用例 ----------------

        private static void TierAppUserPluginPath(TestEnv env)
        {
            DataRootResolver.ResetForTests();
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                AppUserPluginPath = env.PluginDir,
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(info.Success, "Success");
            AssertEqual("App.UserPluginPath", info.Source, "Source");
            AssertEqual(env.DataRoot, info.DataRoot, "DataRoot");
            AssertEqual(env.PluginDir, info.UserPluginPath, "UserPluginPath");
            Assert(!string.IsNullOrEmpty(info.CanonicalDataRoot), "CanonicalDataRoot 非空");
        }

        private static void TierLocalDataPath(TestEnv env)
        {
            DataRootResolver.ResetForTests();
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                LocalDataPath = env.DataRoot,
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(info.Success, "Success");
            AssertEqual("SettingHelper.LocalDataPath", info.Source, "Source");
            AssertEqual(env.DataRoot, info.DataRoot, "DataRoot");
            AssertEqual(env.PluginDir, info.UserPluginPath, "UserPluginPath");
        }

        private static void TierSelfAssembly(TestEnv env)
        {
            // 模拟商店版：App.UserPluginPath / LocalDataPath 反射均拿不到
            DataRootResolver.ResetForTests();
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(info.Success, "Success");
            AssertEqual("SelfAssembly", info.Source, "Source");
            AssertEqual(env.DataRoot, info.DataRoot, "DataRoot");
            AssertEqual(env.PluginDir, info.UserPluginPath, "UserPluginPath");
        }

        private static void TierSelfAssemblyAfterBadLocalData(TestEnv env)
        {
            DataRootResolver.ResetForTests();
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                LocalDataPath = Path.Combine(env.TempRoot, "no-such-data-root"),
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(info.Success, "Success");
            AssertEqual("SelfAssembly", info.Source, "Source");
            AssertEqual(env.DataRoot, info.DataRoot, "DataRoot");
        }

        private static void SelfAssemblyLayoutRejects(TestEnv env)
        {
            var notPluginDir = Path.Combine(env.TempRoot, "SomeApp", "SomeDir", "QuickLook.Plugin.PluginManager.dll");
            Assert(DataRootResolver.DataRootFromSelfAssembly(notPluginDir) == null, "非 QuickLook.Plugin 布局应返回 null");
            Assert(DataRootResolver.DataRootFromSelfAssembly(null) == null, "null 应返回 null");
            Assert(DataRootResolver.DataRootFromSelfAssembly("") == null, "空串应返回 null");

            var upper = env.SelfAssembly.ToUpperInvariant();
            AssertEqual(env.DataRoot, DataRootResolver.DataRootFromSelfAssembly(upper), "大小写不敏感");

            // 只有一级 QuickLook.Plugin 目录时（自目录直接叫 QuickLook.Plugin）不算合法布局
            var shallow = Path.Combine(env.DataRoot, "QuickLook.Plugin", "QuickLook.Plugin.PluginManager.dll");
            Assert(DataRootResolver.DataRootFromSelfAssembly(shallow) == null, "缺少命名空间子目录应返回 null");
        }

        private static void TierRoamingFallback(TestEnv env)
        {
            var roaming = Path.Combine(env.TempRoot, "roaming");
            var root = Path.Combine(roaming, "pooi.moe", "QuickLook");
            Directory.CreateDirectory(Path.Combine(root, "QuickLook.Plugin"));
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                SelfAssemblyPath = Path.Combine(env.TempRoot, "bin", "x.dll"),
                RoamingAppData = roaming
            });
            Assert(info.Success, "Success");
            AssertEqual("fallback", info.Source, "Source");
            AssertEqual(root, info.DataRoot, "DataRoot");
        }

        private static void AllInvalidFails(TestEnv env)
        {
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                AppUserPluginPath = Path.Combine(env.TempRoot, "nope1", "QuickLook.Plugin"),
                LocalDataPath = Path.Combine(env.TempRoot, "nope2"),
                SelfAssemblyPath = Path.Combine(env.TempRoot, "bin", "x.dll"),
                RoamingAppData = Path.Combine(env.TempRoot, "roaming-empty")
            });
            Assert(!info.Success, "应失败");
            AssertEqual("none", info.Source, "Source");
            Assert(!string.IsNullOrEmpty(info.Error), "Error 非空");
        }

        private static void SameAsAppPathRejected(TestEnv env)
        {
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                AppUserPluginPath = env.PluginDir,
                AppPath = env.DataRoot,
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(!info.Success, "根目录 == AppPath 应拒绝");
            Assert(info.Error != null && info.Error.IndexOf("application folder", StringComparison.OrdinalIgnoreCase) >= 0,
                "Error 应说明是程序目录: " + info.Error);
        }

        private static void UnderDataRootBoundaries(TestEnv env)
        {
            var info = Resolve(env);
            Assert(DataRootResolver.IsUnderDataRoot(info, env.DataRoot), "根目录自身");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.DataRoot + "\\"), "末尾带分隔符");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.SelfAssembly), "插件文件");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.SelfDir), "插件目录");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.DataRoot.ToUpperInvariant()), "全大写");
            Assert(DataRootResolver.IsUnderDataRoot(info, Path.Combine(env.DataRoot, "QuickLook.Plugin", "..", "QuickLook.Plugin", "x.dll")), "含 .. 的相对折叠");
            Assert(!DataRootResolver.IsUnderDataRoot(info, null), "null");
            Assert(!DataRootResolver.IsUnderDataRoot(info, ""), "空串");
            Assert(!DataRootResolver.IsUnderDataRoot(info, @"C:\Windows\notepad.exe"), "系统文件");
            Assert(!DataRootResolver.IsUnderDataRoot(null, env.DataRoot), "info 为 null");
            Assert(!DataRootResolver.IsUnderDataRoot(new DataRootInfo { Success = false }, env.DataRoot), "info 失败态");
        }

        private static void SiblingPrefixRejected(TestEnv env)
        {
            var info = Resolve(env);
            var sibling = env.DataRoot + "2";
            Directory.CreateDirectory(sibling);
            File.WriteAllText(Path.Combine(sibling, "x.dll"), "");
            Assert(!DataRootResolver.IsUnderDataRoot(info, Path.Combine(sibling, "x.dll")), "QuickLook2 不应命中 QuickLook");
        }

        private static void CanHandleContract(TestEnv env)
        {
            DataRootResolver.ResetForTests();
            DataRootResolver.SetForTests(Resolve(env));
            var plugin = new Plugin();
            Assert(plugin.CanHandle(env.DataRoot), "数据根目录应接管");
            Assert(plugin.CanHandle(env.SelfAssembly), "数据根内文件应接管");
            Assert(!plugin.CanHandle(Path.Combine(env.SelfDir, "QuickLook.Plugin.PluginManager.qlplugin")), ".qlplugin 必须排除");
            Assert(!plugin.CanHandle(null), "null 不接管");
            Assert(!plugin.CanHandle(@"C:\Windows\notepad.exe"), "普通文件不接管");
            DataRootResolver.ResetForTests();
        }

        private static void JunctionTargetResolves(TestEnv env)
        {
            var info = Resolve(env);
            var junction = env.JunctionPath;

            Assert(DataRootResolver.IsUnderDataRoot(info, Path.Combine(junction, "QuickLook.Plugin", "x.dll")),
                "经 junction 访问的路径应命中真实数据根");
            Assert(DataRootResolver.IsUnderDataRoot(info, Path.Combine(junction, "not-there", "y.txt")),
                "junction 下不存在的子路径也应命中（父目录回退解析）");
            Assert(DataRootResolver.IsUnderDataRoot(info, junction), "junction 目录自身应命中");
        }

        private static void JunctionRootResolves(TestEnv env)
        {
            var junction = env.JunctionPath;
            // 模拟 Scoop：宿主报告的 root 是 junction 形态，用户打开的是真实（persist）路径
            var info = DataRootResolver.ResolveCore(new DataRootProbe
            {
                AppUserPluginPath = Path.Combine(junction, "QuickLook.Plugin"),
                SelfAssemblyPath = env.SelfAssembly
            });
            Assert(info.Success, "Success");
            AssertEqual(junction, info.DataRoot, "DataRoot 保留宿主给出的形态");
            AssertEqual(DataRootResolver.CanonicalizeForTests(env.DataRoot), info.CanonicalDataRoot, "CanonicalDataRoot 解析到真实路径");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.SelfAssembly), "真实路径目标应命中 junction 形态的 root");
            Assert(DataRootResolver.IsUnderDataRoot(info, env.DataRoot), "真实根目录应命中");
        }

        private static void SubstResolves(TestEnv env)
        {
            var info = Resolve(env);
            var drive = Native.Subst(env.DataRoot);
            if (drive == null)
            {
                Skip("subst: 无法创建虚拟盘（环境限制）");
                return;
            }
            try
            {
                Assert(DataRootResolver.IsUnderDataRoot(info, drive + "\\QuickLook.Plugin\\x.dll"), "subst 虚拟盘路径应命中");
                Assert(DataRootResolver.IsUnderDataRoot(info, drive + "\\"), "subst 盘根应命中");
                Assert(!DataRootResolver.IsUnderDataRoot(info, @"C:\Windows\notepad.exe"), "无关路径不应命中");
            }
            finally
            {
                Native.Unsubst(drive);
            }
        }

        private static void ShortNameResolves(TestEnv env)
        {
            var info = Resolve(env);
            var shortRoot = Native.ShortPath(env.DataRoot);
            if (string.IsNullOrEmpty(shortRoot) || string.Equals(shortRoot, env.DataRoot, StringComparison.OrdinalIgnoreCase))
            {
                Skip("8.3 短名: 该卷未启用 8.3 生成，或路径已是短名形式");
                return;
            }
            Assert(DataRootResolver.IsUnderDataRoot(info, Path.Combine(shortRoot, "QuickLook.Plugin", "x.dll")),
                "8.3 短名路径应命中: " + shortRoot);
        }

        private static void CacheLifecycle(TestEnv env)
        {
            DataRootResolver.ResetForTests();
            var info = Resolve(env);
            DataRootResolver.SetForTests(info);
            AssertEqual(env.DataRoot, DataRootResolver.DataRoot, "SetForTests 后 DataRoot");
            Assert(DataRootResolver.IsUnderDataRoot(env.SelfAssembly), "无参 IsUnderDataRoot 使用注入结果");

            DataRootResolver.ResetForTests();
            Assert(DataRootResolver.DataRoot != env.DataRoot, "ResetForTests 后不再返回测试注入值");

            // 真实 probe 不抛异常，Source 有值
            var real = DataRootResolver.Resolve();
            Assert(real != null, "Resolve 返回非 null");
            Assert(!string.IsNullOrEmpty(real.Source), "Source 非空");
            DataRootResolver.ResetForTests();
        }

        private static void ConfigXmlParsing(TestEnv env)
        {
            const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<Settings><Topmost>True</Topmost><VolumeDouble>1</VolumeDouble>" +
                "<LastUpdateTicks>639311947594168858</LastUpdateTicks>" +
                "<ExtensionList>htm, html, pdf</ExtensionList>" +
                "<Nested><A>1</A></Nested><Empty></Empty></Settings>";
            var parsed = ConfigLogService.ParseConfigXml(xml);
            Assert(parsed.Success, "应解析成功: " + parsed.Error);
            AssertEqual("6", parsed.Entries.Count.ToString(), "Entries 数量");

            var topmost = parsed.Entries.First(e => e.Key == "Topmost");
            AssertEqual("bool", topmost.Kind, "Topmost 类型");
            var volume = parsed.Entries.First(e => e.Key == "VolumeDouble");
            AssertEqual("number", volume.Kind, "VolumeDouble 类型");
            var ticks = parsed.Entries.First(e => e.Key == "LastUpdateTicks");
            AssertEqual("ticks", ticks.Kind, "LastUpdateTicks 类型");
            Assert(ticks.TicksTime.HasValue && ticks.TicksTime.Value.Year >= 2026, "LastUpdateTicks 应转成时间");
            var list = parsed.Entries.First(e => e.Key == "ExtensionList");
            AssertEqual("list", list.Kind, "ExtensionList 类型");
            AssertEqual("3", list.ListItems.Count.ToString(), "ExtensionList 项数");
            var nested = parsed.Entries.First(e => e.Key == "Nested");
            AssertEqual("xml", nested.Kind, "Nested 类型");
            var empty = parsed.Entries.First(e => e.Key == "Empty");
            AssertEqual("empty", empty.Kind, "Empty 类型");
        }

        private static void ConfigXmlFallback(TestEnv env)
        {
            var wrongRoot = ConfigLogService.ParseConfigXml("<Other><A>1</A></Other>");
            Assert(!wrongRoot.Success, "非 Settings 根应失败");
            Assert(wrongRoot.Error != null && wrongRoot.Error.IndexOf("Settings", StringComparison.OrdinalIgnoreCase) >= 0,
                "错误应说明期望 Settings: " + wrongRoot.Error);

            var malformed = ConfigLogService.ParseConfigXml("<Settings><Bad></Settings>");
            Assert(!malformed.Success, "损坏 XML 应失败");
            Assert(!string.IsNullOrEmpty(malformed.Error), "损坏 XML 应有错误信息");

            var empty = ConfigLogService.ParseConfigXml("");
            Assert(!empty.Success, "空文件应失败");
        }

        private static void ConfigXmlBooleanToggle(TestEnv env)
        {
            var path = Path.Combine(env.TempRoot, "QuickLook.BoolToggleTest.config");
            File.WriteAllText(path,
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<Settings>\n  <Topmost>True</Topmost>\n  <VolumeDouble>1</VolumeDouble>\n" +
                "  <TriedUnblock>False</TriedUnblock>\n" +
                "  <PlantUMLOnlineConsented>False</PlantUMLOnlineConsented>\n" +
                "  <SomeFutureFlag>False</SomeFutureFlag>\n</Settings>",
                new UTF8Encoding(false));
            var service = new ConfigLogService();
            string error;

            Assert(service.TrySetBooleanSetting(path, "Topmost", false, out error),
                "True → False 应成功: " + error);
            var parsed = service.ReadConfigFile(path);
            Assert(parsed.Success, "切换后 XML 应仍可解析");
            AssertEqual("False", parsed.Entries.First(e => e.Key == "Topmost").Value, "Topmost 应变为 False");
            AssertEqual("1", parsed.Entries.First(e => e.Key == "VolumeDouble").Value, "其它字段应保持不变");
            var raw = File.ReadAllText(path);
            Assert(raw.IndexOf("<?xml", StringComparison.Ordinal) >= 0, "应保留 XML 声明");

            Assert(service.TrySetBooleanSetting(path, "Topmost", true, out error),
                "False → True 应成功: " + error);
            parsed = service.ReadConfigFile(path);
            AssertEqual("True", parsed.Entries.First(e => e.Key == "Topmost").Value, "Topmost 应切回 True");

            Assert(!service.TrySetBooleanSetting(path, "VolumeDouble", true, out error), "数值字段不应被当布尔切换");
            Assert(!service.TrySetBooleanSetting(path, "Missing", true, out error), "不存在的键应拒绝");

            Assert(service.TrySetBooleanSetting(path, "TriedUnblock", true, out error),
                "内部标记也应允许切换: " + error);
            Assert(service.TrySetBooleanSetting(path, "PlantUMLOnlineConsented", true, out error),
                "授权标记也应允许切换: " + error);
            Assert(service.TrySetBooleanSetting(path, "SomeFutureFlag", true, out error),
                "未知布尔项也应允许切换: " + error);
            parsed = service.ReadConfigFile(path);
            AssertEqual("True", parsed.Entries.First(e => e.Key == "TriedUnblock").Value, "TriedUnblock 应变为 True");
            AssertEqual("True", parsed.Entries.First(e => e.Key == "PlantUMLOnlineConsented").Value,
                "PlantUMLOnlineConsented 应变为 True");
            AssertEqual("True", parsed.Entries.First(e => e.Key == "SomeFutureFlag").Value,
                "SomeFutureFlag 应变为 True");
        }

        private static void ConfigXmlEnumCycle(TestEnv env)
        {
            var path = Path.Combine(env.TempRoot, "QuickLook.EnumCycleTest.config");
            File.WriteAllText(path,
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<Settings>\n  <LastTheme>1</LastTheme>\n  <WindowBackdrop>Auto</WindowBackdrop>\n" +
                "  <LastPreviewMode>0</LastPreviewMode>\n  <ProcessRenderMode>0</ProcessRenderMode>\n</Settings>",
                new UTF8Encoding(false));
            var service = new ConfigLogService();
            string error;

            var themeOptions = ConfigLogService.GetEnumOptions("LastTheme");
            Assert(themeOptions != null && themeOptions.Count == 3, "LastTheme 应有 3 个枚举值");
            Assert(service.TrySetEnumSetting(path, "LastTheme", "2", out error),
                "LastTheme 1 → 2 应成功: " + error);
            var parsed = service.ReadConfigFile(path);
            AssertEqual("2", parsed.Entries.First(e => e.Key == "LastTheme").Value, "LastTheme 应变为 2");
            Assert(!service.TrySetEnumSetting(path, "LastTheme", "9", out error), "枚举范围外的值应拒绝");
            AssertEqual("2", service.ReadConfigFile(path).Entries.First(e => e.Key == "LastTheme").Value,
                "拒绝非法值后文件不应变化");

            Assert(service.TrySetEnumSetting(path, "WindowBackdrop", "Acrylic10", out error),
                "WindowBackdrop Auto → Acrylic10 应成功: " + error);
            Assert(service.TrySetEnumSetting(path, "LastPreviewMode", "1", out error),
                "LastPreviewMode 0 → 1 应成功: " + error);
            Assert(service.TrySetEnumSetting(path, "ProcessRenderMode", "1", out error),
                "ProcessRenderMode 0 → 1 应成功: " + error);
            Assert(!service.TrySetEnumSetting(path, "Topmost", "True", out error), "非枚举键不应走枚举写入");

            parsed = service.ReadConfigFile(path);
            AssertEqual("Acrylic10", parsed.Entries.First(e => e.Key == "WindowBackdrop").Value, "WindowBackdrop 值");
            AssertEqual("1", parsed.Entries.First(e => e.Key == "LastPreviewMode").Value, "LastPreviewMode 值");
            AssertEqual("1", parsed.Entries.First(e => e.Key == "ProcessRenderMode").Value, "ProcessRenderMode 值");
        }

        private static void JsonFormatting(TestEnv env)
        {
            string pretty;
            Assert(ConfigLogService.TryFormatJson("{\"a\":1,\"b\":[1,2]}", out pretty), "合法 JSON 应格式化成功");
            Assert(pretty != null && pretty.IndexOf("\n", StringComparison.Ordinal) >= 0, "格式化结果应换行");
            Assert(pretty.IndexOf("\"a\": 1", StringComparison.Ordinal) >= 0, "格式化结果应包含缩进键值: " + pretty);

            string bad;
            Assert(!ConfigLogService.TryFormatJson("{bad", out bad), "非法 JSON 应失败");
        }

        private static void LogLineFiltering(TestEnv env)
        {
            const string raw = "2026-12-24 10:00:00 Info started\r\n" +
                               "2026-12-24 10:01:00 WARN slow\r\n" +
                               "System.Exception: boom\r\n" +
                               "下载失败";
            var all = ConfigLogService.ParseLogLines(raw, false);
            AssertEqual("4", all.Count.ToString(), "全部行数");
            AssertEqual("1", all[0].LineNumber.ToString(), "第 1 行行号");
            AssertEqual("Info", all[0].Level, "第 1 行级别");
            AssertEqual("Warn", all[1].Level, "第 2 行级别");
            AssertEqual("Error", all[2].Level, "第 3 行级别");
            AssertEqual("Error", all[3].Level, "第 4 行中文失败级别");

            var errors = ConfigLogService.ParseLogLines(raw, true);
            AssertEqual("2", errors.Count.ToString(), "异常行数");
            AssertEqual("3", errors[0].LineNumber.ToString(), "首条异常保留原始行号");
            AssertEqual("4", errors[1].LineNumber.ToString(), "次条异常保留原始行号");
        }

        private static void DirectoryListing(TestEnv env)
        {
            var dir = Path.Combine(env.TempRoot, "dir-list-test");
            Directory.CreateDirectory(Path.Combine(dir, "z-folder"));
            Directory.CreateDirectory(Path.Combine(dir, "a-folder"));
            File.WriteAllText(Path.Combine(dir, "b.json"), "{}");
            File.WriteAllText(Path.Combine(dir, "a.config"), "<Settings />");
            File.WriteAllText(Path.Combine(dir, "c.log"), "x");
            File.WriteAllText(Path.Combine(dir, "d.txt"), "x");

            var list = new ConfigLogService().ListDirectory(dir);
            AssertEqual("6", list.Count.ToString(), "目录项数");
            Assert(list[0].IsDirectory && list[1].IsDirectory, "目录应排在文件前面");
            AssertEqual("a-folder", list[0].Name, "目录按名称排序");
            AssertEqual("folder", list[0].Kind, "目录分类");
            AssertEqual("config", list.First(e => e.Name == "a.config").Kind, "配置文件分类");
            AssertEqual("json", list.First(e => e.Name == "b.json").Kind, "JSON 分类");
            AssertEqual("log", list.First(e => e.Name == "c.log").Kind, "日志分类");
            AssertEqual("other", list.First(e => e.Name == "d.txt").Kind, "其他文件分类");
        }

        // ---------------- 基础设施 ----------------

        private static DataRootInfo Resolve(TestEnv env)
        {
            return DataRootResolver.ResolveCore(new DataRootProbe
            {
                AppUserPluginPath = env.PluginDir,
                SelfAssemblyPath = env.SelfAssembly
            });
        }

        private static void Test(string name, Action<TestEnv> body)
        {
            TestEnv env = null;
            try
            {
                env = new TestEnv();
                body(env);
                _pass++;
                Console.WriteLine("PASS  " + name);
            }
            catch (SkipException ex)
            {
                _skip++;
                Console.WriteLine("SKIP  " + name + " — " + ex.Message);
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("FAIL  " + name + " — " + ex.Message);
            }
            finally
            {
                DataRootResolver.ResetForTests();
                if (env != null) env.Dispose();
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception("断言失败: " + message);
        }

        private static void AssertEqual(string expected, string actual, string what)
        {
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                throw new Exception("断言失败: " + what + " 期望 [" + expected + "] 实际 [" + actual + "]");
        }

        private static void Skip(string reason)
        {
            throw new SkipException(reason);
        }

        private sealed class SkipException : Exception
        {
            public SkipException(string message) : base(message) { }
        }
    }
}