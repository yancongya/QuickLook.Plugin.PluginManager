using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace QuickLook.Plugin.PluginManager.Tests
{
    /// <summary>临时数据目录夹具 + 重解析点（junction / subst / 8.3 短名）辅助。</summary>
    internal sealed class TestEnv : IDisposable
    {
        public string TempRoot { get; private set; }
        public string DataRoot { get; private set; }
        public string PluginDir { get; private set; }
        public string SelfDir { get; private set; }
        public string SelfAssembly { get; private set; }

        private string _junction;

        public TestEnv()
        {
            // 名字带空格和长段，确保 8.3 短名存在（若卷启用了 8.3 生成）
            TempRoot = Path.Combine(Path.GetTempPath(), "qlpm-tests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var baseDir = Path.Combine(TempRoot, "QuickLook Data Fixture");
            var dataParent = Path.Combine(baseDir, "pooi.moe");
            DataRoot = Path.Combine(dataParent, "QuickLook");
            PluginDir = Path.Combine(DataRoot, "QuickLook.Plugin");
            SelfDir = Path.Combine(PluginDir, "QuickLook.Plugin.PluginManager");
            Directory.CreateDirectory(SelfDir);
            File.WriteAllText(Path.Combine(DataRoot, "QuickLook.config"), "<Configuration />");
            SelfAssembly = Path.Combine(SelfDir, "QuickLook.Plugin.PluginManager.dll");
            File.WriteAllText(SelfAssembly, "");
            File.WriteAllText(Path.Combine(PluginDir, "QuickLook.Plugin.SomeOther.dll"), "");
        }

        public string JunctionPath
        {
            get
            {
                if (_junction == null)
                {
                    _junction = Path.Combine(TempRoot, "qlpm-junction");
                    if (!Native.MakeJunction(_junction, DataRoot))
                        throw new InvalidOperationException("mklink /J failed for " + _junction);
                }
                return _junction;
            }
        }

        public void Dispose()
        {
            // junction 必须先单独删链接，不能递归删除，否则会删进目标目录
            if (_junction != null)
                Native.RemoveJunction(_junction);
            try
            {
                if (Directory.Exists(TempRoot))
                    Directory.Delete(TempRoot, true);
            }
            catch
            {
            }
        }
    }

    internal static class Native
    {
        public static bool MakeJunction(string link, string target)
        {
            var exit = Run("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"");
            return exit == 0 && Directory.Exists(link);
        }

        public static void RemoveJunction(string link)
        {
            if (!Directory.Exists(link)) return;
            Run("cmd.exe", "/c rmdir \"" + link + "\"");
        }

        /// <summary>创建虚拟盘；失败返回 null（例如盘符被占用或环境不允许）。</summary>
        public static string Subst(string target)
        {
            foreach (var c in "ZYXWVUTSRQPONMLK")
            {
                var drive = c + ":";
                if (Directory.Exists(drive + "\\")) continue;
                var exit = Run("cmd.exe", "/c subst " + drive + " \"" + target + "\"");
                if (exit == 0 && Directory.Exists(drive + "\\")) return drive;
            }
            return null;
        }

        public static void Unsubst(string drive)
        {
            if (string.IsNullOrEmpty(drive)) return;
            Run("cmd.exe", "/c subst " + drive + " /D");
        }

        public static string ShortPath(string path)
        {
            var sb = new StringBuilder(1024);
            var n = GetShortPathNameW(path, sb, (uint)sb.Capacity);
            if (n == 0 || n >= sb.Capacity) return null;
            return sb.ToString();
        }

        private static int Run(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return -1;
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch
            {
                return -1;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetShortPathNameW(string longPath, StringBuilder shortPath, uint bufferLength);
    }
}