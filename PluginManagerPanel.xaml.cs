using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QuickLook.Common.Helpers;
using QuickLook.Common.Plugin;
using QuickLook.Plugin.PluginManager.Models;
using QuickLook.Plugin.PluginManager.Services;

namespace QuickLook.Plugin.PluginManager
{
    public partial class PluginManagerPanel : UserControl, IDisposable
    {
        private sealed class ConfigItem : INotifyPropertyChanged
        {
            private bool _isSelected;

            public string DisplayName { get; set; }
            public string Path { get; set; }
            public bool IsLog { get; set; }
            public bool IsDirectory { get; set; }
            public string SizeText { get; set; }
            public string PurposeText { get; set; }

            public bool IsSelected
            {
                get { return _isSelected; }
                set
                {
                    if (_isSelected == value) return;
                    _isSelected = value;
                    var handler = PropertyChanged;
                    if (handler != null) handler(this, new PropertyChangedEventArgs("IsSelected"));
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        /// <summary>可安装页分组头里的缓存提示文字（GroupStyle 模板经 x:Static 绑定到这里）。</summary>
        public sealed class HintBinder : INotifyPropertyChanged
        {
            private string _text = "";

            public string Text
            {
                get { return _text; }
                set
                {
                    if (_text == value) return;
                    _text = value;
                    var handler = PropertyChanged;
                    if (handler != null) handler(this, new PropertyChangedEventArgs("Text"));
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        public static HintBinder CatalogHint
        {
            get { return CatalogHintInstance; }
        }

        private static readonly HintBinder CatalogHintInstance = new HintBinder();

        /// <summary>下载校验的汇总结果；async 方法不能用 out 参数，故走一个小结果对象。</summary>
        private sealed class PrepareUpdateResult
        {
            public HotUpdatePlan Plan { get; set; }
            public string Failure { get; set; }
            public bool RateLimited { get; set; }
        }

        private readonly InstalledPluginService _installedService = new InstalledPluginService();
        private readonly WikiCatalogService _wikiService = new WikiCatalogService();
        private readonly GitHubReleaseService _githubService = new GitHubReleaseService();
        private readonly ConfigLogService _configService = new ConfigLogService();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private List<PluginInfo> _installed = new List<PluginInfo>();
        private ListCollectionView _installedView;
        private WikiCatalog _catalog;
        private ListCollectionView _availableView;
        private TaskCompletionSource<bool> _confirm;
        private string _selectedConfigPath;
        private string _handoffPath;
        private List<HotUpdatePlan> _hotUpdatePlans = new List<HotUpdatePlan>();
        private ContextObject _context;
        private Themes _theme = Themes.Dark;
        private bool _busy;
        private bool _disposed;
        private bool _autoRefreshTried;
        private bool _hideInstalled = true;
        private bool _onlyUpdates;
        private bool _onlyErrors;
        private bool _hasCheckedUpdates;
        private string _installedSubTab = "all";
        private string _availableSubTab = "active";
        private BackupImportPlan _pendingImportPlan;
        private string _searchText = "";
        private string _installedSearchText = "";
        private readonly DispatcherTimer _installedDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        private readonly DispatcherTimer _availableDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };

        public PluginManagerPanel()
        {
            InitializeComponent();
            _installedDebounce.Tick += (s, e) => { _installedDebounce.Stop(); RefreshInstalledFilter(); };
            _availableDebounce.Tick += (s, e) => { _availableDebounce.Stop(); RefreshAvailableFilter(); };
            Loaded += OnLoaded;
        }

        public void Initialize(string path, ContextObject context)
        {
            _context = context;
            if (_context != null)
                _context.PropertyChanged += OnContextPropertyChanged;

            _theme = ResolveTheme(_context?.Theme ?? Themes.None);
            ApplyTheme();

            var info = DataRootResolver.Resolve();
            if (info.Success)
            {
                DataRootText.Text = Loc.Get("Msg_DataRoot") + ": " + info.DataRoot;
                DataRootText.ToolTip = "source=" + info.Source
                    + (string.Equals(info.CanonicalDataRoot, info.DataRoot, StringComparison.OrdinalIgnoreCase)
                        ? ""
                        : "\ncanonical=" + info.CanonicalDataRoot);
            }
            else
            {
                DataRootText.Text = Loc.Get("Msg_NoDataRoot");
                DataRootText.ToolTip = "source=" + (info.Source ?? "none") + (string.IsNullOrEmpty(info.Error) ? "" : "\n" + info.Error);
                SetStatus(Loc.Get("Status_NoDataRoot"));
            }

            try
            {
                // 主标题旁显示宿主 QuickLook 的版本（插件自身版本显示在预览窗口标题栏）
                var exe = Process.GetCurrentProcess().MainModule != null
                    ? Process.GetCurrentProcess().MainModule.FileName
                    : null;
                var raw = string.IsNullOrEmpty(exe) ? null : FileVersionInfo.GetVersionInfo(exe).FileVersion;
                Version parsed;
                SelfVersionText.Text = string.IsNullOrEmpty(raw)
                    ? ""
                    : Version.TryParse(raw, out parsed) ? "v" + parsed.ToString(3) : "v" + raw;
            }
            catch
            {
            }

            _ = LoadInstalledAsync();
            _ = LoadUsageAsync();
            LoadConfigFiles();
            LoadCatalogCache();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_context != null)
                _context.PropertyChanged -= OnContextPropertyChanged;
            try
            {
                _cts.Cancel();
            }
            catch
            {
            }
            _cts.Dispose();
            Loaded -= OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_autoRefreshTried) return;
            _autoRefreshTried = true;
            if (_catalog == null || _catalog.Plugins.Count == 0)
            {
                Dispatcher.BeginInvoke(new Action(async () => await RefreshCatalogAsync(false)),
                    DispatcherPriority.Background);
            }
        }

        private void OnContextPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ContextObject.Theme)) return;
            _theme = ResolveTheme(_context.Theme);
            ApplyTheme();
        }

        private static Themes ResolveTheme(Themes theme)
        {
            if (theme == Themes.Dark || theme == Themes.Light) return theme;
            try
            {
                return OSThemeHelper.AppsUseDarkTheme() ? Themes.Dark : Themes.Light;
            }
            catch
            {
                return Themes.Dark;
            }
        }

