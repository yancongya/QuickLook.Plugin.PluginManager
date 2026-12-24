using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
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
            public string GroupHeader { get; set; }
            public bool HasGroupHeader
            {
                get { return !string.IsNullOrWhiteSpace(GroupHeader); }
            }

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

        private sealed class ConfigRowItem : INotifyPropertyChanged
        {
            private const int CollapsedItemLimit = 12;
            private readonly List<string> _items;
            private readonly string _expandText;
            private readonly string _collapseText;
            private bool _expanded;
            private bool _isOn;

            public string Key { get; private set; }
            public string FriendlyName { get; private set; }
            public string Description { get; private set; }
            public string RawValue { get; private set; }
            public string BadgeText { get; private set; }
            public string HintText { get; private set; }
            public string ValueText { get; private set; }
            public string ValueDetail { get; private set; }
            public bool IsList { get; private set; }
            public bool IsBoolean { get; private set; }
            public bool IsEnum { get; private set; }
            public bool IsOn
            {
                get { return _isOn; }
                private set
                {
                    if (_isOn == value) return;
                    _isOn = value;
                    Raise("IsOn");
                }
            }
            public bool IsPlainValue { get { return !IsList && !IsBoolean && !IsEnum; } }
            public bool HasDescription { get { return !string.IsNullOrWhiteSpace(Description); } }
            public bool HasValueDetail { get { return !string.IsNullOrWhiteSpace(ValueDetail); } }
            public bool IsExpandable { get; private set; }
            public IReadOnlyList<string> VisibleItems { get; private set; }
            public string ToggleText { get; private set; }

            public ConfigRowItem(string key, string friendlyName, string description, string rawValue, string badge,
                string valueText, string valueDetail, string hint, List<string> items, string expandText,
                string collapseText, bool isBoolean = false, bool isEnum = false)
            {
                Key = key ?? "";
                FriendlyName = string.IsNullOrWhiteSpace(friendlyName) ? Key : friendlyName;
                Description = description ?? "";
                RawValue = rawValue ?? "";
                BadgeText = badge ?? "";
                HintText = hint ?? "";
                ValueText = valueText ?? "";
                ValueDetail = valueDetail ?? "";
                _items = items ?? new List<string>();
                _expandText = expandText ?? "";
                _collapseText = collapseText ?? "";
                IsList = items != null && items.Count > 0;
                IsBoolean = isBoolean;
                IsEnum = isEnum;
                bool parsed;
                _isOn = IsBoolean && bool.TryParse(RawValue, out parsed) && parsed;
                IsExpandable = IsList && _items.Count > CollapsedItemLimit;
                _expanded = !IsExpandable;
                RefreshVisibleItems();
                ToggleText = _expanded ? _collapseText : Loc.Format("Config_ExpandAllCount", _items.Count);
            }

            public void SetBooleanState(bool isOn, string rawValue)
            {
                if (!IsBoolean) return;
                IsOn = isOn;
                RawValue = rawValue ?? (isOn ? "True" : "False");
                ValueText = Loc.Get(isOn ? "Config_ValueOn" : "Config_ValueOff");
                ValueDetail = Loc.Format("Config_RawValue", RawValue);
                Raise("RawValue");
                Raise("ValueText");
                Raise("ValueDetail");
            }

            public void SetEnumState(string rawValue, string valueText)
            {
                if (!IsEnum) return;
                RawValue = rawValue ?? "";
                ValueText = valueText ?? RawValue;
                ValueDetail = Loc.Format("Config_RawValue", RawValue);
                Raise("RawValue");
                Raise("ValueText");
                Raise("ValueDetail");
            }

            public void Toggle()
            {
                if (!IsExpandable) return;
                _expanded = !_expanded;
                RefreshVisibleItems();
                ToggleText = _expanded ? _collapseText : Loc.Format("Config_ExpandAllCount", _items.Count);
                Raise("ToggleText");
            }

            public bool Matches(string query)
            {
                if (string.IsNullOrWhiteSpace(query)) return true;
                if (Contains(Key, query) || Contains(FriendlyName, query) || Contains(Description, query)
                    || Contains(RawValue, query) || Contains(HintText, query) || Contains(BadgeText, query)
                    || Contains(ValueText, query)) return true;
                foreach (var item in _items)
                {
                    if (Contains(item, query)) return true;
                }
                return false;
            }

            private static bool Contains(string text, string query)
            {
                return !string.IsNullOrEmpty(text)
                       && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            private void RefreshVisibleItems()
            {
                if (!IsList)
                {
                    VisibleItems = new List<string>();
                }
                else if (_expanded || _items.Count <= CollapsedItemLimit)
                {
                    VisibleItems = new List<string>(_items);
                }
                else
                {
                    VisibleItems = _items.Take(CollapsedItemLimit).ToList();
                }
                Raise("VisibleItems");
            }

            private void Raise(string name)
            {
                var handler = PropertyChanged;
                if (handler != null) handler(this, new PropertyChangedEventArgs(name));
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        private sealed class DirectoryItemView
        {
            public string Name { get; set; }
            public string Path { get; set; }
            public string Kind { get; set; }
            public string Glyph { get; set; }
            public string MetaText { get; set; }
            public string PurposeText { get; set; }
        }

        private enum ViewerMode
        {
            None,
            Directory,
            XmlConfig,
            JsonFile,
            Log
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
        private readonly List<string> _configReturnStack = new List<string>();
        private readonly List<ConfigRowItem> _allConfigRows = new List<ConfigRowItem>();
        private ViewerMode _viewerMode = ViewerMode.None;
        private bool _xmlStructuredAvailable;
        private bool _jsonPrettyAvailable;
        private bool _showRawSource;
        private bool _suppressConfigSearch;
        private string _rawFileText = "";
        private string _prettyFileText = "";
        private string _structuredJsonText = "";
        private string _currentCopyText = "";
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

            if (_viewerMode == ViewerMode.Log && !string.IsNullOrWhiteSpace(_selectedConfigPath)
                && File.Exists(_selectedConfigPath))
                RenderLogContent();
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
                SetStatus(Loc.Format("StatusBar_Error", scan.Errors[0]));
            else
                SetStatus(Loc.Get("StatusBar_Ready"));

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
                        SetStatus(Loc.Get("StatusBar_Ready"));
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
            _configReturnStack.Clear();
            var items = new List<ConfigItem>();
            var dirs = _configService.GetUsefulDirectories();
            for (var i = 0; i < dirs.Count; i++)
            {
                var dir = dirs[i];
                items.Add(new ConfigItem
                {
                    DisplayName = dir.Name + "\\",
                    Path = dir.Path,
                    IsLog = false,
                    IsDirectory = true,
                    SizeText = FormatBytes(dir.TotalBytes) + " · " + dir.FileCount + " files",
                    PurposeText = Loc.Get(dir.PurposeKey),
                    GroupHeader = i == 0 ? Loc.Get("Config_GroupFolders") : null
                });
            }

            var configFiles = _configService.GetConfigFiles();
            for (var i = 0; i < configFiles.Count; i++)
            {
                var item = MakeConfigItem(configFiles[i], false);
                item.GroupHeader = i == 0 ? Loc.Get("Config_GroupConfigs") : null;
                items.Add(item);
            }

            var firstLog = true;
            var logPath = _configService.LogPath;
            if (!string.IsNullOrWhiteSpace(logPath) && File.Exists(logPath))
            {
                var item = MakeConfigItem(logPath, true);
                item.GroupHeader = firstLog ? Loc.Get("Config_GroupLogs") : null;
                firstLog = false;
                items.Add(item);
            }

            var mgrLog = _configService.ManagerLogPath;
            if (!string.IsNullOrWhiteSpace(mgrLog) && File.Exists(mgrLog))
            {
                var item = MakeConfigItem(mgrLog, true);
                item.GroupHeader = firstLog ? Loc.Get("Config_GroupLogs") : null;
                firstLog = false;
                items.Add(item);
            }

            ConfigCards.ItemsSource = items;
            if (items.Count > 0)
            {
                var firstFile = items.FirstOrDefault(i => !i.IsDirectory) ?? items[0];
                SelectConfigCard(firstFile);
            }
            else
            {
                _selectedConfigPath = null;
                ShowMessage(Loc.Get("Config_NoFiles"));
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

            _configReturnStack.Clear();
            ShowConfigPath(item.Path);
        }

        private void ConfigBack_Click(object sender, RoutedEventArgs e)
        {
            if (_configReturnStack.Count == 0) return;
            var previous = _configReturnStack[_configReturnStack.Count - 1];
            _configReturnStack.RemoveAt(_configReturnStack.Count - 1);
            ShowConfigPath(previous);
        }

        private void ConfigViewerRefresh_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_selectedConfigPath))
                ShowConfigPath(_selectedConfigPath);
        }

        private void ShowConfigPath(string path)
        {
            _selectedConfigPath = path;
            ResetConfigSearch();
            ConfigBackButton.Visibility = _configReturnStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(path))
            {
                ShowMessage(Loc.Get("Config_NoFiles"));
                return;
            }
            if (Directory.Exists(path))
            {
                RenderDirectory(path);
                return;
            }
            if (!File.Exists(path))
            {
                ShowMessage(Loc.Get("Config_NoFiles"));
                return;
            }
            if (_configService.IsLogFile(path))
            {
                RenderLog(path);
                return;
            }
            if (_configService.IsJsonFile(path))
            {
                RenderJson(path);
                return;
            }
            RenderTextOrConfig(path);
        }

        private void SetViewerHeader(string title, string meta, string tooltip)
        {
            ConfigViewerTitle.Text = title ?? "";
            ConfigViewerMeta.Text = meta ?? "";
            ConfigViewerMeta.ToolTip = tooltip;
        }

        private void ShowMessage(string message)
        {
            _viewerMode = ViewerMode.None;
            _selectedConfigPath = null;
            _showRawSource = false;
            _xmlStructuredAvailable = false;
            _jsonPrettyAvailable = false;
            _currentCopyText = message ?? "";
            SetViewerHeader("", "", null);
            ConfigNoticeBar.Visibility = Visibility.Collapsed;
            ConfigStructuredScroll.Visibility = Visibility.Collapsed;
            ConfigDirectoryScroll.Visibility = Visibility.Collapsed;
            LogRichText.Visibility = Visibility.Collapsed;
            ConfigStructuredEmptyText.Visibility = Visibility.Collapsed;
            ConfigText.Visibility = Visibility.Visible;
            ConfigText.Text = message ?? "";
            ConfigSearchPanel.Visibility = Visibility.Collapsed;
            BtnConfigMode.Visibility = Visibility.Collapsed;
            BtnCopyStructured.Visibility = Visibility.Collapsed;
            ChkOnlyErrors.Visibility = Visibility.Collapsed;
            ConfigBackButton.Visibility = _configReturnStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RenderDirectory(string path)
        {
            _viewerMode = ViewerMode.Directory;
            _showRawSource = false;
            _xmlStructuredAvailable = false;
            _jsonPrettyAvailable = false;
            _currentCopyText = path;

            var entries = _configService.ListDirectory(path);
            var views = entries.Select(e => new DirectoryItemView
            {
                Name = e.Name,
                Path = e.Path,
                Kind = e.Kind,
                Glyph = e.IsDirectory ? "\uE8B7" : "\uE8A5",
                MetaText = e.IsDirectory
                    ? Loc.Format("Config_ItemCount", e.ChildCount)
                    : FormatBytes(e.SizeBytes) + " · " + e.ModifiedLocal.ToString("yyyy-MM-dd HH:mm"),
                PurposeText = ResolveDirectoryItemPurpose(e)
            }).ToList();

            SetViewerHeader(Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) + "\\",
                path + " · " + Loc.Format("Config_ItemCount", views.Count), path);
            ConfigDirectoryItems.ItemsSource = views;
            ConfigNoticeBar.Visibility = views.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ConfigNoticeText.Text = views.Count == 0 ? Loc.Get("Config_EmptyDir") : "";
            ConfigDirectoryScroll.Visibility = Visibility.Visible;
            ConfigStructuredScroll.Visibility = Visibility.Collapsed;
            ConfigText.Visibility = Visibility.Collapsed;
            LogRichText.Visibility = Visibility.Collapsed;
            ConfigStructuredEmptyText.Visibility = Visibility.Collapsed;
            ConfigSearchPanel.Visibility = Visibility.Collapsed;
            BtnConfigMode.Visibility = Visibility.Collapsed;
            BtnCopyStructured.Visibility = Visibility.Collapsed;
            ChkOnlyErrors.Visibility = Visibility.Collapsed;
            ConfigRawInfoBar.Visibility = Visibility.Collapsed;
        }

        private static bool NameEquals(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private string ResolveDirectoryItemPurpose(ConfigFileEntry entry)
        {
            if (entry == null) return Loc.Get("Dir_PurposeGenericFile");
            var name = entry.Name ?? "";
            var parentName = "";
            try
            {
                var dir = Path.GetDirectoryName(entry.Path);
                if (!string.IsNullOrEmpty(dir))
                    parentName = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            catch
            {
            }

            if (entry.IsDirectory)
            {
                if (NameEquals(name, "QuickLook.Plugin")) return Loc.Get("Dir_PurposePlugins");
                if (NameEquals(name, "PluginManager")) return Loc.Get("Dir_PurposeManager");
                if (NameEquals(name, "WebView2_Data")) return Loc.Get("Dir_PurposeWebView2Data");
                if (NameEquals(name, "WebViewPlus_Data")) return Loc.Get("Dir_PurposeWebViewPlusData");
                if (NameEquals(parentName, "QuickLook.Plugin")) return Loc.Get("Dir_PurposePluginFolder");
                return Loc.Get("Dir_PurposeGenericFolder");
            }

            if (NameEquals(name, "QuickLook.config")) return Loc.Get("Dir_PurposeMainConfig");
            if (NameEquals(name, "QuickLook.Exception.log")) return Loc.Get("Dir_PurposeExceptionLog");
            if (NameEquals(name, "manager.log")) return Loc.Get("Dir_PurposeManagerLog");
            if (NameEquals(name, "Translations.config")) return Loc.Get("Dir_PurposeTranslations");
            if (name.StartsWith("QuickLook.Plugin.Metadata", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".config", StringComparison.OrdinalIgnoreCase))
                return Loc.Get("Dir_PurposePluginMetadata");
            if (name.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(".config", StringComparison.OrdinalIgnoreCase))
                return Loc.Format("Dir_PurposePluginConfig",
                    name.Substring("QuickLook.Plugin.".Length, name.Length - "QuickLook.Plugin.".Length - ".config".Length));
            if (NameEquals(name, "catalog.json")) return Loc.Get("Dir_PurposeCatalogJson");
            if (NameEquals(name, "custom-sources.json")) return Loc.Get("Dir_PurposeCustomSourcesJson");
            if (NameEquals(name, "release-cache.json")) return Loc.Get("Dir_PurposeReleaseCacheJson");

            var ext = Path.GetExtension(name) ?? "";
            if (string.Equals(ext, ".log", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeLogGeneric");
            if (string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeJsonGeneric");
            if (string.Equals(ext, ".config", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeConfigGeneric");
            if (string.Equals(ext, ".dll", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeDll");
            if (string.Equals(ext, ".qlplugin", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeQlplugin");
            if (string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)) return Loc.Get("Dir_PurposeExe");
            if (string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".gif", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".svg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".ico", StringComparison.OrdinalIgnoreCase))
                return Loc.Get("Dir_PurposeImage");
            if (string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase))
                return Loc.Get("Dir_PurposeTextDoc");
            return Loc.Get("Dir_PurposeGenericFile");
        }

        private void RenderTextOrConfig(string path)
        {
            _viewerMode = ViewerMode.XmlConfig;
            _rawFileText = _configService.ReadText(path);
            _prettyFileText = "";
            _structuredJsonText = "";
            _xmlStructuredAvailable = false;
            _jsonPrettyAvailable = false;
            _showRawSource = false;
            _allConfigRows.Clear();
            _currentCopyText = _rawFileText;

            var info = new FileInfo(path);
            SetViewerHeader(info.Name,
                path + " · " + FormatBytes(info.Length) + " · " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                path);

            var parse = ConfigLogService.ParseConfigXml(_rawFileText);
            var canUseStructured = parse.Success;
            if (canUseStructured)
            {
                _xmlStructuredAvailable = true;
                BuildConfigRows(parse.Entries);
                UpdateConfigOverview(info, path, parse.Entries);
                _structuredJsonText = BuildStructuredJson(parse.Entries);
                SetNotice(parse.Entries.Count == 0 ? Loc.Get("Config_EmptySettingsStructured") : null);
            }
            else
            {
                _allConfigRows.Clear();
                SetNotice(Loc.Format("Config_ParseFallback", parse.Error ?? ""));
            }

            UpdateXmlConfigView();
        }

        private void RenderJson(string path)
        {
            _viewerMode = ViewerMode.JsonFile;
            _rawFileText = _configService.ReadText(path);
            _prettyFileText = "";
            _structuredJsonText = "";
            _xmlStructuredAvailable = false;
            _jsonPrettyAvailable = ConfigLogService.TryFormatJson(_rawFileText, out _prettyFileText);
            _showRawSource = false;
            _allConfigRows.Clear();
            _currentCopyText = _rawFileText;

            var info = new FileInfo(path);
            SetViewerHeader(info.Name,
                path + " · " + FormatBytes(info.Length) + " · " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                path);
            SetNotice(_jsonPrettyAvailable
                ? null
                : Loc.Format("Config_InvalidJson", "JSON parse error"));
            UpdateJsonView();
        }

        private void RenderLog(string path)
        {
            _viewerMode = ViewerMode.Log;
            _xmlStructuredAvailable = false;
            _jsonPrettyAvailable = false;
            _showRawSource = false;
            _allConfigRows.Clear();
            _rawFileText = _configService.ReadText(path);
            _currentCopyText = _rawFileText;

            var info = new FileInfo(path);
            SetViewerHeader(info.Name,
                path + " · " + FormatBytes(info.Length) + " · " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                path);
            SetNotice(null);
            RenderLogContent();
            UpdateLogView();
        }

        private void RenderLogContent()
        {
            var lines = ConfigLogService.ParseLogLines(_rawFileText ?? "", _onlyErrors);
            LogRichText.Document.Blocks.Clear();
            if (lines.Count == 0)
            {
                LogRichText.Document.Blocks.Add(new Paragraph(new Run(Loc.Get("Config_LogNoMatch")))
                {
                    Margin = new Thickness(0),
                    Foreground = GetResourceBrush("PanelSecondary", Brushes.Gray)
                });
                return;
            }

            var displayed = lines;
            const int maxLines = 3000;
            if (lines.Count > maxLines)
            {
                displayed = lines.Skip(lines.Count - maxLines).ToList();
                SetNotice(Loc.Format("Config_LogTruncated", maxLines, lines.Count));
            }
            else
            {
                SetNotice(null);
            }

            var secondary = GetResourceBrush("PanelSecondary", Brushes.Gray);
            var danger = GetResourceBrush("PanelDanger", Brushes.IndianRed);
            var warn = GetResourceBrush("PanelWarn", Brushes.Goldenrod);
            var normal = GetResourceBrush("PanelForeground", Brushes.White);

            foreach (var line in displayed)
            {
                var p = new Paragraph { Margin = new Thickness(0, 0, 0, 1), LineHeight = 16 };
                p.Inlines.Add(new Run(line.LineNumber.ToString().PadLeft(5) + "  ")
                {
                    Foreground = secondary
                });
                Brush foreground;
                if (string.Equals(line.Level, "Error", StringComparison.Ordinal)) foreground = danger;
                else if (string.Equals(line.Level, "Warn", StringComparison.Ordinal)) foreground = warn;
                else foreground = normal;
                p.Inlines.Add(new Run(line.Text) { Foreground = foreground });
                LogRichText.Document.Blocks.Add(p);
            }
        }

        private Brush GetResourceBrush(string key, Brush fallback)
        {
            return TryFindResource(key) as Brush ?? fallback;
        }

        private static readonly HashSet<string> KnownConfigKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "ShowTrayIcon", "UseTransparency", "WindowBackdrop", "WindowBackgroundColor", "Topmost",
            "ShowInTaskbar", "AutoCloseHolding", "CloseOnLostFocus", "ShowReload", "AutoReload",
            "FocusWindowOnOpen", "ShowWindowTransition", "DisableAutoUpdateCheck", "LastUpdateTicks",
            "ProcessRenderMode", "TriedUnblock", "UseExtensionAllowlist", "ExtensionAllowlist",
            "ExtensionBlocklist", "LastTheme", "UseColorProfile", "UseNativeProvider", "RenderSvgWeb",
            "ShouldLoop", "VolumeDouble", "UseHardwareAcceleration", "CheckPreviewHandler",
            "AlwaysUnblockProtectedView", "ToggleTocKey", "LastPreviewMode", "ShowLineNumbers", "WordWrap",
            "UseFormatDetector", "AllowDarkTheme", "FontFamily", "FontSize", "ExtensionList",
            "WindowWidth", "WindowHeight", "DetectEncoding"
        };

        private void ResolveConfigKeyDescription(string key, out string friendlyName, out string description)
        {
            if (!string.IsNullOrEmpty(key) && KnownConfigKeys.Contains(key))
            {
                var titleKey = "CfgTip_" + key + "_Title";
                var title = Loc.Get(titleKey);
                friendlyName = string.Equals(title, titleKey, StringComparison.Ordinal) ? SplitKeyWords(key) : title;
                var descKey = "CfgTip_" + key + "_Desc";
                var desc = Loc.Get(descKey);
                description = string.Equals(desc, descKey, StringComparison.Ordinal) ? "" : desc;
                return;
            }
            friendlyName = SplitKeyWords(key);
            description = "";
        }

        private static string SplitKeyWords(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "";
            var builder = new System.Text.StringBuilder(key.Length + 6);
            for (var i = 0; i < key.Length; i++)
            {
                var c = key[i];
                if (i > 0 && char.IsUpper(c) && (char.IsLower(key[i - 1]) || (i + 1 < key.Length && char.IsLower(key[i + 1]))))
                    builder.Append(' ');
                builder.Append(c);
            }
            return builder.ToString();
        }

        private void UpdateConfigOverview(FileInfo info, string path, IReadOnlyList<ConfigSettingEntry> entries)
        {
            var fileName = Path.GetFileNameWithoutExtension(path);
            string owner;
            if (string.Equals(fileName, "QuickLook", StringComparison.OrdinalIgnoreCase))
            {
                owner = Loc.Get("Config_FileMain");
            }
            else if (fileName.StartsWith("QuickLook.Plugin.", StringComparison.OrdinalIgnoreCase))
            {
                owner = Loc.Format("Config_FilePlugin", fileName.Substring("QuickLook.Plugin.".Length));
            }
            else
            {
                owner = fileName;
            }

            var hasClickable = entries.Any(e => string.Equals(e.Kind, "bool", StringComparison.Ordinal))
                              || entries.Any(e => ConfigLogService.GetEnumOptions(e.Key) != null);
            ConfigOverviewSummary.Text = Loc.Format(hasClickable ? "Config_FileSummaryToggle" : "Config_FileSummary",
                owner, entries.Count);
            var xmlVersion = "";
            var xmlEncoding = "";
            string xmlStandalone;
            string xmlRoot;
            ParseXmlHeader(_rawFileText, out xmlVersion, out xmlEncoding, out xmlStandalone, out xmlRoot);
            ConfigOverviewEncodingChip.Text = Loc.Format("Config_EncodingChip",
                string.IsNullOrWhiteSpace(xmlVersion) ? "1.0" : xmlVersion,
                string.IsNullOrWhiteSpace(xmlEncoding) ? Loc.Get("Config_EncodingUnknown") : xmlEncoding);
            ConfigOverviewFieldsChip.Text = Loc.Format("Config_FieldsCountChip", entries.Count);
            ConfigOverviewReadOnlyChip.Text = Loc.Get(hasClickable ? "Config_ToggleableChip" : "Config_ReadOnlyChip");
            ConfigOverviewSizeChip.Text = Loc.Format("Config_SizeChip", FormatBytes(info.Length));
            ConfigOverviewModifiedChip.Text = Loc.Format("Config_ModifiedChip", info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
            ConfigRowsCard.Visibility = entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string ExtractXmlAttribute(string attributes, string name)
        {
            if (string.IsNullOrEmpty(attributes)) return "";
            var match = Regex.Match(attributes, name + @"\s*=\s*[""']([^""']*)[""']",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success ? match.Groups[1].Value : "";
        }

        private static void ParseXmlHeader(string text, out string version, out string encoding,
            out string standalone, out string root)
        {
            version = "";
            encoding = "";
            standalone = "";
            root = "";
            var xml = text ?? "";
            var declaration = Regex.Match(xml, @"<\?xml\s+(?<attrs>.*?)\?>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (declaration.Success)
            {
                var attrs = declaration.Groups["attrs"].Value;
                version = ExtractXmlAttribute(attrs, "version");
                encoding = ExtractXmlAttribute(attrs, "encoding");
                standalone = ExtractXmlAttribute(attrs, "standalone");
            }
            var body = Regex.Replace(xml, @"<\?xml\s+.*?\?>", "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var rootMatch = Regex.Match(body, @"<\s*(?<name>[A-Za-z_][A-Za-z0-9_.\-:]*)");
            if (rootMatch.Success) root = rootMatch.Groups["name"].Value;
        }

        private void UpdateRawXmlInfo()
        {
            var show = _viewerMode == ViewerMode.XmlConfig && !string.IsNullOrWhiteSpace(_rawFileText)
                       && (!_xmlStructuredAvailable || _showRawSource);
            if (!show)
            {
                ConfigRawInfoBar.Visibility = Visibility.Collapsed;
                ConfigRawInfoText.Text = "";
                return;
            }

            string version;
            string encoding;
            string standalone;
            string root;
            ParseXmlHeader(_rawFileText, out version, out encoding, out standalone, out root);

            string declarationText;
            if (!string.IsNullOrWhiteSpace(version) || !string.IsNullOrWhiteSpace(encoding)
                || !string.IsNullOrWhiteSpace(standalone))
            {
                var standalonePart = string.IsNullOrWhiteSpace(standalone)
                    ? ""
                    : Loc.Format("Config_RawXmlStandalone", standalone);
                declarationText = Loc.Format("Config_RawXmlDecl",
                    string.IsNullOrWhiteSpace(version) ? "?" : version,
                    string.IsNullOrWhiteSpace(encoding) ? "?" : encoding,
                    standalonePart);
            }
            else
            {
                declarationText = Loc.Get("Config_RawXmlDeclMissing");
            }

            var parse = ConfigLogService.ParseConfigXml(_rawFileText);
            string rootText;
            if (string.IsNullOrWhiteSpace(root) || !parse.Success)
                rootText = Loc.Get("Config_RawXmlRootInvalid");
            else if (parse.Entries.Count == 0)
                rootText = Loc.Format("Config_RawXmlRootEmpty", root);
            else
                rootText = Loc.Format("Config_RawXmlRoot", root, parse.Entries.Count);

            ConfigRawInfoText.Text = declarationText + "\n" + rootText;
            ConfigRawInfoBar.Visibility = Visibility.Visible;
        }

        private void BuildConfigRows(IReadOnlyList<ConfigSettingEntry> entries)
        {
            _allConfigRows.Clear();
            foreach (var entry in entries)
            {
                var badge = Loc.Get("Config_Type" + Capitalize(entry.Kind));
                string friendlyName;
                string description;
                ResolveConfigKeyDescription(entry.Key, out friendlyName, out description);
                string hint = "";
                string valueText = entry.Value ?? "";
                string valueDetail = "";
                List<string> items = null;
                var isEnum = false;

                if (string.Equals(entry.Kind, "bool", StringComparison.Ordinal))
                {
                    bool parsedBool;
                    var isOn = bool.TryParse(entry.Value, out parsedBool) && parsedBool;
                    valueText = Loc.Get(isOn ? "Config_ValueOn" : "Config_ValueOff");
                    valueDetail = Loc.Format("Config_RawValue", entry.Value ?? "");
                    hint = Loc.Get("Config_BoolHint");
                }
                else if (string.Equals(entry.Kind, "number", StringComparison.Ordinal))
                {
                    hint = Loc.Get("Config_TypeNumberHint");
                    if (string.Equals(entry.Key, "LastTheme", StringComparison.Ordinal))
                    {
                        isEnum = true;
                        valueText = FormatEnumValueText(entry.Key, entry.Value);
                        valueDetail = Loc.Format("Config_RawValue", entry.Value ?? "");
                        hint = Loc.Get("Config_EnumHint");
                    }
                    else if (string.Equals(entry.Key, "LastPreviewMode", StringComparison.Ordinal))
                    {
                        isEnum = true;
                        valueText = FormatEnumValueText(entry.Key, entry.Value);
                        valueDetail = Loc.Format("Config_RawValue", entry.Value ?? "");
                        hint = Loc.Get("Config_EnumHint");
                    }
                    else if (string.Equals(entry.Key, "ProcessRenderMode", StringComparison.Ordinal))
                    {
                        isEnum = true;
                        valueText = FormatEnumValueText(entry.Key, entry.Value);
                        valueDetail = Loc.Format("Config_RawValue", entry.Value ?? "");
                        hint = Loc.Get("Config_EnumHint");
                    }
                    else if (string.Equals(entry.Key, "WindowWidth", StringComparison.Ordinal)
                             || string.Equals(entry.Key, "WindowHeight", StringComparison.Ordinal))
                    {
                        valueText = (entry.Value ?? "") + " px";
                        hint = "";
                    }
                }
                else if (string.Equals(entry.Kind, "ticks", StringComparison.Ordinal))
                {
                    if (entry.TicksTime.HasValue)
                    {
                        valueText = entry.TicksTime.Value.ToString("yyyy-MM-dd HH:mm:ss");
                        valueDetail = Loc.Format("Config_RawValue", entry.Value ?? "");
                        hint = "";
                    }
                    else
                    {
                        hint = Loc.Format("Config_TypeTicksHint", entry.Value ?? "");
                    }
                }
                else if (string.Equals(entry.Kind, "list", StringComparison.Ordinal))
                {
                    items = entry.ListItems ?? new List<string>();
                    valueText = "";
                    hint = Loc.Format("Config_ListCount", items.Count);
                }
                else if (string.Equals(entry.Kind, "empty", StringComparison.Ordinal))
                {
                    valueText = Loc.Get("Config_EmptyValue");
                }
                else if (string.Equals(entry.Key, "WindowBackdrop", StringComparison.Ordinal))
                {
                    isEnum = true;
                    valueText = FormatEnumValueText(entry.Key, entry.Value);
                    hint = Loc.Get("Config_EnumHint");
                }
                else
                {
                    hint = Loc.Get("Config_TypeTextHint");
                }

                _allConfigRows.Add(new ConfigRowItem(entry.Key, friendlyName, description, entry.Value, badge,
                    valueText, valueDetail, hint, items, Loc.Get("Config_ExpandAll"), Loc.Get("Config_Collapse"),
                    string.Equals(entry.Kind, "bool", StringComparison.Ordinal), isEnum));
            }
        }

        private static string Capitalize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Text";
            return char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        private static string FormatEnumValueText(string key, string raw)
        {
            var value = (raw ?? "").Trim();
            if (string.Equals(key, "LastTheme", StringComparison.Ordinal))
            {
                if (value == "0") return Loc.Get("Config_ThemeNone");
                if (value == "1") return Loc.Get("Config_ThemeDark");
                if (value == "2") return Loc.Get("Config_ThemeLight");
                return value;
            }
            if (string.Equals(key, "LastPreviewMode", StringComparison.Ordinal))
            {
                if (value == "0") return Loc.Get("Config_PreviewPangram");
                if (value == "1") return Loc.Get("Config_PreviewIconFont");
                return value;
            }
            if (string.Equals(key, "ProcessRenderMode", StringComparison.Ordinal))
            {
                if (value == "0") return Loc.Get("Config_RenderDefault");
                if (value == "1") return Loc.Get("Config_RenderSoftware");
                return value;
            }
            return value;
        }

        private static string BuildStructuredJson(IReadOnlyList<ConfigSettingEntry> entries)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in entries)
                map[entry.Key] = entry.Value ?? "";
            return Newtonsoft.Json.JsonConvert.SerializeObject(map, Newtonsoft.Json.Formatting.Indented);
        }

        private void SetNotice(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                ConfigNoticeBar.Visibility = Visibility.Collapsed;
                ConfigNoticeText.Text = "";
            }
            else
            {
                ConfigNoticeText.Text = text;
                ConfigNoticeBar.Visibility = Visibility.Visible;
            }
        }

        private void UpdateXmlConfigView()
        {
            var structured = _viewerMode == ViewerMode.XmlConfig && _xmlStructuredAvailable && !_showRawSource;
            ConfigStructuredScroll.Visibility = structured ? Visibility.Visible : Visibility.Collapsed;
            ConfigDirectoryScroll.Visibility = Visibility.Collapsed;
            LogRichText.Visibility = Visibility.Collapsed;
            ConfigText.Visibility = structured ? Visibility.Collapsed : Visibility.Visible;
            ConfigText.Text = structured ? "" : _rawFileText;

            ConfigSearchPanel.Visibility = structured && _allConfigRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnConfigMode.Visibility = _xmlStructuredAvailable ? Visibility.Visible : Visibility.Collapsed;
            BtnConfigModeText.Text = structured ? Loc.Get("Config_ViewRaw") : Loc.Get("Config_ViewStructured");
            BtnCopyStructured.Visibility = structured && _allConfigRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ChkOnlyErrors.Visibility = Visibility.Collapsed;
            ConfigBackButton.Visibility = _configReturnStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (structured) ApplyConfigFilter();
            else ConfigStructuredEmptyText.Visibility = Visibility.Collapsed;
            UpdateRawXmlInfo();
        }

        private void UpdateJsonView()
        {
            var showPretty = _viewerMode == ViewerMode.JsonFile && _jsonPrettyAvailable && !_showRawSource;
            ConfigStructuredScroll.Visibility = Visibility.Collapsed;
            ConfigDirectoryScroll.Visibility = Visibility.Collapsed;
            LogRichText.Visibility = Visibility.Collapsed;
            ConfigText.Visibility = Visibility.Visible;
            ConfigText.Text = showPretty ? _prettyFileText : _rawFileText;
            ConfigSearchPanel.Visibility = Visibility.Collapsed;
            BtnConfigMode.Visibility = _jsonPrettyAvailable ? Visibility.Visible : Visibility.Collapsed;
            BtnConfigModeText.Text = showPretty ? Loc.Get("Config_ViewRaw") : Loc.Get("Config_ViewFormatted");
            BtnCopyStructured.Visibility = Visibility.Collapsed;
            ChkOnlyErrors.Visibility = Visibility.Collapsed;
            ConfigStructuredEmptyText.Visibility = Visibility.Collapsed;
            ConfigBackButton.Visibility = _configReturnStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ConfigRawInfoBar.Visibility = Visibility.Collapsed;
        }

        private void UpdateLogView()
        {
            ConfigStructuredScroll.Visibility = Visibility.Collapsed;
            ConfigDirectoryScroll.Visibility = Visibility.Collapsed;
            ConfigText.Visibility = Visibility.Collapsed;
            LogRichText.Visibility = Visibility.Visible;
            ConfigSearchPanel.Visibility = Visibility.Collapsed;
            BtnConfigMode.Visibility = Visibility.Collapsed;
            BtnCopyStructured.Visibility = Visibility.Collapsed;
            ChkOnlyErrors.Visibility = Visibility.Visible;
            ConfigStructuredEmptyText.Visibility = Visibility.Collapsed;
            ConfigBackButton.Visibility = _configReturnStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ConfigRawInfoBar.Visibility = Visibility.Collapsed;
        }

        private void ApplyConfigFilter()
        {
            IEnumerable<ConfigRowItem> rows = _allConfigRows;
            var query = ConfigSearchBox.Text == null ? "" : ConfigSearchBox.Text.Trim();
            if (query.Length > 0) rows = rows.Where(r => r.Matches(query));
            var list = rows.ToList();
            ConfigRows.ItemsSource = list;
            ConfigStructuredEmptyText.Visibility =
                list.Count == 0 && _allConfigRows.Count > 0 && _viewerMode == ViewerMode.XmlConfig
                && _xmlStructuredAvailable && !_showRawSource
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void ResetConfigSearch()
        {
            _suppressConfigSearch = true;
            try
            {
                ConfigSearchBox.Text = "";
                if (ConfigSearchPlaceholder != null)
                    ConfigSearchPlaceholder.Visibility = Visibility.Visible;
            }
            finally
            {
                _suppressConfigSearch = false;
            }
        }

        private void ConfigSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (ConfigSearchPlaceholder != null)
                ConfigSearchPlaceholder.Visibility = string.IsNullOrEmpty(ConfigSearchBox.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            if (_suppressConfigSearch) return;
            if (_viewerMode == ViewerMode.XmlConfig && _xmlStructuredAvailable && !_showRawSource)
                ApplyConfigFilter();
        }

        private void BtnConfigMode_Click(object sender, RoutedEventArgs e)
        {
            if (_viewerMode == ViewerMode.XmlConfig && _xmlStructuredAvailable)
            {
                _showRawSource = !_showRawSource;
                UpdateXmlConfigView();
            }
            else if (_viewerMode == ViewerMode.JsonFile && _jsonPrettyAvailable)
            {
                _showRawSource = !_showRawSource;
                UpdateJsonView();
            }
        }

        private void BtnCopyStructured_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_structuredJsonText)) return;
            try
            {
                Clipboard.SetText(_structuredJsonText);
                SetStatus(Loc.Get("Config_Copied"));
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("StatusBar_Error", HttpHelper.Describe(ex)));
            }
        }

        private void ConfigRowToggle_Click(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element == null ? null : element.Tag as ConfigRowItem;
            if (row != null) row.Toggle();
        }

        private void ConfigBoolToggle_Click(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element == null ? null : element.Tag as ConfigRowItem;
            if (row == null || !row.IsBoolean || string.IsNullOrWhiteSpace(_selectedConfigPath)) return;

            var next = !row.IsOn;
            string error;
            if (!_configService.TrySetBooleanSetting(_selectedConfigPath, row.Key, next, out error))
            {
                SetStatus(Loc.Format("Config_BoolSaveFailed", error ?? ""));
                return;
            }

            row.SetBooleanState(next, next ? "True" : "False");
            RefreshConfigAfterWrite(Loc.Format("Config_BoolSaved", row.FriendlyName,
                Loc.Get(next ? "Config_ValueOn" : "Config_ValueOff")));
        }

        private void ConfigEnumCycle_Click(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var row = element == null ? null : element.Tag as ConfigRowItem;
            if (row == null || !row.IsEnum || string.IsNullOrWhiteSpace(_selectedConfigPath)) return;

            var options = ConfigLogService.GetEnumOptions(row.Key);
            if (options == null || options.Count == 0) return;
            var index = -1;
            for (var i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i], row.RawValue ?? "", StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            var next = options[(index + 1) % options.Count];
            string error;
            if (!_configService.TrySetEnumSetting(_selectedConfigPath, row.Key, next, out error))
            {
                SetStatus(Loc.Format("Config_BoolSaveFailed", error ?? ""));
                return;
            }

            var nextText = FormatEnumValueText(row.Key, next);
            row.SetEnumState(next, nextText);
            RefreshConfigAfterWrite(Loc.Format("Config_EnumSaved", row.FriendlyName, nextText));
        }

        private void RefreshConfigAfterWrite(string statusMessage)
        {
            var path = _selectedConfigPath;
            if (string.IsNullOrWhiteSpace(path)) return;
            var info = new FileInfo(path);
            _rawFileText = _configService.ReadText(path);
            _currentCopyText = _rawFileText;
            var parse = ConfigLogService.ParseConfigXml(_rawFileText);
            if (parse.Success)
            {
                _structuredJsonText = BuildStructuredJson(parse.Entries);
                UpdateConfigOverview(info, path, parse.Entries);
            }
            SetViewerHeader(info.Name,
                path + " · " + FormatBytes(info.Length) + " · " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                path);
            SetStatus(statusMessage);
        }

        private void ConfigDirectoryItem_Click(object sender, MouseButtonEventArgs e)
        {
            var element = sender as FrameworkElement;
            var item = element == null ? null : element.Tag as DirectoryItemView;
            if (item == null) return;
            if (!string.IsNullOrWhiteSpace(_selectedConfigPath))
                _configReturnStack.Add(_selectedConfigPath);
            ShowConfigPath(item.Path);
        }

        private void ConfigDirectoryReveal_Click(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var item = element == null ? null : element.Tag as DirectoryItemView;
            if (item == null || string.IsNullOrWhiteSpace(item.Path)) return;
            if (Directory.Exists(item.Path)) RepairService.OpenFolder(item.Path);
            else RepairService.RevealFile(item.Path);
        }

        private void ChkOnlyErrors_Changed(object sender, RoutedEventArgs e)
        {
            var box = sender as CheckBox;
            _onlyErrors = box != null && box.IsChecked == true;
            if (_viewerMode == ViewerMode.Log && !string.IsNullOrWhiteSpace(_selectedConfigPath))
                RenderLogContent();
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
                SetStatus(Loc.Format("StatusBar_Error", ex.Message));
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
            var text = !string.IsNullOrEmpty(_currentCopyText) ? _currentCopyText : ConfigText.Text;
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                Clipboard.SetText(text);
                SetStatus(Loc.Get("Config_Copied"));
            }
            catch (Exception ex)
            {
                SetStatus(Loc.Format("StatusBar_Error", HttpHelper.Describe(ex)));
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
                SetStatus(Loc.Format("StatusBar_Error", error ?? ""));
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
