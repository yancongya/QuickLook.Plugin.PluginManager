using System.Runtime.CompilerServices;

// 让自动化测试项目可以调用 DataRootResolver 的内部探针（不随 update-version.ps1 重写）
[assembly: InternalsVisibleTo("QuickLook.Plugin.PluginManager.Tests")]