        private void ThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            var next = _theme == Themes.Dark ? Themes.Light : Themes.Dark;
            if (_context != null)
            {
                // Setting context.Theme makes QuickLook's window follow too.
                _context.Theme = next;
            }
            _theme = next;
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            var dark = _theme != Themes.Light;
            SetBrush("PanelBackground", dark ? "#202020" : "#F7F7F7");
            SetBrush("PanelForeground", dark ? "#EFEFEF" : "#1A1A1A");
            SetBrush("PanelSecondary", dark ? "#A8A8A8" : "#666666");
            SetBrush("PanelCard", dark ? "#2B2B2B" : "#FFFFFF");
            SetBrush("PanelBorder", dark ? "#3C3C3C" : "#D6D6D6");
            SetBrush("PanelButton", dark ? "#343434" : "#EFEFEF");
            SetBrush("PanelButtonHover", dark ? "#424242" : "#E2E2E2");
            SetBrush("PanelHover", dark ? "#2F2F2F" : "#ECECEC");
            SetBrush("PanelAccent", dark ? "#E0E0E0" : "#2B2B2B");
            SetBrush("PanelAccentHover", dark ? "#FFFFFF" : "#404040");
            SetBrush("PanelAccentText", dark ? "#1A1A1A" : "#FFFFFF");
            SetBrush("PanelDanger", dark ? "#E05A5A" : "#C42B1C");
            SetBrush("PanelWarn", dark ? "#E0B341" : "#8A6100");
            SetBrush("PanelWarnBg", dark ? "#3A3320" : "#FFF4D6");
            SetBrush("PanelSuccess", dark ? "#6BBF6E" : "#2E7D32");

            if (ThemeIcon != null)
            {
                // Show the theme you would switch TO.
                ThemeIcon.Text = dark ? "\uE706" : "\uE708";
                if (ThemeButton != null)
                    ThemeButton.ToolTip = Loc.Get(dark ? "Btn_Theme_Light" : "Btn_Theme_Dark");
            }
        }

        private void SetBrush(string key, string color)
        {
            try
            {
                Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            }
            catch
            {
            }
        }

        private void SetStatus(string text)
        {
            if (_disposed) return;
            StatusText.Text = text ?? "";
        }

        private void SetBusy(bool busy)
        {
            if (_disposed) return;
            _busy = busy;
            BusySpinner.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task LoadUsageAsync()
        {
            if (_disposed) return;
            var summary = await Task.Run(() => _configService.ComputeUsage());
            if (_disposed || summary.TotalBytes <= 0) return;

            var pPct = (int)Math.Round(summary.PluginBytes * 100.0 / summary.TotalBytes);
            var oPct = Math.Max(0, 100 - pPct);
            UsageColPlugin.Width = new GridLength(Math.Max(1, pPct), GridUnitType.Star);
            UsageColOther.Width = new GridLength(Math.Max(1, oPct), GridUnitType.Star);
            DataUsageText.Text = Loc.Format("Msg_DataUsage",
                FormatBytes(summary.TotalBytes),
                FormatBytes(summary.PluginBytes), pPct,
                FormatBytes(summary.OtherBytes), oPct);
            DataUsagePanel.Visibility = Visibility.Visible;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("F1") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("F2") + " MB";
        }

        private async Task LoadInstalledAsync()
        {
            if (_disposed) return;
            SetStatus(Loc.Get("Status_Scanning"));
            var scan = await Task.Run(() => _installedService.Scan());
            if (_disposed) return;
            ApplyInstalledScan(scan);
        }

        private void LoadInstalled()
        {
            if (_disposed) return;
            SetStatus(Loc.Get("Status_Scanning"));
            ApplyInstalledScan(_installedService.Scan());
        }

        private void ApplyInstalledScan(InstalledScanResult scan)
        {
            _installed = scan.Plugins;
            InstalledList.ItemsSource = null;
            _installedView = new ListCollectionView(_installed);
            _installedView.Filter = FilterInstalledEntry;
            InstalledList.ItemsSource = _installedView;

            var userCount = _installed.Count(p => !p.IsBuiltIn);
            var builtInCount = _installed.Count(p => p.IsBuiltIn);
            InstalledCount.Text = Loc.Format("Status_Scanned", userCount, builtInCount);
            UpdateUpdateAllVisibility();
            UpdateInstalledEmpty();

            if (scan.Errors.Count > 0)
                SetStatus(Loc.Format("Status_Error", scan.Errors[0]));
            else
                SetStatus(Loc.Get("Status_Ready"));

            if (_catalog != null)
            {
                WikiCatalogService.MergeInstalled(_catalog, _installed);
                BindAvailable();
            }
        }

        private bool FilterInstalledEntry(object obj)
        {
            var p = obj as PluginInfo;
            if (p == null) return true;
            if (_installedSubTab == "user" && p.IsBuiltIn) return false;
            if (_installedSubTab == "builtin" && !p.IsBuiltIn) return false;
            if (_onlyUpdates && !p.HasUpdate) return false;
            if (!string.IsNullOrEmpty(_installedSearchText))
            {
                var hit = MatchesText(p.DisplayName, _installedSearchText)
                          || MatchesText(p.Description, _installedSearchText)
                          || MatchesText(p.Namespace, _installedSearchText);
                if (!hit) return false;
            }
            return true;
        }

        private void RefreshInstalledFilter()
        {
            if (_installedView != null) _installedView.Refresh();
            UpdateInstalledEmpty();
        }

        private void UpdateInstalledEmpty()
        {
            if (InstalledEmpty == null) return;
            var count = _installedView == null ? 0 : _installedView.Count;
            if (count == 0)
            {
                InstalledEmpty.Text = _onlyUpdates
                    ? Loc.Get("Installed_NoUpdatesEmpty")
                    : Loc.Get("Installed_FilterEmpty");
                InstalledEmpty.Visibility = Visibility.Visible;
            }
            else
            {
                InstalledEmpty.Visibility = Visibility.Collapsed;
            }
        }

        private void InstalledSubTab_Changed(object sender, RoutedEventArgs e)
        {
            if (InstTabUser != null && InstTabUser.IsChecked == true) _installedSubTab = "user";
            else if (InstTabBuiltIn != null && InstTabBuiltIn.IsChecked == true) _installedSubTab = "builtin";
            else _installedSubTab = "all";
            RefreshInstalledFilter();
        }

        private void InstalledSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            var box = sender as TextBox;
            _installedSearchText = box == null ? "" : box.Text.Trim();
            _installedDebounce.Stop();
            _installedDebounce.Start();
        }

        private async void FilterUpdates_Changed(object sender, RoutedEventArgs e)
        {
            var box = sender as CheckBox;
            _onlyUpdates = box != null && box.IsChecked == true;
            RefreshInstalledFilter();
            if (_onlyUpdates && !_hasCheckedUpdates && !_busy && _installed.Any(p => p.CanCheckUpdate))
            {
                await CheckUpdatesAsync(_installed.ToList());
            }
        }

        private void UpdateUpdateAllVisibility()
        {
            if (BtnUpdateAll == null) return;
            var any = _installed.Any(p => p.CanUpdate);
            BtnUpdateAll.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LoadCatalogCache()
        {
            _catalog = _wikiService.LoadCache();
            if (_catalog == null)
            {
                CatalogHintInstance.Text = Loc.Get("Available_Empty");
                AvailableEmpty.Visibility = Visibility.Visible;
                return;
            }

            WikiCatalogService.MergeInstalled(_catalog, _installed);
            BindAvailable();
            CatalogHintInstance.Text = Loc.Get("Available_Stale");
        }

        private void BindAvailable()
        {
            if (_catalog == null)
            {
                AvailableList.ItemsSource = null;
                AvailableEmpty.Visibility = Visibility.Visible;
                return;
            }

            _availableView = new ListCollectionView(_catalog.Plugins);
            _availableView.Filter = FilterAvailableEntry;
            AvailableList.ItemsSource = _availableView;
            UpdateAvailableEmpty();
        }

        private bool FilterAvailableEntry(object obj)
        {
            var entry = obj as CatalogEntry;
            if (entry == null) return true;
            if (_availableSubTab == "legacy" && !entry.IsLegacy) return false;
            if (_availableSubTab == "active" && entry.IsLegacy) return false;
            if (_hideInstalled && entry.IsInstalled)
                return false;
            if (!string.IsNullOrEmpty(_searchText))
            {
                var hit = Matches(entry.Name) || Matches(entry.Description);
                if (!hit) return false;
            }
            return true;
        }

        private void AvailableSubTab_Changed(object sender, RoutedEventArgs e)
        {
            if (AvailTabLegacy != null && AvailTabLegacy.IsChecked == true) _availableSubTab = "legacy";
            else _availableSubTab = "active";
            RefreshAvailableFilter();
        }

        private static bool MatchesText(string text, string query)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private bool Matches(string text)
        {
            return MatchesText(text, _searchText);
        }

        private void RefreshAvailableFilter()
        {
            if (_availableView != null)
            {
                _availableView.Refresh();
                UpdateAvailableEmpty();
            }
        }

        private void AvailableSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            var box = sender as TextBox;
            _searchText = box == null ? "" : box.Text.Trim();
            _availableDebounce.Stop();
            _availableDebounce.Start();
        }

        private void UpdateAvailableEmpty()
        {
            var visible = _availableView == null ? 0 : _availableView.Count;
            AvailableEmpty.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void HideInstalled_Changed(object sender, RoutedEventArgs e)
        {
            var box = sender as CheckBox;
            if (box != null) _hideInstalled = box.IsChecked == true;
            if (_availableView != null)
            {
                _availableView.Refresh();
                UpdateAvailableEmpty();
            }
        }

        private async Task RefreshCatalogAsync(bool userInitiated)
        {
            if (_busy || _disposed) return;
            if (!DataRootResolver.Resolve().Success)
            {
                SetStatus(Loc.Get("Status_NoDataRoot"));
                return;
            }

            SetBusy(true);
            SetStatus(Loc.Get("Available_Loading"));
            try
            {
                var result = await _wikiService.RefreshAsync(_cts.Token);
                if (_disposed) return;

                if (result.Catalog != null)
                {
                    _catalog = result.Catalog;
                    WikiCatalogService.MergeInstalled(_catalog, _installed);
                    BindAvailable();
                    CatalogHintInstance.Text = result.FromCache ? Loc.Get("Available_Stale") : Loc.Get("Available_Fresh");
                    if (!string.IsNullOrWhiteSpace(result.Error))
                        SetStatus(Loc.Format("Status_CatalogFailed", result.Error));
                    else
                        SetStatus(Loc.Get("Status_Ready"));
                }
                else
                {
                    CatalogHintInstance.Text = Loc.Format("Status_CatalogFailed", result.Error ?? "");
                    SetStatus(Loc.Format("Status_CatalogFailed", result.Error ?? ""));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("Status_CatalogFailed", HttpHelper.Describe(ex)));
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>窗口右上角总刷新：按当前页签执行对应的刷新动作。</summary>
        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var index = Tabs.SelectedIndex;
            if (index == 0)
            {
                LoadInstalled();
                _ = LoadUsageAsync();
                if (_installed.Any(p => p.CanCheckUpdate))
                    await CheckUpdatesAsync(_installed.ToList());
            }
            else if (index == 1)
                await RefreshCatalogAsync(true);
            else if (index == 2)
            {
                LoadConfigFiles();
                _ = LoadUsageAsync();
            }
            else
            {
                LoadInstalled();
                _ = LoadUsageAsync();
            }
        }

        private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
        {
            var path = DataRootResolver.UserPluginPath;
            if (string.IsNullOrWhiteSpace(path)) SetStatus(Loc.Get("Status_NoDataRoot"));
            else RepairService.OpenFolder(path);
        }

        private void OpenWiki_Click(object sender, RoutedEventArgs e)
        {
            RepairService.OpenUrl("https://github.com/QL-Win/QuickLook/wiki/Available-Plugins");
        }

        private void OpenRepo_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetEntry(sender);
            if (entry != null) RepairService.OpenUrl(entry.RepoUrl);
        }

        private void Releases_Click(object sender, RoutedEventArgs e)
        {
            var entry = GetEntry(sender);
            if (entry != null) RepairService.OpenUrl(entry.ReleasesUrl);
        }

        private async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var entry = GetEntry(sender);
            if (entry == null) return;

            await DownloadAndHandoffAsync(entry.RepoUrl, ExpectedNamespace(entry.Name), entry.Name,
                entry.Name, RepoName(entry.RepoUrl), null);
        }

        private async void UpdateInstalled_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var plugin = GetPlugin(sender);
            if (plugin == null || string.IsNullOrWhiteSpace(plugin.CatalogRepoUrl)) return;

            await DownloadAndHandoffAsync(plugin.CatalogRepoUrl, plugin.Namespace, plugin.DisplayName,
                plugin.DisplayName, plugin.Namespace, RepoName(plugin.CatalogRepoUrl));
        }

        private async Task DownloadAndHandoffAsync(string repoUrl, string expectedNamespace,
            string displayName, params string[] aliases)
        {
            if (string.IsNullOrWhiteSpace(repoUrl)) return;
            SetBusy(true);
            try
            {
                var result = await PrepareUpdateAsync(repoUrl, expectedNamespace, displayName, aliases);
                if (result.Plan != null)
                    ShowHotUpdateOverlay(new List<HotUpdatePlan> { result.Plan });
            }
            finally
            {
                SetBusy(false);
            }
        }

        /// <summary>
        /// 解析发行版、下载并校验出一个热更新计划。失败时只更新状态栏并返回 null，不弹交接窗口。
        /// </summary>
        private async Task<PrepareUpdateResult> PrepareUpdateAsync(string repoUrl, string expectedNamespace,
            string displayName, params string[] aliases)
        {
            var result = new PrepareUpdateResult();
            SetStatus(Loc.Format("Status_Resolving", displayName));
            try
            {
                var release = await _githubService.GetLatestAsync(repoUrl, _cts.Token, forceRefresh: true);
                string reason;
                var asset = GitHubReleaseService.SelectAsset(release, expectedNamespace, out reason);
                if (asset == null)
                {
                    result.Failure = Loc.Format("Status_NoRelease", reason ?? "");
                    SetStatus(result.Failure);
                    return result;
                }

                var directory = Path.Combine(Path.GetTempPath(), "QuickLook.PluginManager",
                    Guid.NewGuid().ToString("N"));
                var progress = new Progress<double>(value =>
                {
                    SetStatus(Loc.Format("Status_Downloading", displayName) + " " +
                              ((int)value).ToString() + "%");
                });

                var downloaded = await _githubService.DownloadAsync(asset, directory, progress, _cts.Token);
                if (_disposed || string.IsNullOrWhiteSpace(downloaded)) return result;

                string err;
                var aliasList = (aliases ?? new string[0]).Where(a => !string.IsNullOrWhiteSpace(a)).ToArray();
                var plan = HotUpdateService.PreparePlan(downloaded, expectedNamespace, out err, aliasList);
                if (plan == null)
                {
                    result.Failure = Loc.Format("Status_DownloadFailed", err ?? "");
                    SetStatus(result.Failure);
                    return result;
                }

                plan.DisplayName = displayName;
                result.Plan = plan;
                return result;
            }
            catch (OperationCanceledException)
            {
            }
            catch (GitHubApiException ex)
            {
                result.RateLimited = ex.IsRateLimited;
                result.Failure = result.RateLimited
                    ? Loc.Get("Status_RateLimited")
                    : Loc.Format("Status_DownloadFailed", HttpHelper.Describe(ex));
                SetStatus(result.Failure);
            }
            catch (Exception ex)
            {
                result.Failure = Loc.Format("Status_DownloadFailed", HttpHelper.Describe(ex));
                SetStatus(result.Failure);
            }
            return result;
        }

        private void ShowHotUpdateOverlay(List<HotUpdatePlan> plans)
        {
            if (plans == null || plans.Count == 0) return;

            _hotUpdatePlans = plans;
            _handoffPath = plans.Count == 1 ? plans[0].PackagePath : null;

            if (plans.Count == 1)
            {
                var plan = plans[0];
                HandoffTitle.Text = Loc.Get("Handoff_Title");
                HandoffMessage.Text = Loc.Format("Handoff_Message", plan.PackagePath, plan.PackageSha256);
                SetStatus(Loc.Get("Status_RestartRequired"));
            }
            else
            {
                var lines = plans.Select(p =>
                {
                    var name = string.IsNullOrWhiteSpace(p.DisplayName) ? p.Namespace : p.DisplayName;
                    return "- " + name + "  v" + (p.Version ?? "") + "  (" + ShortHash(p.PackageSha256) + ")";
                });
                HandoffTitle.Text = Loc.Format("Handoff_BatchTitle", plans.Count);
                HandoffMessage.Text = Loc.Format("Handoff_BatchMessage", plans.Count, string.Join("\n", lines));
                SetStatus(Loc.Format("Status_BatchReady", plans.Count));
            }

            BtnHandoffOpen.Visibility = plans.Count == 1 ? Visibility.Visible : Visibility.Collapsed;
            HandoffOverlay.Visibility = Visibility.Visible;
        }

        private void ShowHotUpdateOverlay(string packagePath, string expectedNamespace, params string[] aliases)
        {
            string err;
            var plan = HotUpdateService.PreparePlan(packagePath, expectedNamespace, out err, aliases);
            if (plan == null)
            {
                SetStatus(Loc.Format("Status_DownloadFailed", err ?? ""));
                return;
            }
            ShowHotUpdateOverlay(new List<HotUpdatePlan> { plan });
        }

        private static string ShortHash(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            return value.Length <= 12 ? value : value.Substring(0, 12);
        }

        private async void CheckAllUpdates_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            await CheckUpdatesAsync(_installed.ToList());
        }

        private async void UpdateAll_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var targets = _installed.Where(p => p != null && p.CanUpdate).ToList();
            if (targets.Count == 0) return;

            SetBusy(true);
            var plans = new List<HotUpdatePlan>();
            var failed = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                for (var i = 0; i < targets.Count; i++)
                {
                    if (_disposed || _cts.IsCancellationRequested) break;

                    var plugin = targets[i];
                    var key = string.IsNullOrWhiteSpace(plugin.Namespace) ? plugin.DisplayName : plugin.Namespace;
                    if (string.IsNullOrWhiteSpace(key) || !seen.Add(key)) continue;

                    var prefix = "(" + (i + 1) + "/" + targets.Count + ") ";
                    var result = await PrepareUpdateAsync(plugin.CatalogRepoUrl, plugin.Namespace,
                        prefix + plugin.DisplayName,
                        plugin.DisplayName, plugin.Namespace, RepoName(plugin.CatalogRepoUrl));

                    if (result.Plan == null)
                        failed.Add(string.IsNullOrWhiteSpace(result.Failure)
                            ? plugin.DisplayName
                            : plugin.DisplayName + " - " + result.Failure);
                    else
                    {
                        result.Plan.DisplayName = plugin.DisplayName;
                        plans.Add(result.Plan);

                        // 同命名空间的用户/内置行共享同一次替换；立即清掉其余行的“可更新”，
                        // 避免用户在交接弹窗里误以为还有一个插件没被纳入。
                        foreach (var same in _installed)
                        {
                            if (same == null || !string.Equals(same.Namespace, plugin.Namespace,
                                    StringComparison.OrdinalIgnoreCase)) continue;
                            same.LatestVersion = result.Plan.Version;
                            same.HasUpdate = false;
                        }
                        UpdateUpdateAllVisibility();
                    }

                    if (result.RateLimited) break;
                    if (i + 1 < targets.Count) await Task.Delay(200, _cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                SetBusy(false);
            }

            if (plans.Count > 0)
            {
                ShowHotUpdateOverlay(plans);
                if (failed.Count > 0)
                    SetStatus(Loc.Format("Status_UpdateAllPartial", plans.Count, failed.Count, string.Join("; ", failed)));
            }
            else if (failed.Count > 0)
            {
                SetStatus(Loc.Format("Status_UpdateAllFailed", failed.Count, string.Join("; ", failed)));
            }
        }

        private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var plugin = GetPlugin(sender);
            if (plugin == null) return;
            await CheckUpdatesAsync(new List<PluginInfo> { plugin });
        }

        private async Task CheckUpdatesAsync(List<PluginInfo> targets)
        {
            if (targets == null || targets.Count == 0) return;

            if (_catalog == null || _catalog.Plugins.Count == 0)
            {
                LoadCatalogCache();
                if (_catalog == null || _catalog.Plugins.Count == 0)
                    await RefreshCatalogAsync(false);
                if (_catalog == null || _catalog.Plugins.Count == 0)
                {
                    SetStatus(Loc.Get("Status_CatalogFailed"));
                    return;
                }
                LoadInstalled();
            }

            var withRepo = targets.Where(p => p.CanCheckUpdate).ToList();
            if (withRepo.Count == 0)
            {
                SetStatus(Loc.Format("Status_NoCatalogRepo", targets[0].DisplayName));
                return;
            }

            // 用户插件会覆盖同命名空间的内置插件；检查版本时按生效（最高）版本比较，
            // 否则内置行会一直显示“可更新”，即便用户目录里已经是最新版。
            var effectiveVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var installed in _installed)
            {
                if (installed == null || installed.IsBuiltIn || string.IsNullOrWhiteSpace(installed.Namespace)
                    || string.IsNullOrWhiteSpace(installed.Version)) continue;

                string current;
                if (!effectiveVersions.TryGetValue(installed.Namespace, out current)
                    || VersionUtil.IsNewer(installed.Version, current))
                    effectiveVersions[installed.Namespace] = installed.Version;
            }

            SetBusy(true);
            var updates = 0;
            var rateLimited = false;
            try
            {
                for (var i = 0; i < withRepo.Count; i++)
                {
                    var plugin = withRepo[i];
                    var prefix = withRepo.Count > 1 ? $"({i + 1}/{withRepo.Count}) " : "";
                    SetStatus(Loc.Format("Status_CheckingUpdate", prefix + plugin.DisplayName));
                    try
                    {
                        var release = await _githubService.CheckLatestTagAsync(plugin.CatalogRepoUrl, _cts.Token);
                        var latest = release?.TagName;
                        var compareVersion = plugin.Version;
                        string effective;
                        if (effectiveVersions.TryGetValue(plugin.Namespace, out effective)
                            && VersionUtil.IsNewer(effective, compareVersion))
                            compareVersion = effective;

                        var newer = !string.IsNullOrWhiteSpace(latest) && VersionUtil.IsNewer(latest, compareVersion);
                        plugin.LatestVersion = latest;
                        plugin.HasUpdate = newer;
                        if (newer) updates++;
                    }
                    catch (GitHubApiException ex)
                    {
                        if (ex.IsRateLimited) { rateLimited = true; break; }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch
                    {
                    }

                    if (i + 1 < withRepo.Count)
                        await Task.Delay(200, _cts.Token);
                }

                _hasCheckedUpdates = true;
                UpdateUpdateAllVisibility();
                RefreshInstalledFilter();

                if (rateLimited)
                    SetStatus(Loc.Get("Status_RateLimited"));
                else if (targets.Count == 1)
                    SetStatus(withRepo[0].HasUpdate
                        ? Loc.Format("Status_UpdateAvailable", withRepo[0].DisplayName, withRepo[0].LatestVersion ?? "")
                        : Loc.Format("Status_UpToDate", withRepo[0].DisplayName));
                else
                    SetStatus(updates > 0
                        ? Loc.Format("Status_UpdatesChecked", updates, withRepo.Count)
                        : Loc.Get("Status_NoUpdates"));
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void Uninstall_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var plugin = GetPlugin(sender);
            if (plugin == null) return;

            var confirmed = await ConfirmAsync(Loc.Get("Confirm_Uninstall_Title"),
                Loc.Format("Confirm_Uninstall_Message", plugin.DisplayName),
                Loc.Get("Confirm_Uninstall_Button"));
            if (!confirmed) return;

            SetBusy(true);
            try
            {
                var result = _installedService.Uninstall(plugin);
                if (result.Success)
                {
                    SetStatus(Loc.Format("Status_Uninstalled", plugin.DisplayName));
                    LoadInstalled();
                }
                else
                {
                    SetStatus(Loc.Format("Status_UninstallFailed", result.Error));
                }
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("Status_UninstallFailed", HttpHelper.Describe(ex)));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void Reveal_Click(object sender, RoutedEventArgs e)
        {
            var plugin = GetPlugin(sender);
            if (plugin == null) return;
            if (!string.IsNullOrWhiteSpace(plugin.DllPath) && File.Exists(plugin.DllPath))
                RepairService.RevealFile(plugin.DllPath);
            else
                RepairService.OpenFolder(plugin.FolderPath);
        }

        private void LoadConfigFiles()
        {
            var items = new List<ConfigItem>();
            foreach (var dir in _configService.GetUsefulDirectories())
            {
                items.Add(new ConfigItem
                {
                    DisplayName = dir.Name + "\\",
                    Path = dir.Path,
                    IsLog = false,
                    IsDirectory = true,
                    SizeText = FormatBytes(dir.TotalBytes) + " · " + dir.FileCount + " files",
                    PurposeText = Loc.Get(dir.PurposeKey)
                });
            }

            foreach (var file in _configService.GetConfigFiles())
                items.Add(MakeConfigItem(file, false));

            var logPath = _configService.LogPath;
            if (!string.IsNullOrWhiteSpace(logPath) && File.Exists(logPath))
                items.Add(MakeConfigItem(logPath, true));

            var mgrLog = _configService.ManagerLogPath;
            if (!string.IsNullOrWhiteSpace(mgrLog) && File.Exists(mgrLog))
                items.Add(MakeConfigItem(mgrLog, true));

            ConfigCards.ItemsSource = items;
            if (items.Count > 0)
            {
                var firstFile = items.FirstOrDefault(i => !i.IsDirectory) ?? items[0];
                SelectConfigCard(firstFile);
            }
            else
            {
                _selectedConfigPath = null;
                ConfigText.Text = Loc.Get("Config_NoFiles");
            }
        }

        private static ConfigItem MakeConfigItem(string file, bool isLog)
        {
            string sizeText = "";
            try
            {
                var bytes = new FileInfo(file).Length;
                sizeText = bytes >= 1024 * 1024
                    ? (bytes / 1048576.0).ToString("0.0") + " MB"
                    : Math.Max(1, bytes / 1024) + " KB";
            }
            catch
            {
            }

            return new ConfigItem
            {
                DisplayName = Path.GetFileName(file),
                Path = file,
                IsLog = isLog,
                SizeText = sizeText,
                PurposeText = isLog
                    ? Loc.Get("Config_PurposeLog")
                    : string.Equals(Path.GetFileName(file), "QuickLook.config",
                        StringComparison.OrdinalIgnoreCase)
                        ? Loc.Get("Config_PurposeMain")
                        : Loc.Get("Config_PurposePlugin")
            };
        }

        private void ConfigCards_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // ItemsControl.ItemsPanelRoot 在 net462 不可用，从视觉树取第一个子面板（即 UniformGrid）
            if (VisualTreeHelper.GetChildrenCount(ConfigCards) == 0) return;
            var grid = VisualTreeHelper.GetChild(ConfigCards, 0) as UniformGrid;
            if (grid == null) return;
            grid.Columns = Math.Max(1, Math.Min(4, (int)(ConfigCards.ActualWidth / 260)));
        }

        private void SelectConfigCard(ConfigItem item)
        {
            var items = ConfigCards.ItemsSource as IEnumerable<ConfigItem>;
            if (items != null)
            {
                foreach (var i in items)
                    i.IsSelected = ReferenceEquals(i, item);
            }

            _selectedConfigPath = item.Path;
            RenderSelectedConfigText();
        }

        private void RenderSelectedConfigText()
        {
            if (string.IsNullOrWhiteSpace(_selectedConfigPath))
            {
                ConfigText.Text = Loc.Get("Config_NoFiles");
                return;
            }
            if (Directory.Exists(_selectedConfigPath))
            {
                try
                {
                    var entries = Directory.GetFileSystemEntries(_selectedConfigPath, "*", SearchOption.TopDirectoryOnly)
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                        .Select(p => (Directory.Exists(p) ? "[DIR]  " : "[FILE] ") + Path.GetFileName(p));
                    ConfigText.Text = _selectedConfigPath + Environment.NewLine + new string('-', 48) + Environment.NewLine
                                      + string.Join(Environment.NewLine, entries);
                }
                catch (Exception ex)
                {
                    ConfigText.Text = "[" + ex.Message + "]";
                }
                return;
            }
            var raw = _configService.ReadText(_selectedConfigPath);
            if (_onlyErrors)
            {
                var lines = raw.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
                    .Where(l => l.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0
                                || l.IndexOf("Fail", StringComparison.OrdinalIgnoreCase) >= 0);
                ConfigText.Text = string.Join(Environment.NewLine, lines);
            }
            else
            {
                ConfigText.Text = raw;
            }
        }

        private void ChkOnlyErrors_Changed(object sender, RoutedEventArgs e)
        {
            var box = sender as CheckBox;
            _onlyErrors = box != null && box.IsChecked == true;
            RenderSelectedConfigText();
        }

        private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("QuickLook Host: " + (SelfVersionText.Text ?? ""));
            var rootInfo = DataRootResolver.Resolve();
            sb.AppendLine("DataRoot: " + (rootInfo.Success ? rootInfo.DataRoot : ""));
            sb.AppendLine("DataRoot source: " + (rootInfo.Source ?? "none"));
            if (rootInfo.Success && !string.IsNullOrEmpty(rootInfo.CanonicalDataRoot)
                && !string.Equals(rootInfo.CanonicalDataRoot, rootInfo.DataRoot, StringComparison.OrdinalIgnoreCase))
                sb.AppendLine("DataRoot canonical: " + rootInfo.CanonicalDataRoot);
            sb.AppendLine("Installed Plugins (" + _installed.Count + "):");
            foreach (var p in _installed)
                sb.AppendLine("  - " + p.DisplayName + " [" + p.TypeText + "] " + p.DisplayVersion + (p.HasUpdate ? " -> " + p.LatestVersion : ""));

            var logPath = _configService.LogPath;
            if (!string.IsNullOrWhiteSpace(logPath) && File.Exists(logPath))
            {
                sb.AppendLine();
                sb.AppendLine("Recent Exception Log (tail 4KB):");
                sb.AppendLine(_configService.ReadText(logPath, 4096));
            }
            try
            {
                Clipboard.SetText(sb.ToString());
                SetStatus(Loc.Get("Status_DiagCopied"));
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("Status_Error", ex.Message));
            }
        }

        private void ConfigCard_Click(object sender, MouseButtonEventArgs e)
        {
            var element = sender as FrameworkElement;
            var item = element == null ? null : element.Tag as ConfigItem;
            if (item != null) SelectConfigCard(item);
        }

        private void ConfigCopy_Click(object sender, RoutedEventArgs e)
        {
            var item = GetConfigItem(sender);
            if (item != null) SelectConfigCard(item);
            if (string.IsNullOrEmpty(ConfigText.Text)) return;
            try
            {
                Clipboard.SetText(ConfigText.Text);
                SetStatus(Loc.Get("Config_Copied"));
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("Status_Error", HttpHelper.Describe(ex)));
            }
        }

        private void ConfigReveal_Click(object sender, RoutedEventArgs e)
        {
            var item = GetConfigItem(sender);
            if (item == null || string.IsNullOrWhiteSpace(item.Path))
            {
                SetStatus(Loc.Get("Config_NoFiles"));
                return;
            }
            RepairService.RevealFile(item.Path);
        }

        private async void ConfigClearLog_Click(object sender, RoutedEventArgs e)
        {
            var item = GetConfigItem(sender);
            if (item != null) SelectConfigCard(item);
            await ClearLogAsync();
        }

        private static ConfigItem GetConfigItem(object sender)
        {
            var element = sender as FrameworkElement;
            return element == null ? null : element.Tag as ConfigItem;
        }

        private async Task ClearLogAsync()
        {
            var logPath = _configService.LogPath;
            if (string.IsNullOrWhiteSpace(logPath) || !File.Exists(logPath))
            {
                SetStatus(Loc.Get("Config_NoLog"));
                return;
            }

            var confirmed = await ConfirmAsync(Loc.Get("Confirm_Cleanup_Title"),
                Loc.Get("Config_Hint"), Loc.Get("Btn_ClearLog"));
            if (!confirmed) return;

            string error;
            if (_configService.TryClearLog(out error))
            {
                SetStatus(Loc.Get("Config_LogCleared"));
                LoadConfigFiles();
            }
            else
            {
                SetStatus(Loc.Format("Config_LogClearFailed", error ?? ""));
            }
        }

        private void RepairOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            var path = DataRootResolver.UserPluginPath;
            if (string.IsNullOrWhiteSpace(path)) SetStatus(Loc.Get("Status_NoDataRoot"));
            else RepairService.OpenFolder(path);
        }

        private async void RepairRestart_Click(object sender, RoutedEventArgs e)
        {
            await RestartWithConfirmAsync();
        }

        private async void Restart_Click(object sender, RoutedEventArgs e)
        {
            await RestartWithConfirmAsync();
        }

        private async Task RestartWithConfirmAsync()
        {
            if (_busy) return;
            var confirmed = await ConfirmAsync(Loc.Get("Confirm_Restart_Title"),
                Loc.Get("Confirm_Restart_Message"), Loc.Get("Btn_Restart"));
            if (!confirmed) return;

            string error;
            if (!RepairService.RestartQuickLook(out error))
                SetStatus(Loc.Format("Status_Error", error ?? ""));
        }

        private async void RepairCleanup_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var confirmed = await ConfirmAsync(Loc.Get("Confirm_Cleanup_Title"),
                Loc.Get("Confirm_Cleanup_Message"), Loc.Get("Repair_Cleanup"));
            if (!confirmed) return;

            SetBusy(true);
            try
            {
                var result = RepairService.CleanupLeftovers();
                if (result.Errors.Count > 0)
                    SetStatus(Loc.Format("Status_CleanupFailed", result.Errors.Count));
                else
                    SetStatus(Loc.Format("Status_CleanupDone", result.RemovedFiles, result.RemovedDirectories));
                LoadInstalled();
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void RepairUnblock_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var result = RepairService.UnblockPluginFiles();
            if (result.Errors.Count > 0)
                SetStatus(Loc.Format("Status_UnblockFailed", result.Errors[0]));
            else
                SetStatus(Loc.Format("Status_Unblocked", result.UnblockedFiles));
        }

        private async void RepairNetworkDiag_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            SetBusy(true);
            SetStatus(Loc.Get("Status_NetworkDiagRunning"));
            try
            {
                var result = await RepairService.ProbeNetworkAsync(_cts.Token);
                if (_disposed) return;

                // Show the report in the confirm overlay so it stays readable.
                await ConfirmAsync(Loc.Get("Repair_NetworkDiag"),
                    RepairService.FormatProbeResult(result), Loc.Get("Btn_Close"),
                    hideCancel: true, monospace: true);
                SetStatus(Loc.Get("Status_NetworkDiagDone"));
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("Status_NetworkDiagFailed", HttpHelper.Describe(ex)));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void HandoffOpen_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_handoffPath))
                RepairService.RevealFile(_handoffPath);
        }

        private void HandoffHotUpdate_Click(object sender, RoutedEventArgs e)
        {
            if (_hotUpdatePlans.Count == 0) return;
            SetStatus(_hotUpdatePlans.Count == 1
                ? Loc.Get("Status_HotUpdating")
                : Loc.Format("Status_BatchUpdating", _hotUpdatePlans.Count));
            string err;
            if (!HotUpdateService.ApplyAndRestart(_hotUpdatePlans, out err))
                SetStatus(Loc.Format("Status_HotUpdateFailed", err ?? ""));
        }

        private void HandoffClose_Click(object sender, RoutedEventArgs e)
        {
            HandoffOverlay.Visibility = Visibility.Collapsed;
            _hotUpdatePlans = new List<HotUpdatePlan>();
        }

        private async void BackupExport_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "ZIP Archive (*.zip)|*.zip",
                FileName = "QuickLook-Backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"
            };
            if (dlg.ShowDialog() != true) return;

            SetBusy(true);
            try
            {
                var res = await Task.Run(() => BackupService.ExportBackup(dlg.FileName));
                if (!res.Success)
                {
                    SetStatus(Loc.Format("Backup_ExportFailed", res.Error ?? ""));
                    return;
                }
                try { Clipboard.SetText(res.PackageSha256); } catch { }
                await ConfirmAsync(Loc.Get("Repair_BackupExport"),
                    Loc.Format("Backup_ExportDone", res.ZipPath, res.PluginCount, res.ConfigCount, res.FileCount, res.PackageSha256),
                    Loc.Get("Btn_Close"), hideCancel: true, monospace: true);
                SetStatus(Loc.Format("Status_Downloaded", Path.GetFileName(res.ZipPath)));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void BackupImport_Click(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "ZIP Backup (*.zip)|*.zip"
            };
            if (dlg.ShowDialog() != true) return;
            await VerifyAndPromptRestoreAsync(dlg.FileName);
        }

        private async Task VerifyAndPromptRestoreAsync(string zipPath)
        {
            if (_busy) return;
            SetBusy(true);
            BackupImportPlan plan = null;
            string error = null;
            try
            {
                plan = await Task.Run(() => BackupService.VerifyAndStageBackup(zipPath, out error));
            }
            finally
            {
                SetBusy(false);
            }

            if (plan == null)
            {
                SetStatus(Loc.Format("Backup_ImportFailed", error ?? ""));
                await ConfirmAsync(Loc.Get("Msg_Error"),
                    Loc.Format("Backup_ImportFailed", error ?? ""),
                    Loc.Get("Btn_Close"), hideCancel: true);
                return;
            }

            _pendingImportPlan = plan;
            BackupImportSummary.Text = Loc.Format("Backup_CompareHeader", plan.FileCount) + "\nSHA-256: " + plan.PackageSha256;
            BackupCompareList.ItemsSource = plan.Items;
            BackupImportOverlay.Visibility = Visibility.Visible;
        }

        private void BackupImportCancel_Click(object sender, RoutedEventArgs e)
        {
            BackupImportOverlay.Visibility = Visibility.Collapsed;
            var plan = _pendingImportPlan;
            _pendingImportPlan = null;
            if (plan != null)
            {
                try { if (Directory.Exists(plan.StagingRoot)) Directory.Delete(plan.StagingRoot, true); } catch { }
            }
        }

        private void BackupImportConfirm_Click(object sender, RoutedEventArgs e)
        {
            var plan = _pendingImportPlan;
            if (plan == null) return;
            var selected = plan.Items.Where(i => i.IsSelected).Select(i => i.RelativeRoot).ToList();
            string err;
            if (!BackupService.ApplyRestoreAndRestart(plan, selected, out err))
                SetStatus(Loc.Format("Backup_ImportFailed", err ?? ""));
        }

        private async void Panel_Drop(object sender, DragEventArgs e)
        {
            if (_busy) return;
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            var file = files[0];
            if (file.EndsWith(".qlplugin", StringComparison.OrdinalIgnoreCase))
            {
                ShowHotUpdateOverlay(file, null);
            }
            else if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                await VerifyAndPromptRestoreAsync(file);
            }
            else
            {
                SetStatus(Loc.Get("Status_DropUnsupported"));
            }
        }

        private void Panel_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (ConfirmOverlay.Visibility == Visibility.Visible)
                {
                    CompleteConfirm(false);
                    e.Handled = true;
                }
                else if (BackupImportOverlay.Visibility == Visibility.Visible)
                {
                    BackupImportCancel_Click(this, new RoutedEventArgs());
                    e.Handled = true;
                }
                else if (HandoffOverlay.Visibility == Visibility.Visible)
                {
                    HandoffOverlay.Visibility = Visibility.Collapsed;
                    _hotUpdatePlans = new List<HotUpdatePlan>();
                    e.Handled = true;
                }
                return;
            }
            if (e.Key == Key.F5)
            {
                RefreshButton_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (e.Key == Key.F)
                {
                    if (Tabs.SelectedIndex == 0) InstalledSearch.Focus();
                    else if (Tabs.SelectedIndex == 1) AvailableSearch.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.D1) { Tabs.SelectedIndex = 0; e.Handled = true; }
                else if (e.Key == Key.D2) { Tabs.SelectedIndex = 1; e.Handled = true; }
                else if (e.Key == Key.D3) { Tabs.SelectedIndex = 2; e.Handled = true; }
                else if (e.Key == Key.D4) { Tabs.SelectedIndex = 3; e.Handled = true; }
            }
        }

        private Task<bool> ConfirmAsync(string title, string message, string okText,
            bool hideCancel = false, bool monospace = false)
        {
            if (_confirm != null) return Task.FromResult(false);
            _confirm = new TaskCompletionSource<bool>();
            ConfirmTitle.Text = title;
            ConfirmMessage.Text = message;
            ConfirmOk.Content = okText;
            ConfirmCancel.Visibility = hideCancel ? Visibility.Collapsed : Visibility.Visible;
            ConfirmMessage.FontFamily = monospace ? new FontFamily("Consolas") : SystemFonts.MessageFontFamily;
            ConfirmDialog.Width = monospace ? 560 : 440;
            ConfirmOverlay.Visibility = Visibility.Visible;
            return _confirm.Task;
        }

        private void ConfirmOk_Click(object sender, RoutedEventArgs e)
        {
            CompleteConfirm(true);
        }

        private void ConfirmCancel_Click(object sender, RoutedEventArgs e)
        {
            CompleteConfirm(false);
        }

        private void CompleteConfirm(bool result)
        {
            var source = _confirm;
            _confirm = null;
            ConfirmOverlay.Visibility = Visibility.Collapsed;
            if (source != null) source.TrySetResult(result);
        }

        private static PluginInfo GetPlugin(object sender)
        {
            var element = sender as FrameworkElement;
            return element == null ? null : element.Tag as PluginInfo;
        }

        private static CatalogEntry GetEntry(object sender)
        {
            var element = sender as FrameworkElement;
            return element == null ? null : element.Tag as CatalogEntry;
        }

        private static string ExpectedNamespace(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            return name.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase)
                ? name
                : "QuickLook.Plugin." + name;
        }

        private static string RepoName(string repoUrl)
        {
            if (string.IsNullOrWhiteSpace(repoUrl)) return null;
            try
            {
                var uri = new Uri(repoUrl);
                return uri.Segments.Length == 0 ? null : uri.Segments[uri.Segments.Length - 1].Trim('/');
            }
            catch
            {
                return null;
            }
        }
    }
}
